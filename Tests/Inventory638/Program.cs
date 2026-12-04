using GTec.Application.Inventory;
using GTec.Domain.Entities;
using GTec.Domain.Identity;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Services.Inventory;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.FileProviders;

// TEST ONLY. Every fixture uses a private SQLite :memory: database, destroyed on dispose.
// Real transactions prove application rollback. This does not simulate SQL Server triggers/locking.
var checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);checks++;Console.WriteLine("PASS "+name);}
async Task Reject(Func<Task> action,string name){try{await action();}catch(InvalidOperationException){Check(true,name);return;}throw new Exception("FAIL not rejected: "+name);}
await using(var f=await Fixture.Create())
{
    var b=await f.Batch("A");var i=await f.Item(b,10);
    Check(b.Status=="Draft" && i.CountedQuantity==10 && !await f.Db.InventoryTransactions.AnyAsync() && !await f.Db.InventoryBalances.AnyAsync(),"A Draft isolation");
    await f.Service.UpdateItemAsync(i.Id,new(b.Id,f.Sku.Id,f.L1.Id,11,0,0,0,null,SourceDescription:"edited"),i.RowVersion,"tester");
    Check(i.CountedQuantity==11 && i.SourceDescription=="edited","Detail update");
    await f.Service.UpdateItemAsync(i.Id,new(b.Id,f.Sku.Id,f.L1.Id,10,0,0,0,null),i.RowVersion,"tester");
    var disposable=await f.Item(b,1);
    await f.Service.DeleteItemAsync(disposable.Id,disposable.RowVersion);
    Check(await f.Db.OpeningBalanceItems.CountAsync()==1,"Detail delete");
    await f.Service.UpdateBatchAsync(b.Id,new(f.Wh.Id,b.BatchCode,"Edited batch","Initial",DateTime.Today,"header remark"),b.RowVersion,"tester");
    Check(b.Remarks=="header remark","Header edit");
    var empty=await f.Batch("EMPTY");await f.Service.DeleteBatchAsync(empty.Id,empty.RowVersion);
    Check(!await f.Db.OpeningBalanceBatches.AnyAsync(x=>x.Id==empty.Id),"Empty Draft delete");
    var report=await f.Service.CheckBatchAsync(b.Id,"tester");
    Check(report.IsValid && report.Items.Single().Status=="Warning","Check nullable cost warning");
    await f.Service.PrepareBatchAsync(b.Id,"tester");
    Check(b.Status=="ReadyToPost" && i.Status=="Confirmed" && !await f.Db.InventoryTransactions.AnyAsync(),"Confirmation does not create stock");
    await f.Service.ReopenBatchAsync(b.Id,"tester");
    Check(b.Status=="Draft" && i.Status=="PendingReview","Withdraw confirmation permits draft editing");
    await f.Service.PrepareBatchAsync(b.Id,"tester");await f.Service.PostAsync(b.Id,"tester");
    Check(b.Status=="Posted" && i.Status=="Posted" && b.PostedAt!=null && b.PostedBy=="tester","B Posting and audit");
    var t=await f.Db.InventoryTransactions.SingleAsync();var balance=await f.Db.InventoryBalances.SingleAsync();
    Check(t.Quantity==10 && t.TransactionType=="OpeningBalance" && t.OpeningBalanceBatchId==b.Id && t.OpeningBalanceItemId==i.Id,"B Ledger +10 and provenance");
    Check(balance.Quantity==10 && balance.InventoryLotId==i.InventoryLotId,"B Balance 10");
    Check(t.UnitCost==null && i.UnitCost==null,"D Nullable cost posting");
    await Reject(()=>f.Service.PostAsync(b.Id,"tester"),"E Duplicate post rejected");
    Check(await f.Db.InventoryTransactions.CountAsync()==1 && (await f.Db.InventoryBalances.SingleAsync()).Quantity==10,"E Duplicate creates no additional stock");
    await Reject(()=>f.Service.UpdateItemAsync(i.Id,new(b.Id,f.Sku.Id,f.L1.Id,5,0,0,0,null),i.RowVersion,"tester"),"Posted item edit rejected");
    await Reject(()=>f.Service.DeleteItemAsync(i.Id,i.RowVersion),"Posted item delete rejected");
    var query=new InventoryOpeningQueryService(f.Db);
    var detail=await query.DetailAsync(b.Id);var list=await query.BatchesAsync(new());
    Check(detail!.LedgerCount==1 && detail.BalanceCount==1 && detail.Items.Items.Single().Sku=="TEST-SKU" && detail.QuantitySummary=="10 EA","Detail query and posting result counts");
    Check(list.TotalCount==1 && list.Items.Single().QuantitySummary=="10 EA","Paged batch query and unit totals");
    var supplemental=await f.Batch("SUP","Supplemental");await f.Item(supplemental,2);await f.Service.PrepareBatchAsync(supplemental.Id,"tester");await f.Service.PostAsync(supplemental.Id,"tester");
    Check(await f.Db.InventoryBalances.SumAsync(x=>x.Quantity)==12,"Supplemental preserves existing source stock");
}
await using(var f=await Fixture.Create())
{
    var b=await f.Batch("C");await f.Item(b,10);await f.Item(b,20,f.L2.Id);
    await f.Service.PrepareBatchAsync(b.Id,"tester");await f.Service.PostAsync(b.Id,"tester");
    Check(await f.Db.InventoryBalances.Where(x=>x.WarehouseLocationId==f.L1.Id).SumAsync(x=>x.Quantity)==10 && await f.Db.InventoryBalances.Where(x=>x.WarehouseLocationId==f.L2.Id).SumAsync(x=>x.Quantity)==20,"C Multi-Location 10 / 20");
}
await using(var f=await Fixture.Create())
{
    var b=await f.Batch("F");var other=await f.Service.CreateWarehouseAsync(new("WH-OTHER","Other"),"tester");
    var zone=await f.Service.CreateLocationAsync(new(other.Id,null,"Zone","B","B"),"tester");
    var rack=await f.Service.CreateLocationAsync(new(other.Id,zone.Id,"Rack","01","01"),"tester");
    var level=await f.Service.CreateLocationAsync(new(other.Id,rack.Id,"Level","L01","L01"),"tester");
    await Reject(()=>f.Item(b,10,level.Id),"F Cross-warehouse Location rejected");
    Check(!await f.Db.InventoryTransactions.AnyAsync() && !await f.Db.InventoryBalances.AnyAsync(),"F Rejection leaves stock unchanged");
    await Reject(()=>f.Item(b,-1),"Negative quantity rejected");
    await Reject(()=>f.Item(b,1.00001m),"Excess precision rejected");
    var item=await f.Item(b,10);f.Unit.IsActive=false;await f.Db.SaveChangesAsync();
    Check(!(await f.Service.CheckBatchAsync(b.Id,"tester")).IsValid,"Inactive unit blocks confirmation");
    await Reject(()=>f.Service.PrepareBatchAsync(b.Id,"tester"),"Invalid unit prepare rejected");
}
await using(var f=await Fixture.Create())
{
    var b=await f.Batch("G");await f.Item(b,10);await f.Item(b,20,f.L2.Id);await f.Service.PrepareBatchAsync(b.Id,"tester");
    f.Db.SaveCounter=0;f.Db.FailAfterSave=3;
    try{await f.Service.PostAsync(b.Id,"tester");throw new Exception("FAIL injection did not fire");}catch(InjectedFailure){}
    f.Db.FailAfterSave=0;f.Db.ChangeTracker.Clear();
    Check((await f.Db.OpeningBalanceBatches.SingleAsync()).Status=="ReadyToPost" && await f.Db.OpeningBalanceItems.AllAsync(x=>x.Status=="Confirmed" && x.InventoryLotId==null),"G Batch/items rolled back after injected Save failure");
    Check(!await f.Db.InventoryTransactions.AnyAsync() && !await f.Db.InventoryBalances.AnyAsync() && !await f.Db.InventoryLots.AnyAsync(),"G Partial ledger, balance and lots fully rolled back");
}
await using(var f=await Fixture.Create())
{
    var options=new Snapshot(new InventoryPolicyOptions{EnableTestOperations=true,RequireInitialOpening=false});
    var policy=new InventoryOperationPolicy(f.Db,options);
    var service=new InventoryTestOperationService(f.Db,policy,options,new TestHost());
    var receive=await service.ReceiveAsync(new(f.Sku.Id,f.L1.Id,"Available",10,null,null,"637 regression"),"tester");
    await service.IssueAsync(new(receive.BalanceId,4,"637 regression"),"tester");
    Check(!await f.Db.OpeningBalanceBatches.AnyAsync() && await f.Db.InventoryTransactions.SumAsync(x=>x.Quantity)==6 && (await f.Db.InventoryBalances.SingleAsync()).Quantity==6,"H 637 no-opening Receive 10 Issue 4 Balance/Ledger 6");
}
await using(var f=await Fixture.Create())
{
    var b=await f.Batch("FOUR");await f.Service.CreateItemAsync(new(b.Id,f.Sku.Id,f.L1.Id,3,2,1,4,null),"tester");
    await f.Service.PrepareBatchAsync(b.Id,"tester");await f.Service.PostAsync(b.Id,"tester");
    Check(await f.Db.InventoryTransactions.CountAsync()==4 && await f.Db.InventoryBalances.CountAsync()==4 && await f.Db.InventoryBalances.SumAsync(x=>x.Quantity)==10,"Four inventory states preserved");
}
await using(var f=await Fixture.Create())
{
    f.Sku.Product.InternalProfile!.IsSerialManaged=true;await f.Db.SaveChangesAsync();
    var b=await f.Batch("SERIAL");await f.Service.CreateItemAsync(new(b.Id,f.Sku.Id,f.L1.Id,1,0,0,0,null,"S1"),"tester");await f.Service.CreateItemAsync(new(b.Id,f.Sku.Id,f.L2.Id,1,0,0,0,null,"S1"),"tester");
    Check(!(await f.Service.CheckBatchAsync(b.Id,"tester")).IsValid,"Duplicate serial blocks batch");await Reject(()=>f.Service.PrepareBatchAsync(b.Id,"tester"),"Serial duplicate prepare rejected");
}
await using(var f=await Fixture.Create())
{
    var b=await f.Batch("CONFIRMED-DRAFT");var i=await f.Item(b,10);
    await f.Service.ConfirmItemAsync(i.Id,"tester");
    await f.Service.UpdateItemAsync(i.Id,new(b.Id,f.Sku.Id,f.L1.Id,12,0,0,0,null),i.RowVersion,"tester");
    Check(i.Status=="Draft" && i.CountedQuantity==12 && i.ValidationStatus=="Blocking","Confirmed detail in Draft can edit and must revalidate");
    await f.Service.ConfirmItemAsync(i.Id,"tester");await f.Service.DeleteItemAsync(i.Id,i.RowVersion);
    Check(!await f.Db.OpeningBalanceItems.AnyAsync(),"Confirmed detail in Draft can delete before posting");
}
await using(var f=await Fixture.Create())
{
    var b=await f.Batch("STALE");var i=await f.Item(b,10);var old=i.RowVersion.ToArray();
    await f.Service.UpdateItemAsync(i.Id,new(b.Id,f.Sku.Id,f.L1.Id,11,0,0,0,null),i.RowVersion,"tester");
    try{await f.Service.UpdateItemAsync(i.Id,new(b.Id,f.Sku.Id,f.L1.Id,99,0,0,0,null),old,"tester");throw new Exception("FAIL stale version accepted");}catch(DbUpdateConcurrencyException){}
    f.Db.ChangeTracker.Clear();Check((await f.Db.OpeningBalanceItems.SingleAsync()).CountedQuantity==11,"Stale edit rejected without changing persisted quantity");
}
await using(var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer("Server=localhost;Database=Offline638;Integrated Security=True;TrustServerCertificate=True").Options))
{
    var inv=db.Model.GetEntityTypes().Where(x=>x.GetSchema()=="inv" && x.ClrType!=typeof(OpeningBalanceExcelImport) && x.ClrType!=typeof(OpeningBalanceImage) && x.ClrType!=typeof(OpeningBalanceImageCandidate) && x.ClrType!=typeof(OpeningMaterialDecision)).ToArray();
    Check(inv.Length==9 && inv.All(x=>x.FindPrimaryKey()!.Properties.All(p=>p.ClrType==typeof(int))),"SQL Server provider model: existing nine inv tables and int PK");
    Check(inv.SelectMany(x=>x.GetForeignKeys()).All(x=>x.DeleteBehavior==DeleteBehavior.Restrict),"SQL Server provider model: Restrict FKs retained");
    Check(db.Model.FindEntityType(typeof(OpeningBalanceBatch))!.FindProperty("RowVersion")!.IsConcurrencyToken,"SQL Server provider model: batch rowversion retained");
    Check(db.Model.FindEntityType(typeof(InventoryTransaction))!.GetIndexes().Any(x=>x.IsUnique && x.Properties.Any(p=>p.Name=="OpeningBalanceItemId")),"SQL Server provider model: unique posting source retained");
}
Console.WriteLine($"{checks} checks passed. Test-only SQLite databases disposed; no committed fixtures in project/production DB.");
Console.WriteLine("NOT VERIFIED: SQL Server trigger execution, parallel SQL Server requests, browser end-to-end UI. SQLite tests are application-service tests, not SQL Server certification.");
sealed class InjectedFailure:Exception;
sealed class Fixture: IAsyncDisposable
{
    public SqliteConnection Connection=null!;public FixtureDbContext Db=null!;public InventoryFoundationService Service=null!;
    public Warehouse Wh=null!;public WarehouseLocation L1=null!,L2=null!;public ProductSku Sku=null!;public Unit Unit=null!;
    public static async Task<Fixture> Create()
    {
        var f=new Fixture{Connection=new("Data Source=:memory:")};await f.Connection.OpenAsync();
        f.Db=new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(f.Connection).Options);await f.Db.Database.EnsureCreatedAsync();f.Service=new(f.Db,new InventoryLocationValidationService(f.Db),new FixtureStorageMessages());
        f.Unit=new(){UnitCode="EA",UnitName="Each"};f.Db.Add(f.Unit);await f.Db.SaveChangesAsync();
        var product=new Product{ProductCode="TEST-PRODUCT",ProductName="Test",BaseUnitId=f.Unit.Id,InternalProfile=new(){IsStockItem=true}};
        f.Sku=new(){SkuCode="TEST-SKU",Product=product,BaseUnitId=f.Unit.Id};f.Db.Add(f.Sku);await f.Db.SaveChangesAsync();
        f.Wh=await f.Service.CreateWarehouseAsync(new("WH-TEST","Test"),"tester");
        var zone=await f.Service.CreateLocationAsync(new(f.Wh.Id,null,"Zone","A","A"),"tester");var rack=await f.Service.CreateLocationAsync(new(f.Wh.Id,zone.Id,"Rack","01","01"),"tester");
        var level=await f.Service.CreateLocationAsync(new(f.Wh.Id,rack.Id,"Level","L01","L01"),"tester");
        f.L1=level;f.L2=await f.Service.CreateLocationAsync(new(f.Wh.Id,rack.Id,"Level","L02","L02"),"tester");return f;
    }
    public Task<OpeningBalanceBatch> Batch(string code,string type="Initial")=>Service.CreateBatchAsync(new(Wh.Id,"OB-"+code,code,type,DateTime.Today),"tester");
    public Task<OpeningBalanceItem> Item(OpeningBalanceBatch b,decimal qty,int? loc=null)=>Service.CreateItemAsync(new(b.Id,Sku.Id,loc??L1.Id,qty,0,0,0,null),"tester");
    public async ValueTask DisposeAsync(){await Db.DisposeAsync();await Connection.DisposeAsync();}
}
// Narrow SQLite test model. Never used/registered by the application. Production mappings stay unchanged.
sealed class FixtureDbContext(DbContextOptions<ApplicationDbContext> options):ApplicationDbContext(options)
{
    public int FailAfterSave,SaveCounter;
    protected override void OnModelCreating(ModelBuilder m)
    {
        Type[] keep=[typeof(OpeningMaterialDecision),typeof(Warehouse),typeof(WarehouseLocation),typeof(WarehouseBin),typeof(InventoryLot),typeof(OpeningBalanceBatch),typeof(OpeningBalanceExcelImport),typeof(OpeningBalanceImage),typeof(OpeningBalanceImageCandidate),typeof(FileMaster),typeof(OpeningBalanceItem),typeof(OpeningBalanceAttachment),typeof(OpeningBalanceAiAnalysis),typeof(InventoryBalance),typeof(InventoryTransaction),typeof(Product),typeof(ProductSku),typeof(ProductInternalProfile),typeof(Unit),typeof(User)];
        foreach(var t in typeof(Product).Assembly.GetTypes().Where(x=>x.IsClass && !keep.Contains(x)))m.Ignore(t);
        foreach(var t in m.Model.GetEntityTypes().ToArray().Where(x=>!keep.Contains(x.ClrType)))m.Ignore(t.ClrType);
        foreach(var t in keep)m.Entity(t).HasKey(t==typeof(ProductInternalProfile)?"ProductId":"Id");
        m.Entity<Product>().HasOne(x=>x.InternalProfile).WithOne(x=>x.Product).HasForeignKey<ProductInternalProfile>(x=>x.ProductId);
        m.Entity<ProductSku>().HasOne(x=>x.Product).WithMany(x=>x.Skus).HasForeignKey(x=>x.ProductId);
        m.Entity<ProductSku>().HasOne(x=>x.BaseUnit).WithMany().HasForeignKey(x=>x.BaseUnitId);
        m.Entity<ProductSku>().Ignore(x=>x.PurchaseUnit);m.Entity<ProductSku>().Ignore(x=>x.SalesUnit);
        m.Entity<Product>().HasOne(x=>x.BaseUnit).WithMany().HasForeignKey(x=>x.BaseUnitId);
        m.Entity<WarehouseLocation>().HasOne<Warehouse>().WithMany().HasForeignKey(x=>x.WarehouseId);
        m.Entity<OpeningBalanceBatch>().HasOne<Warehouse>().WithMany().HasForeignKey(x=>x.WarehouseId);
        m.Entity<OpeningBalanceItem>().HasOne<OpeningBalanceBatch>().WithMany().HasForeignKey(x=>x.OpeningBalanceBatchId);
        m.Entity<OpeningBalanceItem>().HasOne<ProductSku>().WithMany().HasForeignKey(x=>x.ProductSkuId);
        m.Entity<OpeningBalanceItem>().HasOne<WarehouseLocation>().WithMany().HasForeignKey(x=>x.WarehouseLocationId);
        m.Entity<InventoryLot>().HasOne<ProductSku>().WithMany().HasForeignKey(x=>x.ProductSkuId);
        m.Entity<InventoryBalance>().HasOne<InventoryLot>().WithMany().HasForeignKey(x=>x.InventoryLotId);
        m.Entity<InventoryTransaction>().HasOne<InventoryLot>().WithMany().HasForeignKey(x=>x.InventoryLotId);
        m.Entity<OpeningBalanceItem>().Property(x=>x.CountedQuantity).HasComputedColumnSql("AvailableQuantity + PendingInspectionQuantity + DamagedQuantity + ScrapQuantity",stored:true);
        foreach(var t in new[]{typeof(OpeningBalanceBatch),typeof(OpeningBalanceExcelImport),typeof(OpeningBalanceImage),typeof(OpeningBalanceImageCandidate),typeof(OpeningBalanceItem),typeof(InventoryBalance)})m.Entity(t).Property<byte[]>("RowVersion").IsConcurrencyToken().ValueGeneratedNever();
        m.Entity<InventoryBalance>().HasIndex(x=>new{x.ProductSkuId,x.WarehouseLocationId,x.BinId,x.InventoryLotId,x.InventoryStatus}).IsUnique();
        m.Entity<InventoryTransaction>().HasIndex(x=>new{x.OpeningBalanceItemId,x.InventoryStatus}).IsUnique().HasFilter("TransactionType = 'OpeningBalance' AND OpeningBalanceItemId IS NOT NULL");
        m.Entity<InventoryLot>().HasIndex(x=>x.LotCode).IsUnique();m.Entity<InventoryLot>().HasIndex(x=>new{x.ProductSkuId,x.SerialNumber}).IsUnique();
        foreach(var fk in m.Model.GetEntityTypes().SelectMany(x=>x.GetForeignKeys()))fk.DeleteBehavior=DeleteBehavior.Restrict;
    }
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,CancellationToken ct=default)
    {
        foreach(var e in ChangeTracker.Entries().Where(x=>x.State is EntityState.Added or EntityState.Modified))
            if(e.Metadata.FindProperty("RowVersion")!=null)e.Property("RowVersion").CurrentValue=Guid.NewGuid().ToByteArray();
        var count=await base.SaveChangesAsync(acceptAllChangesOnSuccess,ct);
        if(++SaveCounter==FailAfterSave)throw new InjectedFailure();return count;
    }
}
sealed class Snapshot(InventoryPolicyOptions value):IOptionsSnapshot<InventoryPolicyOptions>{public InventoryPolicyOptions Value=>value;public InventoryPolicyOptions Get(string? name)=>value;}
sealed class TestHost:IHostEnvironment{public string EnvironmentName{get;set;}=Environments.Development;public string ApplicationName{get;set;}="Test";public string ContentRootPath{get;set;}=".";public IFileProvider ContentRootFileProvider{get;set;}=new NullFileProvider();}

sealed class FixtureStorageMessages : IInventoryStorageMessages { public string Format(string code,params object[] arguments)=>code; }
