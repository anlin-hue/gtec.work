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
    public class AssetInventoriesController : Controller
    {
        private readonly IAssetInventoryService _assetInventoryService;
        private readonly IAssetService _assetService;
        private readonly IGeneralAssetService _generalAssetService;

        public AssetInventoriesController(
            IAssetInventoryService assetInventoryService,
            IAssetService assetService,
            IGeneralAssetService generalAssetService)
        {
            _assetInventoryService = assetInventoryService;
            _assetService = assetService;
            _generalAssetService = generalAssetService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(AssetInventoryListFilterDto filter, CancellationToken cancellationToken)
        {
            var result = await _assetInventoryService.GetPagedListAsync(filter, cancellationToken);
            ViewBag.Filter = filter;
            return View(result);
        }

        [HttpGet]
        public async Task<IActionResult> Create(CancellationToken cancellationToken)
        {
            var options = await PopulateCreateOptionsAsync(cancellationToken);

            var model = new AssetInventoryCreateDto
            {
                AssetDomainCode = AssetDomainCodes.It,
                InventoryDate = DateTime.Today,
                ScopeType = AssetInventoryScopeCodes.All,
                CompanyId = options.Companies.FirstOrDefault(x => x.Code == AssetNumberingRules.DefaultCompanyCode)?.Id
                    ?? options.Companies.FirstOrDefault()?.Id
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(AssetInventoryCreateDto model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                await PopulateCreateOptionsAsync(cancellationToken);
                return View(model);
            }

            try
            {
                var id = await _assetInventoryService.CreateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "資產盤點作業已建立，盤點快照已依目前範圍產生。";
                return RedirectToAction(nameof(Details), new { id, key = "general_asset_02" });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateCreateOptionsAsync(cancellationToken);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var model = await _assetInventoryService.GetDetailsAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["AssetError"] = "找不到指定的資產盤點作業。";
                return RedirectToAction(nameof(Index), new { key = "general_asset_02" });
            }

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Check(int itemId, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _assetInventoryService.GetItemForEditAsync(itemId, cancellationToken);
                await PopulateCheckOptionsAsync(cancellationToken);
                return View(model);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Index), new { key = "general_asset_02" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Check(AssetInventoryItemEditDto model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                await PopulateCheckOptionsAsync(cancellationToken);
                return View(model);
            }

            try
            {
                await _assetInventoryService.UpdateItemAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "盤點結果已儲存。";
                return RedirectToAction(nameof(Details), null, new { id = model.AssetInventoryId, key = "general_asset_02" }, "asset-inventory-progress");
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateCheckOptionsAsync(cancellationToken);
                return View(model);
            }
        }

        [HttpGet]
        public async Task<IActionResult> Resolve(int itemId, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _assetInventoryService.GetForResolveAsync(itemId, cancellationToken);
                return View(model);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Index), new { key = "general_asset_02" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Resolve(AssetInventoryResolveDto model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                await _assetInventoryService.ResolveDifferenceAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "盤點差異已標記為處理完成。";
                return RedirectToAction(nameof(Details), null, new { id = model.AssetInventoryId, key = "general_asset_02" }, "asset-inventory-differences");
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                return View(model);
            }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Complete(int id, CancellationToken cancellationToken)
        {
            try
            {
                await _assetInventoryService.CompleteAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "資產盤點作業已結案。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Details), new { id, key = "general_asset_02" });
        }

        private async Task<AssetEditOptionsDto> PopulateCreateOptionsAsync(CancellationToken cancellationToken)
        {
            var itOptions = await _assetService.GetEditOptionsAsync(cancellationToken);
            var generalOptions = await _generalAssetService.GetEditOptionsAsync(cancellationToken);

            ViewBag.CompanyOptions = ToSelectList(itOptions.Companies, "請選擇所屬公司");
            ViewBag.ItAssetCategoryOptions = ToSelectList(itOptions.Categories, "請選擇電腦資產類別");
            ViewBag.GeneralAssetCategoryGroupOptions = ToNameSelectList(generalOptions.CategoryGroups, "請選擇總務資產群組");
            ViewBag.GeneralAssetCategoryItems = generalOptions.Categories;
            ViewBag.AssetLocationOptions = ToSelectList(itOptions.Locations, "請選擇所在地點");
            return itOptions;
        }

        private async Task PopulateCheckOptionsAsync(CancellationToken cancellationToken)
        {
            var options = await _assetService.GetEditOptionsAsync(cancellationToken);
            ViewBag.EmployeeOptions = ToSelectList(options.Employees, "請選擇實際使用人");
            ViewBag.AssetLocationOptions = ToSelectList(options.Locations, "請選擇實際所在地點");
        }

        private static List<SelectListItem> ToNameSelectList(IEnumerable<AssetLookupOptionDto> items, string emptyText)
        {
            var result = new List<SelectListItem>
            {
                new() { Value = string.Empty, Text = emptyText }
            };

            result.AddRange(items.Select(x => new SelectListItem
            {
                Value = x.Id.ToString(),
                Text = x.Name
            }));

            return result;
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

        private long? GetCurrentEmployeeId()
        {
            var raw = User.FindFirst("EmployeeID")?.Value
                      ?? User.FindFirst("EmployeeId")?.Value
                      ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            return long.TryParse(raw, out var employeeId) ? employeeId : null;
        }
    }
}
