using GTec.Application.Inventory;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace GTec.Infrastructure.Services.Inventory;

public sealed class InventoryLocationValidationService(ApplicationDbContext db) : IInventoryLocationValidationService
{
    public async Task<WarehouseLocation> ValidateLevelLocationAsync(int locationId, int? warehouseId = null, CancellationToken ct = default)
    {
        var location = await db.WarehouseLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == locationId, ct)
            ?? throw new InventoryStorageException("LocationNotFound");
        if (location.LocationType != "Level") throw new InventoryStorageException("LocationMustBeLevel");
        if (!location.IsActive || (warehouseId.HasValue && warehouseId != location.WarehouseId)
            || !await db.Warehouses.AnyAsync(x => x.Id == location.WarehouseId && x.IsActive, ct))
            throw new InventoryStorageException("LocationInactive");
        return location;
    }
    public async Task<WarehouseBin> ValidateBinAsync(int binId, CancellationToken ct = default)
    {
        var bin = await db.WarehouseBins.AsNoTracking().SingleOrDefaultAsync(x => x.Id == binId, ct)
            ?? throw new InventoryStorageException("BinNotFound");
        if (bin.Status == InventoryCodes.BinStatuses.Retired) throw new InventoryStorageException("BinRetired");
        if (!bin.IsActive || bin.Status != InventoryCodes.BinStatuses.Active) throw new InventoryStorageException("BinInactive");
        return bin;
    }
    public async Task<WarehouseBin> ValidateBinAtLocationAsync(int binId, int locationId, CancellationToken ct = default)
    {
        var bin = await ValidateBinAsync(binId, ct);
        if (bin.CurrentWarehouseLocationId != locationId)
        {
            var current = await db.WarehouseLocations.Where(x => x.Id == bin.CurrentWarehouseLocationId).Select(x => x.LocationCode).SingleOrDefaultAsync(ct);
            throw new InventoryStorageException("BinCurrentLocationMismatch", bin.BinCode, current ?? "—");
        }
        return bin;
    }
    public async Task ValidateStorageTargetAsync(int? locationId, int? binId, int? warehouseId = null, CancellationToken ct = default)
    {
        if (locationId.HasValue) await ValidateLevelLocationAsync(locationId.Value, warehouseId, ct);
        if (binId.HasValue)
        {
            if (!locationId.HasValue) throw new InventoryStorageException("LocationNotFound");
            await ValidateBinAtLocationAsync(binId.Value, locationId.Value, ct);
        }
    }
}
