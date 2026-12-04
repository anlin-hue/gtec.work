using System.Security.Claims;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

using GTec.Domain.Authorization;
using GTec.Procurix.Web.Authorization;
namespace GTec.Procurix.Web.Areas.Project.Controllers
{
    [Area("Project")]
    [Authorize]
    [Route("Project/[controller]/[action]")]
    public class ProjectContractValuationsController : Controller
    {
        private const string SubcontractContractTypeCode = "SUBCONTRACT";
        private readonly IProjectContractService _projectContractService;
        private readonly IProjectContractValuationService _projectContractValuationService;
        private readonly IProjectBusinessAttachmentService _projectBusinessAttachmentService;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public ProjectContractValuationsController(
            IProjectContractService projectContractService,
            IProjectContractValuationService projectContractValuationService,
            IProjectBusinessAttachmentService projectBusinessAttachmentService,
            IWebHostEnvironment webHostEnvironment)
        {
            _projectContractService = projectContractService;
            _projectContractValuationService = projectContractValuationService;
            _projectBusinessAttachmentService = projectBusinessAttachmentService;
            _webHostEnvironment = webHostEnvironment;
        }

        [ProjectPermission(ProjectPermissionCodes.ViewBillingPayments, ProjectResourceType.ProjectContract, "projectContractId")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "projectContractId")]
        [HttpGet]
        public async Task<IActionResult> Index(int projectContractId, CancellationToken cancellationToken)
        {
            var contract = await _projectContractService.GetByIdAsync(projectContractId, cancellationToken);
            if (contract == null)
            {
                TempData["ProjectError"] = "找不到指定的合約資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            if (!IsSubcontract(contract.ContractTypeCode))
            {
                TempData["ProjectError"] = "只有下包合約可以查看下包估驗 / 計價紀錄。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = projectContractId });
            }

            var model = await _projectContractValuationService.GetListByContractIdAsync(projectContractId, cancellationToken);
            ViewBag.Contract = contract;
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ViewBillingPayments, ProjectResourceType.ProjectContractValuation, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractValuation, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var model = await _projectContractValuationService.GetByIdAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["ProjectError"] = "找不到指定的下包估驗 / 計價資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            if (!IsSubcontract(model.ContractTypeCode))
            {
                TempData["ProjectError"] = "只有下包合約可以查看下包估驗 / 計價紀錄。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }

            ViewBag.Attachments = await _projectBusinessAttachmentService.GetListAsync("PROJECT_CONTRACT_VALUATION", model.Id, cancellationToken);
            ViewData["ContractValuationCanEdit"] = string.Equals(model.ValuationStatusCode, "DRAFT", StringComparison.OrdinalIgnoreCase)
                || string.Equals(model.ValuationStatusCode, "SUBMITTED", StringComparison.OrdinalIgnoreCase);
            ViewData["ContractValuationCanCancel"] = (string.Equals(model.ValuationStatusCode, "APPROVED", StringComparison.OrdinalIgnoreCase)
                || string.Equals(model.ValuationStatusCode, "PAYABLE", StringComparison.OrdinalIgnoreCase))
                && model.PaidAmount.GetValueOrDefault() <= 0m
                && !model.PaymentDate.HasValue;
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractValuations, ProjectResourceType.ProjectContract, "projectContractId")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "projectContractId")]
        [HttpGet]
        public async Task<IActionResult> Create(int projectContractId, CancellationToken cancellationToken)
        {
            var contract = await _projectContractService.GetByIdAsync(projectContractId, cancellationToken);
            if (contract == null)
            {
                TempData["ProjectError"] = "找不到指定的合約資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            if (!IsSubcontract(contract.ContractTypeCode))
            {
                TempData["ProjectError"] = "只有下包合約可以新增下包估驗 / 計價紀錄。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = projectContractId });
            }
            if (!CanCreateValuation(contract.ContractStatusCode))
            {
                TempData["ProjectError"] = "只有已簽約或執行中的下包合約可以新增估驗 / 計價紀錄。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = projectContractId });
            }
            if (!await _projectContractValuationService.CanCreateNextAsync(projectContractId, cancellationToken))
            {
                TempData["ProjectError"] = "前一期下包估驗尚未核准；須至少為已核准、待付款或已付款，才能建立下一期估驗。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = projectContractId });
            }

            var model = await _projectContractValuationService.GetForCreateAsync(projectContractId, cancellationToken);
            await PopulateLookupViewDataAsync(model, cancellationToken);
            ViewBag.Contract = contract;
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractValuations, ProjectResourceType.ProjectContract, "model", PropertyName = nameof(ProjectContractValuationEditDto.ProjectContractId))]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "model", PropertyName = nameof(ProjectContractValuationEditDto.ProjectContractId))]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ProjectContractValuationEditDto model, CancellationToken cancellationToken)
        {
            var contract = await _projectContractService.GetByIdAsync(model.ProjectContractId, cancellationToken);
            if (contract == null)
            {
                TempData["ProjectError"] = "找不到指定的合約資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            if (!IsSubcontract(contract.ContractTypeCode))
            {
                TempData["ProjectError"] = "只有下包合約可以新增下包估驗 / 計價紀錄。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }
            if (!CanCreateValuation(contract.ContractStatusCode))
            {
                TempData["ProjectError"] = "只有已簽約或執行中的下包合約可以新增估驗 / 計價紀錄。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }
            if (!await _projectContractValuationService.CanCreateNextAsync(model.ProjectContractId, cancellationToken))
            {
                TempData["ProjectError"] = "前一期下包估驗尚未核准；須至少為已核准、待付款或已付款，才能建立下一期估驗。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }

            if (!ModelState.IsValid)
            {
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.Contract = contract;
                return View(model);
            }

            try
            {
                await _projectContractValuationService.CreateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "下包估驗 / 計價新增成功，合約累計工程款與計價執行率已重新計算。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.Contract = contract;
                return View(model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ViewBillingPayments, ProjectResourceType.ProjectContractValuation, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractValuation, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Report(int id, bool autoPrint = false, CancellationToken cancellationToken = default)
        {
            var model = await _projectContractValuationService.GetByIdAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["ProjectError"] = "找不到指定的下包估驗 / 計價資料。";
                return RedirectToAction(nameof(Details), new { id });
            }
            if (!IsSubcontract(model.ContractTypeCode))
            {
                TempData["ProjectError"] = "只有下包合約可以產生工程估驗單。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }
            await PopulateReportViewDataAsync(model, cancellationToken);
            ViewData["AutoPrint"] = autoPrint;
            return View("Report", model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractValuations, ProjectResourceType.ProjectContractValuation, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractValuation, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _projectContractValuationService.GetForEditAsync(id, cancellationToken);
                var contract = await _projectContractService.GetByIdAsync(model.ProjectContractId, cancellationToken);
                if (contract == null)
                {
                    TempData["ProjectError"] = "找不到指定的合約資料。";
                    return RedirectToAction("Index", "Projects", new { area = "Project" });
                }

                if (!IsSubcontract(contract.ContractTypeCode))
                {
                    TempData["ProjectError"] = "只有下包合約可以編輯下包估驗 / 計價紀錄。";
                    return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
                }

                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.Contract = contract;
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }
            catch (InvalidOperationException ex)
            {
                this.SetErrorMessage(ex);
                var valuation = await _projectContractValuationService.GetByIdAsync(id, cancellationToken);
                return valuation == null
                    ? RedirectToAction("Index", "Projects", new { area = "Project" })
                    : RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = valuation.ProjectContractId });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractValuations, ProjectResourceType.ProjectContractValuation, "id", ComparisonResourceType = ProjectResourceType.ProjectContract, ComparisonArgumentName = "model", ComparisonPropertyName = nameof(ProjectContractValuationEditDto.ProjectContractId))]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractValuation, "id")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ProjectContractValuationEditDto model, CancellationToken cancellationToken)
        {
            if (!model.Id.HasValue)
            {
                model.Id = id;
            }

            if (model.Id != id)
            {
                return BadRequest();
            }

            var contract = await _projectContractService.GetByIdAsync(model.ProjectContractId, cancellationToken);
            if (contract == null)
            {
                TempData["ProjectError"] = "找不到指定的合約資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            if (!IsSubcontract(contract.ContractTypeCode))
            {
                TempData["ProjectError"] = "只有下包合約可以編輯下包估驗 / 計價紀錄。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }

            if (!ModelState.IsValid)
            {
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.Contract = contract;
                return View(model);
            }

            try
            {
                await _projectContractValuationService.UpdateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "下包估驗 / 計價更新成功，合約累計工程款與計價執行率已重新計算。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.Contract = contract;
                return View(model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractValuations, ProjectResourceType.ProjectContractValuation, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractValuation, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var model = await _projectContractValuationService.GetByIdAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["ProjectError"] = "找不到指定的下包估驗 / 計價資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            if (!IsSubcontract(model.ContractTypeCode))
            {
                TempData["ProjectError"] = "只有下包合約可以刪除下包估驗 / 計價紀錄。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }
            if (!string.Equals(model.ValuationStatusCode, "DRAFT", StringComparison.OrdinalIgnoreCase))
            {
                TempData["ProjectError"] = "只有草稿估驗可以刪除；已核准估驗如需重作，請使用「作廢估驗」。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }

            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractValuations, ProjectResourceType.ProjectContractValuation, "id", ComparisonResourceType = ProjectResourceType.ProjectContract, ComparisonArgumentName = "projectContractId")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractValuation, "id")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, int projectContractId, CancellationToken cancellationToken)
        {
            try
            {
                await _projectContractValuationService.DeleteAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "下包估驗 / 計價已刪除，合約累計工程款與計價執行率已重新計算。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = projectContractId });
        }


        [ProjectPermission(ProjectPermissionCodes.ManageContractValuations, ProjectResourceType.ProjectContractValuation, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractValuation, "id")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelApproved(int id, int projectContractId, string reason, CancellationToken cancellationToken)
        {
            try
            {
                await _projectContractValuationService.CancelApprovedAsync(id, reason, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "下包估驗已作廢並保留原核准紀錄；請重新建立新的估驗單。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = projectContractId });
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractValuations, ProjectResourceType.ProjectContractValuation, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractValuation, "id")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(200L * 1024L * 1024L)]
        public async Task<IActionResult> UploadAttachments(int id, string fileCategory, string? description, List<IFormFile>? files, CancellationToken cancellationToken)
        {
            try
            {
                if (files == null || files.Count == 0) throw new InvalidOperationException("請選擇至少一個附件。");
                var uploadItems = new List<(Stream Content, string FileName, string? ContentType, long Length)>();
                foreach (var file in files.Where(x => x.Length > 0))
                    uploadItems.Add((file.OpenReadStream(), file.FileName, file.ContentType, file.Length));
                try
                {
                    await _projectBusinessAttachmentService.UploadManyAsync("PROJECT_CONTRACT_VALUATION", id, fileCategory, description, uploadItems, GetCurrentUserId(), cancellationToken);
                }
                finally
                {
                    foreach (var item in uploadItems) await item.Content.DisposeAsync();
                }
                TempData["ProjectSuccess"] = "下包估驗附件已上傳。";
            }
            catch (Exception ex) { this.SetErrorMessage(ex); }
            return RedirectToAction(nameof(Details), new { id });
        }

        [ProjectPermission(ProjectPermissionCodes.ViewBillingPayments, ProjectResourceType.ProjectContractValuation, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractValuation, "id")]
        [HttpGet]
        public async Task<IActionResult> DownloadAttachment(int id, int fileMasterId, CancellationToken cancellationToken)
        {
            try
            {
                var result = await _projectBusinessAttachmentService.DownloadAsync("PROJECT_CONTRACT_VALUATION", id, fileMasterId, GetCurrentUserId(), HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString(), cancellationToken);
                return File(result.Content.ToArray(), result.ContentType, result.FileName);
            }
            catch (Exception ex) { this.SetErrorMessage(ex); return RedirectToAction(nameof(Details), new { id }); }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractValuations, ProjectResourceType.ProjectContractValuation, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractValuation, "id")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAttachment(int id, int fileMasterId, CancellationToken cancellationToken)
        {
            try
            {
                await _projectBusinessAttachmentService.DeleteAsync("PROJECT_CONTRACT_VALUATION", id, fileMasterId, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "附件已刪除。";
            }
            catch (Exception ex) { this.SetErrorMessage(ex); }
            return RedirectToAction(nameof(Details), new { id });
        }

        private async Task PopulateLookupViewDataAsync(ProjectContractValuationEditDto model, CancellationToken cancellationToken)
        {
            ViewBag.ValuationStatusOptions = ToCodeSelectList(
                await _projectContractValuationService.GetValuationStatusOptionsAsync(cancellationToken),
                model.ValuationStatusCode,
                true);
        }

        private static List<SelectListItem> ToCodeSelectList(IReadOnlyList<LookupOptionDto> items, string? selectedValue, bool includeEmpty = false)
        {
            var result = new List<SelectListItem>();
            if (includeEmpty)
            {
                result.Add(new SelectListItem { Value = string.Empty, Text = "請選擇" });
            }

            result.AddRange(items.Select(x => new SelectListItem
            {
                Value = x.Code,
                Text = string.IsNullOrWhiteSpace(x.Code) ? x.Name : $"{x.Name}（{x.Code}）",
                Selected = !string.IsNullOrWhiteSpace(selectedValue) && x.Code == selectedValue
            }));

            return result;
        }

        private async Task PopulateReportViewDataAsync(ProjectContractValuationListItemDto model, CancellationToken cancellationToken)
        {
            var valuations = await _projectContractValuationService.GetListByContractIdAsync(model.ProjectContractId, cancellationToken);
            var priorItems = valuations
                .Where(x => x.Id != model.Id && IsBeforeCurrentValuation(x, model) && x.IsActive)
                .ToList();

            ViewData["GeneratedAt"] = GetTaipeiNow();
            ViewData["ReportLogoDataUri"] = GetReportLogoDataUri();
            ViewData["PreviousValuationValue"] = priorItems.Sum(GetValuationValueExcludingTax);
            ViewData["PreviousValuationTax"] = priorItems.Sum(GetValuationTaxAmount);
            ViewData["PreviousValuationTotal"] = priorItems.Sum(x => GetValuationValueExcludingTax(x) + GetValuationTaxAmount(x));
            ViewData["PreviousAdvanceDeduction"] = priorItems.Sum(x => x.AdvancePaymentDeductionAmount ?? 0m);
            ViewData["PreviousDeduction"] = priorItems.Sum(x => x.DeductionAmount ?? 0m);
            ViewData["PreviousWithholding"] = priorItems.Sum(x => x.WithholdingAmount ?? 0m);
            ViewData["PreviousRetentionValue"] = priorItems.Sum(x => GetRetentionComponents(x).Net);
            ViewData["PreviousRetentionTax"] = priorItems.Sum(x => GetRetentionComponents(x).Tax);
            ViewData["PreviousRetention"] = priorItems.Sum(x => GetRetentionComponents(x).Gross);
            ViewData["PreviousPayable"] = priorItems.Sum(x => x.PayableAmount ?? 0m);
            ViewData["PreviousPaid"] = priorItems.Sum(x => (x.PaidAmount ?? 0m) > 0m ? (x.PaidAmount ?? 0m) : (x.PayableAmount ?? 0m));
        }

        private static bool IsBeforeCurrentValuation(ProjectContractValuationListItemDto candidate, ProjectContractValuationListItemDto current)
        {
            if (candidate.ValuationPeriodNo.HasValue && current.ValuationPeriodNo.HasValue)
            {
                if (candidate.ValuationPeriodNo.Value != current.ValuationPeriodNo.Value)
                {
                    return candidate.ValuationPeriodNo.Value < current.ValuationPeriodNo.Value;
                }
            }

            var candidateDate = candidate.ValuationDate ?? DateTime.MinValue;
            var currentDate = current.ValuationDate ?? DateTime.MinValue;
            return candidateDate < currentDate || (candidateDate == currentDate && candidate.Id < current.Id);
        }

        private static decimal GetValuationValueExcludingTax(ProjectContractValuationListItemDto item)
        {
            if (item.ValuationAmountExcludingTax.HasValue && (item.ValuationAmountExcludingTax.Value != 0m || item.ValuationAmount == 0m))
            {
                return item.ValuationAmountExcludingTax.Value;
            }

            var divisor = 1m + item.TaxRate / 100m;
            return divisor > 0m ? decimal.Round(item.ValuationAmount / divisor, Math.Clamp(item.CurrencyDecimalPlaces, 0, 6), MidpointRounding.AwayFromZero) : item.ValuationAmount;
        }

        private static decimal GetValuationTaxAmount(ProjectContractValuationListItemDto item)
        {
            var value = GetValuationValueExcludingTax(item);
            return decimal.Round(value * item.TaxRate / 100m, Math.Clamp(item.CurrencyDecimalPlaces, 0, 6), MidpointRounding.AwayFromZero);
        }

        private static (decimal Net, decimal Tax, decimal Gross) GetRetentionComponents(ProjectContractValuationListItemDto item)
        {
            var raw = item.RetentionAmount ?? 0m;
            if (raw <= 0m)
            {
                return (0m, 0m, 0m);
            }

            var decimals = Math.Clamp(item.CurrencyDecimalPlaces, 0, 6);
            var valuationNet = GetValuationValueExcludingTax(item);
            var valuationGross = valuationNet + GetValuationTaxAmount(item);
            if (valuationNet <= 0m)
            {
                return (0m, 0m, 0m);
            }

            decimal NormalizeRate(decimal rate) => decimal.Round(rate, 2, MidpointRounding.AwayFromZero);
            var rateFromNet = NormalizeRate(raw / valuationNet * 100m);
            var rateFromGross = valuationGross > 0m ? NormalizeRate(raw / valuationGross * 100m) : rateFromNet;
            static decimal DistanceToCommonRate(decimal rate)
            {
                decimal[] common = { 0m, 5m, 10m, 15m, 20m, 25m, 30m, 50m, 100m };
                return common.Min(x => Math.Abs(x - rate));
            }
            var retentionRate = DistanceToCommonRate(rateFromNet) <= DistanceToCommonRate(rateFromGross)
                ? rateFromNet
                : rateFromGross;

            var net = decimal.Round(valuationNet * retentionRate / 100m, decimals, MidpointRounding.AwayFromZero);
            var tax = decimal.Round(net * item.TaxRate / 100m, decimals, MidpointRounding.AwayFromZero);
            return (net, tax, net + tax);
        }


        private string GetReportLogoDataUri()
        {
            var logoPath = Path.Combine(_webHostEnvironment.WebRootPath, "media", "brand", "gtec-logo-full.svg");
            if (!System.IO.File.Exists(logoPath))
            {
                return string.Empty;
            }

            var svgBytes = System.IO.File.ReadAllBytes(logoPath);
            return $"data:image/svg+xml;base64,{Convert.ToBase64String(svgBytes)}";
        }

        private static DateTime GetTaipeiNow()
        {
            foreach (var timeZoneId in new[] { "Asia/Taipei", "Taipei Standard Time" })
            {
                try
                {
                    return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(timeZoneId));
                }
                catch (TimeZoneNotFoundException) { }
                catch (InvalidTimeZoneException) { }
            }

            return DateTime.UtcNow.AddHours(8);
        }

        private static bool CanCreateValuation(string? contractStatusCode)
        {
            return string.Equals(contractStatusCode, "SIGNED", StringComparison.OrdinalIgnoreCase)
                || string.Equals(contractStatusCode, "ACTIVE", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsSubcontract(string? contractTypeCode)
        {
            return string.Equals(contractTypeCode, SubcontractContractTypeCode, StringComparison.OrdinalIgnoreCase);
        }

        private string? GetCurrentUserId()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier);
        }

        private int? GetCurrentEmployeeId()
        {
            var raw = User.FindFirst("EmployeeID")?.Value
                      ?? User.FindFirst("EmployeeId")?.Value
                      ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            return int.TryParse(raw, out var employeeId) ? employeeId : null;
        }
    }
}
