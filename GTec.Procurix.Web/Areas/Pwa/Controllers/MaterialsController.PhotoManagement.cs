using GTec.Application.Inventory.Lookup;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Pwa.Models;
using GTec.Procurix.Web.Authorization;
using GTec.Procurix.Web.Inventory.Lookup;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Pwa.Controllers;

public sealed partial class MaterialsController
{
    [HttpGet("~/Pwa/PhotoManagement")]
    public async Task<IActionResult> PhotoManagement(string? type, int? productId, int? skuId, int? warehouseId,
        string? q, int page = 1, CancellationToken ct = default)
    {
        var access = await PwaPhotoManagementAccess.AllowedTypesAsync(authorization, User);
        if (access.Count == 0 || type != null && !access.Contains(type)) return Forbid();
        if (!ModelState.IsValid || q?.Length > 200 || page is < 1 or > 100000) return BadRequest();
        type ??= access[0];
        var warehouse = type == "warehouse";
        var scopes = warehouse ? (await stock.OptionsAsync(ct, activeWarehousesOnly: true)).Warehouses : [];
        if (warehouseId.HasValue && (!warehouse || !scopes.Any(w => w.Id == warehouseId))) return NotFound();
        if (productId.HasValue && warehouse || skuId.HasValue && (type == "product" ||
            (warehouse ? !warehouseId.HasValue : !productId.HasValue))) return NotFound();

        var product = productId.HasValue
            ? await db.LiveProducts.AsNoTracking().Where(p => p.Id == productId && p.IsActive)
                .Select(p => p.ProductCode + " · " + p.ProductName).SingleOrDefaultAsync(ct)
            : null;
        if (productId.HasValue && product == null) return NotFound();
        var sku = skuId.HasValue
            ? await db.LiveProductSkus.AsNoTracking()
                .Where(s => s.Id == skuId && s.IsActive && s.Product.IsActive && (warehouse || s.ProductId == productId))
                .Select(s => s.SkuCode + " · " + (s.SkuName ?? s.Product.ProductName)).SingleOrDefaultAsync(ct)
            : null;
        if (skuId.HasValue && sku == null) return NotFound();

        PhotoGalleryView? gallery = null;
        StockPage<StockSuggestion>? choices = null;
        if (type == "product" && productId is int selectedProduct)
            gallery = await ProductGalleryAsync(selectedProduct, "pwa-manage-product-gallery", manage: true, ct);
        else if (warehouse && warehouseId is int wh && skuId is int warehouseSku)
        {
            try { gallery = await WarehouseGalleryAsync(wh, warehouseSku, ct); }
            catch (UnauthorizedAccessException) { return Forbid(); }
        }
        else if (skuId is int selectedSku)
            gallery = await SkuGalleryAsync(selectedSku, editable: true, "pwa-manage-sku-gallery", ct);
        else if ((!warehouse && !productId.HasValue) || (warehouse && warehouseId.HasValue))
        {
            var rows = await stock.SearchUnifiedAsync(q, warehouseId, page, ct,
                materialsOnly: !warehouse, includeLocations: false, includeBins: false);
            choices = new(rows.Items.Select(r => new StockSuggestion(r.Id, r.Code, r.Name, r.Summary)).ToArray(),
                rows.TotalCount, rows.Page, rows.PageSize);
        }
        else if (productId.HasValue)
        {
            var term = q?.Trim() ?? "";
            var rows = db.LiveProductSkus.AsNoTracking()
                .Where(s => s.ProductId == productId && s.IsActive &&
                    (s.SkuCode.Contains(term) || (s.SkuName != null && s.SkuName.Contains(term))));
            const int size = 20;
            choices = new(await rows.OrderBy(s => s.SkuCode).ThenBy(s => s.Id)
                .Skip((page - 1) * size).Take(size)
                .Select(s => new StockSuggestion(s.Id, s.SkuCode, s.SkuName ?? s.Product.ProductName, null, null))
                .ToListAsync(ct), await rows.CountAsync(ct), page, size);
        }
        return View(new PwaPhotoManagementViewModel(type, access, productId, skuId, warehouseId, product, sku,
            scopes, q, choices, gallery));
    }

    private async Task<PhotoGalleryView> WarehouseGalleryAsync(int warehouseId, int skuId, CancellationToken ct)
    {
        var rows = await photos.ListAsync(warehouseId, skuId, ct);
        return new PhotoGalleryView("pwa-manage-warehouse-gallery", rows.Select(p => new GalleryPhoto(p.Id,
            Url.Action(nameof(WarehousePhoto), new { warehouseId, skuId, photoId = p.Id })!,
            "倉庫照片 " + p.SortOrder, p.IsPrimary)).ToArray(),
            Url.Action(nameof(Upload), new { id = skuId, warehouseId }),
            Url.Action(nameof(ChangePhoto), new { id = skuId, warehouseId }), warehouseId);
    }
}
