using GTec.Domain.Entities;
namespace GTec.Application.Inventory;
public sealed record CreateWarehouseBinRequest(string? BinName = null, int? CurrentWarehouseLocationId = null);
public sealed record WarehouseBinChange(string Version, string? BinName = null, int? ToWarehouseLocationId = null, string? Reason = null, string? Remark = null);
public sealed record WarehouseBinRow(int Id, string BinCode, string? BinName, int? CurrentWarehouseLocationId, string? LocationCode, string Status, bool HasInventory, string Version);
public sealed record WarehouseBinHistory(int Id, string? FromLocation, string? ToLocation, DateTime MovedAt, string? MovedBy, string Reason, string? Remark, string? OperationId);
public sealed record WarehouseBinPage(IReadOnlyList<WarehouseBinRow> Items, int TotalCount, int Page, int PageSize, string Sort, bool Descending);
public interface IWarehouseBinService
{
    Task<WarehouseBin> GetAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<WarehouseBinRow>> SearchAsync(string? keyword, int? locationId = null, bool includeRetired = false, CancellationToken ct = default);
    Task<string> NormalizeCodeNumberAsync(string number, CancellationToken ct = default);
    Task<WarehouseBinPage> SearchPageAsync(string? keyword, bool includeRetired, int page, int pageSize, string sort, bool descending, CancellationToken ct = default, bool exactBinCode = false);
    Task<WarehouseBin> CreateAsync(CreateWarehouseBinRequest request, string? userId, CancellationToken ct = default);
    Task<WarehouseBin?> FindByCodeAsync(string binCode, CancellationToken ct = default);
    Task<WarehouseBin> EditAsync(int id, WarehouseBinChange request, string? userId, CancellationToken ct = default);
    Task<WarehouseBin> MoveAsync(int id, WarehouseBinChange request, string? userId, CancellationToken ct = default);
    Task<WarehouseBin> RetireAsync(int id, WarehouseBinChange request, string? userId, CancellationToken ct = default);
    Task<WarehouseBin> ReactivateAsync(int id, WarehouseBinChange request, string? userId, CancellationToken ct = default);
    Task<IReadOnlyList<WarehouseBinHistory>> HistoryAsync(int id, CancellationToken ct = default);
}
