namespace GTec.Application.Inventory.Lookup;

public static class StockLookupPermissions { public const string Use = "Inventory.StockLookup.Use"; }
public sealed record StockLookupFilter(string? Q = null, int? WarehouseId = null, int? ZoneId = null,
    string? Storage = null, bool IncludeZero = false, int Page = 1, int PageSize = 20, string Sort = "Code");
public sealed record StockPage<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize)
{
    public bool HasMore => (long)Page * PageSize < TotalCount;
    public string? Query { get; init; }
}
public sealed record StockSuggestion(int Id, string Code, string Name, string? Specification, string? Context = null);
public sealed record StockWarehouseOverview(int SkuCount, int LocationCount, int BinCount);
public sealed record StockLookupResult(string Kind, int Id, string Code, string Name, string? Summary, long? MainPhotoId = null, decimal? Quantity = null, string? Unit = null, long? ProductPhotoId = null)
{
    public int? SkuCount { get; init; }
    public int? MatchedSkuId { get; init; }
}
public sealed record StockPosition(string Kind, int Id, string Code, string Name, int? WarehouseId, string? WarehouseName, string? LocationCode);
public sealed record StockTarget(string Kind, int Id, string Code);
public sealed record StockOption(int Id, string Code, string Name, int? WarehouseId = null);
public sealed record StockOptions(IReadOnlyList<StockOption> Warehouses, IReadOnlyList<StockOption> Zones);
public sealed record StockTotal(string Status, string Unit, decimal Quantity, int UnitId);
public sealed record StockCard(string Kind, int Id, string Code, string Name, string? Specification,
    string? Status, int PositionCount, int ItemCount, IReadOnlyList<StockTotal> Totals, IReadOnlyList<string> Warnings)
{
    public bool HasStock { get; init; }
    public bool IsActive { get; init; } = true;
    public long? MainPhotoId { get; init; }
}
public sealed record StockHeader(string Kind, int Id, string Code, string Name, string? Specification,
    string? Status, int? LocationId, string? LocationCode, string? Warehouse, string? Zone, string? Rack, string? Level,
    DateTime? LastStockAt, DateTime? LastMovedAt, IReadOnlyList<string> Warnings)
{
    public IReadOnlyList<StockTotal> Totals { get; init; } = Array.Empty<StockTotal>();
    public string? BaseUnit { get; init; }
    public bool HasStock { get; init; }
}
public sealed record StockLine(int SkuId, string SkuCode, string Name, string? Specification, string Unit, int UnitId,
    int LocationId, string? LocationCode, int? BinId, string? BinCode, string Status, decimal Quantity,
    DateTime? LastStockAt, IReadOnlyList<string> Warnings)
{
    public string? WarehouseName { get; init; }
    public string? LotCode { get; init; }
}
public sealed record StockTransactionSummary(int Id, int SkuId, string Type, string Status, decimal Quantity,
    string Unit, int UnitId, DateTime OccurredAt, int LocationId, string? LocationCode, int? BinId, string? BinCode,
    string? LotCode, string? SourceType, string? SourceReference, string? BatchCode, int? ItemId, bool CaptureSource);
public sealed record StockMovementSummary(int Id, DateTime MovedAt, string? FromLocation, string? ToLocation, string Reason);
public interface IStockLookupAccess
{
    Task RequireAsync(CancellationToken ct = default);
    Task<bool> RequireMaterialAsync(bool warehouse, CancellationToken ct = default)
        => throw new UnauthorizedAccessException();
}
public interface IStockLookupService
{
    Task<IReadOnlyList<StockSuggestion>> SuggestAsync(string kind, StockLookupFilter filter, CancellationToken ct = default);
    Task<StockTarget?> ResolveAsync(string code, CancellationToken ct = default);
    Task<StockWarehouseOverview> WarehouseOverviewAsync(int? warehouseId, CancellationToken ct = default);
    Task<StockPage<StockLookupResult>> SearchUnifiedAsync(string? term, int? warehouseId, int page,
        CancellationToken ct = default, bool materialsOnly = false, bool includeLocations = true, bool includeBins = true, bool includeItems = true);
    Task<StockPosition?> PositionAsync(string kind, int id, int? warehouseId, CancellationToken ct = default);
    Task<StockTarget?> ResolvePositionAsync(string code, int? warehouseId, CancellationToken ct = default);
    Task<StockPage<StockLookupResult>?> PositionMaterialsAsync(string kind, int id, int? warehouseId, int page, CancellationToken ct = default);
    Task<StockOptions> OptionsAsync(CancellationToken ct = default, bool activeWarehousesOnly = false);
    Task<StockHeader?> HeaderAsync(string kind, int id, CancellationToken ct = default);
    Task<StockPage<StockCard>> SearchAsync(string kind, StockLookupFilter filter, int? layerId = null, CancellationToken ct = default);
    Task<StockPage<StockCard>> SearchSelectedAsync(string kind, int selectedId, StockLookupFilter filter, CancellationToken ct = default);
    Task<StockPage<StockLine>> LinesAsync(string kind, int id, StockLookupFilter filter, bool looseOnly = false, CancellationToken ct = default);
    Task<StockPage<StockTransactionSummary>> TransactionsAsync(string kind, int id, StockLookupFilter filter, CancellationToken ct = default);
    Task<StockPage<StockMovementSummary>> MovementsAsync(int binId, StockLookupFilter filter, CancellationToken ct = default);
}
