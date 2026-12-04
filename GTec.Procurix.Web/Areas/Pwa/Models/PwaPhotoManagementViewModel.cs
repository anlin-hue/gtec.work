using GTec.Application.Inventory.Lookup;
using GTec.Procurix.Web.Inventory.Lookup;

namespace GTec.Procurix.Web.Areas.Pwa.Models;

public sealed record PwaPhotoManagementViewModel(
    string Type, IReadOnlyList<string> AllowedTypes, int? ProductId, int? SkuId, int? WarehouseId,
    string? ProductLabel, string? SkuLabel, IReadOnlyList<StockOption> Warehouses,
    string? Keyword, StockPage<StockSuggestion>? Choices, PhotoGalleryView? Gallery);

public sealed record PwaCaptureSearchRow(int Id, string Code, string Name, string? Specification, int? ProductId, long? PhotoId);