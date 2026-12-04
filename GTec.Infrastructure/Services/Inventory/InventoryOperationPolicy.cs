using GTec.Application.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
namespace GTec.Infrastructure.Services.Inventory;

public sealed class InventoryOperationPolicy(ApplicationDbContext db, IOptionsSnapshot<InventoryPolicyOptions> options) : IInventoryOperationPolicy
{
    public async Task<InventoryPolicyDecision> EvaluateAsync(int warehouseId, CancellationToken ct = default)
    {
        if (!await db.Warehouses.AnyAsync(x => x.Id == warehouseId && x.IsActive, ct))
            throw new InvalidOperationException("找不到啟用的倉庫。");
        var opened = await db.OpeningBalanceBatches.AnyAsync(x => x.WarehouseId == warehouseId && x.BatchType == GTec.Domain.Inventory.InventoryCodes.Initial && x.Status == "Posted", ct);
        return new InventoryPolicyDecision(opened, options.Value.RequireInitialOpening);
    }
}
