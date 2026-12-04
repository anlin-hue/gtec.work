using System.Reflection;
using System.Text.Json;
using GTec.Application.Inventory;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Services.Inventory;
using GTec.Procurix.Web.Areas.Inventory.Controllers;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

// Regression checks only: EF InMemory, actual CookieTempDataProvider and real controller/query.
// No user database, real HTTP server, SQL scripts or Posting are executed.
var checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);checks++;Console.WriteLine("PASS: "+label);}
var services=new ServiceCollection();services.AddLogging();services.AddControllersWithViews();
services.AddDataProtection().UseEphemeralDataProtectionProvider();
using var sp=services.BuildServiceProvider();var provider=sp.GetRequiredService<ITempDataProvider>();
DefaultHttpContext Context(){var h=new DefaultHttpContext();h.Request.Scheme="https";h.Request.Host=new HostString("localhost",32781);return h;}
int HeaderBytes(DefaultHttpContext h)=>System.Text.Encoding.UTF8.GetByteCount(string.Join("\r\n",h.Response.Headers.SetCookie.ToArray()));
var options=new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
await using var db=new ApplicationDbContext(options);
db.Warehouses.Add(new(){Id=1,WarehouseCode="WH-DY",WarehouseName="大園倉庫"});
db.Units.Add(new(){Id=1,UnitCode="PCS",UnitName="個"});
db.Products.Add(new(){Id=1,ProductCode="P-1",ProductName="測試品項",BaseUnitId=1});
db.ProductSkus.Add(new(){Id=1,ProductId=1,SkuCode="S-1",SkuName="測試規格",BaseUnitId=1});
db.OpeningBalanceBatches.AddRange(new OpeningBalanceBatch{Id=1,WarehouseId=1,BatchCode="OB-DY-660-20261027",BatchName="201-row fixture",BatchType="INITIAL",RowVersion=new byte[8]},
 new OpeningBalanceBatch{Id=2,WarehouseId=1,BatchCode="OTHER",BatchName="Other batch",RowVersion=new byte[8]},
 new OpeningBalanceBatch{Id=3,WarehouseId=1,BatchCode="EMPTY",BatchName="Empty batch",RowVersion=new byte[8]});
for(var i=1;i<=201;i++)db.OpeningBalanceItems.Add(new(){Id=i,OpeningBalanceBatchId=1,WarehouseId=1,ProductSkuId=i is >=139 and <=142?null:1,
 Status=i is >=139 and <=142?"Excluded":"Draft",ValidationStatus=i is >=139 and <=142?"Blocking":"Warning",
 ValidationMessage="成本未知，仍可期初開帳。",AvailableQuantity=1,RowVersion=new byte[8]});
db.OpeningBalanceItems.Add(new(){Id=10001,OpeningBalanceBatchId=2,WarehouseId=1,ProductSkuId=1,ValidationStatus="Blocking",AvailableQuantity=1,RowVersion=new byte[8]});
await db.SaveChangesAsync();var query=new InventoryOpeningQueryService(db);
var detail=await query.DetailAsync(1);
Check(detail is {IncludedCount:197,ExcludedCount:4,BlockingCount:0,WarningCount:197,PendingReviewCount:0},"201 total / 197 included / 4 excluded; excluded Blocking does not block");
Check(detail!.Items.TotalCount==201 && detail.Items.Items.Count==20,"detail stays paged at 20 rows");
db.OpeningBalanceItems.Local.Single(i=>i.Id==150).ValidationStatus="Blocking";
db.OpeningBalanceItems.Local.Single(i=>i.Id==151).Status="PendingReview";await db.SaveChangesAsync();
detail=await query.DetailAsync(1);
Check(detail is {BlockingCount:1,PendingReviewCount:1,WarningCount:196},"blocking/pending outside first page are counted; other batch is excluded");
var later=await query.DetailAsync(1,8,20);
Check(later!.BlockingCount==detail!.BlockingCount && later.PendingReviewCount==detail.PendingReviewCount,"summary remains the same on later pages");
Check(later.Items.Items.Any(x=>x.Item.Id==150 && x.Item.ValidationMessage!=null),"persisted reason is loaded on its detail page");
var empty=await query.DetailAsync(3);
Check(empty is {IncludedCount:0,ExcludedCount:0,BlockingCount:0,WarningCount:0,PendingReviewCount:0},"empty batch has zero summary counts");
Check(await query.DetailAsync(999)==null,"missing batch remains not found");
db.OpeningBalanceItems.Local.Single(i=>i.Id==150).ValidationStatus="Warning";
db.OpeningBalanceItems.Local.Single(i=>i.Id==151).Status="Draft";await db.SaveChangesAsync();
var foundation=DispatchProxy.Create<IInventoryFoundationService,FoundationStub>();var stub=(FoundationStub)(object)foundation;
OpeningBalancesController Controller(DefaultHttpContext h)=>new(foundation,query,db,null!,NullLogger<OpeningBalancesController>.Instance,null!){ControllerContext=new(){HttpContext=h},TempData=new TempDataDictionary(h,provider)};
OpeningValidationReport Report(int count,bool blocking=false,bool longMessages=false)=>new(1,Enumerable.Range(1,count).Select(i=>
 new OpeningValidationRow(i,blocking?"Blocking":i is >=139 and <=142?"Excluded":"Warning",
 longMessages?new string('錯',1000):"成本未知，仍可期初開帳。")).ToArray());
