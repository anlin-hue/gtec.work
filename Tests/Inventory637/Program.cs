using GTec.Application.Inventory;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Services.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.FileProviders;
using Microsoft.SqlServer.TransactSql.ScriptDom;

var checks=0;
void Check(bool ok,string name) { if(!ok) throw new Exception(name); checks++; Console.WriteLine("PASS "+name); }
async Task Reject(Func<Task> action,string name) { try { await action(); } catch(InvalidOperationException) { Check(true,name); return; } throw new Exception("Did not reject: "+name); }
foreach(var opened in new[]{false,true}) foreach(var required in new[]{false,true}) {
    var d=new InventoryPolicyDecision(opened,required);
    Check(d.CanOperate==(opened||!required),$"policy opened={opened} required={required}");
    Check((d.Warning!=null)==(!opened&&!required),"warning truth table");
    if(d.CanOperate) d.EnsureAllowed(); else await Reject(()=>{d.EnsureAllowed();return Task.CompletedTask;},"required opening blocks");
}
var opts=new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("637-"+Guid.NewGuid())
    .ConfigureWarnings(w=>w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options;
await using var db=new FixtureDbContext(opts);
var options=new Snapshot(new InventoryPolicyOptions {EnableTestOperations=true});
var host=new TestHost { EnvironmentName=Environments.Development };
var policy=new InventoryOperationPolicy(db,options);
var service=new InventoryTestOperationService(db,policy,options,host);
var product=new Product { ProductCode="TEST",ProductName="TEST",ProductTypeId=1,ProductCategoryId=1,BaseUnitId=1,
    InternalProfile=new ProductInternalProfile {IsStockItem=true} };
var sku=new ProductSku {Product=product,SkuCode="TEST",BaseUnitId=1};
var wh=new Warehouse {WarehouseCode="WH-TEST",WarehouseName="TEST"};
db.AddRange(sku,wh);await db.SaveChangesAsync();
var loc=new WarehouseLocation {WarehouseId=wh.Id,LocationType="Level",SegmentCode="L01",LocationCode="WH-TEST-A-R01-L01",LocationName="TEST"};
db.Add(loc);await db.SaveChangesAsync();
Check((await policy.EvaluateAsync(wh.Id)).Warning!=null,"unopened warehouse warning");
var receive=await service.ReceiveAsync(new(sku.Id,loc.Id,"Available",10,null,null,"receipt"),"tester");
Check(receive.Warning!=null && !await db.OpeningBalanceBatches.AnyAsync(),"receipt allowed without opening, no fake batch");
var receipt=await db.InventoryTransactions.SingleAsync();
Check(receipt.TransactionType=="Adjustment" && receipt.Quantity==10 && receipt.UnitCost==null && receipt.OpeningBalanceItemId==null && receipt.OpeningBalanceBatchId==null,"nullable cost and no opening provenance");
var issue=await service.IssueAsync(new(receive.BalanceId,4,"issue"),"tester");
Check(await db.InventoryTransactions.SumAsync(x=>x.Quantity)==6 && (await db.InventoryBalances.SingleAsync()).Quantity==6,"receive/issue ledger equals balance");
await Reject(()=>service.IssueAsync(new(receive.BalanceId,7,"over issue"),"tester"),"negative inventory prevented");
Check(await db.InventoryTransactions.CountAsync()==2 && (await db.InventoryBalances.SingleAsync()).Quantity==6,"rejected issue writes nothing");
options.Value.RequireInitialOpening=true;
await Reject(()=>service.ReceiveAsync(new(sku.Id,loc.Id,"Available",1,null,null,"strict"),"tester"),"strict policy integrated receipt");
await Reject(()=>service.IssueAsync(new(receive.BalanceId,1,"strict"),"tester"),"strict policy integrated issue");
var batch=new OpeningBalanceBatch {WarehouseId=wh.Id,BatchCode="INIT",BatchName="INIT",BatchType="Initial",Status="Posted",OpeningDate=DateTime.UtcNow,RowVersion=[]};
db.Add(batch);await db.SaveChangesAsync();
Check((await policy.EvaluateAsync(wh.Id)).CanOperate,"Posted Initial satisfies policy");
batch.Status="Reversed";await db.SaveChangesAsync();
Check(!(await policy.EvaluateAsync(wh.Id)).CanOperate,"Reversed Initial does not satisfy policy");
batch.BatchType="Supplemental";batch.Status="Posted";await db.SaveChangesAsync();
Check(!(await policy.EvaluateAsync(wh.Id)).CanOperate,"Supplemental does not substitute Initial");
options.Value.RequireInitialOpening=false;
host.EnvironmentName=Environments.Production;
Check(!service.IsEnabled,"test entry disabled in Production even with flag");
await Reject(()=>service.ReceiveAsync(new(sku.Id,loc.Id,"Available",1,null,null,"production"),"tester"),"production write rejected");
host.EnvironmentName=Environments.Development;
options.Value.EnableTestOperations=false;
await Reject(()=>service.IssueAsync(new(receive.BalanceId,1,"disabled"),"tester"),"disabled test option rejected");
options.Value.EnableTestOperations=true;
var normalLot=new InventoryLot {ProductSkuId=sku.Id,LotCode="ORDINARY",SourceType="OpeningBalance",ReceivedAt=DateTime.UtcNow};
db.Add(normalLot);await db.SaveChangesAsync();
var normalBalance=new InventoryBalance {ProductSkuId=sku.Id,WarehouseLocationId=loc.Id,InventoryLotId=normalLot.Id,Quantity=10,RowVersion=[]};
db.Add(normalBalance);await db.SaveChangesAsync();
await Reject(()=>service.IssueAsync(new(normalBalance.Id,1,"normal"),"tester"),"ordinary lot protected from fixture issue");
var pending=await service.ReceiveAsync(new(sku.Id,loc.Id,"PendingInspection",2,null,null,"pending"),"tester");
await Reject(()=>service.IssueAsync(new(pending.BalanceId,1,"pending"),"tester"),"pending inspection cannot issue");
foreach(var status in new[]{"Damaged","Scrap"}) {
    var stateReceipt=await service.ReceiveAsync(new(sku.Id,loc.Id,status,2,null,null,"four states"),"tester");
    Check((await db.InventoryBalances.SingleAsync(x=>x.Id==stateReceipt.BalanceId)).InventoryStatus==status,"receipt state "+status);
    await Reject(()=>service.IssueAsync(new(stateReceipt.BalanceId,1,"blocked state"),"tester"),"cannot issue "+status);
}
await Reject(()=>service.ReceiveAsync(new(sku.Id,loc.Id,"Available",0,null,null,"zero"),"tester"),"zero rejected");
await Reject(()=>service.ReceiveAsync(new(sku.Id,loc.Id,"Available",1.00001m,null,null,"precision"),"tester"),"quantity precision");
await Reject(()=>service.ReceiveAsync(new(sku.Id,loc.Id,"BadStatus",1,null,null,"bad"),"tester"),"status validation");
product.InternalProfile!.IsSerialManaged=true;await db.SaveChangesAsync();
await Reject(()=>service.ReceiveAsync(new(sku.Id,loc.Id,"Available",2,null,"S1","serial"),"tester"),"serial requires one unit");
await Reject(()=>service.ReceiveAsync(new(sku.Id,loc.Id,"Available",1,null,null,"serial"),"tester"),"serial requires serial number");
var serialReceipt=await service.ReceiveAsync(new(sku.Id,loc.Id,"Available",1,null,"S1","serial"),"tester");
await Reject(()=>service.ReceiveAsync(new(sku.Id,loc.Id,"Available",1,null,"S1","serial duplicate"),"tester"),"duplicate serial validation");
await service.IssueAsync(new(serialReceipt.BalanceId,1,"serial issue"),"tester");
receipt.Remarks="tamper";
await Reject(()=>db.SaveChangesAsync(),"636 immutable transaction guard retained");
db.Entry(receipt).State=EntityState.Unchanged;
// SQL Server provider model validation, without connecting or executing migrations.
await using var sqlDb=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer("Server=localhost;Database=Offline637;Integrated Security=True;TrustServerCertificate=True").Options);
var inv=sqlDb.Model.GetEntityTypes().Where(x=>x.GetSchema()=="inv" && x.ClrType!=typeof(OpeningBalanceExcelImport) && x.ClrType!=typeof(OpeningBalanceImage) && x.ClrType!=typeof(OpeningBalanceImageCandidate) && x.ClrType!=typeof(OpeningMaterialDecision)).ToList();
Check(inv.Count==9,"nine unchanged inv tables");
Check(inv.All(x=>x.FindPrimaryKey()!.Properties.All(p=>p.ClrType==typeof(int))),"int PKs");
Check(inv.SelectMany(x=>x.GetForeignKeys()).All(x=>x.DeleteBehavior==DeleteBehavior.Restrict),"Restrict inventory FKs retained");
var root=new DirectoryInfo(AppContext.BaseDirectory);
while(root is not null && !File.Exists(Path.Combine(root.FullName,"VERSION"))) root=root.Parent;
if(root is null) throw new Exception("Run checks within the delivered project tree.");
foreach(var path in Directory.GetFiles(Path.Combine(root.FullName,"GTec.Infrastructure","Sql"),"*637*.sql")) {
    var parser=new TSql170Parser(true);parser.Parse(new StringReader(File.ReadAllText(path)),out var errors);
    Check(errors.Count==0,"ScriptDom "+Path.GetFileName(path)+" "+string.Join("; ",errors.Select(x=>x.Message)));
}
Console.WriteLine($"{checks} checks passed. InMemory tests do NOT prove SQL Server transaction, triggers, FK or concurrency behavior.");
sealed class Snapshot(InventoryPolicyOptions value):IOptionsSnapshot<InventoryPolicyOptions> { public InventoryPolicyOptions Value=>value; public InventoryPolicyOptions Get(string? name)=>value; }
sealed class TestHost:IHostEnvironment {
 public string EnvironmentName {get;set;}="Development"; public string ApplicationName {get;set;}="Tests";
 public string ContentRootPath {get;set;}="."; public IFileProvider ContentRootFileProvider {get;set;}=new NullFileProvider();
}

// InMemory has no SQL Server rowversion generator. Supply placeholders only in this test context.
sealed class FixtureDbContext(DbContextOptions<ApplicationDbContext> options):ApplicationDbContext(options)
{
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,CancellationToken ct=default)
    {
        foreach(var entry in ChangeTracker.Entries<InventoryBalance>().Where(x=>x.State==EntityState.Added)) entry.Entity.RowVersion=[];
        return base.SaveChangesAsync(acceptAllChangesOnSuccess,ct);
    }
}
