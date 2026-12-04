using System.Data.Common;
using System.Text.RegularExpressions;
using System.Reflection;
using GTec.Application.Inventory.Lookup;
using GTec.Application.Localization;
using GTec.Application.Storage;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Services.Inventory;
using GTec.Infrastructure.Services.Storage;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

// Deliberately fixed to the authorized, local, isolated R05 database. No external configuration/credentials.
var root = Path.GetFullPath(args.FirstOrDefault() ?? Directory.GetCurrentDirectory());
if (!string.Equals(root, @"C:\dev\repos\wave0707\Test.Procurix", StringComparison.OrdinalIgnoreCase)) throw new Exception("Unexpected workspace.");
const string connection = "Server=localhost;Database=TestProcurixDb_R05;Integrated Security=true;Encrypt=false;TrustServerCertificate=true";
await using (var master = new SqlConnection(connection.Replace("Database=TestProcurixDb_R05", "Database=master")))
{
    await master.OpenAsync();
    await using var command = master.CreateCommand();
    command.CommandText = "IF DB_ID(N'TestProcurixDb_R05') IS NULL BEGIN CREATE DATABASE TestProcurixDb_R05; END";
    await command.ExecuteNonQueryAsync();
}
var capture = new SqlCapture();
var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).AddInterceptors(capture).Options;
await using var db = new ApplicationDbContext(options);
await db.Database.OpenConnectionAsync();
async Task Execute(string sql)
{
    await using var command = db.Database.GetDbConnection().CreateCommand(); command.CommandText = sql; command.CommandTimeout=120; await command.ExecuteNonQueryAsync();
}
await using (var check = db.Database.GetDbConnection().CreateCommand())
{
    check.CommandText = "SELECT COUNT(*) FROM sys.tables";
    if (Convert.ToInt32(await check.ExecuteScalarAsync()) == 0)
    {
        var schema = db.Database.GenerateCreateScript();
        // Build the latest repository model's prerequisite schema, then apply the delivered R05 T-SQL itself.
        foreach (var batch in Regex.Split(schema, @"^GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase))
            if (!string.IsNullOrWhiteSpace(batch) && !batch.Contains("ProductSkuPhoto", StringComparison.Ordinal)) await Execute(batch);
        await Execute("EXEC sys.sp_addextendedproperty @name=N'R05SyntheticVerification',@value=N'662 R05 repository-only synthetic fixtures'");
    }
    else
    {
        check.CommandText="SELECT COUNT(*) FROM sys.extended_properties WHERE class=0 AND name=N'R05SyntheticVerification'";
        if(Convert.ToInt32(await check.ExecuteScalarAsync())!=1)throw new Exception("Existing DB has no R05 fixture ownership marker; refusing mutations.");
    }
}
foreach(var code in new[]{"Available","Reserved","Damaged"})
    if(!await db.CommonCodes.AnyAsync(x=>x.CodeType=="INV_INVENTORY_STATUS" && x.Code==code)) { db.Add(new CommonCode{CodeType="INV_INVENTORY_STATUS",Code=code,Name=code,CreatedDate=DateTime.UtcNow}); await db.SaveChangesAsync(); }
var sql = await File.ReadAllTextAsync(Path.Combine(root,"GTec.Infrastructure/Sql/662_R05_ProductSkuPhoto.sql"));
await Execute(sql); await Execute(sql);
var checks = 0;
void Check(bool condition,string label) { if(!condition)throw new Exception("FAIL: "+label); checks++; Console.WriteLine("PASS: "+label); }
Check(true,"R05 T-SQL applied twice on isolated SQL Server (syntax/idempotency)");
if(!await db.ProductSkus.AnyAsync(x=>x.SkuCode=="R05-SYNTHETIC-00001"))
{
    var unit=new Unit{UnitCode="R05UNIT",UnitName="個",DisplaySymbol="個",CreatedAt=DateTime.UtcNow};
    var type=new ProductType{TypeCode="R05TEST",TypeName="R05 Synthetic",AllowsStock=true,CreatedAt=DateTime.UtcNow};
    var brand=new ProductBrand{BrandCode="R05BRAND",BrandName="R05 Synthetic Brand"};
    db.AddRange(unit,type,brand); await db.SaveChangesAsync();
    var category=new ProductCategory{CategoryCode="R05CATEGORY",CategoryName="R05 Synthetic Category",ProductTypeId=type.Id,CreatedAt=DateTime.UtcNow};db.Add(category);await db.SaveChangesAsync();
    var product=new Product{ProductCode="R05-SYNTHETIC",ProductName="R05 Synthetic Item",ProductTypeId=type.Id,ProductCategoryId=category.Id,ProductBrandId=brand.Id,BaseUnitId=unit.Id,ModelNumber="R05-1920",CreatedAt=DateTime.UtcNow};
    db.Add(product);await db.SaveChangesAsync();
    var skus=Enumerable.Range(1,66).Select(i=>new ProductSku{ProductId=product.Id,SkuCode=$"R05-SYNTHETIC-{i:00000}",SkuName="Synthetic full specification / long wrapping attribute / verification fixture "+i,BaseUnitId=unit.Id,IsActive=i%3!=0,CreatedAt=DateTime.UtcNow}).ToArray();
    db.AddRange(skus);await db.SaveChangesAsync();
    var wh=new Warehouse{WarehouseCode="R05WH",WarehouseName="R05 Synthetic Warehouse",CreatedAt=DateTime.UtcNow};db.Add(wh);await db.SaveChangesAsync();
    var zone=new WarehouseLocation{WarehouseId=wh.Id,LocationType="Zone",SegmentCode="Z1",LocationCode="R05WH-Z1",LocationName="R05 Zone",CreatedAt=DateTime.UtcNow};db.Add(zone);await db.SaveChangesAsync();
    var rack=new WarehouseLocation{WarehouseId=wh.Id,ParentLocationId=zone.Id,LocationType="Rack",SegmentCode="R1",LocationCode="R05WH-Z1-R1",LocationName="R05 Rack",CreatedAt=DateTime.UtcNow};db.Add(rack);await db.SaveChangesAsync();
    for(var i=1;i<=45;i++) {
        var location=new WarehouseLocation{WarehouseId=wh.Id,ParentLocationId=rack.Id,LocationType="Level",SegmentCode=$"L{i}",LocationCode=$"R05WH-Z1-R1-L{i}",LocationName=$"R05 Level {i}",CreatedAt=DateTime.UtcNow};db.Add(location);await db.SaveChangesAsync();
        var lot=new InventoryLot{ProductSkuId=skus[0].Id,LotCode=$"R05LOT-{i}",SourceReference=$"R05REF-{i:000}",ReceivedAt=DateTime.UtcNow,CreatedAt=DateTime.UtcNow};db.Add(lot);await db.SaveChangesAsync();
        db.Add(new InventoryBalance{ProductSkuId=skus[0].Id,WarehouseLocationId=location.Id,InventoryLotId=lot.Id,InventoryStatus=i==45?"Damaged":"Available",Quantity=i,CreatedAt=DateTime.UtcNow});
        db.Add(new InventoryTransaction{ProductSkuId=skus[0].Id,WarehouseLocationId=location.Id,InventoryLotId=lot.Id,InventoryStatus=i==45?"Damaged":"Available",Quantity=i,OccurredAt=DateTime.UtcNow.AddMinutes(-i),CreatedAt=DateTime.UtcNow});await db.SaveChangesAsync();
    }
    var attr=new ProductAttribute{AttributeCode="R05SPEC",AttributeName="Formal synthetic attribute",DataType="Text",SortOrder=1,UnitId=unit.Id};db.Add(attr);await db.SaveChangesAsync();
    db.Add(new ProductAttributeValue{ProductId=product.Id,ProductSkuId=skus[0].Id,ProductAttributeId=attr.Id,ValueText=new string('X',180)});await db.SaveChangesAsync();
    Directory.SetCurrentDirectory(Path.Combine(root,"GTec.Procurix.Web"));
    var provider=new LocalFileStorageService(Options.Create(new StorageOptions()));
    var storage=new FileStorageAppService(provider,db,NullLogger<FileStorageAppService>.Instance);
    for(var i=0;i<3;i++) {
        var bytes=await File.ReadAllBytesAsync(Path.Combine(root,$"Tests/StockItemR05/Fixtures/photo{i}.png"));
        using var content=new MemoryStream(bytes);
        var file=await storage.UploadAsync(new FileUploadRequestDto{Content=content,OriginalFileName=$"r05-synthetic-{i}.png",ContentType="image/png",FileSizeBytes=bytes.Length,ModuleCode="PRODUCT",ReferenceType="PRODUCT_SKU",ReferenceId=skus[0].Id.ToString(),FileCategory="photos",Prefix="r05-verification"});
        db.Add(new ProductSkuPhoto{ProductSkuId=skus[0].Id,FileMasterId=file.FileMasterId,IsPrimary=i==1,SortOrder=i,PhotoType=i==1?"Nameplate":"Front",Caption="Synthetic fixture "+i,CreatedAt=DateTime.UtcNow});await db.SaveChangesAsync();
    }
}
Directory.SetCurrentDirectory(Path.Combine(root,"GTec.Procurix.Web"));
var sku=await db.ProductSkus.AsNoTracking().SingleAsync(x=>x.SkuCode=="R05-SYNTHETIC-00001");
var unitId=sku.BaseUnitId;
var access=new TestAccess();
var local=new LocalFileStorageService(Options.Create(new StorageOptions()));
var fileService=new FileStorageAppService(local,db,NullLogger<FileStorageAppService>.Instance);
var service=new ItemLookupService(db,access,new TestLabels(unitId),fileService);
capture.Commands.Clear();
var list=await service.ListAsync(new(Q:"R05 Synthetic"));
Check(list.TotalCount==66 && list.Items.Count==20,"Item partial ProductName search, default paging, disabled included");
Check(capture.Commands.Count==2,"List count + one SQL projection: no photo N+1");
Check(!capture.Commands.Any(x=>x.Contains("ObjectName")||x.Contains("FileSizeBytes")),"List only selects primary photo ID metadata, no storage keys/bytes");
Check(list.Items[0].Totals.Single().Quantity==990 && list.Items[0].PositionCount==45,"Available-only sum and distinct positions");
Check((await service.ListAsync(new(Q:"R05BRAND"))).TotalCount==0,"Brand name search does not accidentally use brand code");
Check((await service.ListAsync(new(Q:"Synthetic Brand"))).TotalCount==66,"Brand partial search SQL translation");
Check((await service.ListAsync(new(IsActive:false))).TotalCount==22,"Disabled filter");
Check((await service.ListAsync(new(HasInventory:true))).TotalCount==1,"HasInventory true filter");
Check((await service.ListAsync(new(HasInventory:false))).TotalCount==65,"HasInventory false filter");
Check((await service.ListAsync(new(Page:4))).Items.Count==6,"Page 4 preserved by server paging");
foreach(var sort in new[]{"Name","NameDesc","Code","CodeDesc"})await service.ListAsync(new(Sort:sort,BrandId:await db.Products.Where(x=>x.Id==sku.ProductId).Select(x=>x.ProductBrandId).SingleAsync()));
var detail=await service.DetailAsync(sku.Id) ?? throw new Exception("Missing detail");
Check(detail.Photos.Count==3 && detail.Photos[0].PhotoType=="Nameplate" && list.Items[0].MainPhotoId==detail.Photos[0].Id,"Shared primary selection in list/detail");
var emptyDetail=await service.DetailAsync(sku.Id+1);
Check(emptyDetail is {Quantity:null,Photos.Count:0},"No-balance and no-photo detail uses empty state");
Check(detail.Attributes.Count==1 && detail.Quantity==1035,"Formal attributes and all-status ledger total");
Check((await service.ReadPhotoAsync(sku.Id,detail.Photos[0].Id))?.Content.Length>0,"Private read uses existing local storage service");
Check(await service.ReadPhotoAsync(sku.Id+1,detail.Photos[0].Id)==null,"Photo route cannot cross SKU association");
var primaryFileId=await db.Set<ProductSkuPhoto>().Where(x=>x.Id==detail.Photos[0].Id).Select(x=>x.FileMasterId).SingleAsync();
await service.ValidatePhotoAsync(new(sku.Id,primaryFileId,detail.Photos[0].Id,true,"Nameplate",null));
var duplicatePrimaryRejected=false;try{await service.ValidatePhotoAsync(new(sku.Id,primaryFileId,null,true,null,null));}catch(ArgumentException){duplicatePrimaryRejected=true;}
Check(duplicatePrimaryRejected,"Photo service validates primary uniqueness against live metadata");
await using(var tx=await db.Database.BeginTransactionAsync()) {
    await db.Database.ExecuteSqlRawAsync("UPDATE prd.ProductSkuPhoto SET IsActive=0 WHERE Id={0}",detail.Photos[0].Id);
    var fallback=(await service.DetailAsync(sku.Id))!;
    Check(fallback.Photos.Count==2 && fallback.Photos[0].Id!=detail.Photos[0].Id,"Inactive primary falls back to lowest active SortOrder");
    await tx.RollbackAsync();
}
foreach(var sort in new[]{"Updated","UpdatedAsc","Location","LocationDesc","Quantity","QuantityDesc"}) {
    var rows=await service.StockAsync(sku.Id,new(Q:"R05 Level",Sort:sort,Page:3));Check(rows.Items.Count==5 && rows.TotalCount==45,"Stock SQL grouping/filter/sort/page: "+sort);
}
foreach(var sort in new[]{"Date","DateAsc","Type","Quantity","QuantityDesc"}) {
    var rows=await service.TransactionsAsync(sku.Id,new(Q:"R05REF",Sort:sort,Page:3));Check(rows.Items.Count==5 && rows.TotalCount==45,"Transaction SQL search/sort/page: "+sort);
}
var opts=await service.OptionsAsync(sku.Id);
Check(opts.Locations.Count==45,"Detail dropdowns use real SKU positions/history");
await service.StockAsync(sku.Id,new(WarehouseId:opts.Warehouses[0].Id,LocationId:opts.Locations[0].Id,Status:"Available"));
await service.TransactionsAsync(sku.Id,new(WarehouseId:opts.Warehouses[0].Id,LocationId:opts.Locations[0].Id,Type:"OpeningBalance",From:DateTime.UtcNow.AddDays(-1),To:DateTime.UtcNow));
async Task Reject(string command,string label) {
    var failed=false;try{await Execute(command);}catch(SqlException){failed=true;}Check(failed,label);
}
await Reject($"INSERT prd.ProductSkuPhoto(ProductSkuId,FileMasterId,IsPrimary) SELECT {sku.Id},FileMasterId,1 FROM prd.ProductSkuPhoto WHERE Id={detail.Photos[0].Id}","DB filtered unique primary guard");
await Reject($"INSERT prd.ProductSkuPhoto(ProductSkuId,FileMasterId) SELECT {sku.Id},FileMasterId FROM prd.ProductSkuPhoto WHERE ProductSkuId={sku.Id}","DB multi-row five-active guard and rollback");
Check(await db.Set<ProductSkuPhoto>().CountAsync(x=>x.ProductSkuId==sku.Id && x.IsActive)==3,"Rejected insert did not change existing photos");
foreach(var invalid in new[]{".svg",".gif",".exe"}) { var rejected=false;try{SkuPhotoRules.Validate(invalid,"image/png",10,0,false,false,null,null);}catch(ArgumentException){rejected=true;}Check(rejected,"Reject extension "+invalid); }
foreach(var pair in new[]{(".jpg","image/jpeg"),(".jpeg","image/jpeg"),(".png","image/png"),(".webp","image/webp")})SkuPhotoRules.Validate(pair.Item1,pair.Item2,SkuPhotoRules.MaxBytes,4,false,false,null,null);
foreach(var scenario in new[]{0,1,2}) { var rejected=false;try{SkuPhotoRules.Validate(".png","image/png",scenario==0?SkuPhotoRules.MaxBytes+1:1,scenario==1?5:0,scenario==2,scenario==2,null,null);}catch(ArgumentException){rejected=true;}Check(rejected,"Service size/active/primary validation "+scenario); }
access.Deny=true;
var denied=false;try{await service.ReadPhotoAsync(sku.Id,detail.Photos[0].Id);}catch(UnauthorizedAccessException){denied=true;}Check(denied,"Photo service enforces StockLookup access");
Console.WriteLine($"PASS: {checks} checks. DB=localhost/TestProcurixDb_R05; synthetic SKU={sku.Id}; no Identity users created, no production data.");
await File.WriteAllTextAsync(Path.Combine(root,"Documentation/Warehouse/662/R05/662_R05_SyntheticFixture.json"),System.Text.Json.JsonSerializer.Serialize(new{skuId=sku.Id,database="TestProcurixDb_R05",checks}));

sealed class TestAccess : IStockLookupAccess { public bool Deny {get;set;} public Task RequireAsync(CancellationToken ct=default){ct.ThrowIfCancellationRequested();if(Deny)throw new UnauthorizedAccessException();return Task.CompletedTask;} }
sealed class TestLabels(int unitId) : ILocalizationLookupService {
    public Task<IReadOnlyDictionary<int,LocalizedUnit>> UnitsAsync(IEnumerable<int> ids,CancellationToken ct=default)=>Task.FromResult<IReadOnlyDictionary<int,LocalizedUnit>>(new Dictionary<int,LocalizedUnit>{{unitId,new(unitId,"R05UNIT","個","個",null)}});
    public Task<IReadOnlyList<LocalizedCodeList>> CodeListsAsync(IEnumerable<string> types,CancellationToken ct=default)=>Task.FromResult<IReadOnlyList<LocalizedCodeList>>([new(1,"INV_INVENTORY_STATUS","Available","可用",null,1,true),new(2,"INV_INVENTORY_STATUS","Damaged","損壞",null,2,true)]);
    public Task<IReadOnlyDictionary<string,string>> UnitDisplayMapAsync(IReadOnlyDictionary<string,string> source,CancellationToken ct=default)=>Task.FromResult(source);
}
sealed class SqlCapture : DbCommandInterceptor {
    public List<string> Commands {get;}=[];
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData data,InterceptionResult<DbDataReader> result,CancellationToken ct=default){Commands.Add(command.CommandText);return ValueTask.FromResult(result);}
}
