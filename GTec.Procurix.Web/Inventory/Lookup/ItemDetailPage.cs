using GTec.Application.Inventory.Lookup;
using GTec.Procurix.Web.Areas.Pwa.Models;

namespace GTec.Procurix.Web.Inventory.Lookup;

public sealed record ItemDetailPage(ItemInfo Item, ItemFilterOptions Options, string ReturnUrl,
    IReadOnlyList<StockOption> Warehouses, WarehousePhotoGallery Gallery);
