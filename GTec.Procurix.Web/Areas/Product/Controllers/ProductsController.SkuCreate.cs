using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Procurix.Web.Areas.Product.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Product.Controllers;

public sealed partial class ProductsController
{
    private const string SkuCreatePermission = "Product.Products.Edit";

    [HttpGet("{productId:int}"), ProductPermission(SkuCreatePermission)]
    public Task<IActionResult> CreateSku(int productId, CancellationToken ct) => SkuCreateViewAsync(productId, new(), ct);

    [HttpPost("{productId:int}"), ProductPermission(SkuCreatePermission), ValidateAntiForgeryToken, SkipStatusCodePages]
    [RequestSizeLimit(53L * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 53L * 1024 * 1024)]
    public async Task<IActionResult> CreateSku(int productId, SkuCreateViewModel input,
        [FromServices] ICloudStorageService storage, [FromServices] ILogger<ProductsController> logger,
        [FromServices] IAuthorizationService authorization, CancellationToken ct)
    {
        var photos = await ValidateCreatePhotosAsync(input.Photos, input.PrimaryPhotoIndex, ct);
        if (photos.Count > 0 && !(await authorization.AuthorizeAsync(User, "Product.Skus.Photos.Manage")).Succeeded)
            return ProductPermissionAttribute.Forbidden(ControllerContext);
        if (!ModelState.IsValid) return await SkuCreateFailureAsync(productId, input, ct);
        var stored = new List<string>();
        try
        {
            var id = await _crud.CreateSkuAsync(productId, input.ToInput(),
                (skuId, token) => SaveCreatePhotosAsync(skuId, photos, input.PrimaryPhotoIndex ?? 0, stored, token, sku: true), Actor, ct);
            TempData["ProductSuccess"] = "品項已新增。";
            return WantsMediaJson() ? Json(new { redirectUrl = Url.Action(nameof(SkuDetails), new { skuId = id }) })
                : RedirectToAction(nameof(SkuDetails), new { skuId = id });
        }
        catch (Exception ex)
        {
            if (ex is FileStorageCompensationException uploadError) stored.Add(uploadError.ObjectName);
            _db.ChangeTracker.Clear();
            if (stored.Count > 0) await CompensateCreatePhotosAsync(null, storage, stored, logger);
            if (ex is OperationCanceledException) throw;
            if (ex is not InvalidOperationException) logger.LogError(ex, "SKU create failed for Product {ProductId}", productId);
            var key = ex is GTec.Infrastructure.Services.Products.ProductSkuValidationException fieldError
                ? SkuCreateField(input, fieldError.Field) : "";
            ModelState.AddModelError(key, ex is InvalidOperationException ? ex.Message : "品項未能完成儲存，請重新檢查後再試。");
            if (photos.Count > 0 && !WantsMediaJson()) ModelState.AddModelError("Photos", "請重新選取待上傳照片。");
            return await SkuCreateFailureAsync(productId, input, ct);
        }
    }

    [HttpPost("{productId:int}"), ProductPermission(SkuCreatePermission), ValidateAntiForgeryToken, SkipStatusCodePages]
    public async Task<IActionResult> CreateSkuPreview(int productId, SkuCreateViewModel input, CancellationToken ct)
    {
        try { return Json(await _crud.ReviewSkuCreateAsync(productId, input.ToInput(), ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("{productId:int}"), ProductPermission(SkuCreatePermission)]
    public Task<IActionResult> CreateSkuAttributePicker(int productId, string? keyword, int pageIndex = 1, CancellationToken ct = default) =>
        SkuAttributePageAsync(productId, keyword, pageIndex, ct);

    private async Task<IActionResult> SkuAttributePageAsync(int productId, string? keyword, int pageIndex = 1, CancellationToken ct = default)
    {
        if (pageIndex is < 1 or > 1000000 || keyword?.Length > 200) return BadRequest();
        var term = keyword?.Trim() ?? "";
        var rows = await _db.CategoryAttributes.AsNoTracking().Where(x => x.IsSkuAttribute && x.ProductAttribute.IsActive
                && _db.LiveProducts.Any(p => p.Id == productId && p.ProductCategoryId == x.ProductCategoryId)
                && (x.ProductAttribute.AttributeCode.Contains(term) || x.ProductAttribute.AttributeName.Contains(term)))
            .Select(x => new { x.ProductAttribute.Id, Code = x.ProductAttribute.AttributeCode, Text = x.ProductAttribute.AttributeName })
            .OrderBy(x => x.Code).ThenBy(x => x.Id).Skip((pageIndex - 1) * 30).Take(31).ToArrayAsync(ct);
        return Json(new { items = rows.Take(30), next = rows.Length > 30 ? (int?)pageIndex + 1 : null });
    }

    [HttpGet, ProductPermission(SkuCreatePermission)]
    public Task<IActionResult> SkuCreateMasterPicker(string kind, string? keyword, int pageIndex = 1, CancellationToken ct = default) =>
        ProductMasterPickerAsync(kind, keyword, pageIndex, ct);

    private Task<IActionResult> SkuCreateFailureAsync(int productId, SkuCreateViewModel input, CancellationToken ct) =>
        WantsMediaJson()
            ? Task.FromResult<IActionResult>(BadRequest(new { errors = ModelState.Where(x => x.Value?.Errors.Count > 0)
                .ToDictionary(x => x.Key, x => x.Value!.Errors.Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage)
                    ? "請檢查欄位格式。" : e.ErrorMessage).ToArray()) }))
            : SkuCreateViewAsync(productId, input, ct);

    private static string SkuCreateField(SkuCreateViewModel input, string field)
    {
        if (!field.StartsWith("Attribute:", StringComparison.Ordinal)) return field;
        return int.TryParse(field.AsSpan("Attribute:".Length), out var id) &&
            input.Attributes.FindIndex(x => x.AttributeId == id) is var index && index >= 0
            ? $"Attributes[{index}]" : "Attributes";
    }

    private async Task<IActionResult> SkuCreateViewAsync(int productId, SkuCreateViewModel input, CancellationToken ct)
    {
        var form = await DesktopPageAsync(productId, false, null, null, ct);
        if (form is null || !form.Product.IsActive) return NotFound();
        form.AttributeMasters = await _db.CategoryAttributes.AsNoTracking().Where(x => x.ProductCategoryId == form.Product.ProductCategoryId
            && x.IsSkuAttribute && x.ProductAttribute.IsActive).OrderBy(x => x.SortOrder).Select(x => x.ProductAttribute).ToListAsync(ct);
        form.RequiredAttributeIds = (await _db.CategoryAttributes.AsNoTracking().Where(x => x.ProductCategoryId == form.Product.ProductCategoryId
            && x.IsSkuAttribute && x.IsRequired).Select(x => x.ProductAttributeId).ToListAsync(ct)).ToHashSet();
        form.Attributes = input.Attributes;
        foreach (var id in form.RequiredAttributeIds)
            if (form.Attributes.All(x => x.AttributeId != id)) form.Attributes.Add(new() { AttributeId = id });
        var auth = HttpContext.RequestServices.GetRequiredService<IAuthorizationService>();
        if ((await auth.AuthorizeAsync(User, "Product.Skus.Photos.Manage")).Succeeded) form.Permissions.Add("Product.Skus.Photos.Manage");
        input.Form = form;
        return View("CreateSku", input);
    }
}
