using GTec.Domain.Entities;
namespace GTec.Application.Inventory;

public sealed record CreateWarehouseRequest(string Code, string Name);
public sealed record CreateLocationRequest(int WarehouseId, int? ParentLocationId, string Type, string SegmentCode, string Name);
public sealed record CreateOpeningBatchRequest(int WarehouseId, string Code, string Name, string Type = GTec.Domain.Inventory.InventoryCodes.General, DateTime OpeningDate = default, string? Remarks = null, bool AutoNumber = false, bool AutoName = false);
public sealed record CreateOpeningItemRequest(int BatchId, int? ProductSkuId, int? LocationId,
    decimal Available, decimal PendingInspection, decimal Damaged, decimal Scrap, decimal? UnitCost,
    string? SerialNumber = null, string? SourceDescription = null, int? BinId = null);

public interface IInventoryFoundationService
{
    Task<Warehouse> CreateWarehouseAsync(CreateWarehouseRequest request, string? userId, CancellationToken ct = default);
    Task<WarehouseLocation> CreateLocationAsync(CreateLocationRequest request, string? userId, CancellationToken ct = default);
    Task<(string Code, string Name)> PreviewBatchAsync(CreateOpeningBatchRequest request, CancellationToken ct = default);
    Task<OpeningBalanceBatch> CreateBatchAsync(CreateOpeningBatchRequest request, string? userId, CancellationToken ct = default);
    Task<OpeningBalanceItem> CreateItemAsync(CreateOpeningItemRequest request, string? userId, CancellationToken ct = default);
    Task<OpeningValidationRow> ValidateDraftItemAsync(CreateOpeningItemRequest request, CancellationToken ct = default);
    Task ConfirmItemAsync(int itemId, string? userId, CancellationToken ct = default);
    Task ConfirmItemsAsync(int batchId, IReadOnlyDictionary<int,byte[]> versions, string? userId, CancellationToken ct = default);
    Task AssignPlacementAsync(int batchId, IReadOnlyDictionary<int,byte[]> versions, int locationId, int? binId, string? userId, CancellationToken ct = default);
    Task SetItemExcludedAsync(int batchId, int itemId, byte[] rowVersion, bool exclude, string reason, string? userId, CancellationToken ct = default);
    Task SetBatchStatusAsync(int batchId, string status, string? userId, CancellationToken ct = default);
    Task PostReceiveAsync(int batchId, string? userId, CancellationToken ct = default);
    Task PostAsync(int batchId, string? userId, CancellationToken ct = default);
    Task PostAsync(int batchId, byte[] rowVersion, string? userId, CancellationToken ct = default);
    Task UpdateBatchAsync(int batchId, CreateOpeningBatchRequest request, byte[] rowVersion, string? userId, CancellationToken ct = default);
    Task UpdateItemAsync(int itemId, CreateOpeningItemRequest request, byte[] rowVersion, string? userId, CancellationToken ct = default);
    Task DeleteItemAsync(int itemId, byte[] rowVersion, CancellationToken ct = default);
    Task DeleteBatchAsync(int batchId, byte[] rowVersion, CancellationToken ct = default);
    Task<OpeningValidationReport> CheckBatchAsync(int batchId, string? userId, CancellationToken ct = default);
    Task PrepareBatchAsync(int batchId, string? userId, CancellationToken ct = default);
    Task ReopenBatchAsync(int batchId, string? userId, CancellationToken ct = default);
    Task ReverseAsync(int batchId, string reason, string? userId, CancellationToken ct = default);
}

public sealed record OpeningValidationRow(int ItemId, string Status, string? Message);
public sealed record OpeningValidationReport(int BatchId, IReadOnlyList<OpeningValidationRow> Items)
{
    public bool IsValid => Items.Count>0 && Items.Any(x=>x.Status!="Excluded") && Items.All(x=>x.Status!="Blocking");
}
