using GTec.Procurix.Web.Areas.Inventory.Models;
using System.Security.Claims;
using GTec.Application.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace GTec.Procurix.Web.Areas.Inventory.Controllers;

[Area("Inventory"),Authorize(Policy="Inventory.Foundation.Manage"),Route("Inventory/MaterialReview/[action]")]
public sealed class MaterialReviewController(IMaterialReviewService service,IAuthorizationService authorization,ILogger<MaterialReviewController> logger):Controller
{
    public const string IndexRoute = "Inventory.MaterialReview.Index";
    private string UserId=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new InvalidOperationException("請重新登入。");
    private string Error(Exception ex)
    {
        logger.LogWarning(ex,"Material review failed for {UserId}",User.FindFirstValue(ClaimTypes.NameIdentifier));
        return OpeningPresentation.Error(ex,"物料整理未完成，請重新開啟比較頁面；詳細原因已記錄供管理員查詢。");
    }
    private IActionResult Back(MaterialReviewContext context)=>RedirectToAction(nameof(Review),
        new{context.Kind,context.Id,context.RowNumber,context.Token,context.BatchPage,context.BatchPageSize,context.BatchFilter});
    [HttpGet("/Inventory/MaterialReview/Index", Name = IndexRoute)]
    public async Task<IActionResult> Index([FromServices] ApplicationDbContext db, string? keyword, int page = 1,
        bool onlySuspected = false, int? batchId = null, int? batchPage = null, int? batchPageSize = null,
        string? batchFilter = null, int? batchItemId = null, CancellationToken ct = default)
    {
        ViewBag.CanEditMaster = (await authorization.AuthorizeAsync(User, null, "Product.Products.Edit")).Succeeded;
        ViewBag.OnlySuspected = onlySuspected;
        if (batchId is > 0 && await db.OpeningBalanceBatches.AsNoTracking().AnyAsync(b => b.Id == batchId, ct))
        {
            batchPage = batchPage is > 1 ? batchPage : null;
            batchPageSize = batchPageSize is 10 or 20 or 50 or 100 ? batchPageSize : null;
            batchFilter = batchFilter is "errors" or "pending" ? batchFilter : null;
            if (batchItemId.HasValue && !await db.OpeningBalanceItems.AsNoTracking()
                .AnyAsync(i => i.Id == batchItemId && i.OpeningBalanceBatchId == batchId, ct))
                batchItemId = null;

            var returnUrl = Url.Action("Details", "OpeningBalances", new
            {
                area = "Inventory", id = batchId, pageIndex = batchPage, pageSize = batchPageSize,
                itemFilter = batchFilter, itemId = batchItemId
            }, protocol: null, host: null, fragment: "inventory-detail-card");
            if (Url.IsLocalUrl(returnUrl))
            {
                ViewData["MaterialBatchReturnUrl"] = returnUrl;
                ViewData["MaterialBatchContext"] = new Dictionary<string, string?>
                {
                    ["batchId"] = batchId.Value.ToString(),
                    ["batchPage"] = batchPage?.ToString(),
                    ["batchPageSize"] = batchPageSize?.ToString(),
                    ["batchFilter"] = batchFilter,
                    ["batchItemId"] = batchItemId?.ToString()
                };
            }
        }
        return View(await service.ListAsync(keyword, page, onlySuspected, ct));
    }
    [HttpGet]public async Task<IActionResult> Review(MaterialReviewContext context,string? search,CancellationToken ct=default)
    {
        try
        {
            ViewBag.Search=search;ViewBag.CanEditMaster=(await authorization.AuthorizeAsync(User,null,"Product.Products.Edit")).Succeeded;
            return View(await service.ReviewAsync(context,UserId,search,ct));
        }
        catch(Exception ex) when(ex is not OperationCanceledException){TempData["MaterialError"]=Error(ex);return RedirectToAction(nameof(Index));}
    }
    [HttpPost,ValidateAntiForgeryToken]public async Task<IActionResult> Decide(MaterialReviewContext context,string version,string decision,int? targetSkuId,string targetHash,bool saveAlias,bool confirmed,CancellationToken ct)
    {
        if((context.Kind=="Master"||saveAlias)&&!(await authorization.AuthorizeAsync(User,null,"Product.Products.Edit")).Succeeded)return Forbid();
        try
        {
            if(!ModelState.IsValid||!confirmed)throw new InvalidOperationException("請明確確認人工判斷，並選擇對應主檔。");
            if(await service.IsTerminalBatchSourceAsync(context,ct))return Conflict("已終結批次僅供查閱，不能新增或修改物料判斷。");
            await service.DecideAsync(context,version,decision,targetSkuId,targetHash,saveAlias,UserId,ct);
            TempData["MaterialSuccess"]="人工判斷已保存。Draft 替換需重新檢查；Posted 僅留紀錄。未合併主檔或修改歷史庫存。";
        }
        catch(Exception ex) when(ex is not OperationCanceledException){TempData["MaterialError"]=Error(ex);}
        return Back(context);
    }
    [HttpPost,ValidateAntiForgeryToken]public async Task<IActionResult> Cleanup(MaterialReviewContext context,string version,bool confirmed,CancellationToken ct)
    {
        if(context.Kind=="Master"&&!(await authorization.AuthorizeAsync(User,null,"Product.Products.Edit")).Succeeded)return Forbid();
        try
        {
            if(!ModelState.IsValid)throw new InvalidOperationException("清理請求格式無效。");
            if(await service.IsTerminalBatchSourceAsync(context,ct))return Conflict("已終結批次僅供查閱，不能修改物料資料。");
            await service.CleanupAsync(context,version,confirmed,UserId,ct);TempData["MaterialSuccess"]="已套用畫面預覽的基本格式清理，請重新檢查來源／Draft。";
        }
        catch(Exception ex) when(ex is not OperationCanceledException){TempData["MaterialError"]=Error(ex);}
        return Back(context);
    }
    [HttpGet]public async Task<IActionResult> Aliases(int page=1,CancellationToken ct=default)
    {
        ViewBag.CanEditMaster=(await authorization.AuthorizeAsync(User,null,"Product.Products.Edit")).Succeeded;ViewBag.Page=Math.Max(1,page);return View(await service.AliasesAsync(page,ct));
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy="Product.Products.Edit")]
    public async Task<IActionResult> AliasState(int id,string version,bool active,bool confirmed,CancellationToken ct)
    {
        try
        {
            if(!confirmed||!ModelState.IsValid)throw new InvalidOperationException("請確認 Alias 狀態調整。");
            await service.SetAliasActiveAsync(id,version,active,UserId,ct);TempData["MaterialSuccess"]="Alias 狀態已更新，不影響已建立明細或歷史庫存。";
        }
        catch(Exception ex) when(ex is not OperationCanceledException){TempData["MaterialError"]=Error(ex);}
        return RedirectToAction(nameof(Aliases));
    }
}
