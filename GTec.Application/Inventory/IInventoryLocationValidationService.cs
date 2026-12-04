using GTec.Domain.Entities;
namespace GTec.Application.Inventory;

public sealed class InventoryStorageException(string code, params object[] arguments) : InvalidOperationException(code)
{
    public string Code { get; } = code;
    public object[] Arguments { get; } = arguments;
}
public interface IInventoryLocationValidationService
{
    Task<WarehouseLocation> ValidateLevelLocationAsync(int locationId, int? warehouseId = null, CancellationToken ct = default);
    Task<WarehouseBin> ValidateBinAsync(int binId, CancellationToken ct = default);
    Task<WarehouseBin> ValidateBinAtLocationAsync(int binId, int locationId, CancellationToken ct = default);
    Task ValidateStorageTargetAsync(int? locationId, int? binId, int? warehouseId = null, CancellationToken ct = default);
}
