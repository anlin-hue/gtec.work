using GTec.Application.Inventory.Lookup;
using GTec.Application.Inventory;

namespace GTec.Procurix.Web.Areas.Pwa.Models;

public sealed record PwaStockLookupViewModel(IReadOnlyList<StockOption> Warehouses, int? WarehouseId, string? Keyword, string Focus, bool MaterialsOnly = false, bool CanReadPositions = false);
public sealed record PwaMaterialDetailViewModel(ItemInfo Item, StockPage<ItemStockRow>? Positions, bool Warehouse, int? WarehouseId, IReadOnlyList<StockOption> WarehouseOptions, IReadOnlyList<WarehousePhotoGroup> WarehousePhotoGroups);
public sealed record PwaWarehouseOverviewViewModel(IReadOnlyList<StockOption> Warehouses, int? WarehouseId, StockWarehouseOverview Summary);

public sealed record PwaStockPositionViewModel(StockPosition Position, int? WarehouseId);

public sealed record WarehousePhotoGroup(StockOption Warehouse, IReadOnlyList<WarehousePhoto> Photos);
public sealed record WarehousePhotoGallery(int SkuId, int? WarehouseId, bool CanUpload, IReadOnlyList<WarehousePhotoGroup> Groups)
{
    public IReadOnlyList<WarehousePhoto> WarehousePhotos => Groups.SelectMany(g => g.Photos).ToArray();
}

public sealed record PwaProductDetailViewModel(int Id, string Name, string Code, string Category, string? Brand,
    string? Model, string? Summary, IReadOnlyList<string> Aliases, int? MatchedSkuId, string ReturnUrl,
    GTec.Procurix.Web.Inventory.Lookup.PhotoGalleryView Gallery);
