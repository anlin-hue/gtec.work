using System.Security.Cryptography;
using GTec.Infrastructure.Services.Products;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Product.Controllers;

public sealed partial class ProductsController
{
    public const string SkuDeletePermission = "Product.Skus.Delete";

    [HttpGet("{id:int}"), ProductPermission(SkuDeletePermission)]
    public Task<IActionResult> DeleteSku(int id, CancellationToken ct) => SkuLifecycleViewAsync(id, false, ct);

    [HttpGet("{id:int}"), ProductPermission(SkuDeletePermission)]
    public Task<IActionResult> RestoreSku(int id, CancellationToken ct) => SkuLifecycleViewAsync(id, true, ct);

    [HttpPost("{id:int}"), ProductPermission(SkuDeletePermission), ValidateAntiForgeryToken, SkipStatusCodePages]
    public Task<IActionResult> DeleteSku(int id, string? confirmation, CancellationToken ct) => ChangeSkuLifecycleAsync(id, false, confirmation, ct);

    [HttpPost("{id:int}"), ProductPermission(SkuDeletePermission), ValidateAntiForgeryToken, SkipStatusCodePages]
    public Task<IActionResult> RestoreSku(int id, string? confirmation, CancellationToken ct) => ChangeSkuLifecycleAsync(id, true, confirmation, ct);

    private async Task<IActionResult> SkuLifecycleViewAsync(int id, bool restore, CancellationToken ct, string? error = null)
    {
        var review = await _crud.ReviewSkuLifecycleAsync(id, restore, ct);
        if (review is null) return NotFound();
        ViewData["Restore"] = restore;
        ViewData["Error"] = error;
        if (review.Allowed) ViewData["Confirmation"] = SkuLifecycleProtector(id, restore).Protect(review.Stamp);
        return View("SkuLifecycle", review);
    }

    private IDataProtector SkuLifecycleProtector(int id, bool restore) => HttpContext.RequestServices
        .GetRequiredService<IDataProtectionProvider>().CreateProtector("SingleSkuLifecycle.v1", Actor, id.ToString(), restore ? "restore" : "delete");

    private async Task<IActionResult> ChangeSkuLifecycleAsync(int id, bool restore, string? confirmation, CancellationToken ct)
    {
        string stamp;
        try { stamp = SkuLifecycleProtector(id, restore).Unprotect(confirmation ?? ""); }
        catch (CryptographicException)
        { return await SkuLifecycleViewAsync(id, restore, ct, "確認已失效，請重新檢查。"); }
        var productId = await _db.ProductSkus.Where(x => x.Id == id).Select(x => (int?)x.ProductId).SingleOrDefaultAsync(ct);
        if (!productId.HasValue) return NotFound();
        try
        {
            await _crud.ChangeSkuLifecycleAsync(id, restore, stamp, Actor, ct);
            TempData["ProductSuccess"] = restore ? "品項已復原。" : "品項已刪除。";
            return RedirectToAction(nameof(SkuIndex), new { productId });
        }
        catch (InvalidOperationException ex)
        {
            _db.ChangeTracker.Clear();
            return await SkuLifecycleViewAsync(id, restore, ct, ex.Message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _db.ChangeTracker.Clear();
            HttpContext.RequestServices.GetRequiredService<ILogger<ProductsController>>()
                .LogError(ex, "SKU lifecycle failed for {SkuId}; Restore {Restore}; Trace {TraceId}", id, restore, HttpContext.TraceIdentifier);
            return await SkuLifecycleViewAsync(id, restore, ct, "品項異動未完成，請重新檢查。");
        }
    }
}
