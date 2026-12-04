namespace GTec.Application.Inventory.Lookup;

public sealed record ItemListFilter(string? Q = null, int? BrandId = null, int? WarehouseId = null,
    string? InventoryStatus = null, bool? HasInventory = null, bool? IsActive = null,
    string Sort = "Name", int Page = 1, int PageSize = 20, int? SelectedId = null);
public sealed record ItemTableFilter(string? Q = null, int? WarehouseId = null, int? LocationId = null,
    int? BinId = null, string? Status = null, string? Type = null, DateTime? From = null, DateTime? To = null,
    string Sort = "Updated", int Page = 1, int PageSize = 20)
{
    public bool SplitLots { get; init; }
    public bool IncludeSourceDocument { get; init; }
}
public sealed record ItemPhoto(long Id, string? PhotoType, string? Caption);
public sealed record SkuPhotoValidation(int ProductSkuId, int FileMasterId, long? ExistingPhotoId,
    bool IsPrimary, string? PhotoType, string? Caption);
public sealed record ItemAttribute(string Name, string Value, string? Unit)
{
    public bool? BooleanValue { get; init; }
}
public sealed record ItemInfo(int Id, int ProductId, string SkuCode, string ProductName, string? SkuName,
    bool IsActive, string? ModelNumber, string ProductCode, string? Category, string? Brand, string Unit,
    decimal? Quantity, IReadOnlyList<ItemPhoto> Photos, IReadOnlyList<ItemAttribute> Attributes)
{
    public long? ProductPhotoId { get; init; }
    public decimal? AvailableQuantity { get; init; }
}
public sealed record ItemStockRow(int LocationId, string Warehouse, string Location, int? BinId, string? Bin,
    string Status, decimal Quantity, string Unit, DateTime? Updated)
{
    public string? LotCode { get; init; }
    public bool BinUnlocated { get; init; }
    public int? LocationWarehouseId { get; init; }
    public string? LocationCode { get; init; }
}
public sealed record ItemSourceDocument(int BatchId, int ItemId, bool IsReceive);
public sealed record ItemTransactionRow(int Id, DateTime Date, string Type, string Warehouse, string Location,
    string? Bin, decimal Quantity, string Unit, string? Reference, string? CreatedBy)
{
    public string? Source { get; init; }
    public ItemSourceDocument? SourceDocument { get; init; }
    public string? SourceUrl { get; init; }
}
public sealed record ItemFilterOptions(IReadOnlyList<StockOption> Brands, IReadOnlyList<StockOption> Warehouses,
    IReadOnlyList<StockOption> Locations, IReadOnlyList<StockOption> Bins, IReadOnlyList<string> Statuses,
    IReadOnlyList<string> TransactionTypes)
{
    public IReadOnlyDictionary<string,string> StatusNames { get; init; } = new Dictionary<string,string>();
}
public interface IItemLookupService
{
    Task<StockPage<StockCard>> ListAsync(ItemListFilter filter, CancellationToken ct = default);
    Task<ItemInfo?> DetailAsync(int id, int? warehouseId, CancellationToken ct = default);
    Task<ItemInfo?> MaterialDetailAsync(int id, bool warehouse, int? warehouseId, CancellationToken ct = default);
    Task<ItemFilterOptions> OptionsAsync(int? skuId = null, CancellationToken ct = default, int? warehouseId = null);
    Task<StockPage<ItemStockRow>> StockAsync(int id, ItemTableFilter filter, CancellationToken ct = default);
    Task<StockPage<ItemTransactionRow>> TransactionsAsync(int id, ItemTableFilter filter, CancellationToken ct = default);
    Task<GTec.Application.Storage.Dtos.CloudStorageDownloadResult?> ReadPhotoAsync(int skuId, long photoId, CancellationToken ct = default);
    Task<GTec.Application.Storage.Dtos.CloudStorageDownloadResult?> ReadMaterialPhotoAsync(int skuId, long photoId, bool warehouse, CancellationToken ct = default);
    Task<GTec.Application.Storage.Dtos.CloudStorageDownloadResult?> ReadMaterialProductPhotoAsync(int skuId, long photoId, bool warehouse, CancellationToken ct = default);
    Task ValidatePhotoAsync(SkuPhotoValidation input, CancellationToken ct = default);
}
