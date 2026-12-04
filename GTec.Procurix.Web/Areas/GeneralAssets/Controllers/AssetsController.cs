using System.Security.Claims;
using System.Globalization;
using GTec.Application.GeneralAssets;
using GTec.Application.GeneralAssets.Dtos;
using GTec.Procurix.Web.Infrastructure.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace GTec.Procurix.Web.Areas.GeneralAssets.Controllers
{
    [Area("GeneralAssets")]
    [Authorize(Policy = "GeneralAssets.Assets.View")]
    //[Authorize]
    [Route("GeneralAssets/[controller]/[action]")]
    public class AssetsController : Controller
    {
        private readonly IAssetService _assetService;
        private readonly IAssetFileService _assetFileService;
        private readonly IAssetMovementService _assetMovementService;
        private readonly IAssetMaintenanceService _assetMaintenanceService;
        private readonly IAssetLoanService _assetLoanService;
        private readonly IAssetDisposalService _assetDisposalService;

        public AssetsController(
            IAssetService assetService,
            IAssetFileService assetFileService,
            IAssetMovementService assetMovementService,
            IAssetMaintenanceService assetMaintenanceService,
            IAssetLoanService assetLoanService,
            IAssetDisposalService assetDisposalService)
        {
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
            var result = await _assetService.GetPagedListAsync(filter, cancellationToken);
            var options = await _assetService.GetEditOptionsAsync(cancellationToken);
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
                var result = await _assetService.GenerateNumberAsync(
                    companyId.Value,
                    assetCategoryId.Value,
                    purchaseDate,
                    cancellationToken);

                return Json(new
                {
                    assetNo = result.AssetNo,
                    computerName = result.ComputerName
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
            var dto = await _assetService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["AssetError"] = "找不到指定的資產資料。";
                return RedirectToAction(nameof(Index), new { key = "general_asset_01" });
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
            var options = await _assetService.GetEditOptionsAsync(cancellationToken);
            PopulateOptions(options);

            var model = new AssetEditDto
            {
                IsActive = true,
                CompanyId = options.Companies.FirstOrDefault(x => x.Code == AssetNumberingRules.DefaultCompanyCode)?.Id
                    ?? options.Companies.FirstOrDefault()?.Id,
                AssetCategoryId = options.Categories.FirstOrDefault(x => x.Code == "NOTEBOOK")?.Id ?? options.Categories.FirstOrDefault()?.Id,
                AssetStatusId = options.Statuses.FirstOrDefault(x => x.Code == AssetStatusCodes.Spare)?.Id ?? options.Statuses.FirstOrDefault()?.Id
            };

            return View(model);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> CopyCreate(int id, CancellationToken cancellationToken)
        {
            try
            {
                var source = await _assetService.GetByIdAsync(id, cancellationToken);
                if (source == null)
                {
                    TempData["AssetError"] = "找不到指定的資產資料。";
                    return RedirectToAction(nameof(Index), new { key = "general_asset_01" });
                }

                var model = await _assetService.GetForCopyCreateAsync(id, cancellationToken);
                await PopulateOptionsAsync(cancellationToken);
                ApplyCopyCreateContext(source);

                return View("Create", model);
            }
            catch (KeyNotFoundException)
            {
                TempData["AssetError"] = "找不到指定的資產資料。";
                return RedirectToAction(nameof(Index), new { key = "general_asset_01" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            AssetEditDto input,
            int? copySourceId,
            CancellationToken cancellationToken)
        {
            NormalizeCreateModelState(copySourceId);

            if (!ModelState.IsValid)
            {
                await RestorePostedAssetValuesAsync(input, cancellationToken);
                await PopulateOptionsAsync(cancellationToken);
                await RestoreCopyCreateContextAsync(copySourceId, cancellationToken);
                return View(input);
            }

            try
            {
                var id = await _assetService.CreateAsync(input, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = copySourceId.HasValue
                    ? "資產資料複製新增成功。"
                    : "資產資料新增成功。";
                return RedirectToAction(nameof(Details), new { id, key = "general_asset_01" });
            }
            catch (Exception ex)
            {
                AddAssetValidationError(ex);
                await RestorePostedAssetValuesAsync(input, cancellationToken);
                await PopulateOptionsAsync(cancellationToken);
                await RestoreCopyCreateContextAsync(copySourceId, cancellationToken);
                return View(input);
            }
        }

        private void NormalizeCreateModelState(int? copySourceId)
        {
            // These values are not editable create-form data. The nullable Id hidden input is
            // rendered as an empty string on Create, and the computer-asset form does not use
            // AssetCategoryGroupId. Neither item may block a valid insert.
            ModelState.Remove(nameof(AssetEditDto.Id));
            ModelState.Remove(nameof(AssetEditDto.AssetCategoryGroupId));

            if (!copySourceId.HasValue)
            {
                ModelState.Remove(nameof(copySourceId));
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _assetService.GetForEditAsync(id, cancellationToken);
                await PopulateOptionsAsync(cancellationToken);
                return View(model);
            }
            catch (KeyNotFoundException)
            {
                TempData["AssetError"] = "找不到指定的資產資料。";
                return RedirectToAction(nameof(Index), new { key = "general_asset_01" });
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
                await RestorePostedAssetValuesAsync(input, cancellationToken);
                await RestoreLockedEditFieldsAsync(input, id, cancellationToken);
                await PopulateOptionsAsync(cancellationToken);
                return View(input);
            }

            try
            {
                await _assetService.UpdateAsync(input, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "資產資料更新成功。";
                return RedirectToAction(nameof(Details), new { id, key = "general_asset_01" });
            }
            catch (Exception ex)
            {
                AddAssetValidationError(ex);
                await RestorePostedAssetValuesAsync(input, cancellationToken);
                await RestoreLockedEditFieldsAsync(input, id, cancellationToken);
                await PopulateOptionsAsync(cancellationToken);
                return View(input);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var dto = await _assetService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["AssetError"] = "找不到指定的資產資料。";
                return RedirectToAction(nameof(Index), new { key = "general_asset_01" });
            }

            return View(dto);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            try
            {
                await _assetService.DeactivateAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "資產資料已封存。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { key = "general_asset_01" });
        }

        private async Task RestoreCopyCreateContextAsync(int? copySourceId, CancellationToken cancellationToken)
        {
            if (!copySourceId.HasValue || copySourceId.Value <= 0)
            {
                return;
            }

            var source = await _assetService.GetByIdAsync(copySourceId.Value, cancellationToken);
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
            var current = await _assetService.GetForEditAsync(id, cancellationToken);
            model.AssetStatusId = current.AssetStatusId;
            model.AssetLocationId = current.AssetLocationId;
            model.CompanyId = current.CompanyId;
            model.DepartmentId = current.DepartmentId;
            model.AssignedEmployeeId = current.AssignedEmployeeId;
            model.IsActive = current.IsActive;

            if (!string.IsNullOrWhiteSpace(current.AssetNo))
            {
                model.AssetCategoryId = current.AssetCategoryId;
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
            var options = await _assetService.GetEditOptionsAsync(cancellationToken);
            PopulateOptions(options);
        }

        private void AddAssetValidationError(Exception exception)
        {
            this.AddFormError(exception, "系統處理失敗，資料未儲存。");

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
                return;
            }

            ModelState.AddModelError(fieldName, message);
        }

        private async Task RestorePostedAssetValuesAsync(
            AssetEditDto model,
            CancellationToken cancellationToken)
        {
            if (!Request.HasFormContentType)
            {
                return;
            }

            var form = await Request.ReadFormAsync(cancellationToken);

            static string? ReadText(IFormCollection formValues, string fieldName, string? fallback)
            {
                return formValues.TryGetValue(fieldName, out var value)
                    ? value.ToString()
                    : fallback;
            }

            static int? ReadInt(IFormCollection formValues, string fieldName, int? fallback)
            {
                if (!formValues.TryGetValue(fieldName, out var value))
                {
                    return fallback;
                }

                return int.TryParse(value.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                    ? parsed
                    : null;
            }

            static DateTime? ReadDate(IFormCollection formValues, string fieldName, DateTime? fallback)
            {
                if (!formValues.TryGetValue(fieldName, out var value))
                {
                    return fallback;
                }

                return DateTime.TryParseExact(
                    value.ToString(),
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var parsed)
                    ? parsed.Date
                    : null;
            }

            model.AssetNo = ReadText(form, nameof(AssetEditDto.AssetNo), model.AssetNo);
            model.AssetName = ReadText(form, nameof(AssetEditDto.AssetName), model.AssetName);
            model.ComputerName = ReadText(form, nameof(AssetEditDto.ComputerName), model.ComputerName);
            model.AssetCategoryGroupId = ReadInt(form, nameof(AssetEditDto.AssetCategoryGroupId), model.AssetCategoryGroupId);
            model.AssetCategoryId = ReadInt(form, nameof(AssetEditDto.AssetCategoryId), model.AssetCategoryId);
            model.AssetStatusId = ReadInt(form, nameof(AssetEditDto.AssetStatusId), model.AssetStatusId);
            model.AssetLocationId = ReadInt(form, nameof(AssetEditDto.AssetLocationId), model.AssetLocationId);
            model.CompanyId = ReadInt(form, nameof(AssetEditDto.CompanyId), model.CompanyId);
            model.ProjectId = ReadInt(form, nameof(AssetEditDto.ProjectId), model.ProjectId);
            model.DepartmentId = ReadInt(form, nameof(AssetEditDto.DepartmentId), model.DepartmentId);
            model.AssignedEmployeeId = ReadInt(form, nameof(AssetEditDto.AssignedEmployeeId), model.AssignedEmployeeId);
            model.VendorId = ReadInt(form, nameof(AssetEditDto.VendorId), model.VendorId);
            model.Brand = ReadText(form, nameof(AssetEditDto.Brand), model.Brand);
            model.Model = ReadText(form, nameof(AssetEditDto.Model), model.Model);
            model.SerialNo = ReadText(form, nameof(AssetEditDto.SerialNo), model.SerialNo);
            model.InvoiceNo = ReadText(form, nameof(AssetEditDto.InvoiceNo), model.InvoiceNo);
            model.PurchaseRequestNo = ReadText(form, nameof(AssetEditDto.PurchaseRequestNo), model.PurchaseRequestNo);
            model.PurchaseDate = ReadDate(form, nameof(AssetEditDto.PurchaseDate), model.PurchaseDate);
            model.WarrantyEndDate = ReadDate(form, nameof(AssetEditDto.WarrantyEndDate), model.WarrantyEndDate);
            model.Purpose = ReadText(form, nameof(AssetEditDto.Purpose), model.Purpose);
            model.Remarks = ReadText(form, nameof(AssetEditDto.Remarks), model.Remarks);

            if (form.TryGetValue(nameof(AssetEditDto.IsActive), out var isActiveValues))
            {
                model.IsActive = isActiveValues.Any(value =>
                    bool.TryParse(value, out var parsed) && parsed);
            }
        }

        private void PopulateOptions(AssetEditOptionsDto options, bool includeEmpty = false)
        {
            ViewBag.CompanyOptions = ToSelectList(options.Companies, includeEmpty ? "全部公司" : "請選擇公司");
            ViewBag.ProjectOptions = ToSelectList(options.Projects, includeEmpty ? "全部專案" : "請選擇專案");
            ViewBag.DepartmentOptions = ToSelectList(options.Departments, includeEmpty ? "全部部門" : "請選擇部門");
            ViewBag.EmployeeOptions = ToSelectList(options.Employees, includeEmpty ? "全部使用人" : "請選擇使用人");
            ViewBag.VendorOptions = ToSelectList(options.Vendors, "請選擇購買廠商");
            ViewBag.AssetCategoryOptions = ToSelectList(options.Categories, includeEmpty ? "全部類別" : "請選擇資產類別");
            ViewBag.AssetInitialStatusOptions = ToSelectList(
                options.Statuses.Where(x => x.Code is AssetStatusCodes.InUse or AssetStatusCodes.Spare),
                "請選擇資產狀態");
            ViewBag.AssetInUseStatusId = options.Statuses.FirstOrDefault(x => x.Code == AssetStatusCodes.InUse)?.Id.ToString() ?? string.Empty;
            ViewBag.AssetSpareStatusId = options.Statuses.FirstOrDefault(x => x.Code == AssetStatusCodes.Spare)?.Id.ToString() ?? string.Empty;
            ViewBag.ComputerAssetCategoryIds = string.Join(",", options.Categories
                .Where(x => AssetNumberingRules.IsComputerCategory(x.Code))
                .Select(x => x.Id));
            ViewBag.AssetStatusOptions = ToSelectList(options.Statuses, includeEmpty ? "全部狀態" : "請選擇資產狀態");
            ViewBag.AssetLocationOptions = ToSelectList(options.Locations, includeEmpty ? "全部地點" : "請選擇所在地點");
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
