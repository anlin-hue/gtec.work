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
    public class AssetMaintenancesController : Controller
    {
        private const string ItMenuKey = "general_asset_01";
        private const string GeneralMenuKey = "general_asset_03";
        private const string DashboardMenuKey = "general_asset_00";

        private readonly IAssetMaintenanceService _assetMaintenanceService;
        private readonly IAssetService _assetService;
        private readonly IGeneralAssetService _generalAssetService;

        public AssetMaintenancesController(
            IAssetMaintenanceService assetMaintenanceService,
            IAssetService assetService,
            IGeneralAssetService generalAssetService)
        {
            _assetMaintenanceService = assetMaintenanceService;
            _assetService = assetService;
            _generalAssetService = generalAssetService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            [FromQuery] AssetMaintenanceListFilterDto filter,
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

            var result = await _assetMaintenanceService.GetPagedListAsync(filter, cancellationToken);
            ViewBag.Filter = filter;
            ViewBag.RequestKey = ResolveRequestKey(key, filter.AssetDomainCode);
            return View(result);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, string? key, CancellationToken cancellationToken)
        {
            var item = await _assetMaintenanceService.GetDetailsAsync(id, cancellationToken);
            if (item == null)
            {
                TempData["AssetError"] = "找不到指定的維修單。";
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
                var model = await _assetMaintenanceService.GetForCreateAsync(assetId, cancellationToken);
                await PopulateFormViewDataAsync(asset, key, cancellationToken);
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
            AssetMaintenanceCreateDto model,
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
                await PopulateFormViewDataAsync(asset, key, cancellationToken);
                return View(model);
            }

            try
            {
                var id = await _assetMaintenanceService.CreateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "報修單已建立，資產狀態尚未變更；開始維修時才會正式建立送修異動。";
                return RedirectToAction(nameof(Details), new { id, key = ResolveDomainRoute(asset.AssetDomainCode).MenuKey });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateFormViewDataAsync(asset, key, cancellationToken);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Start(int id, string? key, CancellationToken cancellationToken)
        {
            try
            {
                var details = await RequireDetailsAsync(id, cancellationToken);
                var model = await _assetMaintenanceService.GetForStartAsync(id, cancellationToken);
                await PopulateProcessViewDataAsync(details, key, true, cancellationToken);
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
        public async Task<IActionResult> Start(
            AssetMaintenanceStartDto model,
            string? key,
            CancellationToken cancellationToken)
        {
            var details = await _assetMaintenanceService.GetDetailsAsync(model.Id, cancellationToken);
            if (details == null)
            {
                TempData["AssetError"] = "找不到指定的維修單。";
                return RedirectToAction(nameof(Index), new { key = ResolveRequestKey(key, null) });
            }

            if (!ModelState.IsValid)
            {
                await PopulateProcessViewDataAsync(details, key, true, cancellationToken);
                return View(model);
            }

            try
            {
                await _assetMaintenanceService.StartAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "已開始維修，並同步建立送修異動；資產狀態已更新為維修中。";
                return RedirectToAction(nameof(Details), new { id = model.Id, key = ResolveDomainRoute(details.AssetDomainCode).MenuKey });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                details = await RequireDetailsAsync(model.Id, cancellationToken);
                await PopulateProcessViewDataAsync(details, key, true, cancellationToken);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Complete(int id, string? key, CancellationToken cancellationToken)
        {
            try
            {
                var details = await RequireDetailsAsync(id, cancellationToken);
                var model = await _assetMaintenanceService.GetForCompleteAsync(id, cancellationToken);
                await PopulateProcessViewDataAsync(details, key, false, cancellationToken);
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
        public async Task<IActionResult> Complete(
            AssetMaintenanceCompleteDto model,
            string? key,
            CancellationToken cancellationToken)
        {
            var details = await _assetMaintenanceService.GetDetailsAsync(model.Id, cancellationToken);
            if (details == null)
            {
                TempData["AssetError"] = "找不到指定的維修單。";
                return RedirectToAction(nameof(Index), new { key = ResolveRequestKey(key, null) });
            }

            if (!ModelState.IsValid)
            {
                await PopulateProcessViewDataAsync(details, key, false, cancellationToken);
                return View(model);
            }

            try
            {
                await _assetMaintenanceService.CompleteAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "維修已完成，並同步建立維修完成異動；資產狀態已回復至使用中或備用。";
                return RedirectToAction(nameof(Details), new { id = model.Id, key = ResolveDomainRoute(details.AssetDomainCode).MenuKey });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                details = await RequireDetailsAsync(model.Id, cancellationToken);
                await PopulateProcessViewDataAsync(details, key, false, cancellationToken);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Cancel(int id, string? key, CancellationToken cancellationToken)
        {
            try
            {
                var details = await RequireDetailsAsync(id, cancellationToken);
                var model = await _assetMaintenanceService.GetForCancelAsync(id, cancellationToken);
                PopulateRoute(details.AssetDomainCode, key);
                ViewBag.Maintenance = details;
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
            AssetMaintenanceCancelDto model,
            string? key,
            CancellationToken cancellationToken)
        {
            var details = await _assetMaintenanceService.GetDetailsAsync(model.Id, cancellationToken);
            if (details == null)
            {
                TempData["AssetError"] = "找不到指定的維修單。";
                return RedirectToAction(nameof(Index), new { key = ResolveRequestKey(key, null) });
            }

            if (!ModelState.IsValid)
            {
                PopulateRoute(details.AssetDomainCode, key);
                ViewBag.Maintenance = details;
                return View(model);
            }

            try
            {
                await _assetMaintenanceService.CancelAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "報修單已取消；因尚未開始維修，資產狀態沒有變更。";
                return RedirectToAction(nameof(Details), new { id = model.Id, key = ResolveDomainRoute(details.AssetDomainCode).MenuKey });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                details = await RequireDetailsAsync(model.Id, cancellationToken);
                PopulateRoute(details.AssetDomainCode, key);
                ViewBag.Maintenance = details;
                return View(model);
            }
        }

        private async Task PopulateFormViewDataAsync(
            AssetDto asset,
            string? key,
            CancellationToken cancellationToken)
        {
            PopulateRoute(asset.AssetDomainCode, key);
            ViewBag.Asset = asset;
            ViewBag.VendorOptions = ToSelectList(await _assetMaintenanceService.GetVendorOptionsAsync(cancellationToken), "請選擇維修廠商");
        }

        private async Task PopulateProcessViewDataAsync(
            AssetMaintenanceDetailsDto details,
            string? key,
            bool includeVendors,
            CancellationToken cancellationToken)
        {
            PopulateRoute(details.AssetDomainCode, key);
            ViewBag.Maintenance = details;
            if (includeVendors)
            {
                ViewBag.VendorOptions = ToSelectList(await _assetMaintenanceService.GetVendorOptionsAsync(cancellationToken), "請選擇維修廠商");
            }
        }

        private void PopulateRoute(string assetDomainCode, string? key)
        {
            var route = ResolveDomainRoute(assetDomainCode);
            ViewBag.AssetControllerName = route.ControllerName;
            ViewBag.AssetMenuKey = route.MenuKey;
            ViewBag.RequestKey = ResolveRequestKey(key, assetDomainCode);
            ViewBag.AssetListTitle = route.ListTitle;
        }

        private async Task<AssetMaintenanceDetailsDto> RequireDetailsAsync(int id, CancellationToken cancellationToken)
            => await _assetMaintenanceService.GetDetailsAsync(id, cancellationToken)
               ?? throw new KeyNotFoundException("找不到指定的維修單。");

        private async Task<AssetDto?> GetAssetAsync(int assetId, CancellationToken cancellationToken)
            => await _assetService.GetByIdAsync(assetId, cancellationToken)
               ?? await _generalAssetService.GetByIdAsync(assetId, cancellationToken);

        private IActionResult RedirectToAssetDetails(int assetId, string? key)
        {
            var route = string.Equals(key, GeneralMenuKey, StringComparison.OrdinalIgnoreCase)
                ? ResolveDomainRoute(AssetDomainCodes.General)
                : ResolveDomainRoute(AssetDomainCodes.It);
            return RedirectToAction("Details", route.ControllerName, new { area = "GeneralAssets", id = assetId, key = route.MenuKey });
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

        private static IEnumerable<SelectListItem> ToSelectList(IEnumerable<AssetLookupOptionDto> items, string placeholder)
        {
            yield return new SelectListItem(placeholder, string.Empty);
            foreach (var item in items)
            {
                yield return new SelectListItem(item.Name, item.Id.ToString());
            }
        }

        private sealed record AssetDomainRoute(string ControllerName, string MenuKey, string ListTitle);
    }
}
