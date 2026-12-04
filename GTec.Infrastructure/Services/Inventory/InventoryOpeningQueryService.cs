using GTec.Application.Common.Models;
using GTec.Application.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace GTec.Infrastructure.Services.Inventory;
public sealed class InventoryOpeningQueryService(ApplicationDbContext db):IInventoryOpeningQueryService
{
    private async Task<Dictionary<string,string>> PeopleAsync(IEnumerable<string?> actors,CancellationToken ct)
    {
        var ids=actors.Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>x!).Distinct().ToArray();
        var profiles=await db.UserProfiles.AsNoTracking().Where(x=>ids.Contains(x.UserId)).Select(x=>new {
            x.UserId,x.DisplayNameOverride,EmployeeName=x.Employee==null?null:x.Employee.DisplayName }).ToListAsync(ct);
        static bool Name(string? value)=>!string.IsNullOrWhiteSpace(value)&&!value.Contains('@');
        var result=new Dictionary<string,string>();
        foreach(var p in profiles)
        {
            var name=Name(p.DisplayNameOverride)?p.DisplayNameOverride:Name(p.EmployeeName)?p.EmployeeName:null;
            if(name is not null)result[p.UserId]=name;
        }
        var employeeIds=ids.Select(x=>int.TryParse(x,out var id)?id:0).Where(x=>x>0).ToArray();
        var employees=await db.Employees.AsNoTracking().Where(x=>employeeIds.Contains(x.Id)).Select(x=>new{x.Id,x.DisplayName}).ToListAsync(ct);
        foreach(var employee in employees)if(Name(employee.DisplayName))result.TryAdd(employee.Id.ToString(),employee.DisplayName);
        return result;
    }
    private static string Person(string? actor,Dictionary<string,string> names,bool initial,bool poster=false)
    {
        if(actor is not null&&names.TryGetValue(actor,out var name))return name;
        if(string.IsNullOrWhiteSpace(actor))return poster?"-":initial?"系統開帳":"系統";
        if(actor.StartsWith("660-DayuanOpening",StringComparison.OrdinalIgnoreCase)||actor.Equals("system",StringComparison.OrdinalIgnoreCase)||actor.StartsWith("system:",StringComparison.OrdinalIgnoreCase))return initial?"系統開帳":"系統";
        return "未設定姓名";
    }
    private async Task<Dictionary<int,string>> QuantitiesAsync(int[] ids,CancellationToken ct)
    {
        var groups=await (from i in db.OpeningBalanceItems.AsNoTracking()
            join s in db.ProductSkus on i.ProductSkuId equals s.Id into skus from s in skus.DefaultIfEmpty()
            join u in db.Units on s.BaseUnitId equals u.Id into units from u in units.DefaultIfEmpty()
            where ids.Contains(i.OpeningBalanceBatchId) && i.Status!="Excluded"
            group i by new {i.OpeningBalanceBatchId,Unit=u==null?"未指定單位":u.UnitCode} into g
            select new {g.Key.OpeningBalanceBatchId,g.Key.Unit,Qty=g.Sum(x=>x.AvailableQuantity+x.PendingInspectionQuantity+x.DamagedQuantity+x.ScrapQuantity)}).ToListAsync(ct);
        return groups.GroupBy(x=>x.OpeningBalanceBatchId).ToDictionary(x=>x.Key,x=>string.Join(" / ",x.Select(y=>y.Qty.ToString("0.####")+" "+y.Unit)));
    }
    public async Task<PagedResult<OpeningBatchListRow>> BatchesAsync(OpeningBatchFilter f,CancellationToken ct=default)
    {
        f.PageSize=new[]{10,20,50,100}.Contains(f.PageSize)?f.PageSize:20;f.PageIndex=Math.Max(1,f.PageIndex);
        var rows=db.OpeningBalanceBatches.AsNoTracking().AsQueryable();
        if(f.WarehouseId.HasValue)rows=rows.Where(x=>x.WarehouseId==f.WarehouseId);
        if(!string.IsNullOrWhiteSpace(f.Status))rows=rows.Where(x=>x.Status==f.Status);
        if(!string.IsNullOrWhiteSpace(f.Type))rows=rows.Where(x=>x.BatchType==f.Type);
        if(!string.IsNullOrWhiteSpace(f.Keyword)){var k=f.Keyword.Trim();rows=rows.Where(x=>x.BatchCode.Contains(k)||x.BatchName.Contains(k)||(x.Remarks!=null&&x.Remarks.Contains(k)));}
        var count=await rows.CountAsync(ct);f.PageIndex=Math.Min(f.PageIndex,Math.Max(1,(int)Math.Ceiling(count/(double)f.PageSize)));
        var list=await (from b in rows join w in db.Warehouses on b.WarehouseId equals w.Id
            join creator in db.Users on b.CreatedBy equals creator.Id into creators from creator in creators.DefaultIfEmpty()
            join poster in db.Users on b.PostedBy equals poster.Id into posters from poster in posters.DefaultIfEmpty()
            orderby b.Id descending
            select new OpeningBatchListRow {Id=b.Id,Code=b.BatchCode,Name=b.BatchName,Warehouse=w.WarehouseCode+" / "+w.WarehouseName,
                Date=b.OpeningDate,Type=b.BatchType,Status=b.Status,DetailCount=db.OpeningBalanceItems.Count(x=>x.OpeningBalanceBatchId==b.Id),
                CreatedBy=b.CreatedBy,CreatedAt=b.CreatedAt,PostedBy=b.PostedBy,PostedAt=b.PostedAt})
            .Skip((f.PageIndex-1)*f.PageSize).Take(f.PageSize).ToListAsync(ct);
        var totals=await QuantitiesAsync(list.Select(x=>x.Id).ToArray(),ct);foreach(var row in list)row.QuantitySummary=totals.GetValueOrDefault(row.Id,"0");
        var people=await PeopleAsync(list.SelectMany(x=>new[]{x.CreatedBy,x.PostedBy}),ct);
        foreach(var row in list){row.CreatedBy=Person(row.CreatedBy,people,row.Type=="INITIAL");row.PostedBy=Person(row.PostedBy,people,row.Type=="INITIAL",true);}
        return new() {Items=list,TotalCount=count,PageIndex=f.PageIndex,PageSize=f.PageSize};
    }
    public async Task<OpeningBatchDetail?> DetailAsync(int id,int pageIndex=1,int pageSize=20,CancellationToken ct=default,string? itemFilter=null)
    {
        var batch=await db.OpeningBalanceBatches.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);if(batch is null)return null;
        pageSize=new[]{10,20,50,100}.Contains(pageSize)?pageSize:20;pageIndex=Math.Max(1,pageIndex);
        // Read persisted validation for the entire batch, independently of the current page.
        // Never round-trip per-item validation reports through Cookie TempData.
        var summary=await db.OpeningBalanceItems.AsNoTracking().Where(x=>x.OpeningBalanceBatchId==id)
            .GroupBy(x=>x.OpeningBalanceBatchId).Select(g=>new {
                Total=g.Count(),Excluded=g.Count(x=>x.Status=="Excluded"),
                Blocking=g.Count(x=>x.Status!="Excluded" && x.ValidationStatus=="Blocking"),
                Warning=g.Count(x=>x.Status!="Excluded" && x.ValidationStatus=="Warning"),
                PendingReview=g.Count(x=>x.Status!="Excluded" && x.Status=="PendingReview")
            }).SingleOrDefaultAsync(ct);
        var query=db.OpeningBalanceItems.AsNoTracking().Where(x=>x.OpeningBalanceBatchId==id);
        var count=summary?.Total??0;
        if(itemFilter=="errors")query=query.Where(x=>x.Status!="Excluded" && x.ValidationStatus=="Blocking");
        else if(itemFilter=="pending")query=query.Where(x=>x.Status=="Draft" || x.Status=="PendingReview");
        else itemFilter=null;
        var filteredCount=itemFilter==null?count:await query.CountAsync(ct);
        pageIndex=Math.Min(pageIndex,Math.Max(1,(int)Math.Ceiling(filteredCount/(double)pageSize)));
        var items=await (from i in query
            join s in db.ProductSkus on i.ProductSkuId equals s.Id into skus from s in skus.DefaultIfEmpty()
            join p in db.Products on s.ProductId equals p.Id into products from p in products.DefaultIfEmpty()
            join l in db.WarehouseLocations on i.WarehouseLocationId equals l.Id into locations from l in locations.DefaultIfEmpty()
            join u in db.Units on s.BaseUnitId equals u.Id into units from u in units.DefaultIfEmpty()
            join lot in db.InventoryLots on i.InventoryLotId equals lot.Id into lots from lot in lots.DefaultIfEmpty()
            orderby i.Id select new OpeningItemRow {Item=i,Sku=s==null?null:s.SkuCode,Product=p==null?null:p.ProductName,Specification=s==null?null:(s.SkuName??(p==null?null:p.SpecificationSummary)),
                Location=l==null?null:l.LocationCode,Bin=db.WarehouseBins.Where(b=>b.Id==i.BinId).Select(b=>b.BinCode).FirstOrDefault(),Unit=u==null?null:u.UnitCode,Lot=lot==null?null:lot.LotCode}).Skip((pageIndex-1)*pageSize).Take(pageSize).ToListAsync(ct);
        var warehouse=await db.Warehouses.Where(x=>x.Id==batch.WarehouseId).Select(x=>x.WarehouseCode+" / "+x.WarehouseName).SingleAsync(ct);
        var originalReceipts=db.InventoryTransactions.Where(x=>x.OpeningBalanceBatchId==id && x.ReversalOfTransactionId==null &&
            (x.TransactionType=="OpeningBalance" || x.TransactionType=="Receive") &&
            db.OpeningBalanceItems.Any(item=>item.Id==x.OpeningBalanceItemId && item.OpeningBalanceBatchId==id &&
                item.InventoryLotId==x.InventoryLotId));
        var postedLots=originalReceipts.Select(x=>x.InventoryLotId);
        var totals=await QuantitiesAsync([id],ct);
        var people=await PeopleAsync(new[]{batch.CreatedBy,batch.PostedBy},ct);
        var placements=batch.Status=="ReadyToPost"
            ?await (from item in db.OpeningBalanceItems.AsNoTracking()
                join location in db.WarehouseLocations on item.WarehouseLocationId equals location.Id
                join bin in db.WarehouseBins on item.BinId equals bin.Id into bins from bin in bins.DefaultIfEmpty()
                where item.OpeningBalanceBatchId==id && item.Status=="Confirmed"
                group item by new {location.LocationCode, Bin=bin==null?null:bin.BinCode} into placed
                orderby placed.Key.LocationCode,placed.Key.Bin
                select new OpeningPlacementSummary(placed.Key.LocationCode=="WH-DY-D-R01-L01"?"D 區地面":placed.Key.LocationCode,
                    placed.Key.Bin,placed.Count())).ToListAsync(ct)
            :[];
        return new() {Batch=batch,Warehouse=warehouse,CreatedBy=Person(batch.CreatedBy,people,batch.BatchType=="INITIAL"),
            PostedBy=Person(batch.PostedBy,people,batch.BatchType=="INITIAL",true),
            Items=new() {Items=items,TotalCount=filteredCount,PageIndex=pageIndex,PageSize=pageSize},QuantitySummary=totals.GetValueOrDefault(id,"0"),ItemFilter=itemFilter,
            IncludedCount=count-(summary?.Excluded??0),ExcludedCount=summary?.Excluded??0,
            BlockingCount=summary?.Blocking??0,WarningCount=summary?.Warning??0,PendingReviewCount=summary?.PendingReview??0,Placements=placements,
            LedgerCount=await originalReceipts.CountAsync(ct),
            BalanceCount=await db.InventoryBalances.CountAsync(x=>postedLots.Contains(x.InventoryLotId),ct)};
    }
}
