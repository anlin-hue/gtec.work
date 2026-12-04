using System.Globalization;
using System.Security.Claims;
using GTec.Infrastructure.Services.Inventory;
using GTec.Procurix.Web.Inventory.Lookup;
using GTec.Application.Inventory.Lookup;
using GTec.Application.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using GTec.Procurix.Web.Areas.Pwa.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Pwa.Controllers;

[Area("Pwa"), Authorize, Route("Pwa/Materials")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed partial class MaterialsController(IStockLookupService stock, IItemLookupService items,
    IWarehouseMaterialPhotoService photos, IAuthorizationService authorization, ApplicationDbContext db, MaterialRequestCartService cart) : Controller
{
    private const string ProductView = "Product.Products.View";

    [HttpGet(""), Authorize(Policy = ProductView)]
    public async Task<IActionResult> Index(string? q, string? keyword)
        => View("~/Areas/Pwa/Views/StockLookup/Unified.cshtml",
            new PwaStockLookupViewModel([], null, q ?? keyword, "item", MaterialsOnly: true,
                CanReadPositions: await AllowedAsync(StockLookupPermissions.Use)));

    [HttpGet("UnifiedRows"), Authorize(Policy = ProductView)]
    public async Task<IActionResult> UnifiedRows(string? q, int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return BadRequest();
        return Json(await stock.SearchUnifiedAsync(q, null, page, ct, materialsOnly: true,
            includeLocations: false, includeBins: false));
    }

    [HttpGet("Product/{id:int}"), Authorize(Policy = ProductView)]
    public async Task<IActionResult> Product(int id, int? matchedSkuId, string? returnUrl, CancellationToken ct)
    {
        var product = await db.LiveProducts.AsNoTracking().Where(p => p.Id == id).Select(p => new
        {
            p.Id, p.IsActive, p.ProductName, p.ProductCode, p.ModelNumber, p.SpecificationSummary,
            Category = p.ProductCategory.CategoryName, Brand = p.ProductBrand == null ? null : p.ProductBrand.BrandName,
            Aliases = p.Aliases.Where(a => a.IsActive).OrderBy(a => a.Id).Select(a => a.AliasName).ToArray()
        }).SingleOrDefaultAsync(ct);
        if (product == null) return NotFound();
        var gallery = await ProductGalleryAsync(id, "pwa-product-gallery", manage: false, ct);
        return View(new PwaProductDetailViewModel(id, product.ProductName, product.ProductCode, product.Category,
            product.Brand, product.ModelNumber, product.SpecificationSummary, product.Aliases, matchedSkuId,
            IsExpectedPath(Url, returnUrl, "/Pwa/Materials") ? returnUrl! : "/Pwa/Materials", gallery));
    }

    private async Task<PhotoGalleryView> ProductGalleryAsync(int id, string galleryId, bool manage, CancellationToken ct)
    {
        var media = await db.ProductMedia.AsNoTracking().Where(p => p.ProductId == id && p.IsActive &&
                (manage || p.MediaType == "IMAGE"))
            .OrderByDescending(p => p.IsPrimary).ThenBy(p => p.SortOrder).ThenBy(p => p.Id)
            .Select(p => new { p.Id, p.Title, p.IsPrimary, p.FileMaster.ContentType, p.MediaType }).ToListAsync(ct);
        var images = media.Where(p => p.MediaType == "IMAGE").Select(p => new GalleryPhoto(p.Id,
            Url.Action("Media", "Products", new { area = "Product", mediaId = p.Id })!, p.Title ?? "物料照片",
            p.IsPrimary, p.ContentType)).ToArray();
        return new PhotoGalleryView(galleryId, images,
            manage ? Url.Action("UploadMedia", "Products", new { area = "Product", id }) : null,
            manage ? Url.Action("MoveMedia", "Products", new { area = "Product", mediaId = 0 }) : null)
        {
            SortOrder = manage && media.Any(p => p.MediaType != "IMAGE") ? media.Select(p => p.Id).ToArray() : null
        };
    }

    [HttpGet("Product/{id:int}/Skus"), Authorize(Policy = ProductView)]
    public async Task<IActionResult> ProductSkus(int id, int page = 1, int? matchedSkuId = null, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || page is < 1 or > 100000) return BadRequest();
        if (!await db.LiveProducts.AnyAsync(p => p.Id == id, ct)) return NotFound();
        const int size = 20;
        var photoRows = db.Set<GTec.Domain.Entities.ProductSkuPhoto>().AsNoTracking()
            .Where(p => p.IsPrimary && p.IsActive && p.FileMaster.IsActive && p.FileMaster.DeletedAt == null)
            .OrderByDescending(p => p.IsPrimary).ThenBy(p => p.SortOrder).ThenBy(p => p.Id);
        var skus = await db.LiveProductSkus.AsNoTracking().Where(s => s.ProductId == id)
            .OrderByDescending(s => s.Id == matchedSkuId).ThenByDescending(s => s.IsActive)
            .ThenByDescending(s => s.IsDefault).ThenBy(s => s.SkuCode).ThenBy(s => s.Id)
            .Skip((page - 1) * size).Take(size + 1)
            .Select(s => new
            {
                s.Id, s.SkuName, s.SkuCode, s.BaseUnitId,
                Unit = s.BaseUnit.UnitName, Active = s.IsActive && s.Product.IsActive,
                PhotoId = photoRows.Where(p => p.ProductSkuId == s.Id).Select(p => (long?)p.Id).FirstOrDefault()
            }).ToListAsync(ct);
        var current = skus.Take(size).ToArray();
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
        var saved = await cart.QuantitiesAsync(actor, current.Select(s => s.Id).ToArray(), ct);
        return Json(new { hasMore = skus.Count > size, items = current.Select(s => new
        {
            s.Id, s.SkuName, s.SkuCode, s.BaseUnitId, s.Unit, s.Active,
            Matched = s.Id == matchedSkuId,
            InCart = saved.ContainsKey(s.Id),
            Photo = s.PhotoId.HasValue ? Url.Action(nameof(Photo), new { skuId = s.Id, photoId = s.PhotoId }) : null
        }) });
    }

    [HttpGet("Product/{id:int}/Skus/{skuId:int}/Gallery"), Authorize(Policy = ProductView)]
    public async Task<IActionResult> InlineSkuGallery(int id, int skuId, CancellationToken ct)
    {
        if (!await db.LiveProductSkus.AsNoTracking().AnyAsync(s => s.Id == skuId && s.ProductId == id, ct))
            return NotFound();
        var gallery = await SkuGalleryAsync(skuId, editable: false, $"pwa-inline-sku-gallery-{skuId}", ct);
        if (gallery.Photos.Count == 0) return NoContent();
        return PartialView("_SkuPhotoStage", gallery);
    }

    private async Task<PhotoGalleryView> SkuGalleryAsync(int skuId, bool editable, string galleryId, CancellationToken ct)
    {
        var skuPhotos = await db.Set<GTec.Domain.Entities.ProductSkuPhoto>().AsNoTracking()
            .Where(p => p.ProductSkuId == skuId && p.IsActive && p.FileMaster.IsActive && p.FileMaster.DeletedAt == null)
            .OrderByDescending(p => p.IsPrimary).ThenBy(p => p.SortOrder).ThenBy(p => p.Id)
            .Select(p => new { p.Id, p.Caption, p.IsPrimary }).ToListAsync(ct);
        return new PhotoGalleryView(galleryId, skuPhotos.Select(p => new GalleryPhoto(p.Id,
            Url.Action(nameof(Photo), new { skuId, photoId = p.Id })!, p.Caption ?? "品項照片", p.IsPrimary)).ToArray(),
            editable ? Url.Action("SkuPhotoUpload", "Products", new { area = "Product", id = skuId }) : null,
            editable ? Url.Action("SkuPhoto", "Products", new { area = "Product", id = skuId }) : null);
    }

    internal static string? ProductReturnUrl(IUrlHelper url, string? value, int? expectedProductId = null)
    {
        if (value == null || value.Length > 1500 || !url.IsLocalUrl(value)) return null;
        var path = value.Split('?', '#')[0];
        const string prefix = "/Pwa/Materials/Product/";
        return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && int.TryParse(path.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            && id > 0 && (!expectedProductId.HasValue || id == expectedProductId) ? value : null;
    }

    private static bool IsExpectedPath(IUrlHelper url, string? value, string path)
        => value != null && value.Length <= 1500 && url.IsLocalUrl(value)
            && string.Equals(value.Split('?', '#')[0], path, StringComparison.OrdinalIgnoreCase);

    [HttpGet("Item/{id:int}")]
    public async Task<IActionResult> Item(int id, bool warehouse, int? warehouseId, int page = 1, string? returnUrl = null, CancellationToken ct = default)
    {
        if (!await AllowedAsync(warehouse ? StockLookupPermissions.Use : ProductView)) return Forbid();
        if (!ModelState.IsValid || !await ValidWarehouseAsync(warehouseId, ct)) return BadRequest();
        var item = await items.MaterialDetailAsync(id, warehouse, warehouseId, ct);
        if (item == null) return NotFound();
        var positions = item.Quantity.HasValue
            ? await items.StockAsync(id, new ItemTableFilter(WarehouseId: warehouseId, Sort: "Location", Page: page), ct)
            : null;
        var options = warehouse
            ? await db.Warehouses.AsNoTracking().Where(w => w.IsActive).OrderBy(w => w.WarehouseCode)
                .Select(w => new StockOption(w.Id, w.WarehouseCode, w.WarehouseName)).ToListAsync(ct)
            : [];
        var photoGroups = new List<WarehousePhotoGroup>();
        foreach (var option in options.Where(w => !warehouseId.HasValue || w.Id == warehouseId))
        {
            try
            {
                var rows = await photos.ListAsync(option.Id, id, ct);
                if (rows.Count > 0 || warehouseId.HasValue) photoGroups.Add(new(option, rows));
            }
            catch (UnauthorizedAccessException) { return Forbid(); }
        }
        if (!warehouse)
        {
            var sku = await db.LiveProductSkus.AsNoTracking().Where(s => s.Id == id)
                .Select(s => new { s.ProductId }).SingleOrDefaultAsync(ct);
            if (sku == null) return NotFound();
            ViewData["SkuGallery"] = await SkuGalleryAsync(id, editable: false, "pwa-sku-gallery", ct);
            ViewData["ProductReturn"] = ProductReturnUrl(Url, returnUrl, sku.ProductId)
                ?? Url.Action(nameof(Product), new { id = sku.ProductId, matchedSkuId = id });
        }
        return View(new PwaMaterialDetailViewModel(item, positions, warehouse, warehouseId, options, photoGroups));
    }

    [HttpGet("Photo/{skuId:int}/{photoId:long}")]
    public async Task<IActionResult> Photo(int skuId, long photoId, bool warehouse, CancellationToken ct)
    {
        if (!await AllowedAsync(warehouse ? StockLookupPermissions.Use : ProductView)) return Forbid();
        var file = await items.ReadMaterialPhotoAsync(skuId, photoId, warehouse, ct);
        if (file == null) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(file.Content, file.ContentType);
    }

    [HttpGet("ProductPhoto/{skuId:int}/{photoId:long}")]
    public async Task<IActionResult> ProductPhoto(int skuId, long photoId, bool warehouse, CancellationToken ct)
    {
        if (!await AllowedAsync(warehouse ? StockLookupPermissions.Use : ProductView)) return Forbid();
        var file = await items.ReadMaterialProductPhotoAsync(skuId, photoId, warehouse, ct);
        if (file == null) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(file.Content, file.ContentType);
    }

    [HttpGet("WarehousePhoto/{warehouseId:int}/{skuId:int}/{photoId:long}")]
    public async Task<IActionResult> WarehousePhoto(int warehouseId, int skuId, long photoId, CancellationToken ct)
    {
        try
        {
            var file = await photos.ReadAsync(warehouseId, skuId, photoId, ct);
            if (file == null) return NotFound();
            Response.Headers.CacheControl = "private, no-store";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(file.Content, file.ContentType);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("Item/{id:int}/Photos"), ValidateAntiForgeryToken, SkipStatusCodePages]
    [RequestSizeLimit(53L * 1024 * 1024)]
    public async Task<IActionResult> Upload(int id, int warehouseId, List<IFormFile> files, CancellationToken ct)
    {
        if (!ModelState.IsValid || warehouseId <= 0 || files.Count is < 1 or > SkuPhotoRules.MaxActive) return BadRequest();
        if (!await AllowedAsync(WarehouseMaterialPhotoPermissions.Manage) || !await AllowedAsync(StockLookupPermissions.Use))
            return StatusCode(StatusCodes.Status403Forbidden);
        var streams = new List<Stream>(files.Count);
        try
        {
            foreach (var file in files) streams.Add(file.OpenReadStream());
            var uploads = files.Select((file, index) => new WarehousePhotoUpload(streams[index], file.FileName, file.ContentType, file.Length)).ToArray();
            return Json(await photos.UploadAsync(warehouseId, id, uploads, ct));
        }
        catch (UnauthorizedAccessException) { return StatusCode(StatusCodes.Status403Forbidden); }
        finally
        {
            foreach (var stream in streams) await stream.DisposeAsync();
        }
    }

    [HttpPost("Item/{id:int}/Photos/Change"), ValidateAntiForgeryToken, SkipStatusCodePages]
    public async Task<IActionResult> ChangePhoto(int id, int warehouseId, string action, long photoId, long[]? order, CancellationToken ct)
    {
        if (!ModelState.IsValid || warehouseId <= 0) return BadRequest();
        try { await photos.ChangeAsync(warehouseId, id, action, photoId, order, ct); return Ok(new { saved = true }); }
        catch (UnauthorizedAccessException) { return StatusCode(StatusCodes.Status403Forbidden); }
        catch (InvalidOperationException error) { return BadRequest(new { message = error.Message }); }
    }

    private async Task<bool> AllowedAsync(string policy) => (await authorization.AuthorizeAsync(User, null, policy)).Succeeded;

    private async Task<bool> ValidWarehouseAsync(int? id, CancellationToken ct)
        => !id.HasValue || (await AllowedAsync(StockLookupPermissions.Use)
            && (await stock.OptionsAsync(ct, activeWarehousesOnly: true)).Warehouses.Any(warehouse => warehouse.Id == id));
}
