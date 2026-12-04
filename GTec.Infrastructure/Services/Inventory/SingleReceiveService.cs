using System.Data;
using System.Globalization;
using System.Text.Json;
using GTec.Application.Common.Interfaces;
using GTec.Application.Common.Models;
using GTec.Application.Inventory;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Services.Common;
using GTec.Infrastructure.Services.Products;
using Microsoft.EntityFrameworkCore;
using static GTec.Infrastructure.Services.Products.ProductSkuCrudService;

namespace GTec.Infrastructure.Services.Inventory;

public sealed class SingleReceiveService(ApplicationDbContext db,
    IInventoryFoundationService receiving, IInventoryLocationValidationService storage, IAuditLogService audit)
{
    public const string Policy = "Inventory.Foundation.Manage";
    public const string DefaultSource = InventoryCodes.General;
    public const string PostedAction = "Inventory.SingleReceivePosted";

    public sealed record Draft(int? ProductId, EditInput? Product, string? Alias, EditInput? Sku,
        string? ProductStamp, string? SkuStamp);
    public sealed record Request(Guid OperationId, int? SkuId, Draft? Draft, string Quantity, int UnitId,
        int WarehouseId, int LocationId, int? BinId, string Source, string? Remark, string? SerialNumber, string? UnitCost, DateOnly? ReceiveDate = null);
    public sealed record Result(int ReceiptId, string Code);

    public IQueryable<Product> ReceivableProducts => db.LiveProducts.AsNoTracking()
        .Where(x => x.IsActive && x.InternalProfile != null && x.InternalProfile.IsStockItem && x.BaseUnit.IsActive);

    public IQueryable<ProductSku> ReceivableSkus => db.LiveProductSkus.AsNoTracking()
        .Where(x => x.IsActive && x.Product.IsActive && x.Product.InternalProfile != null && x.Product.InternalProfile.IsStockItem
            && x.BaseUnit.IsActive);

    public async Task<Result> PostAsync(Request input, string actor, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(actor)) throw new UnauthorizedAccessException();
        if (input.OperationId == Guid.Empty)
            throw new ProductSkuValidationException("Selection", "請重新開啟一般入庫頁。");

        if (input.SkuId is not > 0 || input.Draft is not null)
            throw new ProductSkuValidationException("Selection", "請選取既有品項。");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        // Idempotency uses the same committed audit row as the receipt. Failed attempts leave neither.
        var context = JsonSerializer.Serialize(new { input.OperationId });
        await NumberingCommitLock.AcquireAsync(db, "SingleReceive:" + input.OperationId.ToString("N"), ct);
        var postedId = await db.AuditLogs.AsNoTracking()
            .Where(x => x.Action == PostedAction && x.ActorUserId == actor && x.DataJson == context)
            .Select(x => x.TargetId).SingleOrDefaultAsync(ct);
        if (int.TryParse(postedId, out var id))
        {
            var receipt = await db.OpeningBalanceBatches.AsNoTracking().SingleAsync(x => x.Id == id, ct);
            return new(receipt.Id, receipt.BatchCode);
        }

        var quantity = ParseAmount(input.Quantity, "Quantity", true)!.Value;
        var cost = ParseAmount(input.UnitCost, "UnitCost", false);
        var remark = OptionalDraftText(input.Remark, 1000, "Remark");
        var serial = OptionalDraftText(input.SerialNumber, 100, "SerialNumber");
        var sku = await ReceivableSkus.Include(x => x.Product).ThenInclude(x => x.InternalProfile)
            .SingleOrDefaultAsync(x => x.Id == input.SkuId, ct)
            ?? throw new ProductSkuValidationException("Selection", "品項已停用、無效或不可入庫，請重新選取。");

        if (input.UnitId != sku.BaseUnitId)
            throw new ProductSkuValidationException("UnitId", "基本單位已變更，請重新選取品項。");
        if (sku.Product.InternalProfile?.IsSerialManaged == true && (quantity != 1 || serial == null))
            throw new ProductSkuValidationException(serial == null ? "SerialNumber" : "Quantity", "序號管理品項每筆數量必須為 1 並填寫序號。");

        // Same permanent sequence as formal capture receipts, under the caller's Serializable transaction.
        var sequence = await db.NumberingSequences.FromSqlInterpolated(
            $"SELECT * FROM com.NumberingSequence WITH (UPDLOCK,HOLDLOCK) WHERE DocType={"INV_RECEIVE"} AND Year=0")
            .SingleOrDefaultAsync(ct);
        if (sequence == null || !sequence.IsActive || sequence.CurrentNo < 0 || sequence.CurrentNo == int.MaxValue
            || sequence.Padding is < 1 or > 12 || string.IsNullOrWhiteSpace(sequence.Prefix))
            throw new SingleReceiveConfigurationException("INV_RECEIVE numbering unavailable.");
        sequence.CurrentNo++;
        sequence.UpdatedAt = DateTime.UtcNow;
        var code = sequence.Prefix + "-" + sequence.CurrentNo.ToString(CultureInfo.InvariantCulture).PadLeft(sequence.Padding, '0');

        if (!InventoryCodes.BatchTypes.Contains(input.Source) || !await db.CommonCodes.AnyAsync(
            x => x.CodeType == InventoryCodes.ReceiptSourceCodeType && x.Code == input.Source && x.IsActive, ct))
            throw new ProductSkuValidationException("Source", "入庫來源未啟用，請重新選取。");

        if (!await db.Warehouses.AnyAsync(x => x.Id == input.WarehouseId && x.IsActive, ct))
            throw new ProductSkuValidationException("WarehouseId", "倉庫已停用或不存在，請重新選取。");
        try { await storage.ValidateLevelLocationAsync(input.LocationId, input.WarehouseId, ct); }
        catch (InventoryStorageException)
        { throw new ProductSkuValidationException("LocationId", "儲位已停用或不屬於目前倉庫，請重新選取。"); }
        if (input.BinId is { } binId)
        {
            try { await storage.ValidateBinAtLocationAsync(binId, input.LocationId, ct); }
            catch (InventoryStorageException ex) when (ex.Code == "BinCurrentLocationMismatch")
            { throw new ProductSkuValidationException("BinId", "箱子目前位置與已確認的入庫位置不同，請重新選取箱號。若尚未定位，請先至箱子管理指定位置。"); }
            catch (InventoryStorageException)
            { throw new ProductSkuValidationException("BinId", "箱子已停用、退役或不可入庫，請重新選取箱號。"); }
        }
        if (serial != null)
        {
            if (sku.Product.InternalProfile?.IsSerialManaged != true)
                throw new ProductSkuValidationException("SerialNumber", "此品項未使用序號管理。");
            if (await db.InventoryLots.AnyAsync(x => x.ProductSkuId == sku.Id && x.SerialNumber == serial, ct))
                throw new ProductSkuValidationException("SerialNumber", "此品項序號已存在。");
        }

        var batch = await receiving.CreateBatchAsync(new(input.WarehouseId, code, code, input.Source,
            input.ReceiveDate?.ToDateTime(TimeOnly.MinValue) ?? DateTime.UtcNow.AddHours(8).Date, remark), actor, ct);
        await receiving.CreateItemAsync(new(batch.Id, sku.Id, input.LocationId, quantity, 0, 0, 0, cost,
            serial, remark, input.BinId), actor, ct);
        await receiving.PrepareBatchAsync(batch.Id, actor, ct);
        await receiving.PostReceiveAsync(batch.Id, actor, ct);

        await AddAuditAsync(PostedAction, nameof(OpeningBalanceBatch), batch.Id, code, code, actor, context,
            new
            {
                sku.Id, Quantity = quantity, input.UnitId, input.Source,
                Before = new { Quantity = 0, WarehouseId = (int?)null, LocationId = (int?)null, BinId = (int?)null },
                After = new { Quantity = quantity, input.WarehouseId, input.LocationId, input.BinId },
                OperationTime = DateTime.UtcNow, Result = "Succeeded", Remark = remark
            }, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(batch.Id, code);
    }

    private Task AddAuditAsync(string action, string type, int id, string code, string? name, string actor,
        string context, object current, CancellationToken ct) =>
        audit.AddPendingAsync(new AuditLogCreateDto
        {
            Action = action, TargetType = type, TargetId = id.ToString(CultureInfo.InvariantCulture),
            TargetCode = code, TargetName = name, ActorUserId = actor, Summary = $"{type} {action}",
            DataJson = context, NewValuesJson = JsonSerializer.Serialize(current)
        }, ct);

    private static decimal? ParseAmount(string? raw, string field, bool required)
    {
        if (!required && string.IsNullOrWhiteSpace(raw)) return null;
        if (!decimal.TryParse(raw?.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)
            || amount < 0 || required && amount == 0 || amount > 99999999999999.9999m || decimal.Round(amount, 4) != amount)
            throw new ProductSkuValidationException(field, "請輸入有效數值，最多十四位整數及四位小數。");
        return amount;
    }
}

public sealed class SingleReceiveConfigurationException(string message) : Exception(message);

