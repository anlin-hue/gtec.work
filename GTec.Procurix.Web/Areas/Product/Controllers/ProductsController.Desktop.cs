using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography;
using System.Security.Claims;
using GTec.Domain.Entities;
using GTec.Domain.Products;
using GTec.Infrastructure.Services.Products;
using GTec.Procurix.Web.Areas.Product.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Product.Controllers;

public sealed partial class ProductsController
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException("登入狀態無效。");

    [HttpGet("{id:int}"), ProductPermission("Product.Products.Edit")]
    public async Task<IActionResult> Edit(int id, int? sourceSkuId, string? returnUrl, CancellationToken ct)
    {
        var page = await DesktopPageAsync(id, false, sourceSkuId, null, ct, returnUrl);
        return page == null ? NotFound() : View(page);
    }
    [HttpPost("{id:int}"), ValidateAntiForgeryToken, ProductPermission("Product.Products.Edit")]
    public Task<IActionResult> Edit(int id, ProductSkuDesktopViewModel model, CancellationToken ct) => DesktopSaveAsync(id, false, model, ct);

    [HttpGet("{skuId:int}"), ProductPermission("Product.Skus.Edit")]
    public async Task<IActionResult> EditSku(int skuId, string? returnUrl, CancellationToken ct)
    {
        var page = await DesktopPageAsync(skuId, true, skuId, null, ct, returnUrl);
        return page == null ? NotFound() : View(page);
    }
    [HttpPost("{skuId:int}"), ValidateAntiForgeryToken, ProductPermission("Product.Skus.Edit")]
    public Task<IActionResult> EditSku(int skuId, ProductSkuDesktopViewModel model, CancellationToken ct) => DesktopSaveAsync(skuId, true, model, ct);

    [HttpPost("{id:int}"), ValidateAntiForgeryToken, Authorize]
    public async Task<IActionResult> DesktopNamePreview(int id, bool sku, ProductSkuDesktopViewModel model, CancellationToken ct)
    {
        var authorization = HttpContext.RequestServices.GetRequiredService<IAuthorizationService>();
        if (!(await authorization.AuthorizeAsync(User, sku ? "Product.Skus.Edit" : "Product.Products.Edit")).Succeeded) return ProductPermissionAttribute.Forbidden(ControllerContext);
        var productId = sku ? await _db.LiveProductSkus.Where(x => x.Id == id).Select(x => x.ProductId).SingleAsync(ct) : id;
        var name = await _crud.SuggestedNameAsync(productId, sku ? id : null, model.Input(), ct);
        var duplicate = sku && await _db.LiveProductSkus.AnyAsync(x => x.ProductId == productId && x.Id != id && x.SkuName == name, ct);
        return Json(new { name, duplicate });
    }

    [HttpPost("{id:int}"), ValidateAntiForgeryToken, ProductPermission("Product.Products.Edit"), SkipStatusCodePages]
    public async Task<IActionResult> ProductRenamePreview(int id, ProductSkuDesktopViewModel model, CancellationToken ct)
    {
        ModelState.Remove(nameof(model.Product));
        ModelState.Remove(nameof(model.Sku));
        if (!ModelState.IsValid || model.Id != id) return BadRequest(new { message = "請檢查必填欄位及格式。" });
        try
        {
            var preview = await _crud.PreviewProductRenameAsync(id, model.Input(), ct);
            if (preview == null) return Json(new { rows = Array.Empty<object>() });
            return Json(new { preview.ProductCode, preview.OldName, preview.NewName, preview.Rows,
                confirmation = RenameProtector(id).Protect(preview.Stamp) });
        }
        catch (InvalidOperationException error) { return BadRequest(new { message = error.Message }); }
    }

    [HttpPost("{id:int}"), ValidateAntiForgeryToken, ProductPermission("Product.Skus.Edit"), SkipStatusCodePages]
    public async Task<IActionResult> SkuRenamePreview(int id, ProductSkuDesktopViewModel model, CancellationToken ct)
    {
        ModelState.Remove(nameof(model.Product));
        ModelState.Remove(nameof(model.Sku));
        if (!ModelState.IsValid || model.Id != id) return BadRequest(new { message = "請檢查必填欄位及格式。" });
        try
        {
            var preview = await _crud.PreviewSkuRenameAsync(id, model.Input(), ct);
            if (preview is null) return Json(new { changed = false });
            return Json(new { changed = true, preview.OldName, preview.NewName, preview.WasOverride, preview.Reason,
                confirmation = RenameProtector(id, sku: true).Protect(preview.Stamp) });
        }
        catch (InvalidOperationException error) { return BadRequest(new { message = error.Message }); }
    }

    private IDataProtector RenameProtector(int id, bool sku = false) =>
        HttpContext.RequestServices.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(sku ? "SkuRenamePreview" : "ProductRenamePreview", Actor, id.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private async Task<IActionResult> DesktopSaveAsync(int id, bool sku, ProductSkuDesktopViewModel model, CancellationToken ct)
    {
        ProductSkuValidationException? fieldError = null;
        // Navigation and display-only objects are always reconstructed from the database.
        ModelState.Remove(nameof(model.Product)); ModelState.Remove(nameof(model.Sku));
        if (id != model.Id) return BadRequest();
        if (ModelState.IsValid)
        {
            try
            {
                var input = model.Input();
                if (!string.IsNullOrEmpty(input.NamingConfirmation))
                {
                    try { input = input with { NamingConfirmation = RenameProtector(id, sku).Unprotect(input.NamingConfirmation) }; }
                    catch (CryptographicException) { throw new InvalidOperationException("品項名稱預覽無效，請重新檢查差異。"); }
                }
                await _crud.SaveAsync(id, sku, input, Actor, ct);
                TempData["ProductSuccess"] = sku ? "品項資料已更新" : "產品資料已更新";
                if (sku) return RedirectToAction(nameof(SkuDetails), new { skuId = id });
                var productId = sku
                    ? await _db.LiveProductSkus.Where(x => x.Id == id).Select(x => x.ProductId).SingleAsync(ct)
                    : id;
                var selectedSku = sku ? id : await _db.LiveProductSkus.Where(x => x.Id == model.SourceSkuId && x.ProductId == id)
                    .Select(x => (int?)x.Id).SingleOrDefaultAsync(ct);
                return LocalRedirect(ProductDetailUrl(productId, selectedSku, model.ReturnUrl));
            }
            catch (ProductSkuValidationException e) { fieldError = e; _db.ChangeTracker.Clear(); }
            catch (InvalidOperationException e) { ModelState.AddModelError(nameof(model.Name), e.Message); _db.ChangeTracker.Clear(); }
            catch (DbUpdateException e) when (!sku)
            {
                HttpContext.RequestServices.GetRequiredService<ILogger<ProductsController>>()
                    .LogError(e, "Product edit failed for {ProductId}, trace {TraceId}.", id, HttpContext.TraceIdentifier);
                _db.ChangeTracker.Clear();
                ModelState.AddModelError(nameof(model.Name), "物料與品項未能儲存，請重新檢查差異後再試。");
            }
        }
        TempData["ErrorMessage"] = "資料未儲存，請修正標示欄位。";
        var page = await DesktopPageAsync(id, sku, model.SourceSkuId, model, ct);
        if (page != null && fieldError != null)
        {
            var attributeId = fieldError.Field.StartsWith("Attribute:", StringComparison.Ordinal) &&
                int.TryParse(fieldError.Field["Attribute:".Length..], out var parsed) ? parsed : 0;
            var index = page.Attributes.FindIndex(x => x.AttributeId == attributeId);
            var type = page.AttributeMasters.FirstOrDefault(x => x.Id == attributeId)?.DataType.ToUpperInvariant();
            var member = type is "NUMBER" or "DECIMAL" or "INTEGER" ? "Number" : type is "BOOLEAN" or "BOOL" ? "Boolean" : type is "DATE" or "DATETIME" ? "Date" : "Text";
            ModelState.AddModelError(index >= 0 ? $"Attributes[{index}].{member}" : nameof(model.Name), fieldError.Message);
        }
        return page == null ? NotFound() : View(sku ? "EditSku" : "Edit", page);
    }

    private async Task<ProductSkuDesktopViewModel?> DesktopPageAsync(int id, bool isSku, int? sourceSkuId, ProductSkuDesktopViewModel? submitted, CancellationToken ct, string? returnUrl = null)
    {
        var sku = isSku ? await _db.LiveProductSkus.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct) : null;
        if (isSku && sku == null) return null;
        var product = await _db.LiveProducts.AsNoTracking().Include(x => x.ProductCategory).Include(x => x.ProductBrand).Include(x => x.BaseUnit)
            .SingleOrDefaultAsync(x => x.Id == (sku == null ? id : sku.ProductId), ct);
        if (product == null) return null;
        var children = await _db.LiveProductSkus.AsNoTracking().Where(x => x.ProductId == product.Id).OrderBy(x => x.SkuCode).ToListAsync(ct);
        var source = isSku ? id : children.Any(x => x.Id == sourceSkuId) ? sourceSkuId!.Value : children.FirstOrDefault(x => x.IsDefault)?.Id ?? children.FirstOrDefault()?.Id ?? 0;
        var model = submitted ?? new ProductSkuDesktopViewModel { Name = sku?.SkuName ?? product.ProductName, ModelNumber = product.ModelNumber,
            Description = product.Description, ManufacturerPartNumber = sku?.ManufacturerPartNumber, CategoryId = product.ProductCategoryId,
            BrandId = product.ProductBrandId, BaseUnitId = product.BaseUnitId, PurchaseUnitId = sku?.PurchaseUnitId, SalesUnitId = sku?.SalesUnitId,
            ExpectedUpdatedAt = sku == null ? product.UpdatedAt : sku.UpdatedAt };
        model.Id = id; model.IsSku = isSku; model.SourceSkuId = source; model.ReturnUrl = ProductDetailUrl(product.Id, sku != null || sourceSkuId == source ? source : null, submitted?.ReturnUrl ?? returnUrl);
        model.Product = product; model.Sku = sku; model.Skus = children;
        if (!isSku)
        {
            product.Media = await _db.ProductMedia.AsNoTracking().Where(x => x.ProductId == product.Id && x.IsActive)
                .Include(x => x.FileMaster).ToListAsync(ct);
        }
        var ids = children.Select(x => x.Id).ToArray();
        model.Stock = await _db.InventoryBalances.AsNoTracking().Where(x => ids.Contains(x.ProductSkuId)).GroupBy(x => x.ProductSkuId)
            .Select(x => new { Id = x.Key, Quantity = x.Sum(y => y.Quantity) }).ToDictionaryAsync(x => x.Id, x => x.Quantity, ct);
        var specifications = await _db.ProductAttributeValues.AsNoTracking().Include(x => x.ProductAttribute).ThenInclude(x => x.Unit)
            .Where(x => x.ProductId == product.Id).ToListAsync(ct);
        model.SpecSummary = children.ToDictionary(child => child.Id, child => string.Join(" · ", specifications
            .Where(x => x.ProductSkuId == null || x.ProductSkuId == child.Id).GroupBy(x => x.ProductAttributeId)
            .Select(group => group.OrderByDescending(x => x.ProductSkuId.HasValue).First()).OrderBy(x => x.ProductAttribute.SortOrder).Take(4)
            .Select(x => x.ProductAttribute.AttributeName + "：" + (x.ValueText ?? x.ValueNumber?.ToString(x.ProductAttribute.DataType.Equals("Integer", StringComparison.OrdinalIgnoreCase) ? "0" : "F2", System.Globalization.CultureInfo.InvariantCulture)
                ?? (x.ValueBoolean.HasValue ? x.ValueBoolean.Value ? "是" : "否" : x.ValueDate?.ToString("yyyy-MM-dd"))) + " " + (x.ProductAttribute.Unit?.DisplaySymbol ?? ""))));
        model.HasHistory = await _crud.HasHistoryAsync(ids, ct);
        model.Categories = await _db.ProductCategories.AsNoTracking().Where(x => x.IsActive || x.Id == product.ProductCategoryId).OrderBy(x => x.CategoryName).ToListAsync(ct);
        model.Brands = await _db.ProductBrands.AsNoTracking().Where(x => x.IsActive || x.Id == product.ProductBrandId).OrderBy(x => x.BrandName).ToListAsync(ct);
        model.Units = await _db.Units.AsNoTracking().Where(x => x.IsActive || x.Id == product.BaseUnitId).OrderBy(x => x.UnitName).ToListAsync(ct);
        model.AttributeMasters = await _db.ProductAttributes.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.SortOrder).ThenBy(x => x.AttributeName).ToListAsync(ct);
        model.RequiredAttributeIds = (await _db.CategoryAttributes.AsNoTracking().Where(x => x.ProductCategoryId == product.ProductCategoryId && x.IsRequired && x.IsSkuAttribute == isSku)
            .Select(x => x.ProductAttributeId).ToListAsync(ct)).ToHashSet();
        if (submitted == null) model.Attributes = await _db.ProductAttributeValues.AsNoTracking().Where(x => x.ProductId == product.Id && x.ProductSkuId == (isSku ? id : (int?)null))
            .Select(x => new DesktopAttributeInput { AttributeId = x.ProductAttributeId, Text = x.ValueText, Number = x.ValueNumber, Boolean = x.ValueBoolean, Date = x.ValueDate }).ToListAsync(ct);
        foreach (var required in model.RequiredAttributeIds)
            if (model.Attributes.All(x => x.AttributeId != required)) model.Attributes.Add(new DesktopAttributeInput { AttributeId = required });
        if (isSku)
        {
            model.SuggestedName = SkuNameFormatter.Build(await new ProductSkuNamingService(_db).InputAsync(product, id, ct));
            model.Photos = await _db.Set<ProductSkuPhoto>().AsNoTracking().Where(x => x.ProductSkuId == id && x.IsActive).OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToListAsync(ct);
            model.Vendors = await _db.ProductSkuVendors.AsNoTracking().Include(x => x.Vendor).Where(x => x.ProductSkuId == id).ToListAsync(ct);
        }
        var authorization = HttpContext.RequestServices.GetRequiredService<IAuthorizationService>();
        foreach (var code in new[] { "Product.Products.Edit", "Product.Products.Status", "Product.Skus.Edit", "Product.Skus.Status", "Product.Skus.Transfer", "Product.Skus.Photos.Manage", "Product.Skus.Vendors.Manage" })
            if ((await authorization.AuthorizeAsync(User, code)).Succeeded) model.Permissions.Add(code);
        var lifecyclePermission = isSku ? SkuDeletePermission : DeletePermission;
        if ((await authorization.AuthorizeAsync(User, lifecyclePermission)).Succeeded)
            model.Permissions.Add(lifecyclePermission);

        return model;
    }

    private async Task<IActionResult> ImmediateAsync(Func<Task> change)
    {
        try { await change(); return Json(new { success = true, message = "操作已完成" }); }
        catch (InvalidOperationException e) { _db.ChangeTracker.Clear(); return BadRequest(new { message = e.Message }); }
        catch (ArgumentException e) { _db.ChangeTracker.Clear(); return BadRequest(new { message = e.Message }); }
    }

    [HttpPost("{id:int}"), ValidateAntiForgeryToken, ProductPermission("Product.Products.Status")]
    public Task<IActionResult> ProductStatus(int id, bool active, CancellationToken ct) => ImmediateAsync(() => _crud.ChangeStatusAsync(id, false, active, Actor, ct));
    [HttpPost("{id:int}"), ValidateAntiForgeryToken, ProductPermission("Product.Skus.Status")]
    public Task<IActionResult> SkuStatus(int id, bool active, CancellationToken ct) => ImmediateAsync(() => _crud.ChangeStatusAsync(id, true, active, Actor, ct));
    [HttpPost("{id:int}"), ValidateAntiForgeryToken, ProductPermission("Product.Skus.Status")]
    public Task<IActionResult> SkuDefault(int id, CancellationToken ct) => ImmediateAsync(() => _crud.SetDefaultAsync(id, Actor, ct));
    // R08 display-only lookup adapters for the existing Shared Master Picker.
    [HttpGet("{id:int}"), ProductPermission("Product.Products.Edit")]
    public async Task<IActionResult> ProductCategoryPicker(int id, string? keyword, CancellationToken ct)
    {
        var selected = await _db.LiveProducts.AsNoTracking().Where(x => x.Id == id).Select(x => (int?)x.ProductCategoryId).SingleOrDefaultAsync(ct);
        if (selected == null) return NotFound();
        var term = keyword?.Trim() ?? "";
        return Json(await _db.ProductCategories.AsNoTracking().Where(x => (x.IsActive || x.Id == selected) && term != "" && x.CategoryName.Contains(term))
            .OrderBy(x => x.CategoryName).Take(50).Select(x => new { id = x.Id, text = x.CategoryName }).ToListAsync(ct));
    }

    [HttpGet("{id:int}"), ProductPermission("Product.Products.Edit")]
    public async Task<IActionResult> ProductBrandPicker(int id, string? keyword, CancellationToken ct)
    {
        var product = await _db.LiveProducts.AsNoTracking().Where(x => x.Id == id).Select(x => new { x.ProductBrandId }).SingleOrDefaultAsync(ct);
        if (product == null) return NotFound();
        var term = keyword?.Trim() ?? "";
        return Json(await _db.ProductBrands.AsNoTracking().Where(x => (x.IsActive || x.Id == product.ProductBrandId) && term != "" && x.BrandName.Contains(term))
            .OrderBy(x => x.BrandName).Take(50).Select(x => new { id = x.Id, text = x.BrandName }).ToListAsync(ct));
    }

    // R10 display-only Product attribute lookup for the same shared editor used by SKU.
    [HttpGet("{id:int}"), ProductPermission("Product.Products.Edit")]
    public async Task<IActionResult> ProductAttributePicker(int id, string? keyword, CancellationToken ct)
    {
        if (!await _db.LiveProducts.AsNoTracking().AnyAsync(x => x.Id == id, ct)) return NotFound();
        var term = keyword?.Trim() ?? "";
        return Json(await _db.ProductAttributes.AsNoTracking().Where(x => x.IsActive && term != "" && x.AttributeName.Contains(term))
            .OrderBy(x => x.AttributeName).Take(50).Select(x => new { id = x.Id, text = x.AttributeName }).ToListAsync(ct));
    }

    // R09 read-only adapters for the existing Shared Master Picker.
    [HttpGet("{id:int}"), ProductPermission("Product.Skus.Edit")]
    public async Task<IActionResult> SkuUnitPicker(int id, string? keyword, CancellationToken ct, int pageIndex = 1)
    {
        if (!await _db.LiveProductSkus.AnyAsync(x => x.Id == id, ct)) return NotFound();
        return await ProductMasterPickerAsync("Unit", keyword, pageIndex, ct);
    }

    [HttpGet("{id:int}"), ProductPermission("Product.Skus.Edit")]
    public async Task<IActionResult> SkuAttributePicker(int id, string? keyword, CancellationToken ct, int pageIndex = 1)
    {
        var productId = await _db.LiveProductSkus.Where(x => x.Id == id).Select(x => (int?)x.ProductId).SingleOrDefaultAsync(ct);
        return productId.HasValue ? await SkuAttributePageAsync(productId.Value, keyword, pageIndex, ct) : NotFound();
    }

    [HttpPost("{id:int}"), ValidateAntiForgeryToken, ProductPermission("Product.Skus.Transfer")]
    public async Task<IActionResult> SkuTransfer(int id, int targetId, string reason, bool confirmCrossCategory, CancellationToken ct)
    {
        try
        {
            return await ImmediateAsync(() => _crud.TransferAsync(id, targetId, reason, confirmCrossCategory, Actor, ct));
        }
        catch (DbUpdateException exception)
        {
            _db.ChangeTracker.Clear();
            HttpContext.RequestServices.GetRequiredService<ILogger<ProductsController>>()
                .LogError(exception, "SKU transfer could not be saved for {SkuId}", id);
            return Conflict(new { message = "移轉未完成，請重新確認目標物料及品項資料後再試。" });
        }
    }
    [HttpGet("{id:int}"), ProductPermission("Product.Skus.Transfer")]
    public async Task<IActionResult> SkuTransferProductPicker(int id, string? keyword, int pageIndex = 1, CancellationToken ct = default)
    {
        const int pageSize = 30;
        if (pageIndex < 1 || pageIndex > int.MaxValue / pageSize || keyword?.Length > 200) return BadRequest();
        var source = await _db.LiveProductSkus.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new { x.ProductId, x.BaseUnitId }).SingleOrDefaultAsync(ct);
        if (source is null) return NotFound();
        var term = keyword?.Trim() ?? "";
        var rows = await _db.LiveProducts.AsNoTracking()
            .Where(x => x.IsActive && x.Id != source.ProductId && x.BaseUnitId == source.BaseUnitId &&
                (x.ProductCode.Contains(term) || x.ProductName.Contains(term)))
            .OrderBy(x => x.ProductCode).ThenBy(x => x.Id)
            .Skip((pageIndex - 1) * pageSize).Take(pageSize + 1)
            .Select(x => new { x.Id, Code = x.ProductCode, Text = x.ProductName }).ToListAsync(ct);
        return Json(new { items = rows.Take(pageSize), next = rows.Count > pageSize ? (int?)pageIndex + 1 : null });
    }

    [HttpGet("{id:int}"), ProductPermission("Product.Skus.Transfer")]
    public async Task<IActionResult> SkuTransferPreview(int id, int targetId, CancellationToken ct)
    {
        var sku = await _db.LiveProductSkus.AsNoTracking().Include(x => x.BaseUnit)
            .Include(x => x.Product).ThenInclude(x => x.ProductCategory)
            .Include(x => x.Product).ThenInclude(x => x.ProductType).SingleOrDefaultAsync(x => x.Id == id, ct);
        var target = await _db.LiveProducts.AsNoTracking().Include(x => x.BaseUnit)
            .Include(x => x.ProductCategory).Include(x => x.ProductType)
            .SingleOrDefaultAsync(x => x.Id == targetId && x.IsActive, ct);
        if (sku == null || target == null) return NotFound();
        var codes = await _db.ProductSkus.AsNoTracking().Where(x => x.ProductId == targetId).Select(x => x.SkuCode).ToArrayAsync(ct);
        var cross = sku.Product.ProductCategoryId != target.ProductCategoryId || sku.Product.ProductTypeId != target.ProductTypeId;
        var blocked = sku.BaseUnitId != target.BaseUnitId;
        return Json(new { code = GTec.Domain.Inventory.SkuCodeRules.Next(target.ProductCode, codes),
            suggestedName = SkuNameFormatter.Build(await new ProductSkuNamingService(_db).InputAsync(target, id, ct)), cross, blocked,
            targetProduct = target.ProductCode + " / " + target.ProductName,
            sourceCategory = sku.Product.ProductCategory.CategoryName, targetCategory = target.ProductCategory.CategoryName,
            sourceType = sku.Product.ProductType.TypeName, targetType = target.ProductType.TypeName,
            sourceUnit = sku.BaseUnit.UnitName, targetUnit = target.BaseUnit.UnitName,
            warning = blocked ? ProductSkuCrudService.DifferentBaseUnit : cross ? "來源與目標產品分類／類型不同，請再次確認。" : "" });
    }
    // Read-only, bounded keyset search for the SKU relation drawer. Save rules remain in SaveVendorAsync.
    [HttpGet("{id:int}"), ProductPermission("Product.Skus.Vendors.Manage")]
    public async Task<IActionResult> SkuVendorSearch(int id, string? keyword, int afterId = 0, CancellationToken ct = default)
    {
        var term = keyword?.Trim() ?? "";
        if (term.Length > 200 || afterId < 0) return BadRequest(new { message = "搜尋條件無效。" });
        if (!await _db.LiveProductSkus.AsNoTracking().AnyAsync(x => x.Id == id, ct)) return NotFound();
        var query = _db.Vendors.AsNoTracking().Where(x => x.IsActive && x.Id > afterId);
        if (term.Length > 0)
            query = query.Where(x => x.VendorName.Contains(term)
                || (x.VendorCode != null && x.VendorCode.Contains(term))
                || (x.TaxIdNumber != null && x.TaxIdNumber.Contains(term)));
        var rows = await query.OrderBy(x => x.Id).Take(31).Select(v => new {
            id = v.Id, code = v.VendorCode, name = v.VendorName, taxId = v.TaxIdNumber,
            relation = _db.ProductSkuVendors.Where(x => x.ProductSkuId == id && x.VendorId == v.Id)
                .Select(x => new { id = x.Id, active = x.IsActive, partNumber = x.VendorProductCode, remark = x.Remark }).FirstOrDefault()
        }).ToListAsync(ct);
        var items = rows.Take(30).ToArray();
        return Json(new { items, nextCursor = rows.Count > 30 ? (int?)items[^1].id : null });
    }

    [HttpPost("{id:int}"), ValidateAntiForgeryToken, ProductPermission("Product.Skus.Vendors.Manage")]
    public Task<IActionResult> SkuVendor(int id, int vendorId, string? partNumber, string? remark, bool active, long? relationId, CancellationToken ct) =>
        ImmediateAsync(() => _crud.SaveVendorAsync(id, vendorId, partNumber, remark, active, Actor, ct, relationId));
    [HttpPost("{id:int}"), ValidateAntiForgeryToken, ProductPermission("Product.Skus.Photos.Manage")]
    public Task<IActionResult> SkuPhoto(int id, string action, long photoId, long[]? order, CancellationToken ct) =>
        ImmediateAsync(() => _skuPhotos.ChangeAsync(id, action, photoId, order, Actor, ct));
    [HttpGet("{skuId:int}/{photoId:long}"), ProductPermission("Product.Skus.Edit")]
    public Task<IActionResult> SkuPhotoPreview(int skuId, long photoId, CancellationToken ct) =>
        ReadSkuPhotoAsync(skuId, photoId, null, ct);

    [HttpGet("{id:int}/{skuId:int}/{photoId:long}"), Authorize(Policy = "Product.Products.View")]
    public Task<IActionResult> CatalogSkuPhoto(int id, int skuId, long photoId, CancellationToken ct) =>
        ReadSkuPhotoAsync(skuId, photoId, id, ct);

    private async Task<IActionResult> ReadSkuPhotoAsync(int skuId, long photoId, int? productId, CancellationToken ct)
    {
        var photo = await _db.Set<ProductSkuPhoto>().AsNoTracking().Where(x => x.Id == photoId && x.ProductSkuId == skuId && x.IsActive && _db.LiveProductSkus.Any(s => s.Id == skuId)
            && (!productId.HasValue || x.ProductSku.ProductId == productId)
            && x.FileMaster.IsActive && x.FileMaster.DeletedAt == null).Select(x => new { x.FileMaster.ObjectName, x.FileMaster.ContentType, x.FileMaster.FileSizeBytes }).SingleOrDefaultAsync(ct);
        if (photo == null || photo.FileSizeBytes is <= 0 or > 10 * 1024 * 1024 || photo.ContentType is not ("image/jpeg" or "image/png" or "image/webp")) return NotFound();
        var content = await _fileStorage.TryReadAsync(photo.ObjectName, ct);
        if (content == null) return NotFound();
        Response.Headers.CacheControl = "private, no-store"; Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(content.Content, photo.ContentType, enableRangeProcessing: false);
    }
    [HttpPost("{id:int}"), ValidateAntiForgeryToken, ProductPermission("Product.Skus.Photos.Manage"), RequestSizeLimit(53L * 1024 * 1024)]
    public async Task<IActionResult> SkuPhotoUpload(int id, List<IFormFile> files, CancellationToken ct)
    {
        if (files.Count is < 1 or > 5 || files.Any(x => x.Length is <= 0 or > 10 * 1024 * 1024)) return BadRequest(new { message = "最多五張，每張不得超過 10 MB。" });
        var streams = new List<MemoryStream>();
        try
        {
            foreach (var file in files) { var stream = new MemoryStream(); streams.Add(stream); await file.CopyToAsync(stream, ct); stream.Position = 0; }
            var uploads = files.Select((file, i) => new ProductSkuPhotoService.Upload(streams[i], file.FileName, file.ContentType, file.Length)).ToArray();
            return await ImmediateAsync(() => _skuPhotos.UploadAsync(id, uploads, Actor, ct));
        }
        finally { foreach (var stream in streams) await stream.DisposeAsync(); }
    }
}
