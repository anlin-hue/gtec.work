using System.Security.Claims;
using GTec.Application.GeneralAssets;
using GTec.Application.GeneralAssets.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace GTec.Procurix.Web.Areas.GeneralAssets.Controllers
{
    [Area("GeneralAssets")]
    [Authorize(Policy = "GeneralAssets.Assets.View")]
    //[Authorize]
    [Route("GeneralAssets/[controller]/[action]")]
    public class AssetDisposalsController : Controller
    {
        private const string ItMenuKey = "general_asset_01";
        private const string GeneralMenuKey = "general_asset_03";
        private const string DashboardMenuKey = "general_asset_00";

        private readonly IAssetDisposalService _assetDisposalService;
        private readonly IAssetService _assetService;
        private readonly IGeneralAssetService _generalAssetService;

        public AssetDisposalsController(
            IAssetDisposalService assetDisposalService,
            IAssetService assetService,
            IGeneralAssetService generalAssetService)
        {
            _assetDisposalService = assetDisposalService;
            _assetService = assetService;
            _generalAssetService = generalAssetService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            [FromQuery] AssetDisposalListFilterDto filter,
            string? key,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(filter.AssetDomainCode))
            {
                if (string.Equals(key, ItMenuKey, StringComparison.OrdinalIgnoreCase))
                {
                    filter.AssetDomainCode = AssetDomainCodes.It;
                }
                else if (string.Equals(key, GeneralMenuKey, StringComparison.OrdinalIgnoreCase))
                {
                    filter.AssetDomainCode = AssetDomainCodes.General;
                }
            }

            var result = await _assetDisposalService.GetPagedListAsync(filter, cancellationToken);
            ViewBag.Filter = filter;
            ViewBag.RequestKey = ResolveRequestKey(key, filter.AssetDomainCode);
            return View(result);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, string? key, CancellationToken cancellationToken)
        {
            var item = await _assetDisposalService.GetDetailsAsync(id, cancellationToken);
            if (item == null)
            {
                TempData["AssetError"] = "找不到指定的報廢申請。";
                return RedirectToAction(nameof(Index), new { key = ResolveRequestKey(key, null) });
            }

            PopulateRoute(item.AssetDomainCode, key);
            return View(item);
        }

        [HttpGet]
        public async Task<IActionResult> Create(int assetId, string? key, CancellationToken cancellationToken)
        {
            try
            {
                var asset = await GetAssetAsync(assetId, cancellationToken)
                    ?? throw new KeyNotFoundException("找不到指定的資產資料。");
                var model = await _assetDisposalService.GetForCreateAsync(assetId, cancellationToken);
                await PopulateCreateViewDataAsync(asset, model.VendorId, key, cancellationToken);
                return View(model);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAssetDetails(assetId, key);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            AssetDisposalCreateDto model,
            string? key,
            CancellationToken cancellationToken)
        {
            var asset = await GetAssetAsync(model.AssetId, cancellationToken);
            if (asset == null)
            {
                TempData["AssetError"] = "找不到指定的資產資料。";
                return RedirectToAction(nameof(Index), new { key = ResolveRequestKey(key, null) });
            }

            if (!ModelState.IsValid)
            {
                await PopulateCreateViewDataAsync(asset, model.VendorId, key, cancellationToken);
                return View(model);
            }

            try
            {
                var id = await _assetDisposalService.CreateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "報廢申請已建立；確認報廢前資產狀態不會變更。";
                return RedirectToAction(nameof(Details), new { id, key = ResolveDomainRoute(asset.AssetDomainCode).MenuKey });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateCreateViewDataAsync(asset, model.VendorId, key, cancellationToken);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Confirm(int id, string? key, CancellationToken cancellationToken)
        {
            try
            {
                var details = await RequireDetailsAsync(id, cancellationToken);
                var model = await _assetDisposalService.GetForConfirmAsync(id, cancellationToken);
                PopulateRoute(details.AssetDomainCode, key);
                ViewBag.Disposal = details;
                return View(model);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Details), new { id, key = ResolveRequestKey(key, null) });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Confirm(
            AssetDisposalConfirmDto model,
            string? key,
            CancellationToken cancellationToken)
        {
            var details = await _assetDisposalService.GetDetailsAsync(model.Id, cancellationToken);
            if (details == null)
            {
                TempData["AssetError"] = "找不到指定的報廢申請。";
                return RedirectToAction(nameof(Index), new { key = ResolveRequestKey(key, null) });
            }

            if (!ModelState.IsValid)
            {
                PopulateRoute(details.AssetDomainCode, key);
                ViewBag.Disposal = details;
                return View(model);
            }

            try
            {
                await _assetDisposalService.ConfirmAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "資產報廢已完成，並同步建立正式生命周期異動紀錄。";
                return RedirectToAction(nameof(Details), new { id = model.Id, key = ResolveDomainRoute(details.AssetDomainCode).MenuKey });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                details = await RequireDetailsAsync(model.Id, cancellationToken);
                PopulateRoute(details.AssetDomainCode, key);
                ViewBag.Disposal = details;
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Cancel(int id, string? key, CancellationToken cancellationToken)
        {
            try
            {
                var details = await RequireDetailsAsync(id, cancellationToken);
                var model = await _assetDisposalService.GetForCancelAsync(id, cancellationToken);
                PopulateRoute(details.AssetDomainCode, key);
                ViewBag.Disposal = details;
                return View(model);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Details), new { id, key = ResolveRequestKey(key, null) });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(
            AssetDisposalCancelDto model,
            string? key,
            CancellationToken cancellationToken)
        {
            var details = await _assetDisposalService.GetDetailsAsync(model.Id, cancellationToken);
            if (details == null)
            {
                TempData["AssetError"] = "找不到指定的報廢申請。";
                return RedirectToAction(nameof(Index), new { key = ResolveRequestKey(key, null) });
            }

            if (!ModelState.IsValid)
            {
                PopulateRoute(details.AssetDomainCode, key);
                ViewBag.Disposal = details;
                return View(model);
            }

            try
            {
                await _assetDisposalService.CancelAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "報廢申請已取消；資產狀態未變更。";
                return RedirectToAction(nameof(Details), new { id = model.Id, key = ResolveDomainRoute(details.AssetDomainCode).MenuKey });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                details = await RequireDetailsAsync(model.Id, cancellationToken);
                PopulateRoute(details.AssetDomainCode, key);
                ViewBag.Disposal = details;
                return View(model);
            }
        }

        private async Task PopulateCreateViewDataAsync(
            AssetDto asset,
            int? vendorId,
            string? key,
            CancellationToken cancellationToken)
        {
            PopulateRoute(asset.AssetDomainCode, key);
            ViewBag.Asset = asset;
            ViewBag.VendorOptions = ToSelectList(await _assetDisposalService.GetVendorOptionsAsync(cancellationToken), "請選擇回收／處理廠商");
        }

        private void PopulateRoute(string assetDomainCode, string? key)
        {
            var route = ResolveDomainRoute(assetDomainCode);
            ViewBag.AssetControllerName = route.ControllerName;
            ViewBag.AssetMenuKey = route.MenuKey;
            ViewBag.RequestKey = ResolveRequestKey(key, assetDomainCode);
            ViewBag.AssetListTitle = route.ListTitle;
        }

        private async Task<AssetDisposalDetailsDto> RequireDetailsAsync(int id, CancellationToken cancellationToken)
            => await _assetDisposalService.GetDetailsAsync(id, cancellationToken)
               ?? throw new KeyNotFoundException("找不到指定的報廢申請。");

        private async Task<AssetDto?> GetAssetAsync(int assetId, CancellationToken cancellationToken)
            => await _assetService.GetByIdAsync(assetId, cancellationToken)
               ?? await _generalAssetService.GetByIdAsync(assetId, cancellationToken);

        private IActionResult RedirectToAssetDetails(int assetId, string? key)
        {
            var route = string.Equals(key, GeneralMenuKey, StringComparison.OrdinalIgnoreCase)
                ? ResolveDomainRoute(AssetDomainCodes.General)
                : ResolveDomainRoute(AssetDomainCodes.It);
            return RedirectToAction("Details", route.ControllerName, new { area = "GeneralAssets", id = assetId, key = route.MenuKey }, "asset-detail-disposal-card");
        }

        private static AssetDomainRoute ResolveDomainRoute(string assetDomainCode)
            => string.Equals(assetDomainCode, AssetDomainCodes.General, StringComparison.OrdinalIgnoreCase)
                ? new AssetDomainRoute("GeneralAssets", GeneralMenuKey, "總務資產清單")
                : new AssetDomainRoute("Assets", ItMenuKey, "電腦資產清單");

        private static string ResolveRequestKey(string? key, string? assetDomainCode)
        {
            if (string.Equals(key, GeneralMenuKey, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(assetDomainCode, AssetDomainCodes.General, StringComparison.OrdinalIgnoreCase))
            {
                return GeneralMenuKey;
            }

            if (string.Equals(key, ItMenuKey, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(assetDomainCode, AssetDomainCodes.It, StringComparison.OrdinalIgnoreCase))
            {
                return ItMenuKey;
            }

            return DashboardMenuKey;
        }

        private long? GetCurrentEmployeeId()
        {
            var raw = User.FindFirst("EmployeeID")?.Value
                      ?? User.FindFirst("EmployeeId")?.Value
                      ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return long.TryParse(raw, out var id) ? id : null;
        }

        private static List<SelectListItem> ToSelectList(IEnumerable<AssetLookupOptionDto> items, string emptyText)
        {
            var result = new List<SelectListItem>
            {
                new() { Value = string.Empty, Text = emptyText }
            };

            result.AddRange(items.Select(x => new SelectListItem
            {
                Value = x.Id.ToString(),
                Text = string.IsNullOrWhiteSpace(x.Code) ? x.Name : $"{x.Code} - {x.Name}"
            }));
            return result;
        }

        private sealed record AssetDomainRoute(string ControllerName, string MenuKey, string ListTitle);
    }
}
