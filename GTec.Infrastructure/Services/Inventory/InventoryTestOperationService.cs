using System.Data;
using GTec.Application.Inventory;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
namespace GTec.Infrastructure.Services.Inventory;

public sealed class InventoryTestOperationService(ApplicationDbContext db, IInventoryOperationPolicy policy,
    IOptionsSnapshot<InventoryPolicyOptions> options, IHostEnvironment environment) : IInventoryTestOperationService
{
    // Explicit opt-in AND non-Production host. This guard protects fixtures; opening enforcement is independently configurable.
    public bool IsEnabled => options.Value.EnableTestOperations && !environment.IsProduction();
    private void EnsureEnabled()
    {
        if (!IsEnabled) throw new InvalidOperationException("測試庫存入口未啟用，或目前為 Production 環境。");
    }
    private static string Reason(string reason)
    {
        var value = (reason ?? "").Trim();
        if (value.Length == 0 || value.Length > 900) throw new InvalidOperationException("測試原因必填，最多 900 字元。");
        return "TEST ONLY: " + value;
    }
    private static void Quantity(decimal quantity)
    {
        if (quantity <= 0 || quantity > 99999999999999.9999m || decimal.Round(quantity, 4) != quantity)
            throw new InvalidOperationException("數量必須大於零，最多十四位整數及四位小數。");
    }
    public async Task<InventoryTestOperationResult> ReceiveAsync(InventoryTestReceiptRequest r, string? userId, CancellationToken ct = default)
    {
        EnsureEnabled(); Quantity(r.Quantity); var remarks = Reason(r.Reason);
        if (!InventoryCodes.InventoryStatuses.Contains(r.InventoryStatus)) throw new InvalidOperationException("庫存狀態不正確。");
        if (r.UnitCost.HasValue && (r.UnitCost < 0 || r.UnitCost > 99999999999999.9999m || decimal.Round(r.UnitCost.Value, 4) != r.UnitCost.Value))
            throw new InvalidOperationException("成本不可為負，最多十四位整數及四位小數。");
        var serial = string.IsNullOrWhiteSpace(r.SerialNumber) ? null : r.SerialNumber.Trim();
        if (serial?.Length > 100) throw new InvalidOperationException("序號最多 100 字元。");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var sku = await db.LiveProductSkus.Include(x => x.Product).ThenInclude(x => x.InternalProfile)
            .SingleOrDefaultAsync(x => x.Id == r.ProductSkuId, ct);
        if (sku is null || !sku.IsActive || !sku.Product.IsActive || sku.Product.InternalProfile?.IsStockItem != true)
            throw new InvalidOperationException("必須指定可管理庫存的啟用 SKU。");
        var location = await db.WarehouseLocations.SingleOrDefaultAsync(x => x.Id == r.WarehouseLocationId && x.IsActive, ct);
        if (location is null || location.LocationType != "Level") throw new InvalidOperationException("須指定啟用的 Level。");
        var decision = await policy.EvaluateAsync(location.WarehouseId, ct); decision.EnsureAllowed();
        if (sku.Product.InternalProfile.IsSerialManaged && (r.Quantity != 1 || serial is null))
            throw new InvalidOperationException("序號管理 SKU 必須數量為 1 並填寫序號。");
        if (!sku.Product.InternalProfile.IsSerialManaged && serial is not null)
            throw new InvalidOperationException("非序號管理 SKU 請勿填寫序號。");
        if (serial is not null && await db.InventoryLots.AnyAsync(x => x.ProductSkuId == sku.Id && x.SerialNumber == serial, ct))
            throw new InvalidOperationException("此 SKU 序號已存在。");
        var now = DateTime.UtcNow;
        var lot = new InventoryLot { ProductSkuId = sku.Id, LotCode = "TEST-637-" + Guid.NewGuid().ToString("N"),
            SourceType = "DevelopmentTest", SourceReference = "637 Test Receipt", SerialNumber = serial,
            ReceivedAt = now, CreatedAt = now, CreatedBy = userId };
        db.InventoryLots.Add(lot); await db.SaveChangesAsync(ct);
        var balance = new InventoryBalance { ProductSkuId = sku.Id, WarehouseLocationId = location.Id, InventoryLotId = lot.Id,
            InventoryStatus = r.InventoryStatus, Quantity = r.Quantity, CreatedAt = now, CreatedBy = userId };
        var movement = new InventoryTransaction { ProductSkuId = sku.Id, WarehouseLocationId = location.Id, InventoryLotId = lot.Id,
            InventoryStatus = r.InventoryStatus, TransactionType = "Adjustment", Quantity = r.Quantity, UnitCost = r.UnitCost,
            OccurredAt = now, Remarks = remarks, CreatedAt = now, CreatedBy = userId };
        db.InventoryBalances.Add(balance); db.InventoryTransactions.Add(movement);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return new(movement.Id, balance.Id, lot.Id, decision.Warning);
    }
    public async Task<InventoryTestOperationResult> IssueAsync(InventoryTestIssueRequest r, string? userId, CancellationToken ct = default)
    {
        EnsureEnabled(); Quantity(r.Quantity); var remarks = Reason(r.Reason);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var balance = await db.InventoryBalances.SingleOrDefaultAsync(x => x.Id == r.InventoryBalanceId, ct)
            ?? throw new InvalidOperationException("找不到庫存餘額。");
        var lot = await db.InventoryLots.SingleAsync(x => x.Id == balance.InventoryLotId, ct);
        // Fixture entry may issue only its own fixture lots, never ordinary inventory.
        if (lot.SourceType != "DevelopmentTest") throw new InvalidOperationException("此入口僅可扣除獨立測試批次。");
        var location = await db.WarehouseLocations.SingleAsync(x => x.Id == balance.WarehouseLocationId, ct);
        if (!location.IsActive || location.LocationType != "Level") throw new InvalidOperationException("儲位未啟用或層級不正確。");
        var decision = await policy.EvaluateAsync(location.WarehouseId, ct); decision.EnsureAllowed();
        var sku = await db.LiveProductSkus.Include(x => x.Product).ThenInclude(x => x.InternalProfile).SingleAsync(x => x.Id == balance.ProductSkuId, ct);
        if (!sku.IsActive || !sku.Product.IsActive || sku.Product.InternalProfile?.IsStockItem != true)
            throw new InvalidOperationException("SKU 未啟用或未管理庫存。");
        if (balance.InventoryStatus != "Available") throw new InvalidOperationException("一般測試出庫僅可扣除 Available 庫存。");
        if (sku.Product.InternalProfile.IsSerialManaged && (r.Quantity != 1 || string.IsNullOrWhiteSpace(lot.SerialNumber)))
            throw new InvalidOperationException("序號管理 SKU 必須數量為 1 並有序號。");
        if (balance.Quantity < r.Quantity) throw new InvalidOperationException("可用數量不足，不可產生負庫存。");
        var cost = await db.InventoryTransactions.Where(x => x.InventoryLotId == lot.Id && x.Quantity > 0)
            .OrderBy(x => x.Id).Select(x => x.UnitCost).FirstOrDefaultAsync(ct);
        var now = DateTime.UtcNow;
        var movement = new InventoryTransaction { ProductSkuId = balance.ProductSkuId, WarehouseLocationId = balance.WarehouseLocationId, BinId = balance.BinId,
            InventoryLotId = balance.InventoryLotId, InventoryStatus = balance.InventoryStatus, TransactionType = "Adjustment", Quantity = -r.Quantity,
            UnitCost = cost, OccurredAt = now, Remarks = remarks, CreatedAt = now, CreatedBy = userId };
        balance.Quantity -= r.Quantity; balance.UpdatedAt = now; balance.UpdatedBy = userId;
        db.InventoryTransactions.Add(movement); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return new(movement.Id, balance.Id, lot.Id, decision.Warning);
    }
}
