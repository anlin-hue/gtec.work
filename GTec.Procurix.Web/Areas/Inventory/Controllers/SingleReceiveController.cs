using System.Security.Claims;
using GTec.Application.Common.Interfaces;
using GTec.Application.Common.Models;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Services.Inventory;
using GTec.Infrastructure.Services.Products;
using GTec.Procurix.Web.Areas.Inventory.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Inventory.Controllers;

[Area("Inventory"), Route("Inventory/SingleReceive/[action]")]
[Authorize(Policy = SingleReceiveService.Policy), AutoValidateAntiforgeryToken]
[SkipStatusCodePages, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed partial class SingleReceiveController(ApplicationDbContext db, SingleReceiveService service,
    IErrorLogService errors, IAuthorizationService authorization, ILogger<SingleReceiveController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct, bool existingSkuOnly = false)
    {
        if (existingSkuOnly && !(await authorization.AuthorizeAsync(User, InventoryAdminController.ReadPolicy)).Succeeded) return Forbid();
        ViewData["ExistingSkuOnly"] = existingSkuOnly;
        return View(new SingleReceivePageModel(
            await db.CommonCodes.AsNoTracking().Where(x => x.CodeType == InventoryCodes.ReceiptSourceCodeType && x.IsActive && InventoryCodes.BatchTypes.Contains(x.Code))
                .SingleOrDefaultAsync(x => x.Code == SingleReceiveService.DefaultSource, ct)));
    }

    [HttpGet]
    public Task<IActionResult> Selection(int id, bool product, CancellationToken ct) => RunAsync(async () =>
    {
        if (product)
        {
            var row = await service.ReceivableProducts.Where(x => x.Id == id).Select(x => new
            {
                x.Id, x.ProductCode, x.ProductName, categoryId = x.ProductCategoryId, category = x.ProductCategory.CategoryName,
                brand = x.ProductBrand == null ? null : x.ProductBrand.BrandName, unitId = x.BaseUnitId, unit = x.BaseUnit.UnitName,
                x.ModelNumber, x.Description, serialRequired = x.InternalProfile!.IsSerialManaged
            }).SingleOrDefaultAsync(ct);
            return row == null ? NotFound() : Json(row);
        }
        var sku = await service.ReceivableSkus.Where(x => x.Id == id).Select(x => new
        {
            x.Id, x.ProductId, x.Product.ProductCode, x.Product.ProductName, x.SkuCode, x.SkuName,
            brand = x.Product.ProductBrand == null ? null : x.Product.ProductBrand.BrandName,
            unitId = x.BaseUnitId, unit = x.BaseUnit.UnitName, serialRequired = x.Product.InternalProfile!.IsSerialManaged,
            x.Product.SpecificationSummary
        }).SingleOrDefaultAsync(ct);
        if (sku == null) return NotFound();
        var values = await db.ProductAttributeValues.AsNoTracking()
            .Where(x => x.ProductId == sku.ProductId && (x.ProductSkuId == null || x.ProductSkuId == id) && x.ProductAttribute.IsActive)
            .OrderBy(x => x.ProductAttribute.SortOrder).Select(x => new
            {
                x.ProductAttributeId, x.ProductSkuId, x.ProductAttribute.AttributeName, x.ValueText, x.ValueNumber, x.ValueBoolean, x.ValueDate
            }).ToListAsync(ct);
        var specs = values.GroupBy(x => x.ProductAttributeId).Select(g => g.OrderByDescending(x => x.ProductSkuId.HasValue).First())
            .Select(x => $"{x.AttributeName}：{x.ValueText ?? x.ValueNumber?.ToString("0.####") ?? (x.ValueBoolean is { } b ? (b ? "是" : "否") : x.ValueDate?.ToString("yyyy-MM-dd"))}");
        return Json(new { selection = sku, specifications = string.Join("、", specs), status = "啟用" });
    });

    [HttpPost]
    public Task<IActionResult> Post([FromBody] SingleReceiveService.Request input, CancellationToken ct) => PostCore(input, false, ct);

    [HttpPost, Authorize(Policy = InventoryAdminController.ReadPolicy)]
    public Task<IActionResult> PostExisting([FromBody] SingleReceiveService.Request input, CancellationToken ct) => PostCore(input, true, ct);

    private Task<IActionResult> PostCore(SingleReceiveService.Request input, bool existingSkuOnly, CancellationToken ct) => RunAsync(async () =>
    {
        if (input == null || input.Draft != null || input.SkuId is not > 0)
            return BadRequest(new { field = "Selection", message = "請選取既有品項。" });
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor == null || !(await authorization.AuthorizeAsync(User, SingleReceiveService.Policy)).Succeeded) return Forbid();
        var posted = await service.PostAsync(input, actor, ct);
        TempData["SingleReceiveSuccess"] = $"入庫成功：{posted.Code}";
        return Json(new { url = existingSkuOnly ? Url.Action("Index", "InventoryAdmin") : Url.Action("Details", "FormalReceive", new { area = "Inventory", id = posted.ReceiptId }) });
    });

    private static string UserTerminology(string message) => message.Replace("SKU", "品項")
        .Replace("ProductName", "物料名稱").Replace("ProductAlias", "物料別名").Replace("Attribute", "規格");

    private async Task<IActionResult> RunAsync(Func<Task<IActionResult>> action)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { field = "Selection", message = "資料格式無效，請檢查後重試。" });
        try { return await action(); }
        catch (ProductSkuValidationException ex) { return BadRequest(new { field = ex.Field, message = UserTerminology(ex.Message) }); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var sql = ex as SqlException ?? ex.InnerException as SqlException;
            var race = ex is DbUpdateConcurrencyException || sql?.Number is 1205 or 2601 or 2627;
            var trace = HttpContext.TraceIdentifier;
            var code = "SR-" + Guid.NewGuid().ToString("N");
            // The posting transaction has already been disposed. Do not flush tracked rolled-back entities to log an error.
            db.ChangeTracker.Clear();
            try
            {
                await errors.AddAsync(new ErrorLogCreateDto
                {
                    Source = "SingleReceive", ErrorType = ex.GetType().Name, Message = code, Exception = ex,
                    RequestPath = Request.Path, HttpMethod = Request.Method, TraceId = trace, Handled = true,
                    UserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                });
            }
            catch (Exception logError) { logger.LogError(logError, "Single receive error log failed {Code} {Trace}", code, trace); }
            return StatusCode(race ? 409 : 500, new { code, trace, retryReview = race,
                message = race ? $"資料已變動，請重新確認候選。參考代碼 {code}。" : $"資料未儲存，請稍後重試。參考代碼 {code}。" });
        }
    }
}