var normal=Report(201);stub.Report=normal;
var old=Context();provider.SaveTempData(old,new Dictionary<string,object>{{"OpeningValidation",JsonSerializer.Serialize(normal)}});var oldSize=HeaderBytes(old);
var h=Context();var c=Controller(h);c.TempData["OpeningValidation"]="legacy report";
var action=await c.Action(1,"Check",null,null,CancellationToken.None);
Check(action is RedirectToActionResult {ActionName:"Details"},"Check still redirects to Details");
Check(stub.CheckCalls==1 && stub.OtherCalls==0,"Check calls existing CheckBatchAsync, never Prepare/Post");
Check(!c.TempData.ContainsKey("OpeningValidation"),"legacy report removed; no per-row report stored in TempData");
c.TempData.Save();var normalSize=HeaderBytes(h);
Check(normalSize<4096 && oldSize>normalSize*20,"actual encrypted CookieTempDataProvider stays below 4 KB for 201 results");
Console.WriteLine($"COOKIE_BYTES: legacy={oldSize}, corrected={normalSize}");
stub.Report=Report(5000,longMessages:true);var large=Context();c=Controller(large);await c.Action(1,"Check",null,null,CancellationToken.None);c.TempData.Save();
Check(HeaderBytes(large)==normalSize,"5,000 results do not enlarge the Cookie");
stub.Report=Report(201,true);h=Context();c=Controller(h);await c.Action(1,"Check",null,null,CancellationToken.None);
Check((c.TempData["OpeningSuccess"] as string)?.Contains("阻擋")==true && !c.TempData.ContainsKey("OpeningValidation"),"Blocking feedback stays short and does not hide failure");
db.OpeningBalanceItems.Local.Single(i=>i.Id==151).Status="PendingReview";await db.SaveChangesAsync();
stub.Report=Report(201);h=Context();c=Controller(h);await c.Action(1,"Check",null,null,CancellationToken.None);
Check((c.TempData["OpeningSuccess"] as string)?.Contains("仍有待人工確認")==true,"PendingReview warning still requires human confirmation");
h=Context();c=Controller(h);c.TempData["OpeningValidation"]="legacy report";c.TempData["UnrelatedMessage"]="preserved";
var page=await c.Details(1);
Check(page is ViewResult {Model:OpeningBatchDetail},"Details reads persisted query model");
Check(!c.TempData.ContainsKey("OpeningValidation") && (c.TempData["UnrelatedMessage"] as string)=="preserved","Details removes only the legacy key, preserving unrelated TempData");
Check(!await db.InventoryTransactions.AnyAsync()&&!await db.InventoryLots.AnyAsync()&&!await db.InventoryBalances.AnyAsync(),"no formal inventory was generated by these read/check paths");
Console.WriteLine($"PASS: {checks} regression checks; no user DB, host or Posting.");

public class FoundationStub:DispatchProxy{
 public OpeningValidationReport Report {get;set;}=new(1,[]);public int CheckCalls,OtherCalls;
 protected override object? Invoke(MethodInfo? targetMethod,object?[]? args){
  if(targetMethod?.Name==nameof(IInventoryFoundationService.CheckBatchAsync)){CheckCalls++;return Task.FromResult(Report);}
  OtherCalls++;throw new InvalidOperationException("Unexpected service call: "+targetMethod?.Name);
 }
}
