using System.Data;
using System.Text.Json;
using GTec.Application.Common.Interfaces;
using GTec.Application.Common.Models;
using GTec.Application.Inventory;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Services.Common;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Inventory;

public sealed class InventoryAdminService(ApplicationDbContext db, IInventoryOperationPolicy policy, IInventoryLocationValidationService locations, IAuditLogService audit)
{
    public const string Permission = "Inventory.Foundation.Manage";
    private const decimal Maximum = 99999999999999.9999m;

    public sealed record Correction(int SkuId, string Version, int WarehouseId, int LocationId, int? BinId, decimal Quantity, string Reason);

    public async Task<int> CorrectAsync(int id, Correction input, bool remove, string actor, CancellationToken ct)
    {
        var reason = input.Reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length > 900)
            throw new InvalidOperationException("請填寫管理原因，最多 900 字。");
        if (input.Quantity < 0 || input.Quantity > Maximum || decimal.Round(input.Quantity, 4) != input.Quantity)
            throw new InvalidOperationException("數量不可為負，最多十四位整數及四位小數。");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await NumberingCommitLock.AcquireAsync(db, "InventoryAdminCorrection", ct);
        var source = await db.InventoryBalances.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (source == null || source.ProductSkuId != input.SkuId || Convert.ToBase64String(source.RowVersion) != input.Version)
            throw new InvalidOperationException("庫存明細已變更，請重新載入。");

        var origin = await db.WarehouseLocations.SingleAsync(x => x.Id == source.WarehouseLocationId, ct);
        var sourceWarehouse = await db.Warehouses.AnyAsync(x => x.Id == origin.WarehouseId && x.IsActive, ct);
        if (!sourceWarehouse || origin.WarehouseId <= 0)
            throw new InvalidOperationException("來源倉庫已停用。");
        var destination = remove ? origin : await db.WarehouseLocations.SingleOrDefaultAsync(x =>
            x.Id == input.LocationId && x.WarehouseId == input.WarehouseId && x.IsActive && x.LocationType == "Level", ct)
            ?? throw new InvalidOperationException("目的儲位必須為所選倉庫的啟用儲位。");
        await RequireWarehouseAsync(origin.WarehouseId, ct);
        if (destination.WarehouseId != origin.WarehouseId) await RequireWarehouseAsync(destination.WarehouseId, ct);

        var quantity = remove ? 0 : input.Quantity;
        var bin = remove ? source.BinId : input.BinId;
        if (!remove && bin.HasValue)
        {
            try { await locations.ValidateBinAtLocationAsync(bin.Value, destination.Id, ct); }
            catch (InventoryStorageException)
            {
                throw new InvalidOperationException("箱子須啟用且已定位於目的儲位。請先使用箱子管理定位。");
            }
        }

        var serial = await db.InventoryLots.Where(x => x.Id == source.InventoryLotId).Select(x => x.SerialNumber).SingleAsync(ct);
        if (serial != null && (quantity is not (0 or 1) || (quantity == 1 && await db.InventoryBalances.AnyAsync(x =>
            x.InventoryLotId == source.InventoryLotId && x.Id != source.Id && x.Quantity > 0, ct))))
            throw new InvalidOperationException("同一序號只能保留一筆數量為 1 的庫存。");

        var moved = source.WarehouseLocationId != destination.Id || source.BinId != bin;
        if (source.Quantity == 0)
            throw new InvalidOperationException("此庫存明細已歸零，請使用一般入庫新增庫存。");
        if (!moved && source.Quantity == quantity)
            throw new InvalidOperationException("庫存數量與位置沒有變更。");

        var before = new { WarehouseId = origin.WarehouseId, LocationId = origin.Id, source.BinId, source.Quantity };
        var cost = await db.InventoryTransactions.Where(x => x.InventoryLotId == source.InventoryLotId && x.Quantity > 0)
            .OrderBy(x => x.Id).Select(x => x.UnitCost).FirstOrDefaultAsync(ct);
        var now = DateTime.UtcNow;
        var target = source;
        if (moved)
        {
            target = await db.InventoryBalances.SingleOrDefaultAsync(x => x.ProductSkuId == source.ProductSkuId
                && x.InventoryLotId == source.InventoryLotId && x.InventoryStatus == source.InventoryStatus
                && x.WarehouseLocationId == destination.Id && x.BinId == bin, ct)
                ?? new InventoryBalance
                {
                    ProductSkuId = source.ProductSkuId, InventoryLotId = source.InventoryLotId,
                    InventoryStatus = source.InventoryStatus, WarehouseLocationId = destination.Id, BinId = bin,
                    CreatedBy = actor, CreatedAt = now
                };
            if (target.Quantity + quantity > Maximum)
                throw new InvalidOperationException("目的庫存累加後超過數量上限。");
            Apply(source, -source.Quantity);
            if (quantity > 0)
            {
                if (target.Id == 0) db.InventoryBalances.Add(target);
                Apply(target, quantity);
            }
        }
        else
        {
            Apply(source, quantity - source.Quantity);
        }

        await db.SaveChangesAsync(ct);
        await audit.AddPendingAsync(new AuditLogCreateDto
        {
            Action = remove ? "Inventory.AdminRemove" : "Inventory.AdminCorrect",
            TargetType = nameof(InventoryBalance), TargetId = id.ToString(), ActorUserId = actor,
            Summary = reason,
            DataJson = JsonSerializer.Serialize(new
            {
                source.ProductSkuId, source.InventoryLotId, source.InventoryStatus, Before = before,
                After = new { WarehouseId = destination.WarehouseId, LocationId = destination.Id, BinId = bin,
                    Quantity = quantity, DestinationBalanceId = target.Id, DestinationQuantity = target.Quantity },
                OperationTime = now, Result = "Succeeded", Reason = reason
            })
        }, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return quantity == 0 || target.Id == 0 ? id : target.Id;

        void Apply(InventoryBalance row, decimal delta)
        {
            if (delta == 0) return;
            row.Quantity += delta;
            row.UpdatedAt = now;
            row.UpdatedBy = actor;
            db.InventoryTransactions.Add(new InventoryTransaction
            {
                ProductSkuId = row.ProductSkuId, InventoryLotId = row.InventoryLotId, InventoryStatus = row.InventoryStatus,
                WarehouseLocationId = row.WarehouseLocationId, BinId = row.BinId,
                TransactionType = "Adjustment", Quantity = delta, UnitCost = cost,
                OccurredAt = now, CreatedAt = now, CreatedBy = actor, Remarks = "管理者庫存更正：" + reason
            });
        }
    }

    private async Task RequireWarehouseAsync(int warehouseId, CancellationToken ct)
        => (await policy.EvaluateAsync(warehouseId, ct)).EnsureAllowed();
}
