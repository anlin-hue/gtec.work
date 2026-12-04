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
    public class GeneralAssetsController : Controller
    {
        private const string MenuKey = "general_asset_03";

        private readonly IGeneralAssetService _generalAssetService;
        private readonly IAssetService _assetService;
        private readonly IAssetFileService _assetFileService;
        private readonly IAssetMovementService _assetMovementService;
        private readonly IAssetMaintenanceService _assetMaintenanceService;
        private readonly IAssetLoanService _assetLoanService;
        private readonly IAssetDisposalService _assetDisposalService;

        public GeneralAssetsController(
            IGeneralAssetService generalAssetService,
            IAssetService assetService,
            IAssetFileService assetFileService,
            IAssetMovementService assetMovementService,
            IAssetMaintenanceService assetMaintenanceService,
            IAssetLoanService assetLoanService,
            IAssetDisposalService assetDisposalService)
        {
            _generalAssetService = generalAssetService;
            _assetService = assetService;
            _assetFileService = assetFileService;
            _assetMovementService = assetMovementService;
            _assetMaintenanceService = assetMaintenanceService;
            _assetLoanService = assetLoanService;
            _assetDisposalService = assetDisposalService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(AssetListFilterDto filter, CancellationToken cancellationToken)
        {
            var result = await _generalAssetService.GetPagedListAsync(filter, cancellationToken);
            var options = await _generalAssetService.GetEditOptionsAsync(cancellationToken);
            ViewBag.Filter = filter;
            PopulateOptions(options, includeEmpty: true);
            return View(result);
        }


        [HttpGet]
        public async Task<IActionResult> ProjectLookup(string? keyword, CancellationToken cancellationToken)
        {
            var items = await _assetService.SearchProjectLookupOptionsAsync(keyword, 20, cancellationToken);
            return Json(items.Select(x => new
            {
                id = x.Id,
                code = x.Code,
                text = x.Name,
                meta = string.IsNullOrWhiteSpace(x.SecondaryText)
                    ? "專案主檔"
                    : "專案主檔｜" + x.SecondaryText
            }));
        }

        [HttpGet]
        public async Task<IActionResult> CompanyLookup(string? keyword, CancellationToken cancellationToken)
        {
            var items = await _assetService.SearchCompanyLookupOptionsAsync(keyword, 20, cancellationToken);
            return Json(items.Select(x => new
            {
                id = x.Id,
                code = x.Code,
                text = x.Name,
                meta = string.IsNullOrWhiteSpace(x.SecondaryText)
                    ? "公司主檔"
                    : "公司主檔｜統編：" + x.SecondaryText
            }));
        }

        [HttpGet]
        public async Task<IActionResult> DepartmentLookup(string? keyword, int? companyId, CancellationToken cancellationToken)
        {
            var items = await _assetService.SearchDepartmentLookupOptionsAsync(keyword, companyId, 20, cancellationToken);
            return Json(items.Select(x => new
            {
                id = x.Id,
                code = x.Code,
                text = x.Name,
                meta = string.IsNullOrWhiteSpace(x.SecondaryText)
                    ? "部門主檔"
                    : "部門主檔｜成本中心：" + x.SecondaryText
            }));
        }

        [HttpGet]
        public async Task<IActionResult> EmployeeLookup(string? keyword, CancellationToken cancellationToken)
        {
            var items = await _assetService.SearchEmployeeLookupOptionsAsync(keyword, 20, cancellationToken);
            return Json(items.Select(x => new
            {
                id = x.Id,
                code = x.Code,
                text = x.Name,
                meta = string.IsNullOrWhiteSpace(x.SecondaryText)
                    ? "員工主檔"
                    : "員工主檔｜" + x.SecondaryText
            }));
        }

        [HttpGet]
        public async Task<IActionResult> VendorLookup(string? keyword, CancellationToken cancellationToken)
        {
            var items = await _assetService.SearchVendorLookupOptionsAsync(keyword, 20, cancellationToken);
            return Json(items.Select(x => new
            {
                id = x.Id,
                code = x.Code,
                text = x.Name,
                meta = string.IsNullOrWhiteSpace(x.SecondaryText)
                    ? "廠商主檔"
                    : "廠商主檔｜統編：" + x.SecondaryText
            }));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GenerateNumber(
            int? companyId,
            int? assetCategoryId,
            DateTime? purchaseDate,
            CancellationToken cancellationToken)
        {
            if (!companyId.HasValue || companyId.Value <= 0)
            {
                return BadRequest(new { message = "請先選擇所屬公司。" });
            }

            if (!assetCategoryId.HasValue || assetCategoryId.Value <= 0)
            {
                return BadRequest(new { message = "請先選擇資產類別。" });
            }

            try
            {
                var result = await _generalAssetService.GenerateNumberAsync(
                    companyId.Value,
                    assetCategoryId.Value,
                    purchaseDate,
                    cancellationToken);

                return Json(new
                {
                    assetNo = result.AssetNo,
                    computerName = (string?)null
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var dto = await _generalAssetService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["AssetError"] = "找不到指定的總務資產資料。";
                return RedirectToAction(nameof(Index), new { key = MenuKey });
            }

            ViewBag.AssetFiles = await _assetFileService.GetListByAssetIdAsync(id, cancellationToken);
            ViewBag.AssetMovements = await _assetMovementService.GetListByAssetIdAsync(id, cancellationToken);
            ViewBag.AssetMaintenances = await _assetMaintenanceService.GetListByAssetIdAsync(id, cancellationToken);
            ViewBag.AssetLoans = await _assetLoanService.GetListByAssetIdAsync(id, cancellationToken);
            ViewBag.AssetDisposals = await _assetDisposalService.GetListByAssetIdAsync(id, cancellationToken);
            return View(dto);
        }

        [HttpGet]
        public async Task<IActionResult> Create(CancellationToken cancellationToken)
        {
            var options = await _generalAssetService.GetEditOptionsAsync(cancellationToken);
            PopulateOptions(options);

            var defaultCategory = options.Categories.FirstOrDefault(x => x.Code == "OFFICE_DESK")
                                  ?? options.Categories.FirstOrDefault();
            var model = new AssetEditDto
            {
                IsActive = true,
                CompanyId = options.Companies.FirstOrDefault(x => x.Code == AssetNumberingRules.DefaultCompanyCode)?.Id
                    ?? options.Companies.FirstOrDefault()?.Id,
                AssetCategoryGroupId = defaultCategory?.ParentId
                    ?? options.CategoryGroups.FirstOrDefault()?.Id,
                AssetCategoryId = defaultCategory?.Id,
                AssetStatusId = options.Statuses.FirstOrDefault(x => x.Code == AssetStatusCodes.InUse)?.Id
                    ?? options.Statuses.FirstOrDefault()?.Id
            };

            return View(model);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> CopyCreate(int id, CancellationToken cancellationToken)
        {
            try
            {
                var source = await _generalAssetService.GetByIdAsync(id, cancellationToken);
                if (source == null)
                {
                    TempData["AssetError"] = "找不到指定的總務資產資料。";
                    return RedirectToAction(nameof(Index), new { key = MenuKey });
                }

                var model = await _generalAssetService.GetForCopyCreateAsync(id, cancellationToken);
                await PopulateOptionsAsync(cancellationToken);
                ApplyCopyCreateContext(source);
                return View("Create", model);
            }
            catch (KeyNotFoundException)
            {
                TempData["AssetError"] = "找不到指定的總務資產資料。";
                return RedirectToAction(nameof(Index), new { key = MenuKey });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            AssetEditDto input,
            int? copySourceId,
            CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                await PopulateOptionsAsync(cancellationToken);
                await RestoreCopyCreateContextAsync(copySourceId, cancellationToken);
                return View(input);
            }

            try
            {
                var id = await _generalAssetService.CreateAsync(input, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = copySourceId.HasValue
                    ? "總務資產資料複製新增成功。"
                    : "總務資產資料新增成功。";
                return RedirectToAction(nameof(Details), new { id, key = MenuKey });
            }
            catch (Exception ex)
            {
                AddAssetValidationError(ex);
                await PopulateOptionsAsync(cancellationToken);
                await RestoreCopyCreateContextAsync(copySourceId, cancellationToken);
                return View(input);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _generalAssetService.GetForEditAsync(id, cancellationToken);
                await PopulateOptionsAsync(cancellationToken);
                return View(model);
            }
            catch (KeyNotFoundException)
            {
                TempData["AssetError"] = "找不到指定的總務資產資料。";
                return RedirectToAction(nameof(Index), new { key = MenuKey });
            }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, AssetEditDto input, CancellationToken cancellationToken)
        {
            input.Id ??= id;
            if (input.Id != id)
            {
                return BadRequest();
            }

            if (!ModelState.IsValid)
            {
                await RestoreLockedEditFieldsAsync(input, id, cancellationToken);
                await PopulateOptionsAsync(cancellationToken);
                return View(input);
            }

            try
            {
                await _generalAssetService.UpdateAsync(input, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "總務資產資料更新成功。";
                return RedirectToAction(nameof(Details), new { id, key = MenuKey });
            }
            catch (Exception ex)
            {
                AddAssetValidationError(ex);
                await RestoreLockedEditFieldsAsync(input, id, cancellationToken);
                await PopulateOptionsAsync(cancellationToken);
                return View(input);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var dto = await _generalAssetService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["AssetError"] = "找不到指定的總務資產資料。";
                return RedirectToAction(nameof(Index), new { key = MenuKey });
            }

            return View(dto);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            try
            {
                await _generalAssetService.DeactivateAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "總務資產資料已封存。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { key = MenuKey });
        }

        private async Task RestoreCopyCreateContextAsync(int? copySourceId, CancellationToken cancellationToken)
        {
            if (!copySourceId.HasValue || copySourceId.Value <= 0)
            {
                return;
            }

            var source = await _generalAssetService.GetByIdAsync(copySourceId.Value, cancellationToken);
            if (source != null)
            {
                ApplyCopyCreateContext(source);
            }
        }

        private void ApplyCopyCreateContext(AssetDto source)
        {
            ViewData["AssetCopyMode"] = true;
            ViewData["AssetCopySourceId"] = source.Id;
            ViewData["AssetCopySourceLabel"] = string.IsNullOrWhiteSpace(source.AssetNo)
                ? source.AssetName
                : $"{source.AssetNo} {source.AssetName}";
        }

        private async Task RestoreLockedEditFieldsAsync(AssetEditDto model, int id, CancellationToken cancellationToken)
        {
            var current = await _generalAssetService.GetForEditAsync(id, cancellationToken);
            model.AssetStatusId = current.AssetStatusId;
            model.AssetLocationId = current.AssetLocationId;
            model.CompanyId = current.CompanyId;
            model.DepartmentId = current.DepartmentId;
            model.AssignedEmployeeId = current.AssignedEmployeeId;
            model.IsActive = current.IsActive;

            if (!string.IsNullOrWhiteSpace(current.AssetNo))
            {
                model.AssetCategoryGroupId = current.AssetCategoryGroupId;
                model.AssetCategoryId = current.AssetCategoryId;
                ModelState.Remove(nameof(AssetEditDto.AssetCategoryGroupId));
                ModelState.Remove(nameof(AssetEditDto.AssetCategoryId));
            }

            ModelState.Remove(nameof(AssetEditDto.AssetStatusId));
            ModelState.Remove(nameof(AssetEditDto.AssetLocationId));
            ModelState.Remove(nameof(AssetEditDto.CompanyId));
            ModelState.Remove(nameof(AssetEditDto.DepartmentId));
            ModelState.Remove(nameof(AssetEditDto.AssignedEmployeeId));
            ModelState.Remove(nameof(AssetEditDto.IsActive));
        }

        private async Task PopulateOptionsAsync(CancellationToken cancellationToken)
        {
            var options = await _generalAssetService.GetEditOptionsAsync(cancellationToken);
            PopulateOptions(options);
        }

        private void AddAssetValidationError(Exception exception)
        {
            var message = exception.GetBaseException().Message;
            if (message.Contains("UX_Asset_AssetNo", StringComparison.OrdinalIgnoreCase) ||
                message.Contains("duplicate key", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(nameof(AssetEditDto.AssetNo), "此財產編號已被其他資料使用，請重新取號。");
                return;
            }

            var fieldName = message switch
            {
                var x when x.Contains("必須選擇使用人", StringComparison.Ordinal) ||
                               x.Contains("不可指定使用人", StringComparison.Ordinal) ||
                               x.Contains("使用人不存在", StringComparison.Ordinal) => nameof(AssetEditDto.AssignedEmployeeId),
                var x when x.Contains("財產編號", StringComparison.Ordinal) => nameof(AssetEditDto.AssetNo),
                var x when x.Contains("資產名稱", StringComparison.Ordinal) || x.Contains("必要欄位", StringComparison.Ordinal) => nameof(AssetEditDto.AssetName),
                var x when x.Contains("資產群組", StringComparison.Ordinal) => nameof(AssetEditDto.AssetCategoryGroupId),
                var x when x.Contains("資產類別", StringComparison.Ordinal) => nameof(AssetEditDto.AssetCategoryId),
                var x when x.Contains("資產狀態", StringComparison.Ordinal) || x.Contains("初始狀態", StringComparison.Ordinal) => nameof(AssetEditDto.AssetStatusId),
                var x when x.Contains("所屬公司", StringComparison.Ordinal) || x.Contains("公司", StringComparison.Ordinal) => nameof(AssetEditDto.CompanyId),
                var x when x.Contains("保管部門", StringComparison.Ordinal) => nameof(AssetEditDto.DepartmentId),
                var x when x.Contains("使用人", StringComparison.Ordinal) => nameof(AssetEditDto.AssignedEmployeeId),
                var x when x.Contains("所在地點", StringComparison.Ordinal) => nameof(AssetEditDto.AssetLocationId),
                var x when x.Contains("專案", StringComparison.Ordinal) => nameof(AssetEditDto.ProjectId),
                var x when x.Contains("廠商", StringComparison.Ordinal) => nameof(AssetEditDto.VendorId),
                _ => string.Empty
            };

            if (string.IsNullOrEmpty(fieldName))
            {
                this.AddFormError(exception);
                return;
            }

            ModelState.AddModelError(fieldName, message);
        }

        private void PopulateOptions(AssetEditOptionsDto options, bool includeEmpty = false)
        {
            ViewBag.CompanyOptions = ToSelectList(options.Companies, includeEmpty ? "全部公司" : "請選擇公司");
            ViewBag.ProjectOptions = ToSelectList(options.Projects, includeEmpty ? "全部專案" : "請選擇專案");
            ViewBag.DepartmentOptions = ToSelectList(options.Departments, includeEmpty ? "全部部門" : "請選擇部門");
            ViewBag.EmployeeOptions = ToSelectList(options.Employees, includeEmpty ? "全部使用人" : "請選擇使用人");
            ViewBag.VendorOptions = ToSelectList(options.Vendors, "請選擇購買廠商");
            ViewBag.AssetCategoryGroupOptions = ToNameSelectList(
                options.CategoryGroups,
                includeEmpty ? "全部群組" : "請選擇資產群組");
            ViewBag.AssetCategoryItems = options.Categories;
            ViewBag.AssetCategoryOptions = ToNameSelectList(
                options.Categories,
                includeEmpty ? "全部類別" : "請選擇資產類別");
            ViewBag.AssetInitialStatusOptions = ToSelectList(
                options.Statuses.Where(x => x.Code is AssetStatusCodes.InUse or AssetStatusCodes.Spare),
                "請選擇資產狀態");
            ViewBag.AssetInUseStatusId = options.Statuses.FirstOrDefault(x => x.Code == AssetStatusCodes.InUse)?.Id.ToString() ?? string.Empty;
            ViewBag.AssetSpareStatusId = options.Statuses.FirstOrDefault(x => x.Code == AssetStatusCodes.Spare)?.Id.ToString() ?? string.Empty;
            ViewBag.AssetStatusOptions = ToSelectList(options.Statuses, includeEmpty ? "全部狀態" : "請選擇資產狀態");
            ViewBag.AssetLocationOptions = ToSelectList(options.Locations, includeEmpty ? "全部地點" : "請選擇所在地點");
        }

        private static List<SelectListItem> ToNameSelectList(
            IEnumerable<AssetLookupOptionDto> items,
            string emptyText)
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
