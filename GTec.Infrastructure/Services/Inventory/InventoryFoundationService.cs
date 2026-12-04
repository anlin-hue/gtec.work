using System.Data;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Text.Json;
using GTec.Application.Common.Interfaces;
using GTec.Application.Common.Models;
using GTec.Application.Inventory;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace GTec.Infrastructure.Services.Inventory;

public sealed class InventoryFoundationService(ApplicationDbContext db, IInventoryLocationValidationService storage,IInventoryStorageMessages messages,IFileStorageAppService? files=null,IAuditLogService? audit=null) : IInventoryFoundationService
{
    private async Task ValidateReceiptSourceAsync(string type, CancellationToken ct)
    {
        if (!InventoryCodes.BatchTypes.Contains(type)
            || !await db.CommonCodes.AnyAsync(x => x.CodeType == InventoryCodes.ReceiptSourceCodeType && x.Code == type && x.IsActive, ct))
            throw new InvalidOperationException("入庫來源不正確或未啟用，請先套用 646 基本資料 SQL。");
    }
    private static string Text(string? text, int max, string field)
    {
        var value = (text ?? "").Trim();
        if (value.Length == 0 || value.Length > max) throw new InvalidOperationException($"{field}必填，且不可超過 {max} 字元。");
        return value;
    }
    private static string Code(string? text, int max, string field)
    {
        var value = Text(text, max, field).ToUpperInvariant();
        if (!Regex.IsMatch(value, @"^[A-Z0-9]+(?:-[A-Z0-9]+)*$")) throw new InvalidOperationException($"{field}僅可使用英數字及連字號。");
        return value;
    }
    public async Task<Warehouse> CreateWarehouseAsync(CreateWarehouseRequest r, string? userId, CancellationToken ct = default)
    {
        var code = Code(r.Code, 30, "倉庫代碼");
        if (await db.Warehouses.AnyAsync(x => x.WarehouseCode == code, ct)) throw new InvalidOperationException("倉庫代碼已存在。");
        var row = new Warehouse { WarehouseCode = code, WarehouseName = Text(r.Name,150,"倉庫名稱"), CreatedAt = DateTime.UtcNow, CreatedBy = userId };
        db.Warehouses.Add(row); await db.SaveChangesAsync(ct); return row;
    }
    public async Task<WarehouseLocation> CreateLocationAsync(CreateLocationRequest r, string? userId, CancellationToken ct = default)
    {
        var warehouse = await db.Warehouses.SingleOrDefaultAsync(x => x.Id == r.WarehouseId && x.IsActive, ct)
            ?? throw new InvalidOperationException("找不到啟用的倉庫。");
        if (!InventoryCodes.LocationTypes.Contains(r.Type)) throw new InvalidOperationException("儲位層級不正確。");
        var segment = Code(r.SegmentCode,30,"儲位分段碼");
        if (segment.Contains('-') || segment == "000") throw new InvalidOperationException("分段碼不可含連字號或使用 000。");
        string code;
        if (r.Type == "Zone")
        {
            if (r.ParentLocationId.HasValue) throw new InvalidOperationException("Zone 直接隸屬倉庫。");
            if (!Regex.IsMatch(segment,@"^[A-Z]+$")) throw new InvalidOperationException("Zone 使用英文字母，例如 A。");
            code = warehouse.WarehouseCode + "-" + segment;
        }
        else
        {
            var parent = await db.WarehouseLocations.SingleOrDefaultAsync(x => x.Id == r.ParentLocationId && x.WarehouseId == r.WarehouseId && x.IsActive, ct)
                ?? throw new InvalidOperationException("找不到同一倉庫的啟用父層儲位。");
            var expected = r.Type == "Rack" ? "Zone" : "Rack";
            if (parent.LocationType != expected) throw new InvalidOperationException("儲位必須依 Zone → Rack → Level 建立。");
            if (r.Type == "Rack" && Regex.IsMatch(segment, @"^R[0-9]{2}$")) segment = segment[1..];
            var pattern = r.Type == "Rack" ? @"^[0-9]{2}$" : @"^L[0-9]{2}$";
            if (!Regex.IsMatch(segment,pattern)) throw new InvalidOperationException("分段碼格式：Rack 03 或 R03、Level L02。");
            code = parent.LocationCode + "-" + (r.Type == "Rack" ? "R" + segment : segment);
        }
        if (code.Length > 150) throw new InvalidOperationException("儲位代碼過長。");
        if (await db.WarehouseLocations.AnyAsync(x => x.LocationCode == code,ct)) throw new InvalidOperationException("儲位已存在。");
        var row = new WarehouseLocation { WarehouseId=r.WarehouseId, ParentLocationId=r.ParentLocationId, LocationType=r.Type,
            SegmentCode=segment, LocationCode=code, LocationName=Text(r.Name,150,"儲位名稱"), CreatedAt=DateTime.UtcNow, CreatedBy=userId };
        db.WarehouseLocations.Add(row); await db.SaveChangesAsync(ct); return row;
    }
    private static DateTime BatchToday => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,
        TimeZoneInfo.FindSystemTimeZoneById("Asia/Taipei")).Date;
    private static string ReceiptPrefix(Warehouse warehouse)
    {
        var code=Code(warehouse.WarehouseCode,30,"倉庫代碼");
        var shortCode=code.StartsWith("WH-",StringComparison.Ordinal)?code[3..]:code;
        return $"RCV-{shortCode}-{BatchToday:yyyyMMdd}-";
    }
    private async Task<int> NextReceiptSequence(string prefix,CancellationToken ct)
    {
        var codes=await db.OpeningBalanceBatches.AsNoTracking().Where(x=>x.BatchCode.StartsWith(prefix)).Select(x=>x.BatchCode).ToListAsync(ct);
        var next=codes.Where(x=>x.Length==prefix.Length+3)
            .Select(x=>int.TryParse(x.AsSpan(prefix.Length),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out var n)?n:0)
            .DefaultIfEmpty(0).Max()+1;
        if(next>999)throw new InvalidOperationException("當日批次流水號已用完，請聯絡管理員。");
        return next;
    }
    private async Task<string> ReceiptName(Warehouse warehouse,CreateOpeningBatchRequest r,int sequence,CancellationToken ct)
    {
        var source=await db.CommonCodes.AsNoTracking().Where(x=>x.CodeType==InventoryCodes.ReceiptSourceCodeType&&x.Code==r.Type&&x.IsActive).Select(x=>x.Name).SingleAsync(ct);
        return Text($"{warehouse.WarehouseName}－{source}－{r.OpeningDate:yyyy/MM/dd}"+(sequence>1?$"－{sequence:00}":""),200,"批次名稱");
    }
    public async Task<(string Code,string Name)> PreviewBatchAsync(CreateOpeningBatchRequest r,CancellationToken ct=default)
    {
        await ValidateReceiptSourceAsync(r.Type,ct);
        if(r.OpeningDate==default)throw new InvalidOperationException("請選擇有效入庫日期。");
        var warehouse=await db.Warehouses.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==r.WarehouseId&&x.IsActive,ct)
            ??throw new InvalidOperationException("請選擇啟用的倉庫。");
        var prefix=ReceiptPrefix(warehouse);var next=await NextReceiptSequence(prefix,ct);
        return(prefix+next.ToString("000",System.Globalization.CultureInfo.InvariantCulture),await ReceiptName(warehouse,r,next,ct));
    }
    public async Task<OpeningBalanceBatch> CreateBatchAsync(CreateOpeningBatchRequest r, string? userId, CancellationToken ct = default)
    {
        await ValidateReceiptSourceAsync(r.Type, ct);
        if (r.OpeningDate == default) throw new InvalidOperationException("開帳日期必填。");
        var warehouse=await db.Warehouses.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==r.WarehouseId&&x.IsActive,ct)
            ??throw new InvalidOperationException("找不到啟用的倉庫。");
        var code=r.Code;var name=r.Name;
        // Only this page opts in. Existing imports/manual OB callers retain their code path.
        await using var tx=r.AutoNumber?await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,ct):null;
        if(r.AutoNumber)
        {
            var prefix=ReceiptPrefix(warehouse);var resource="ReceiveBatch:"+prefix;
            await db.Database.ExecuteSqlInterpolatedAsync($@"
DECLARE @result int;
EXEC @result=sys.sp_getapplock @Resource={resource}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000;
IF @result<0 THROW 51000,N'批次取號暫忙，請稍後再試。',1;",ct);
            var next=await NextReceiptSequence(prefix,ct);
            code=prefix+next.ToString("000",System.Globalization.CultureInfo.InvariantCulture);
            if(r.AutoName)name=await ReceiptName(warehouse,r,next,ct);
        }
        code=Code(code,80,"開帳批次代碼");
        if (await db.OpeningBalanceBatches.AnyAsync(x => x.BatchCode==code,ct)) throw new InvalidOperationException("開帳批次代碼已存在。");
        var row=new OpeningBalanceBatch { WarehouseId=r.WarehouseId, BatchCode=code, BatchName=Text(name,200,"批次名稱"),
            BatchType=r.Type, OpeningDate=r.OpeningDate.Date, Remarks=Optional(r.Remarks,1000,"批次備註"), CreatedAt=DateTime.UtcNow, CreatedBy=userId };
        db.OpeningBalanceBatches.Add(row);
        try { await db.SaveChangesAsync(ct);if(tx is not null)await tx.CommitAsync(ct); }
        catch { db.Entry(row).State=EntityState.Detached;throw; }
        return row;
    }
    public async Task<OpeningBalanceItem> CreateItemAsync(CreateOpeningItemRequest r, string? userId, CancellationToken ct = default)
    {
        // Import can borrow its encompassing transaction; only its owner commits it.
        await using var tx=db.Database.CurrentTransaction is null?await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct):null;
        var batch=await db.OpeningBalanceBatches.SingleAsync(x=>x.Id==r.BatchId,ct);
        if (batch.Status!="Draft") throw new InvalidOperationException("此批次不允許新增明細。");
        ValidateQuantities(r.Available,r.PendingInspection,r.Damaged,r.Scrap,r.UnitCost);
        await ValidateDraftReferencesAsync(batch.WarehouseId,r.ProductSkuId,r.LocationId,ct);
        await storage.ValidateStorageTargetAsync(r.LocationId,r.BinId,batch.WarehouseId,ct);
        if (r.SerialNumber?.Length>100 || r.SourceDescription?.Length>1000) throw new InvalidOperationException("序號或來源說明過長。");
        var row=new OpeningBalanceItem { OpeningBalanceBatchId=batch.Id,WarehouseId=batch.WarehouseId,ProductSkuId=r.ProductSkuId,
            WarehouseLocationId=r.LocationId,BinId=r.BinId,AvailableQuantity=r.Available,PendingInspectionQuantity=r.PendingInspection,DamagedQuantity=r.Damaged,
            ScrapQuantity=r.Scrap,UnitCost=r.UnitCost,SerialNumber=string.IsNullOrWhiteSpace(r.SerialNumber)?null:r.SerialNumber.Trim(),SourceDescription=r.SourceDescription,
            CreatedAt=DateTime.UtcNow,CreatedBy=userId };
        db.OpeningBalanceItems.Add(row); await db.SaveChangesAsync(ct); if(tx is not null)await tx.CommitAsync(ct); return row;
    }
    public async Task<OpeningValidationRow> ValidateDraftItemAsync(CreateOpeningItemRequest r,CancellationToken ct=default)
    {
        var batch=await db.OpeningBalanceBatches.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==r.BatchId,ct)
            ??throw new InvalidOperationException("找不到盤點批次。");
        if(batch.Status!="Draft")throw new InvalidOperationException("資料輸入／匯入只允許草稿批次；請先撤回確認。");
        var item=new OpeningBalanceItem {OpeningBalanceBatchId=batch.Id,WarehouseId=batch.WarehouseId,ProductSkuId=r.ProductSkuId,
            WarehouseLocationId=r.LocationId,BinId=r.BinId,AvailableQuantity=r.Available,PendingInspectionQuantity=r.PendingInspection,
            DamagedQuantity=r.Damaged,ScrapQuantity=r.Scrap,UnitCost=r.UnitCost,SerialNumber=string.IsNullOrWhiteSpace(r.SerialNumber)?null:r.SerialNumber.Trim()};
        await ValidateAsync(item,ct);
        return new(0,item.ValidationStatus,item.ValidationMessage);
    }
    private async Task ValidateAsync(OpeningBalanceItem item,CancellationToken ct)
    {
        var sku=await db.LiveProductSkus.Include(x=>x.Product).ThenInclude(x=>x.InternalProfile).SingleOrDefaultAsync(x=>x.Id==item.ProductSkuId,ct);
        var location=await db.WarehouseLocations.SingleOrDefaultAsync(x=>x.Id==item.WarehouseLocationId,ct);
        if (sku is null || !sku.IsActive || !sku.Product.IsActive || sku.Product.InternalProfile?.IsStockItem!=true)
            throw new InvalidOperationException("明細必須指定可管理庫存的啟用 SKU。");
        await storage.ValidateLevelLocationAsync(item.WarehouseLocationId??0,item.WarehouseId,ct);
        await storage.ValidateStorageTargetAsync(item.WarehouseLocationId,item.BinId,item.WarehouseId,ct);
        ValidateQuantities(item.AvailableQuantity,item.PendingInspectionQuantity,item.DamagedQuantity,item.ScrapQuantity,item.UnitCost);
        if(!await db.Units.AnyAsync(x=>x.Id==sku.BaseUnitId && x.IsActive,ct))throw new InvalidOperationException("SKU 基本單位不存在或未啟用。");
        var total=item.AvailableQuantity+item.PendingInspectionQuantity+item.DamagedQuantity+item.ScrapQuantity;
        if (total<=0) throw new InvalidOperationException("確認明細的盤點總數量必須大於零。");
        if (sku.Product.InternalProfile.IsSerialManaged && (total!=1 || string.IsNullOrWhiteSpace(item.SerialNumber)))
            throw new InvalidOperationException("序號管理品項每筆數量必須為 1 並填寫序號。");
        if(sku.Product.InternalProfile.IsSerialManaged &&
            (await db.InventoryLots.AnyAsync(x=>x.ProductSkuId==sku.Id && x.SerialNumber==item.SerialNumber && x.Id!=item.InventoryLotId,ct)
             || await db.OpeningBalanceItems.AnyAsync(x=>x.OpeningBalanceBatchId==item.OpeningBalanceBatchId && x.Id!=item.Id && x.ProductSkuId==sku.Id && x.SerialNumber==item.SerialNumber && x.Status!="Excluded",ct)))
            throw new InvalidOperationException("此 SKU 序號已存在，或同批次有重複序號。");
        if(!sku.Product.InternalProfile.IsSerialManaged && !string.IsNullOrWhiteSpace(item.SerialNumber))throw new InvalidOperationException("非序號管理 SKU 請勿填寫序號。");
        item.ValidationStatus=item.UnitCost.HasValue?"Valid":"Warning";
        item.ValidationMessage=item.UnitCost.HasValue?null:"成本未知，仍可期初開帳。";
    }
    public async Task ConfirmItemAsync(int itemId,string? userId,CancellationToken ct=default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var item=await db.OpeningBalanceItems.SingleAsync(x=>x.Id==itemId,ct);
        var batch=await db.OpeningBalanceBatches.SingleAsync(x=>x.Id==item.OpeningBalanceBatchId,ct);
        await ConfirmItemCoreAsync(batch,item,userId,ct);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task ConfirmItemsAsync(int batchId,IReadOnlyDictionary<int,byte[]> versions,string? userId,CancellationToken ct=default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var batch=await db.OpeningBalanceBatches.SingleAsync(x=>x.Id==batchId,ct);
        foreach(var item in await SelectedItemsAsync(batchId,versions,ct))
            await ConfirmItemCoreAsync(batch,item,userId,ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
    public async Task AssignPlacementAsync(int batchId,IReadOnlyDictionary<int,byte[]> versions,int locationId,int? binId,string? userId,CancellationToken ct=default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var batch=await db.OpeningBalanceBatches.SingleAsync(x=>x.Id==batchId,ct);
        if(batch.Status!="Draft")throw new InvalidOperationException("只能對草稿批次設定位置。");
        await storage.ValidateStorageTargetAsync(locationId,binId,batch.WarehouseId,ct);
        foreach(var item in await SelectedItemsAsync(batchId,versions,ct))
        {
            if(item.Status is not ("Draft" or "PendingReview" or "Confirmed"))
                throw new InvalidOperationException("選取明細目前不可修改。");
            item.WarehouseLocationId=locationId;
            item.BinId=binId;
            item.Status="PendingReview";
            item.ValidationStatus="Blocking";
            item.ValidationMessage="位置已修改，請重新驗證及確認。";
            item.UpdatedAt=DateTime.UtcNow;
            item.UpdatedBy=userId;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
    private async Task<List<OpeningBalanceItem>> SelectedItemsAsync(int batchId,IReadOnlyDictionary<int,byte[]> versions,CancellationToken ct)
    {
        if(versions.Count is <1 or >100)throw new InvalidOperationException("請選取 1 至 100 筆明細。");
        var ids=versions.Keys.ToArray();
        var rows=await db.OpeningBalanceItems.Where(x=>x.OpeningBalanceBatchId==batchId && ids.Contains(x.Id)).ToListAsync(ct);
        if(rows.Count!=ids.Length)throw new InvalidOperationException("選取的明細已變更，請重新開啟批次。");
        foreach(var row in rows)Version(row,versions[row.Id]);
        return rows;
    }
    public async Task SetItemExcludedAsync(int batchId,int itemId,byte[] rowVersion,bool exclude,string reason,string? userId,CancellationToken ct=default)
    {
        reason=Text(reason,500,exclude?"排除原因":"恢復原因");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var batch=await db.OpeningBalanceBatches.SingleAsync(x=>x.Id==batchId,ct);
        var item=(await SelectedItemsAsync(batchId,new Dictionary<int,byte[]>{{itemId,rowVersion}},ct))[0];
        if(batch.Status is not ("Draft" or "Reviewing") ||
            (exclude ? item.Status is not ("Draft" or "PendingReview" or "Confirmed") : item.Status!="Excluded"))
            throw new InvalidOperationException("目前狀態不允許變更排除設定。");
        item.Status=exclude?"Excluded":"PendingReview";
        item.ValidationStatus="Blocking";
        item.ValidationMessage=reason;
        item.UpdatedAt=DateTime.UtcNow;
        item.UpdatedBy=userId;
        if(audit!=null)
            await audit.AddPendingAsync(new AuditLogCreateDto
            {
                Action=exclude?"Inventory.OpeningItemExcluded":"Inventory.OpeningItemRestored",
                TargetType=nameof(OpeningBalanceItem),TargetId=itemId.ToString(),TargetCode=batch.BatchCode,
                ActorUserId=userId,Summary=reason
            },ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
    private async Task ConfirmItemCoreAsync(OpeningBalanceBatch batch,OpeningBalanceItem item,string? userId,CancellationToken ct)
    {
        if(batch.Status is not ("Draft" or "Reviewing") || item.Status is not ("Draft" or "PendingReview"))
            throw new InvalidOperationException("目前狀態不允許確認。");
        await ValidateAsync(item,ct);
        item.Status="Confirmed";
        item.UpdatedAt=DateTime.UtcNow;
        item.UpdatedBy=userId;
    }
    public async Task SetBatchStatusAsync(int batchId,string status,string? userId,CancellationToken ct=default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var batch=await db.OpeningBalanceBatches.SingleAsync(x=>x.Id==batchId,ct);
        var allowed=(batch.Status,status) is ("Draft","Reviewing") or ("Reviewing","Draft") or ("Reviewing","ReadyToPost") or ("ReadyToPost","Reviewing")
            or ("Draft","Cancelled") or ("Reviewing","Cancelled") or ("ReadyToPost","Cancelled");
        if (!allowed) throw new InvalidOperationException("不允許此批次狀態轉換。");
        if (status=="ReadyToPost")
        {
            var items=await db.OpeningBalanceItems.Where(x=>x.OpeningBalanceBatchId==batchId).ToListAsync(ct);
            if (!items.Any(x=>x.Status=="Confirmed") || items.Any(x=>x.Status is not ("Confirmed" or "Excluded"))) throw new InvalidOperationException("須至少有一筆已確認明細，其他明細須確認或排除。");
            foreach(var item in items.Where(x=>x.Status=="Confirmed")) await ValidateAsync(item,ct);
        }
        batch.Status=status;batch.UpdatedAt=DateTime.UtcNow;batch.UpdatedBy=userId;
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public Task PostAsync(int batchId,string? userId,CancellationToken ct=default) => PostCoreAsync(batchId,"OpeningBalance",userId,ct);
    public Task PostAsync(int batchId,byte[] rowVersion,string? userId,CancellationToken ct=default) => PostCoreAsync(batchId,"OpeningBalance",userId,ct,rowVersion);
    public Task PostReceiveAsync(int batchId,string? userId,CancellationToken ct=default) => PostCoreAsync(batchId,"Receive",userId,ct);
    // One ledger/balance writer for opening, mobile receive and Office conversion.
    private async Task PostCoreAsync(int batchId,string transactionType,string? userId,CancellationToken ct,byte[]? rowVersion=null)
    {
        if(string.IsNullOrWhiteSpace(userId))throw new InvalidOperationException("正式入庫必須有可識別的操作人員。");
        // Serializable plus rowversion and unique source indexes prevent duplicate posting.
        if (db.Database.CurrentTransaction is { } outer && outer.GetDbTransaction().IsolationLevel != IsolationLevel.Serializable)
            throw new InvalidOperationException("Formal receipt requires a Serializable transaction.");
        await using var tx=db.Database.CurrentTransaction is null?await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct):null;
        var batch=await db.OpeningBalanceBatches.SingleAsync(x=>x.Id==batchId,ct);
        if(batch.Status!="ReadyToPost") throw new InvalidOperationException("僅 ReadyToPost 批次可正式開帳。");
        if(rowVersion!=null)Version(batch,rowVersion);
        if(batch.BatchType==GTec.Domain.Inventory.InventoryCodes.Initial && await db.OpeningBalanceBatches.AnyAsync(x=>x.WarehouseId==batch.WarehouseId && x.BatchType==GTec.Domain.Inventory.InventoryCodes.Initial && x.Status=="Posted",ct))
            throw new InvalidOperationException("此倉庫已有正式期初開帳，請使用 SUPPLEMENTAL（一般補登）。");
        var items=await db.OpeningBalanceItems.Where(x=>x.OpeningBalanceBatchId==batchId).OrderBy(x=>x.Id).ToListAsync(ct);
        if(!items.Any(x=>x.Status=="Confirmed") || items.Any(x=>x.Status is not ("Confirmed" or "Excluded"))) throw new InvalidOperationException("明細尚未完成審核。");
        if(transactionType=="OpeningBalance")
        {
            await VerifySourceDocumentsAsync(batchId,ct);
            if(tx!=null)
            {
                var invalid=await InvalidateStaleItemsAsync(batch,items,userId,ct);
                if(invalid!=null)
                {
                    await db.SaveChangesAsync(ct);
                    await tx.CommitAsync(ct);
                    throw new InvalidOperationException(invalid);
                }
            }
        }
        foreach(var item in items.Where(x=>x.Status=="Confirmed"))
        {
            await ValidateAsync(item,ct);
            var now=DateTime.UtcNow;
            var lot=new InventoryLot { ProductSkuId=item.ProductSkuId!.Value,LotCode=$"{(transactionType == "Receive" ? "RCV" : "OB")}-{batchId}-{item.Id}",SourceType=transactionType,SourceReference=batch.BatchCode,
                SerialNumber=item.SerialNumber,ReceivedAt=batch.OpeningDate,CreatedAt=now,CreatedBy=userId };
            db.InventoryLots.Add(lot);await db.SaveChangesAsync(ct);
            item.InventoryLotId=lot.Id;
            await db.SaveChangesAsync(ct); // Persist provenance before transaction INSERT triggers validate it.
            var quantities=new[]{item.AvailableQuantity,item.PendingInspectionQuantity,item.DamagedQuantity,item.ScrapQuantity};
            for(var i=0;i<quantities.Length;i++)
            {
                if(quantities[i]==0)continue;
                var state=InventoryCodes.InventoryStatuses[i];
                db.InventoryTransactions.Add(new InventoryTransaction { ProductSkuId=lot.ProductSkuId,WarehouseLocationId=item.WarehouseLocationId!.Value,BinId=item.BinId,
                    InventoryLotId=lot.Id,InventoryStatus=state,TransactionType=transactionType,Quantity=quantities[i],UnitCost=item.UnitCost,OccurredAt=batch.OpeningDate,
                    OpeningBalanceBatchId=batchId,OpeningBalanceItemId=item.Id,CreatedAt=now,CreatedBy=userId });
                // Each opening item creates a distinct source lot, so its balance is new.
                db.InventoryBalances.Add(new InventoryBalance { ProductSkuId=lot.ProductSkuId,WarehouseLocationId=item.WarehouseLocationId.Value,BinId=item.BinId,
                    InventoryLotId=lot.Id,InventoryStatus=state,Quantity=quantities[i],CreatedAt=now,CreatedBy=userId });
            }
            item.Status="Posted";item.UpdatedAt=now;item.UpdatedBy=userId;
        }
        await db.SaveChangesAsync(ct); // Flush ledger and posted items before final batch status.
        batch.Status="Posted";batch.PostedAt=DateTime.UtcNow;batch.PostedBy=userId;batch.UpdatedAt=batch.PostedAt;batch.UpdatedBy=userId;
        if(transactionType=="OpeningBalance" && audit!=null)
            await audit.AddPendingAsync(new AuditLogCreateDto
            {
                Action="Inventory.OpeningPosted",TargetType=nameof(OpeningBalanceBatch),TargetId=batchId.ToString(),
                TargetCode=batch.BatchCode,ActorUserId=userId,OccurredAtUtc=batch.PostedAt,
                DataJson=JsonSerializer.Serialize(new {BatchVersion=Convert.ToBase64String(batch.RowVersion),
                    Included=items.Count(x=>x.Status=="Posted"),Excluded=items.Count(x=>x.Status=="Excluded"),
                    Warnings=items.Count(x=>x.Status=="Posted" && x.ValidationStatus=="Warning")})
            },ct);
        await db.SaveChangesAsync(ct);if(tx is not null)await tx.CommitAsync(ct);
    }
    private async Task<string?> InvalidateStaleItemsAsync(OpeningBalanceBatch batch,List<OpeningBalanceItem> items,string actor,CancellationToken ct)
    {
        var failures=new List<int>();
        foreach(var item in items.Where(x=>x.Status=="Confirmed"))
        {
            try { await ValidateAsync(item,ct); }
            catch(InvalidOperationException ex)
            {
                var message=ex is InventoryStorageException storageError?messages.Format(storageError.Code,storageError.Arguments):ex.Message;
                item.Status="PendingReview";
                item.ValidationStatus="Blocking";
                item.ValidationMessage=message[..Math.Min(1000,message.Length)];
                item.UpdatedAt=DateTime.UtcNow;
                item.UpdatedBy=actor;
                failures.Add(item.Id);
            }
        }
        if(failures.Count==0)return null;
        batch.Status="Draft";
        batch.UpdatedAt=DateTime.UtcNow;
        batch.UpdatedBy=actor;
        return $"{failures.Count} 筆明細的品項、數量或位置已失效（首筆 #{failures[0]}），請重新選取、確認後再放行。";
    }
    private async Task VerifySourceDocumentsAsync(int batchId,CancellationToken ct)
    {
        var documents=await (from source in db.OpeningBalanceSourceDocuments.AsNoTracking()
            join file in db.FileMasters.AsNoTracking() on source.FileMasterId equals file.Id
            where source.OpeningBalanceBatchId==batchId && source.DeletedAt==null
            select new {file.IsActive,file.ObjectName,file.OriginalFileName,source.ContentSha256,source.ParseStatus}).ToListAsync(ct);
        foreach(var document in documents)
        {
            if(document.ParseStatus is "Uploaded" or "Parsing" or "Failed" or "Preview")
                throw new InvalidOperationException($"來源文件「{document.OriginalFileName}」尚未完成匯入，請處理後再放行。");
            var result=document.IsActive && files!=null?await files.TryReadAsync(document.ObjectName,ct):null;
            ct.ThrowIfCancellationRequested();
            if(result is not null)
            {
                await using var content=result.Content;
                var hash=Convert.ToHexString(await SHA256.HashDataAsync(content,ct));
                if(hash==document.ContentSha256)continue;
            }
            throw new InvalidOperationException($"來源文件「{document.OriginalFileName}」無法讀取或內容已變更，請修復來源後再放行。");
        }
    }
    public async Task ReverseAsync(int batchId,string reason,string? userId,CancellationToken ct=default)
    {
        reason=Text(reason,1000,"沖銷原因");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var batch=await db.OpeningBalanceBatches.SingleAsync(x=>x.Id==batchId,ct);
        if(batch.Status!="Posted")throw new InvalidOperationException("僅已開帳批次可沖銷。");
        var sources=await db.InventoryTransactions.Where(x=>x.OpeningBalanceBatchId==batchId && x.ReversalOfTransactionId==null &&
            (x.TransactionType=="OpeningBalance" || x.TransactionType=="Receive") &&
            db.OpeningBalanceItems.Any(item=>item.Id==x.OpeningBalanceItemId && item.OpeningBalanceBatchId==batchId &&
                item.InventoryLotId==x.InventoryLotId)).OrderBy(x=>x.Id).ToListAsync(ct);
        if(sources.Count==0)throw new InvalidOperationException("找不到此批次可核對的原始入庫流水，不能直接沖銷。");
        var lotIds=sources.Select(x=>x.InventoryLotId).Distinct().ToArray();
        var sourceIds=sources.Select(x=>x.Id).ToArray();
        if(await db.OpeningBalanceItems.AnyAsync(item=>item.OpeningBalanceBatchId==batchId && item.Status=="Posted" &&
            (!item.InventoryLotId.HasValue || !lotIds.Contains(item.InventoryLotId.Value)),ct))
            throw new InvalidOperationException("批次含有無法核對原始流水的入庫明細，不能部分沖銷。");
        // The original post creates a new lot per item. Every other entry on those lots is subsequent activity.
        // Serializable protects the ledger and bin-movement reads until the entire reversal commits.
        if(await db.InventoryTransactions.AnyAsync(x=>lotIds.Contains(x.InventoryLotId) && !sourceIds.Contains(x.Id),ct))
            throw new InvalidOperationException("原入庫批號已有後續庫存異動，不能直接整批沖銷。");
        foreach(var bin in sources.Where(x=>x.BinId.HasValue).GroupBy(x=>x.BinId!.Value))
        {
            var receivedAt=bin.Min(x=>x.CreatedAt);
            if(await db.WarehouseBinMovements.AnyAsync(x=>x.BinId==bin.Key && x.MovedAt>=receivedAt,ct))
                throw new InventoryStorageException("BinMovedCannotReverse");
        }
        foreach(var source in sources)
        {
            if (source.BinId.HasValue)
            {
                var bin = await db.WarehouseBins.AsNoTracking().SingleOrDefaultAsync(x => x.Id == source.BinId,ct);
                if (bin == null || bin.CurrentWarehouseLocationId != source.WarehouseLocationId
                    || await db.InventoryBalances.AnyAsync(x => x.BinId == source.BinId && x.Quantity != 0 && x.WarehouseLocationId != source.WarehouseLocationId,ct))
                    throw new InventoryStorageException("BinMovedCannotReverse");
            }
            var balance=await db.InventoryBalances.SingleAsync(x=>x.ProductSkuId==source.ProductSkuId && x.WarehouseLocationId==source.WarehouseLocationId && x.BinId==source.BinId && x.InventoryLotId==source.InventoryLotId && x.InventoryStatus==source.InventoryStatus,ct);
            if(balance.Quantity<source.Quantity)throw new InvalidOperationException("原批次庫存已異動，須先處理後續異動，不可直接沖銷。");
            balance.Quantity-=source.Quantity;balance.UpdatedAt=DateTime.UtcNow;balance.UpdatedBy=userId;
            db.InventoryTransactions.Add(new InventoryTransaction { ProductSkuId=source.ProductSkuId,WarehouseLocationId=source.WarehouseLocationId,BinId=source.BinId,
                InventoryLotId=source.InventoryLotId,InventoryStatus=source.InventoryStatus,TransactionType="Reversal",Quantity=-source.Quantity,
                UnitCost=source.UnitCost,OccurredAt=DateTime.UtcNow,OpeningBalanceBatchId=batchId,OpeningBalanceItemId=source.OpeningBalanceItemId,
                ReversalOfTransactionId=source.Id,Remarks=reason,CreatedAt=DateTime.UtcNow,CreatedBy=userId });
        }
        await db.SaveChangesAsync(ct); // Persist reversing entries before the terminal batch guard.
        batch.Status="Reversed";batch.UpdatedAt=DateTime.UtcNow;batch.UpdatedBy=userId;
        if(audit!=null)
            await audit.AddPendingAsync(new AuditLogCreateDto
            {
                Action="Inventory.OpeningReversed",TargetType=nameof(OpeningBalanceBatch),TargetId=batchId.ToString(),
                TargetCode=batch.BatchCode,ActorUserId=userId,Summary=reason[..Math.Min(500,reason.Length)]
            },ct);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }

    private const decimal QuantityMaximum=99999999999999.9999m;
    private static string? Optional(string? value,int length,string name)
    {
        value=string.IsNullOrWhiteSpace(value)?null:value.Trim();
        if(value?.Length>length)throw new InvalidOperationException($"{name}不可超過 {length} 字元。");return value;
    }
    private static void ValidateQuantities(decimal available,decimal pending,decimal damaged,decimal scrap,decimal? cost)
    {
        var quantities=new[]{available,pending,damaged,scrap};
        if(quantities.Any(x=>x<0 || x>QuantityMaximum || decimal.Round(x,4)!=x) || quantities.Sum()>QuantityMaximum
            || (cost.HasValue && (cost<0 || cost>QuantityMaximum || decimal.Round(cost.Value,4)!=cost)))
            throw new InvalidOperationException("數量及成本不可為負，最多十四位整數與四位小數；盤點總量不可超出欄位容量。");
    }
    private async Task ValidateDraftReferencesAsync(int warehouseId,int? skuId,int? locationId,CancellationToken ct)
    {
        if(!await db.Warehouses.AnyAsync(x=>x.Id==warehouseId && x.IsActive,ct))throw new InvalidOperationException("倉庫未啟用。");
        if(skuId.HasValue && !await db.LiveProductSkus.AnyAsync(x=>x.Id==skuId && x.IsActive && x.Product.IsActive && x.Product.InternalProfile!=null && x.Product.InternalProfile.IsStockItem,ct))throw new InvalidOperationException("SKU 不存在、未啟用或未管理庫存。");
        await storage.ValidateStorageTargetAsync(locationId,null,warehouseId,ct);
    }
    private void Version<T>(T row,byte[] version) where T:class
    {
        if(version.Length==0)throw new InvalidOperationException("缺少資料版本，請重新開啟頁面。");
        db.Entry(row).Property("RowVersion").OriginalValue=version;
    }
    public async Task UpdateBatchAsync(int id,CreateOpeningBatchRequest r,byte[] version,string? userId,CancellationToken ct=default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var batch=await db.OpeningBalanceBatches.SingleAsync(x=>x.Id==id,ct);
        if(batch.Status!="Draft")throw new InvalidOperationException("僅草稿批次可編輯；請先撤回確認。");
        Version(batch,version);
        await ValidateReceiptSourceAsync(r.Type, ct);
        if(r.OpeningDate==default)throw new InvalidOperationException("日期不正確。");
        var code=Code(r.Code,80,"批次編號");
        if(await db.OpeningBalanceBatches.AnyAsync(x=>x.Id!=id && x.BatchCode==code,ct))throw new InvalidOperationException("批次編號重複。");
        if(await db.OpeningBalanceItems.AnyAsync(x=>x.OpeningBalanceBatchId==id,ct) && (r.WarehouseId!=batch.WarehouseId || code!=batch.BatchCode || r.Type!=batch.BatchType))
            throw new InvalidOperationException("已有明細時，不可變更倉庫、批次編號或類型。");
        if(!await db.Warehouses.AnyAsync(x=>x.Id==r.WarehouseId && x.IsActive,ct))throw new InvalidOperationException("倉庫不存在或未啟用。");
        if(batch.WarehouseId!=r.WarehouseId)throw new InvalidOperationException("建立後倉庫維度固定；請另建正確倉庫的批次。");
        batch.BatchCode=code;batch.BatchName=Text(r.Name,200,"批次名稱");batch.BatchType=r.Type;batch.OpeningDate=r.OpeningDate.Date;
        batch.Remarks=Optional(r.Remarks,1000,"備註");batch.UpdatedAt=DateTime.UtcNow;batch.UpdatedBy=userId;
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task UpdateItemAsync(int id,CreateOpeningItemRequest r,byte[] version,string? userId,CancellationToken ct=default)
    {
        await using var tx=db.Database.CurrentTransaction is null?await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct):null;
        var item=await db.OpeningBalanceItems.SingleAsync(x=>x.Id==id && x.OpeningBalanceBatchId==r.BatchId,ct);
        var batch=await db.OpeningBalanceBatches.SingleAsync(x=>x.Id==r.BatchId,ct);
        if(batch.Status!="Draft" || item.Status is not ("Draft" or "PendingReview" or "Confirmed"))throw new InvalidOperationException("僅未入庫批次中的盤點明細可編輯。");
        Version(item,version);ValidateQuantities(r.Available,r.PendingInspection,r.Damaged,r.Scrap,r.UnitCost);
        await ValidateDraftReferencesAsync(batch.WarehouseId,r.ProductSkuId,r.LocationId,ct);
        await storage.ValidateStorageTargetAsync(r.LocationId,r.BinId,batch.WarehouseId,ct);
        item.ProductSkuId=r.ProductSkuId;item.WarehouseLocationId=r.LocationId;item.BinId=r.BinId;item.AvailableQuantity=r.Available;
        item.PendingInspectionQuantity=r.PendingInspection;item.DamagedQuantity=r.Damaged;item.ScrapQuantity=r.Scrap;item.UnitCost=r.UnitCost;
        item.SerialNumber=Optional(r.SerialNumber,100,"序號");item.SourceDescription=Optional(r.SourceDescription,1000,"明細備註");
        item.Status="Draft";item.ValidationStatus="Blocking";item.ValidationMessage="資料已修改，請重新檢查。";item.UpdatedAt=DateTime.UtcNow;item.UpdatedBy=userId;
        await db.SaveChangesAsync(ct);if(tx!=null)await tx.CommitAsync(ct);
    }
    public async Task DeleteItemAsync(int id,byte[] version,CancellationToken ct=default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var item=await db.OpeningBalanceItems.SingleAsync(x=>x.Id==id,ct);
        var batch=await db.OpeningBalanceBatches.SingleAsync(x=>x.Id==item.OpeningBalanceBatchId,ct);
        if(batch.Status!="Draft" || item.Status is not ("Draft" or "PendingReview" or "Confirmed"))throw new InvalidOperationException("只能刪除未入庫批次中的盤點明細。");
        if(await db.OpeningBalanceAttachments.AnyAsync(x=>x.OpeningBalanceItemId==id,ct) || await db.OpeningBalanceAiAnalyses.AnyAsync(x=>x.OpeningBalanceItemId==id,ct))throw new InvalidOperationException("明細已有附件／分析來源，不可直接刪除。");
        var candidate=await db.OpeningBalanceImageCandidates.SingleOrDefaultAsync(x=>x.OpeningBalanceItemId==id,ct);
        if(candidate!=null)
        {
            var ownSource=await (from sourceRow in db.OpeningBalanceSourceRows
                join source in db.OpeningBalanceSourceDocuments on sourceRow.SourceDocumentId equals source.Id
                join image in db.OpeningBalanceImages on source.FileMasterId equals image.FileMasterId
                where sourceRow.OpeningBalanceItemId==id && source.DeletedAt==null && image.Id==candidate.OpeningBalanceImageId
                select source.Id).AnyAsync(ct);
            if(!ownSource)throw new InvalidOperationException("明細已有歷史圖片來源，請保留原始關聯。");
            candidate.OpeningBalanceItemId=null;
            candidate.IsExcluded=true;
            candidate.UpdatedAt=DateTime.UtcNow;
        }
        Version(item,version);db.OpeningBalanceItems.Remove(item);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task DeleteBatchAsync(int id,byte[] version,CancellationToken ct=default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var batch=await db.OpeningBalanceBatches.SingleAsync(x=>x.Id==id,ct);
        if(batch.Status!="Draft" || await db.OpeningBalanceItems.AnyAsync(x=>x.OpeningBalanceBatchId==id,ct))throw new InvalidOperationException("只能刪除沒有明細的 Draft 批次。");
        if(await db.OpeningBalanceImages.AnyAsync(x=>x.OpeningBalanceBatchId==id,ct))throw new InvalidOperationException("批次已有圖片來源，請取消批次以保留追溯。");
        if(await db.OpeningBalanceExcelImports.AnyAsync(x=>x.OpeningBalanceBatchId==id,ct))throw new InvalidOperationException("批次已有 Excel 匯入來源，請取消批次以保留追溯。");
        if(await db.OpeningMaterialDecisions.AnyAsync(x=>x.OpeningBalanceBatchId==id,ct))throw new InvalidOperationException("批次已有物料整理紀錄，請取消批次以保留追溯。");
        Version(batch,version);db.OpeningBalanceBatches.Remove(batch);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task<OpeningValidationReport> CheckBatchAsync(int id,string? userId,CancellationToken ct=default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var batch=await db.OpeningBalanceBatches.SingleAsync(x=>x.Id==id,ct);
        if(batch.Status is not ("Draft" or "Reviewing" or "ReadyToPost"))throw new InvalidOperationException("此批次不允許檢查。");
        var items=await db.OpeningBalanceItems.Where(x=>x.OpeningBalanceBatchId==id).OrderBy(x=>x.Id).ToListAsync(ct);
        var result=new List<OpeningValidationRow>();
        foreach(var item in items)
        {
            if(item.Status=="Excluded") {result.Add(new(item.Id,"Excluded",null));continue;}
            var reviewMessage=item.Status=="PendingReview"?item.ValidationMessage:null;
            try
            {
                await ValidateAsync(item,ct);
                // A technical check is not a human decision about unresolved field data.
                if(!string.IsNullOrWhiteSpace(reviewMessage))
                    item.ValidationMessage=string.IsNullOrWhiteSpace(item.ValidationMessage) || reviewMessage.Contains(item.ValidationMessage,StringComparison.Ordinal)
                        ?reviewMessage:reviewMessage+" "+item.ValidationMessage;
                result.Add(new(item.Id,item.ValidationStatus,item.ValidationMessage));
            }
            catch(InvalidOperationException ex)
            {
                var message=ex is InventoryStorageException se?messages.Format(se.Code,se.Arguments):ex.Message;
                result.Add(new(item.Id,"Blocking",message));
                // A Confirmed row cannot persist Blocking under the existing check constraint.
                // Return an invalid confirmation to review rather than displaying stale success.
                if(item.Status=="Confirmed")item.Status="PendingReview";
                item.ValidationStatus="Blocking";item.ValidationMessage=message;
            }
            item.UpdatedAt=DateTime.UtcNow;item.UpdatedBy=userId;
        }
        if(batch.Status=="ReadyToPost" && result.Any(x=>x.Status=="Blocking"))
        {batch.Status="Reviewing";batch.UpdatedAt=DateTime.UtcNow;batch.UpdatedBy=userId;}
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(id,result);
    }
    public async Task PrepareBatchAsync(int id,string? userId,CancellationToken ct=default)
    {
        if (db.Database.CurrentTransaction is { } outer && outer.GetDbTransaction().IsolationLevel != IsolationLevel.Serializable)
            throw new InvalidOperationException("Formal receipt requires a Serializable transaction.");
        await using var tx=db.Database.CurrentTransaction is null?await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct):null;
        var batch=await db.OpeningBalanceBatches.SingleAsync(x=>x.Id==id,ct);
        if(batch.Status is not ("Draft" or "Reviewing"))throw new InvalidOperationException("僅草稿／審核中的批次可確認。");
        var items=await db.OpeningBalanceItems.Where(x=>x.OpeningBalanceBatchId==id).OrderBy(x=>x.Id).ToListAsync(ct);
        if(!items.Any(x=>x.Status!="Excluded") || items.Any(x=>x.Status is not ("Draft" or "PendingReview" or "Confirmed" or "Excluded")))throw new InvalidOperationException("須至少一筆可入庫明細，且狀態有效。");
        var pending=items.Where(x=>x.Status=="PendingReview").Select(x=>x.Id).ToArray();
        if(pending.Length>0)throw new InvalidOperationException($"仍有待人工確認明細：{string.Join(", ",pending)}。請先逐筆核對現場資料並確認；批次檢查不會代替人工確認。");
        foreach(var item in items.Where(x=>x.Status!="Excluded"))
        {
            try {await ValidateAsync(item,ct);} catch(InvalidOperationException ex) {throw new InvalidOperationException($"明細 {item.Id}：{(ex is InventoryStorageException se?messages.Format(se.Code,se.Arguments):ex.Message)}");}
            item.Status="Confirmed";item.UpdatedAt=DateTime.UtcNow;item.UpdatedBy=userId;
        }
        batch.Status="ReadyToPost";batch.UpdatedAt=DateTime.UtcNow;batch.UpdatedBy=userId;
        await db.SaveChangesAsync(ct);if(tx is not null)await tx.CommitAsync(ct);
    }
    public async Task ReopenBatchAsync(int id,string? userId,CancellationToken ct=default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var batch=await db.OpeningBalanceBatches.SingleAsync(x=>x.Id==id,ct);
        if(batch.Status is not ("Reviewing" or "ReadyToPost"))throw new InvalidOperationException("只有審核中／待入庫批次可撤回確認。");
        foreach(var item in await db.OpeningBalanceItems.Where(x=>x.OpeningBalanceBatchId==id && x.Status=="Confirmed").ToListAsync(ct))
        {item.Status="PendingReview";item.ValidationStatus="Blocking";item.ValidationMessage="已撤回確認，請重新檢查。";item.UpdatedAt=DateTime.UtcNow;item.UpdatedBy=userId;}
        batch.Status="Draft";batch.UpdatedAt=DateTime.UtcNow;batch.UpdatedBy=userId;
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
}
