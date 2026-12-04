using System.Security.Claims;
using GTec.Application.GeneralAssets;
using GTec.Application.GeneralAssets.Dtos;
using GTec.Procurix.Web.Areas.GeneralAssets.Models;
using GTec.Procurix.Web.Areas.GeneralAssets.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace GTec.Procurix.Web.Areas.GeneralAssets.Controllers
{
    [Area("GeneralAssets")]
    [Authorize(Policy = "GeneralAssets.Assets.View")]
    [Route("GeneralAssets/[controller]/[action]")]
    public class SoftwareAssetsController : Controller
    {
        private const string MenuKey = "general_asset_04";
        private readonly ISoftwareAssetService _softwareAssetService;
        private readonly ISoftwareAssetImportService _importService;

        public SoftwareAssetsController(
            ISoftwareAssetService softwareAssetService,
            ISoftwareAssetImportService importService)
        {
            _softwareAssetService = softwareAssetService;
            _importService = importService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            SoftwareAssetListFilterDto filter,
            CancellationToken cancellationToken)
        {
            var result = await _softwareAssetService.GetPagedListAsync(filter, cancellationToken);
            var options = await _softwareAssetService.GetEditOptionsAsync(cancellationToken);
            ViewBag.Filter = filter;
            PopulateOptions(options, includeEmpty: true);
            return View(result);
        }


        [HttpGet]
        public async Task<IActionResult> DeviceLookup(string? keyword, CancellationToken cancellationToken)
        {
            var options = await _softwareAssetService.GetEditOptionsAsync(cancellationToken);
            var q = (keyword ?? string.Empty).Trim();
            var items = options.Devices
                .Where(x => string.IsNullOrWhiteSpace(q)
                    || (x.Code?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (x.Name?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (x.SecondaryText?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false))
                .Take(30)
                .Select(x => new { id = x.Id, code = x.Code, text = x.Name, meta = x.SecondaryText });
            return Json(items);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var model = await _softwareAssetService.GetByIdAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["AssetError"] = "找不到指定的軟體資產。";
                return RedirectToAction(nameof(Index), new { key = MenuKey });
            }

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Create(CancellationToken cancellationToken)
        {
            var options = await _softwareAssetService.GetEditOptionsAsync(cancellationToken);
            PopulateOptions(options);
            var model = new SoftwareAssetEditDto
            {
                CompanyId = options.Companies.FirstOrDefault(x => x.Code == AssetNumberingRules.DefaultCompanyCode)?.Id
                    ?? options.Companies.FirstOrDefault()?.Id,
                LicenseTypeCode = SoftwareLicenseTypeCodes.Perpetual,
                LicenseStatusCode = SoftwareLicenseStatusCodes.Available,
                SeatCount = 1,
                IsActive = true
            };
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            SoftwareAssetEditDto input,
            CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                ClearLicenseKeyForRedisplay(input);
                await PopulateOptionsAsync(cancellationToken);
                return View(input);
            }

            try
            {
                var id = await _softwareAssetService.CreateAsync(input, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "軟體資產新增成功。";
                return RedirectToAction(nameof(Details), new { id, key = MenuKey });
            }
            catch (Exception ex)
            {
                AddSoftwareAssetValidationError(ex);
                ClearLicenseKeyForRedisplay(input);
                await PopulateOptionsAsync(cancellationToken);
                return View(input);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _softwareAssetService.GetForEditAsync(id, cancellationToken);
                await PopulateOptionsAsync(cancellationToken);
                return View(model);
            }
            catch (KeyNotFoundException)
            {
                TempData["AssetError"] = "找不到指定的軟體資產。";
                return RedirectToAction(nameof(Index), new { key = MenuKey });
            }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            SoftwareAssetEditDto input,
            CancellationToken cancellationToken)
        {
            input.AssetId = id;
            if (!ModelState.IsValid)
            {
                ClearLicenseKeyForRedisplay(input);
                await PopulateOptionsAsync(cancellationToken);
                return View(input);
            }

            try
            {
                await _softwareAssetService.UpdateAsync(input, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "軟體資產更新成功。";
                return RedirectToAction(nameof(Details), new { id, key = MenuKey });
            }
            catch (Exception ex)
            {
                AddSoftwareAssetValidationError(ex);
                ClearLicenseKeyForRedisplay(input);
                await PopulateOptionsAsync(cancellationToken);
                return View(input);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var model = await _softwareAssetService.GetByIdAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["AssetError"] = "找不到指定的軟體資產。";
                return RedirectToAction(nameof(Index), new { key = MenuKey });
            }

            return View(model);
        }

        [HttpPost("{id:int}")]
        [ActionName(nameof(Delete))]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            try
            {
                await _softwareAssetService.DeactivateAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "軟體資產已封存。";
                return RedirectToAction(nameof(Index), new { key = MenuKey });
            }
            catch (Exception ex)
            {
                TempData["AssetError"] = ex.ToUserMessage();
                return RedirectToAction(nameof(Details), new { id, key = MenuKey });
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Assign(int id, CancellationToken cancellationToken)
        {
            var asset = await _softwareAssetService.GetByIdAsync(id, cancellationToken);
            if (asset == null)
            {
                TempData["AssetError"] = "找不到指定的軟體資產。";
                return RedirectToAction(nameof(Index), new { key = MenuKey });
            }

            if (asset.Assignments.Count(x => x.IsActive) >= asset.SeatCount)
            {
                TempData["AssetError"] = "授權席次已用完，請先解除既有分配或增加席次。";
                return RedirectToAction(nameof(Details), new { id, key = MenuKey });
            }

            ViewBag.SoftwareAsset = asset;
            await PopulateOptionsAsync(cancellationToken);
            return View(new SoftwareAssignmentEditDto
            {
                SoftwareLicenseId = id,
                AssignedAt = DateTime.Today,
                ProjectId = asset.ProjectId
            });
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Assign(
            int id,
            SoftwareAssignmentEditDto model,
            CancellationToken cancellationToken)
        {
            model.SoftwareLicenseId = id;
            if (!ModelState.IsValid)
            {
                ViewBag.SoftwareAsset = await _softwareAssetService.GetByIdAsync(id, cancellationToken);
                await PopulateOptionsAsync(cancellationToken);
                return View(model);
            }

            try
            {
                await _softwareAssetService.CreateAssignmentAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "軟體授權使用分配新增成功。";
                return RedirectToAction(nameof(Details), new { id, key = MenuKey });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                ViewBag.SoftwareAsset = await _softwareAssetService.GetByIdAsync(id, cancellationToken);
                await PopulateOptionsAsync(cancellationToken);
                return View(model);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EndAssignment(
            int assignmentId,
            int softwareAssetId,
            DateTime? unassignedAt,
            CancellationToken cancellationToken)
        {
            try
            {
                await _softwareAssetService.EndAssignmentAsync(
                    assignmentId,
                    unassignedAt?.Date ?? DateTime.Today,
                    GetCurrentEmployeeId(),
                    cancellationToken);
                TempData["AssetSuccess"] = "軟體授權使用分配已解除。";
            }
            catch (Exception ex)
            {
                TempData["AssetError"] = ex.ToUserMessage();
            }

            return RedirectToAction(nameof(Details), new { id = softwareAssetId, key = MenuKey });
        }

        [HttpGet]
        public IActionResult ImportTemplate()
        {
            const string header = "項次,電腦名稱,廠牌,型號,財產編號,發票號碼,請採購單編號,購買日期,項目,軟體序號,購買廠商,使用者,所在地點,備註,管理員 Email,專案編號\r\n";
            var bytes = System.Text.Encoding.UTF8.GetPreamble()
                .Concat(System.Text.Encoding.UTF8.GetBytes(header))
                .ToArray();
            return File(bytes, "text/csv; charset=utf-8", "SoftwareAssetImportTemplate.csv");
        }

        [HttpGet]
        public async Task<IActionResult> Import(CancellationToken cancellationToken)
        {
            ViewBag.RecentBatches = await _importService.GetRecentBatchesAsync(20, cancellationToken);
            return View(new SoftwareAssetImportUploadViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(10 * 1024 * 1024)]
        public async Task<IActionResult> Import(
            SoftwareAssetImportUploadViewModel model,
            CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid || model.File == null)
            {
                ViewBag.RecentBatches = await _importService.GetRecentBatchesAsync(20, cancellationToken);
                return View(model);
            }

            try
            {
                var rows = await SoftwareAssetImportFileParser.ParseAsync(model.File, cancellationToken);
                var batchId = await _importService.StageAsync(
                    model.File.FileName,
                    rows,
                    GetCurrentEmployeeId(),
                    cancellationToken);
                return RedirectToAction(nameof(ImportPreview), new { id = batchId, key = MenuKey });
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(
                    nameof(model.File),
                    ex.ToUserMessage("無法解析匯入檔案，請確認檔案格式與欄位標題後再試。"));
                ViewBag.RecentBatches = await _importService.GetRecentBatchesAsync(20, cancellationToken);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> ImportPreview(int id, CancellationToken cancellationToken)
        {
            var model = await _importService.GetBatchAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["AssetError"] = "找不到指定的匯入批次。";
                return RedirectToAction(nameof(Import), new { key = MenuKey });
            }

            return View(model);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmImport(int id, CancellationToken cancellationToken)
        {
            try
            {
                var count = await _importService.ImportAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = $"軟體資產匯入完成，共新增 {count} 筆。";
                return RedirectToAction(nameof(ImportPreview), new { id, key = MenuKey });
            }
            catch (Exception ex)
            {
                TempData["AssetError"] = ex.ToUserMessage();
                return RedirectToAction(nameof(ImportPreview), new { id, key = MenuKey });
            }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelImport(int id, CancellationToken cancellationToken)
        {
            try
            {
                await _importService.CancelAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["AssetSuccess"] = "軟體資產匯入批次已取消。";
            }
            catch (Exception ex)
            {
                TempData["AssetError"] = ex.ToUserMessage();
            }

            return RedirectToAction(nameof(ImportPreview), new { id, key = MenuKey });
        }

        private async Task PopulateOptionsAsync(CancellationToken cancellationToken)
        {
            var options = await _softwareAssetService.GetEditOptionsAsync(cancellationToken);
            PopulateOptions(options);
        }

        private void AddSoftwareAssetValidationError(Exception exception)
        {
            var message = exception.GetBaseException().Message;
            var fieldName = message switch
            {
                var x when x.Contains("軟體名稱", StringComparison.Ordinal) => nameof(SoftwareAssetEditDto.AssetName),
                var x when x.Contains("所屬公司", StringComparison.Ordinal) => nameof(SoftwareAssetEditDto.CompanyId),
                var x when x.Contains("專案", StringComparison.Ordinal) => nameof(SoftwareAssetEditDto.ProjectId),
                var x when x.Contains("購買廠商", StringComparison.Ordinal) => nameof(SoftwareAssetEditDto.VendorId),
                var x when x.Contains("授權類型", StringComparison.Ordinal) => nameof(SoftwareAssetEditDto.LicenseTypeCode),
                var x when x.Contains("授權狀態", StringComparison.Ordinal) => nameof(SoftwareAssetEditDto.LicenseStatusCode),
                var x when x.Contains("授權席次", StringComparison.Ordinal) => nameof(SoftwareAssetEditDto.SeatCount),
                var x when x.Contains("授權到期日", StringComparison.Ordinal) => nameof(SoftwareAssetEditDto.LicenseEndDate),
                var x when x.Contains("電腦資產", StringComparison.Ordinal) => nameof(SoftwareAssetEditDto.DeviceAssetId),
                var x when x.Contains("使用人", StringComparison.Ordinal) => nameof(SoftwareAssetEditDto.AssignedEmployeeId),
                var x when x.Contains("所在地點", StringComparison.Ordinal) => nameof(SoftwareAssetEditDto.AssetLocationId),
                _ => string.Empty
            };

            if (string.IsNullOrEmpty(fieldName))
            {
                this.AddFormError(exception);
                return;
            }

            ModelState.AddModelError(fieldName, message);
        }

        private void PopulateOptions(SoftwareAssetEditOptionsDto options, bool includeEmpty = false)
        {
            ViewBag.CompanyOptions = ToIdSelectList(options.Companies, includeEmpty ? "全部公司" : "請選擇公司");
            ViewBag.ProjectOptions = ToIdSelectList(options.Projects, includeEmpty ? "全部專案" : "請選擇專案");
            ViewBag.VendorOptions = ToIdSelectList(options.Vendors, "請選擇購買廠商");
            ViewBag.DeviceOptions = ToIdSelectList(options.Devices, "請選擇電腦資產");
            ViewBag.EmployeeOptions = ToIdSelectList(options.Employees, "請選擇使用人");
            ViewBag.LocationOptions = ToIdSelectList(options.Locations, "請選擇所在地點");
            ViewBag.LicenseTypeOptions = ToCodeSelectList(options.LicenseTypes, includeEmpty ? "全部授權類型" : "請選擇授權類型");
            ViewBag.LicenseStatusOptions = ToCodeSelectList(options.LicenseStatuses, includeEmpty ? "全部授權狀態" : "請選擇授權狀態");
        }

        private static List<SelectListItem> ToIdSelectList(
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
                Text = string.IsNullOrWhiteSpace(x.Code) ? x.Name : $"{x.Code} - {x.Name}"
            }));
            return result;
        }

        private static List<SelectListItem> ToCodeSelectList(
            IEnumerable<AssetLookupOptionDto> items,
            string emptyText)
        {
            var result = new List<SelectListItem>
            {
                new() { Value = string.Empty, Text = emptyText }
            };
            result.AddRange(items.Select(x => new SelectListItem
            {
                Value = x.Code,
                Text = x.Name
            }));
            return result;
        }

        private void ClearLicenseKeyForRedisplay(SoftwareAssetEditDto model)
        {
            model.LicenseKey = null;
            ModelState.Remove(nameof(SoftwareAssetEditDto.LicenseKey));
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
