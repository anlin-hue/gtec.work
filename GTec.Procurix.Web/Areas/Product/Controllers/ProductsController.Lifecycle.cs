using System.Security.Cryptography;
using GTec.Application.Common.Interfaces;
using GTec.Application.Common.Models;
using GTec.Infrastructure.Services.Products;
using GTec.Procurix.Web.Areas.Product.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Product.Controllers;

public sealed partial class ProductsController
{
    [HttpGet("{id:int}"), ProductPermission(DeletePermission)]
    public Task<IActionResult> Delete(int id, CancellationToken ct) => LifecycleViewAsync(id, false, ct);

    [HttpGet("{id:int}"), ProductPermission(DeletePermission)]
    public Task<IActionResult> Restore(int id, CancellationToken ct) => LifecycleViewAsync(id, true, ct);

    [HttpPost("{id:int}"), ProductPermission(DeletePermission), ValidateAntiForgeryToken, SkipStatusCodePages]
    public Task<IActionResult> Delete(int id, string? confirmation, CancellationToken ct) => ChangeLifecycleAsync(id, false, confirmation, ct);

    [HttpPost("{id:int}"), ProductPermission(DeletePermission), ValidateAntiForgeryToken, SkipStatusCodePages]
    public Task<IActionResult> Restore(int id, string? confirmation, CancellationToken ct) => ChangeLifecycleAsync(id, true, confirmation, ct);

    [HttpGet, ProductPermission(DeletePermission)]
    public async Task<IActionResult> Deleted(string? keyword, int page = 1, CancellationToken ct = default)
    {
        const int size = DeletedProductIndex.PageSize;
        keyword = keyword?.Trim() ?? "";
        var query = _db.Products.AsNoTracking().Where(x => x.IsDeleted &&
            (x.ProductCode.Contains(keyword) || x.ProductName.Contains(keyword)));
        var count = await query.CountAsync(ct);
        var pages = Math.Max(1, (int)Math.Ceiling(count / (decimal)size));
        page = Math.Clamp(page, 1, pages);
        var items = await query.OrderByDescending(x => x.DeletedAt).ThenBy(x => x.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(x => new DeletedProductRow(x.Id, x.ProductCode, x.ProductName, x.ProductCategory.CategoryName,
                x.ProductBrand == null ? null : x.ProductBrand.BrandName, x.Skus.Count, x.DeletedAt,
                _db.Users.Where(u => u.Id == x.DeletedBy).Select(u => u.UserName).FirstOrDefault() ?? x.DeletedBy,
                x.IsActive)).ToArrayAsync(ct);
        return View(new DeletedProductIndex(items, keyword, page, pages, count));
    }

    private async Task<IActionResult> LifecycleViewAsync(int id, bool restore, CancellationToken ct, string? error = null)
    {
        var review = await _crud.ReviewLifecycleAsync(id, restore, ct);
        if (review is null) return NotFound();
        var confirmation = review.Allowed ? LifecycleProtector(id, restore).Protect(review.Stamp) : null;
        return View("Delete", new ProductDeleteViewModel(review, restore, confirmation, error));
    }

    private IDataProtector LifecycleProtector(int id, bool restore) => HttpContext.RequestServices
        .GetRequiredService<IDataProtectionProvider>().CreateProtector("ProductSkuLifecycle.v1", Actor, id.ToString(), restore ? "restore" : "delete");

    private async Task<IActionResult> ChangeLifecycleAsync(int id, bool restore, string? confirmation, CancellationToken ct)
    {
        string stamp;
        try { stamp = LifecycleProtector(id, restore).Unprotect(confirmation ?? ""); }
        catch (CryptographicException)
        {
            return await LifecycleViewAsync(id, restore, ct, "確認已失效，請重新檢查後再執行。");
        }
        try
        {
            await _crud.ChangeLifecycleAsync(id, restore, stamp, Actor, ct);
            TempData["ProductSuccess"] = restore ? "物料已復原。" : "物料已刪除。";
            return restore ? RedirectToAction(nameof(Deleted)) : RedirectToRoute("ProductIndex");
        }
        catch (InvalidOperationException ex)
        {
            _db.ChangeTracker.Clear();
            return await LifecycleViewAsync(id, restore, ct, ex.Message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _db.ChangeTracker.Clear();
            var logger = HttpContext.RequestServices.GetRequiredService<ILogger<ProductsController>>();
            logger.LogError(ex, "Product lifecycle operation failed. Product {ProductId}, Restore {Restore}, Trace {TraceId}", id, restore, HttpContext.TraceIdentifier);
            try
            {
                await HttpContext.RequestServices.GetRequiredService<IErrorLogService>().AddAsync(new ErrorLogCreateDto
                {
                    Source = nameof(ChangeLifecycleAsync), Exception = ex, TraceId = HttpContext.TraceIdentifier,
                    RequestPath = Request.Path, HttpMethod = Request.Method, UserId = Actor, Handled = true
                }, CancellationToken.None);
            }
            catch (Exception logError)
            {
                logger.LogError(logError, "Product lifecycle ErrorLog could not be saved. Trace {TraceId}", HttpContext.TraceIdentifier);
            }
            return await LifecycleViewAsync(id, restore, ct, "操作未能完成，物料及品項狀態已保留。請重新檢查。");
        }
    }
}
