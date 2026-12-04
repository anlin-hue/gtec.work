using System.Globalization;
using System.Security.Claims;
using GTec.Infrastructure.Services.Inventory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Pwa.Controllers;

[Area("Pwa"), Authorize(Policy = "Product.Products.View"), Route("Pwa/Materials/Cart")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MaterialCartController(MaterialRequestCartService cart) : Controller
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["MaterialReturn"] = MaterialsController.ProductReturnUrl(Url, Request.Query["returnUrl"]);
        return View(await cart.ListAsync(Actor, ct));
    }

    public sealed record BatchSet(int ProductId, IReadOnlyList<MaterialCartSetLine>? Lines, IReadOnlyList<int>? SkuIds = null);

    [HttpPost("BatchSet"), ValidateAntiForgeryToken, SkipStatusCodePages]
    public async Task<IActionResult> Set([FromBody] BatchSet? input, CancellationToken ct)
    {
        if (!ModelState.IsValid || input == null || (input.Lines == null) == (input.SkuIds == null))
            return BadRequest(new { message = "需求資料格式不正確。" });
        try
        {
            var count = input.SkuIds != null
                ? await cart.AddSelectionsAsync(Actor, input.ProductId, input.SkuIds, ct)
                : await cart.SetBatchAsync(Actor, input.ProductId, input.Lines!, ct);
            return Json(new { count });
        }
        catch (InvalidOperationException error) { return BadRequest(new { message = error.Message }); }
    }

    [HttpGet("Count")]
    public async Task<IActionResult> Count(CancellationToken ct) => Json(new { count = await cart.CountAsync(Actor, ct) });

    [HttpPost("Change"), ValidateAntiForgeryToken, SkipStatusCodePages]
    public async Task<IActionResult> Change(int skuId, string action, decimal quantity, CancellationToken ct, decimal? expectedQuantity = null)
    {
        if (!ModelState.IsValid) return BadRequest(new { message = "需求數量格式不正確。" });
        try { return Json(new { count = await cart.ChangeAsync(Actor, skuId, action, quantity, ct, expectedQuantity) }); }
        catch (MaterialCartQuantityConflictException error)
        {
            return Conflict(new { message = error.Message, quantity = error.CurrentQuantity.ToString("0.####", CultureInfo.InvariantCulture) });
        }
        catch (InvalidOperationException error) { return BadRequest(new { message = error.Message }); }
    }
}
