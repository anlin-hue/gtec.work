using System.Security.Claims;
using GTec.Application.GeneralAssets;
using GTec.Application.GeneralAssets.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.GeneralAssets.Controllers
{
    [Area("GeneralAssets")]
    [Authorize(Policy = "GeneralAssets.Assets.View")]
    //[Authorize]
    [Route("GeneralAssets/[controller]/[action]")]
    public class AssetLoansController : Controller
    {
        private const string ItMenuKey = "general_asset_01";
        private const string GeneralMenuKey = "general_asset_03";
        private const string DashboardMenuKey = "general_asset_00";

        private readonly IAssetLoanService _assetLoanService;
        private readonly IAssetService _assetService;
        private readonly IGeneralAssetService _generalAssetService;

        public AssetLoansController(
            IAssetLoanService assetLoanService,
            IAssetService assetService,
            IGeneralAssetService generalAssetService)
        {
            _assetLoanService = assetLoanService;
            _assetService = assetService;
            _generalAssetService = generalAssetService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            [FromQuery] AssetLoanListFilterDto filter,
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

            var result = await _assetLoanService.GetPagedListAsync(filter, cancellationToken);
            ViewBag.Filter = filter;
            ViewBag.RequestKey = ResolveRequestKey(key, filter.AssetDomainCode);
            return View(result);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, string? key, CancellationToken cancellationToken)
        {
            var item = await _assetLoanService.GetDetailsAsync(id, cancellationToken);
            if (item == null)
            {
                TempData["AssetError"] = "找不到指定的借用單。";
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
                var model = await _assetLoanService.GetForCreateAsync(assetId, cancellationToken);
                await PopulateCreateViewDataAsync(asset, model.BorrowerEmployeeId, key, cancellationToken);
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
            AssetLoanCreateDto model,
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
                await PopulateCreateViewDataAsync(asset, model.BorrowerEmployeeId, key, cancellationToken);
                return View(model);
            }

            try
            {
                var id = await _assetLoanService.CreateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "資產已借出，並同步建立領用異動；資產狀態已更新為使用中。";
                return RedirectToAction(nameof(Details), new { id, key = ResolveDomainRoute(asset.AssetDomainCode).MenuKey });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateCreateViewDataAsync(asset, model.BorrowerEmployeeId, key, cancellationToken);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Return(int id, string? key, CancellationToken cancellationToken)
        {
            try
            {
                var details = await RequireDetailsAsync(id, cancellationToken);
                var model = await _assetLoanService.GetForReturnAsync(id, cancellationToken);
                PopulateRoute(details.AssetDomainCode, key);
                ViewBag.Loan = details;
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
        public async Task<IActionResult> Return(
            AssetLoanReturnDto model,
            string? key,
            CancellationToken cancellationToken)
        {
            var details = await _assetLoanService.GetDetailsAsync(model.Id, cancellationToken);
            if (details == null)
            {
                TempData["AssetError"] = "找不到指定的借用單。";
                return RedirectToAction(nameof(Index), new { key = ResolveRequestKey(key, null) });
            }

            if (!ModelState.IsValid)
            {
                PopulateRoute(details.AssetDomainCode, key);
                ViewBag.Loan = details;
                return View(model);
            }

            try
            {
                await _assetLoanService.ReturnAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "資產已歸還，並同步建立歸還異動；資產狀態已更新為備用。";
                return RedirectToAction(nameof(Details), new { id = model.Id, key = ResolveDomainRoute(details.AssetDomainCode).MenuKey });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                details = await RequireDetailsAsync(model.Id, cancellationToken);
                PopulateRoute(details.AssetDomainCode, key);
                ViewBag.Loan = details;
                return View(model);
            }
        }

        private async Task PopulateCreateViewDataAsync(
            AssetDto asset,
            int? borrowerEmployeeId,
            string? key,
            CancellationToken cancellationToken)
        {
            PopulateRoute(asset.AssetDomainCode, key);
            ViewBag.Asset = asset;
            ViewBag.BorrowerText = string.Empty;

            if (borrowerEmployeeId.HasValue)
            {
                var employee = await _assetLoanService.GetEmployeeOptionAsync(borrowerEmployeeId.Value, cancellationToken);
                if (employee != null)
                {
                    ViewBag.BorrowerText = string.IsNullOrWhiteSpace(employee.Code)
                        ? employee.Name
                        : $"{employee.Code} {employee.Name}";
                }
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

        private async Task<AssetLoanDetailsDto> RequireDetailsAsync(int id, CancellationToken cancellationToken)
            => await _assetLoanService.GetDetailsAsync(id, cancellationToken)
               ?? throw new KeyNotFoundException("找不到指定的借用單。");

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

        private sealed record AssetDomainRoute(string ControllerName, string MenuKey, string ListTitle);
    }
}
