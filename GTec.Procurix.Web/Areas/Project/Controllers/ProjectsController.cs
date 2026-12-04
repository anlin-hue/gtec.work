using System.Text.Json;
using System.Text;
using System.Net.Http.Headers;
using System.Diagnostics;
using System.Security.Claims;
using GTec.Application.Common.Authorization;
using GTec.Application.Common.Validation;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

using GTec.Domain.Authorization;
using GTec.Procurix.Web.Authorization;
using GTec.Procurix.Web.Areas.Project.Models;
using Microsoft.Data.SqlClient;
using System.Data;
using GTec.Procurix.Web.Infrastructure;
using GTec.Procurix.Web.Infrastructure.Mvc;
using GTec.Infrastructure.Persistence;
using GTec.Application.Storage.Interfaces;
using GTec.Application.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
namespace GTec.Procurix.Web.Areas.Project.Controllers
{
    [Area("Project")]
    [Authorize]
    [Route("Project/[controller]/[action]")]
    public class ProjectsController : Controller
    {
        private readonly IProjectService _projectService;
        private readonly IProjectProgressService _projectProgressService;
        private readonly IProjectContractService _projectContractService;
        private readonly IProjectAmountSummaryService _amountSummaryService;
        private readonly IProjectPagePermissionService _projectPagePermissionService;
        private readonly IProjectDataScopeService _projectDataScopeService;
        private readonly IProjectWorkflowFormService _projectWorkflowFormService;
        private readonly IProjectDocumentService _projectDocumentService;
        private readonly IAuthorizationService _authorizationService;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly PdfPreviewStore _pdfPreviewStore;
        private readonly IWebHostEnvironment _webHostEnvironment;
        private readonly ApplicationDbContext _db;
        private readonly IFileStorageAppService _fileStorageAppService;
        private readonly IUnitMasterService _unitMasterService;

        public ProjectsController(
            IProjectService projectService,
            IProjectProgressService projectProgressService,
            IProjectContractService projectContractService,
            IProjectAmountSummaryService amountSummaryService,
            IProjectPagePermissionService projectPagePermissionService,
            IProjectDataScopeService projectDataScopeService,
            IProjectWorkflowFormService projectWorkflowFormService,
            IProjectDocumentService projectDocumentService,
            IAuthorizationService authorizationService,
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration,
            PdfPreviewStore pdfPreviewStore,
            IWebHostEnvironment webHostEnvironment,
            ApplicationDbContext db,
            IFileStorageAppService fileStorageAppService,
            IUnitMasterService unitMasterService)
        {
            _projectService = projectService;
            _projectProgressService = projectProgressService;
            _projectContractService = projectContractService;
            _amountSummaryService = amountSummaryService;
            _projectPagePermissionService = projectPagePermissionService;
            _projectDataScopeService = projectDataScopeService;
            _projectWorkflowFormService = projectWorkflowFormService;
            _projectDocumentService = projectDocumentService;
            _authorizationService = authorizationService;
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _pdfPreviewStore = pdfPreviewStore;
            _webHostEnvironment = webHostEnvironment;
            _db = db;
            _fileStorageAppService = fileStorageAppService;
            _unitMasterService = unitMasterService;
        }

        [Authorize(Policy = "Project.Projects.View")]
        [HttpGet]
        public async Task<IActionResult> Index(ProjectListFilterDto filter, CancellationToken cancellationToken)
        {
            var pageKey = Request.Query["key"].ToString();
            var isBidProjectIndex = string.Equals(pageKey, "project_sop_01", StringComparison.OrdinalIgnoreCase)
                || string.Equals(filter.ProjectKindCode, "BID", StringComparison.OrdinalIgnoreCase);
            if (isBidProjectIndex)
            {
                var isLegacyBidNavigation = string.Equals(pageKey, "project_sop_01", StringComparison.OrdinalIgnoreCase)
                    && string.IsNullOrWhiteSpace(filter.ProjectKindCode)
                    && string.Equals(filter.ProjectStageCode, "BIDDING", StringComparison.OrdinalIgnoreCase);

                // 舊 Sidebar / Megamenu 會以 ProjectStageCode=BIDDING 進入備標專案，
                // 這會把已送出（SUBMITTED）等仍屬備標案的資料排除。
                // 將舊導覽參數正規化為 ProjectKindCode=BID；使用者在進階搜尋中
                // 明確指定備標階段時，因表單會帶 ProjectKindCode=BID，仍可正常篩選。
                if (isLegacyBidNavigation)
                {
                    filter.ProjectStageCode = null;
                }

                filter.ProjectKindCode = "BID";
            }

            filter.SortField = string.IsNullOrWhiteSpace(filter.SortField)
                ? "ProjectNo"
                : filter.SortField.Trim();
            filter.SortDirection = string.Equals(filter.SortDirection, "asc", StringComparison.OrdinalIgnoreCase)
                ? "asc"
                : "desc";

            var canGloballyViewContractAmounts = (await _authorizationService.AuthorizeAsync(User, ProjectPermissionCodes.ViewContractAmounts)).Succeeded;
            var canGloballyViewProfitMargin = (await _authorizationService.AuthorizeAsync(User, ProjectPermissionCodes.ViewProfitMargin)).Succeeded;
            var sensitiveSortField = filter.SortField.Trim();
            if ((sensitiveSortField.Equals("RevenueContractAmount", StringComparison.OrdinalIgnoreCase) && !canGloballyViewContractAmounts)
                || (sensitiveSortField.Equals("BudgetGrossMarginRate", StringComparison.OrdinalIgnoreCase) && !canGloballyViewProfitMargin))
            {
                filter.SortField = "ProjectNo";
                filter.SortDirection = "asc";
            }

            var result = await _projectService.GetPagedListAsync(filter, cancellationToken);
            var permissionByProjectId = new Dictionary<int, ProjectPagePermissions>();
            foreach (var item in result.Items)
            {
                var permissions = await _projectPagePermissionService.GetAsync(User, item.Id, cancellationToken);
                permissionByProjectId[item.Id] = permissions;

                if (!permissions.CanViewContractAmounts)
                {
                    item.RevenueContractAmount = null;
                }

                if (!permissions.CanViewProfitMargin)
                {
                    item.BudgetGrossMarginRate = null;
                }
            }

            await PopulateIndexLookupViewDataAsync(filter, cancellationToken);
            ViewBag.Filter = filter;
            ViewBag.CanGloballyViewContractAmounts = canGloballyViewContractAmounts;
            ViewBag.CanGloballyViewProfitMargin = canGloballyViewProfitMargin;
            ViewBag.ProjectPermissionByProjectId = permissionByProjectId;
            return isBidProjectIndex ? View("BidIndex", result) : View(result);
        }


        [Authorize(Policy = "Project.Projects.Create")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TranslateProjectName(string? projectNameCn, CancellationToken cancellationToken)
        {
            var source = (projectNameCn ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(source)) return BadRequest(new { success = false, message = "請先輸入專案中文名稱。" });
            var service=HttpContext.RequestServices.GetRequiredService<DocumentNameTranslationService>();
            var text=HttpContext.RequestServices.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<GTec.Procurix.Web.SharedResource>>();
            try
            {
                var result=await service.TranslateDetailedAsync(source,250,cancellationToken,"PROJECT_NAME_TRANSLATE","PROJECT",project:true);
                return Json(new { success=true,translation=result.Translation,provider=result.Provider,model=result.Model,inputTokens=result.InputTokens,outputTokens=result.OutputTokens,estimatedUsdCost=result.CostUsd,estimatedTwdCost=result.CostTwd,durationMilliseconds=result.DurationMs });
            }
            catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested) { throw; }
            catch(Exception ex)
            {
                var key=ex.Message.StartsWith("Ai.Runtime.",StringComparison.Ordinal)||ex.Message.StartsWith("Documents.Translation.",StringComparison.Ordinal)?ex.Message:"Documents.Translation.Failed";
                return StatusCode(502,new { success=false,message=text[key].Value });
            }
        }

        private static decimal? EstimateDeepSeekSimpleCostUsd(string model, long inputTokens, long cachedInputTokens, long outputTokens)
        {
            var normalized = model.ToLowerInvariant();
            if (!(normalized.Contains("deepseek-v4-flash") || normalized is "deepseek-chat" or "deepseek-reasoner" || normalized.Contains("deepseek-v4-pro"))) return null;
            var pro = normalized.Contains("deepseek-v4-pro");
            var peak = (DateTimeOffset.UtcNow.Hour >= 1 && DateTimeOffset.UtcNow.Hour < 4) || (DateTimeOffset.UtcNow.Hour >= 6 && DateTimeOffset.UtcNow.Hour < 10);
            decimal cachedRate = pro ? (peak ? .044m : .022m) : (peak ? .014m : .007m);
            decimal uncachedRate = pro ? (peak ? 1.32m : .66m) : (peak ? .44m : .22m);
            decimal outputRate = pro ? (peak ? 3.96m : 1.98m) : (peak ? 1.32m : .66m);
            var cached = Math.Clamp(cachedInputTokens, 0, inputTokens); var uncached = Math.Max(0, inputTokens - cached);
            return decimal.Round(((cached * cachedRate) + (uncached * uncachedRate) + (outputTokens * outputRate)) / 1_000_000m, 6);
        }

        [Authorize(Policy = "Project.Projects.Create")]
        [HttpGet]
        public async Task<IActionResult> GeocodeAddress(string? address, CancellationToken cancellationToken)
        {
            var query = (address ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(query)) return BadRequest(new { success = false, message = "請先輸入工程地址、地標或地區。" });

            var apiKey = Environment.GetEnvironmentVariable("GOOGLE_MAPS_API_KEY")
                ?? _configuration["GoogleMaps:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey)) return StatusCode(500, new { success = false, message = "尚未設定 Google Maps API Key。" });

            var url = "https://maps.googleapis.com/maps/api/geocode/json?address=" + Uri.EscapeDataString(query) + "&language=zh-TW&region=tw&key=" + Uri.EscapeDataString(apiKey);
            using var response = await _httpClientFactory.CreateClient().GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode) return StatusCode(502, new { success = false, message = "Google Geocoding API 呼叫失敗。" });

            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var root = doc.RootElement;
            var status = root.TryGetProperty("status", out var statusEl) ? statusEl.GetString() : null;
            if (!string.Equals(status, "OK", StringComparison.OrdinalIgnoreCase) || !root.TryGetProperty("results", out var results) || results.GetArrayLength() == 0)
                return Json(new { success = false, message = status == "ZERO_RESULTS" ? "找不到符合的地址、地標或地區。" : $"定位失敗（{status ?? "UNKNOWN"}）。" });

            var result = results[0];
            var geometry = result.GetProperty("geometry");
            var location = geometry.GetProperty("location");
            double lat = location.GetProperty("lat").GetDouble();
            double lng = location.GetProperty("lng").GetDouble();

            var types = result.TryGetProperty("types", out var typesEl) ? typesEl.EnumerateArray().Select(x => x.GetString() ?? "").ToArray() : Array.Empty<string>();
            var areaLike = types.Any(t => t is "locality" or "administrative_area_level_1" or "administrative_area_level_2" or "administrative_area_level_3" or "political" or "country");
            if (areaLike && geometry.TryGetProperty("viewport", out var viewport) && viewport.TryGetProperty("northeast", out var ne) && viewport.TryGetProperty("southwest", out var sw))
            {
                lat = (ne.GetProperty("lat").GetDouble() + sw.GetProperty("lat").GetDouble()) / 2d;
                lng = (ne.GetProperty("lng").GetDouble() + sw.GetProperty("lng").GetDouble()) / 2d;
            }

            string? city = null, district = null, country = null;
            if (result.TryGetProperty("address_components", out var components))
            {
                foreach (var component in components.EnumerateArray())
                {
                    var longName = component.GetProperty("long_name").GetString();
                    var componentTypes = component.GetProperty("types").EnumerateArray().Select(x => x.GetString() ?? "").ToArray();
                    if (componentTypes.Contains("administrative_area_level_1")) city ??= longName;
                    if (componentTypes.Contains("administrative_area_level_3") || componentTypes.Contains("administrative_area_level_2") || componentTypes.Contains("locality")) district ??= longName;
                    if (componentTypes.Contains("country")) country ??= longName;
                }
            }

            return Json(new { success = true, formattedAddress = result.GetProperty("formatted_address").GetString(), latitude = lat, longitude = lng, city, district, country });
        }

        [Authorize(Policy = "Project.Projects.View")]
        [HttpGet]
        public Task<IActionResult> ProjectLookup(string? keyword, CancellationToken cancellationToken)
        {
            return GetProjectLookupAsync(keyword, 20, cancellationToken);
        }

        [Authorize(Policy = "Project.Projects.View")]
        [HttpGet]
        public Task<IActionResult> PurchaseRequestProjectLookup(string? keyword, CancellationToken cancellationToken)
        {
            return GetProjectLookupAsync(keyword, string.IsNullOrWhiteSpace(keyword) ? 30 : 20, cancellationToken);
        }

        private async Task<IActionResult> GetProjectLookupAsync(string? keyword, int take, CancellationToken cancellationToken)
        {
            var items = await _projectContractService.SearchProjectLookupOptionsAsync(keyword, take, cancellationToken);

            return Json(items.Select(x => new
            {
                id = x.Id,
                code = x.Code,
                text = x.Name,
                meta = string.IsNullOrWhiteSpace(x.Code) ? "專案主檔" : "專案主檔｜編號：" + x.Code
            }));
        }

        [Authorize(Policy = "Project.Projects.View")]
        [HttpGet]
        public async Task<IActionResult> VendorLookup(string? keyword, CancellationToken cancellationToken)
        {
            var items = await _projectService.SearchVendorLookupOptionsAsync(keyword, 20, cancellationToken);

            return Json(items.Select(x => new
            {
                id = x.Id,
                code = x.Code,
                text = x.Name,
                meta = string.IsNullOrWhiteSpace(x.Code) ? "廠商主檔" : "廠商主檔｜代碼：" + x.Code
            }));
        }

        [Authorize(Policy = "Project.Projects.View")]
        [HttpGet]
        public async Task<IActionResult> EmployeeLookup(string? keyword, CancellationToken cancellationToken)
        {
            var items = await _projectService.SearchEmployeeLookupOptionsAsync(keyword, 20, cancellationToken);

            return Json(items.Select(x => new
            {
                id = x.Id,
                code = x.Code,
                text = x.Name,
                meta = string.IsNullOrWhiteSpace(x.Code) ? "員工主檔" : "員工主檔｜員工編號：" + x.Code
            }));
        }


        [Authorize(Policy = "Project.Projects.View")]
        [HttpGet]
        public async Task<IActionResult> DepartmentLookup(string? keyword, CancellationToken cancellationToken)
        {
            var items = await _projectService.SearchDepartmentLookupOptionsAsync(keyword, 20, cancellationToken);

            return Json(items.Select(x => new
            {
                id = x.Code,
                code = x.Code,
                text = x.Name,
                meta = string.IsNullOrWhiteSpace(x.Code) ? "部門主檔" : "部門主檔｜部門代碼：" + x.Code
            }));
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.Project, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Overview(int id, CancellationToken cancellationToken)
        {
            var result = await BuildProjectDetailPageAsync(id, cancellationToken);
            if (result == null)
            {
                return RedirectToAction(nameof(Index));
            }

            return View(result);
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.Project, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var result = await BuildProjectDetailPageAsync(id, cancellationToken);
            if (result == null)
            {
                return RedirectToAction(nameof(Index));
            }

            return View(result);
        }

        private async Task<ProjectEditDto?> BuildProjectDetailPageAsync(int id, CancellationToken cancellationToken)
        {
            var dto = await _projectService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["ProjectError"] = "找不到指定的專案資料。";
                return null;
            }

            try
            {
                var model = await _projectService.GetForEditAsync(id, cancellationToken);
                var projectPermissions = await _projectPagePermissionService.GetAsync(User, id, cancellationToken);
                var contractAccess = await _projectDataScopeService.BuildContractAccessAsync(User, id, cancellationToken);
                var contractScope = contractAccess.GetScope(id);
                var contractSummary = await _projectContractService.GetSummaryByProjectIdAsync(id, contractAccess, cancellationToken);
                var amountSummary = projectPermissions.CanViewAnyFinancialData && contractScope >= ProjectDataScope.Project
                    ? await _amountSummaryService.GetSummaryAsync(id, cancellationToken)
                    : ProjectAmountSummaryDto.Empty(id);

                // 236：未授權的敏感金額不放入 ViewModel／ViewBag，避免只靠 CSS 隱藏。
                if (!projectPermissions.CanViewContractAmounts)
                {
                    model.BidAmount = null;
                    dto.BidAmount = null;
                    model.ContractAmountOrig = null;
                    model.ContractAmountLocal = null;
                    dto.ContractAmountOrig = null;
                    dto.ContractAmountLocal = null;
                    model.OriginalContractAmountSummary = 0m;
                    model.CurrentContractAmountSummary = 0m;
                    dto.OriginalContractAmountSummary = 0m;
                    dto.CurrentContractAmountSummary = 0m;
                    contractSummary.TotalAmount = 0m;
                    contractSummary.ContractAmount = 0m;
                    contractSummary.ChangeAmount = 0m;
                    contractSummary.OwnerContractAmount = 0m;
                    contractSummary.SubcontractAmount = 0m;
                }
                else
                {
                    var contractAmountLocal = amountSummary.EffectiveContractCount > 0
                        ? amountSummary.RevenueContractAmount
                        : (decimal?)null;

                    model.ContractAmountLocal = contractAmountLocal;
                    dto.ContractAmountLocal = contractAmountLocal;
                    model.EffectiveContractCount = amountSummary.EffectiveContractCount;
                    model.OriginalContractAmountSummary = amountSummary.RevenueOriginalContractAmount;
                    model.CurrentContractAmountSummary = amountSummary.RevenueContractAmount;
                    dto.EffectiveContractCount = amountSummary.EffectiveContractCount;
                    dto.OriginalContractAmountSummary = amountSummary.RevenueOriginalContractAmount;
                    dto.CurrentContractAmountSummary = amountSummary.RevenueContractAmount;
                }

                if (!projectPermissions.CanViewBudgetCosts)
                {
                    model.BudgetAmount = null;
                    dto.BudgetAmount = null;
                    model.BudgetAmountSummary = 0m;
                    dto.BudgetAmountSummary = 0m;
                    model.CurrentBudgetItemCount = 0;
                    dto.CurrentBudgetItemCount = 0;
                    model.CurrentBudgetReference = null;
                    dto.CurrentBudgetReference = null;
                }
                else
                {
                    model.BudgetAmountSummary = amountSummary.BudgetAmount;
                    dto.BudgetAmountSummary = amountSummary.BudgetAmount;
                    model.CurrentBudgetItemCount = amountSummary.CurrentBudgetItemCount;
                    dto.CurrentBudgetItemCount = amountSummary.CurrentBudgetItemCount;
                    model.CurrentBudgetReference = amountSummary.CurrentBudgetReference;
                    dto.CurrentBudgetReference = amountSummary.CurrentBudgetReference;
                }

                if (!projectPermissions.CanViewBillingPayments)
                {
                    contractSummary.BilledAmount = 0m;
                    contractSummary.OwnerBilledAmount = 0m;
                    contractSummary.SubcontractValuationAmount = 0m;
                }

                if (!projectPermissions.CanViewProfitMargin)
                {
                    model.LegacyGrossMarginRate = null;
                    dto.LegacyGrossMarginRate = null;
                    model.GrossMarginRate = null;
                    dto.GrossMarginRate = null;
                }
                else
                {
                    model.GrossMarginRate = amountSummary.BudgetGrossMarginRate;
                    dto.GrossMarginRate = amountSummary.BudgetGrossMarginRate;
                }

                await PopulateLookupViewDataAsync(model, cancellationToken);
                ApplyProjectFormModeToViewData(model);
                ViewBag.ProjectDetail = dto;
                ViewBag.ProjectPagePermissions = projectPermissions;
                ViewBag.ProjectProgressSummary = await _projectProgressService.GetSummaryByProjectIdAsync(id, cancellationToken);
                ViewBag.ProjectContractSummary = contractSummary;
                ViewBag.ProjectContracts = Array.Empty<ProjectContractListItemDto>();
                ViewBag.ProjectBidConversion = await _projectService.GetBidConversionByProjectIdAsync(id, cancellationToken);

                if (dto.ProjectStageCode is "BIDDING" or "SUBMITTED" or "AWARDED" or "LOST" or "CANCELLED" or "CONVERTED")
                {
                    var workflowIndex = await _projectWorkflowFormService.GetIndexAsync(id, cancellationToken);
                    var currentQuotationAuthorization = workflowIndex.Forms
                        .Where(x => x.FormTypeCode == ProjectWorkflowFormTypes.QuotationAuthorization && x.IsCurrent)
                        .OrderByDescending(x => x.VersionNo)
                        .FirstOrDefault();
                    ViewData["BidQuotationAuthorizationStatusCode"] = currentQuotationAuthorization?.StatusCode ?? "DRAFT";
                    ViewData["BidQuotationAuthorizationFormId"] = currentQuotationAuthorization?.Id.ToString() ?? string.Empty;
                    ViewData["BidQuotationAuthorizationVersionNo"] = currentQuotationAuthorization?.VersionNo.ToString() ?? string.Empty;
                    ViewData["IsLocalOrDevelopmentEnvironment"] = SystemCompleteTestEnvironment.IsLocalOrDevelopment(_webHostEnvironment, Request) ? "true" : "false";
                    var projectDocuments = await _projectDocumentService.GetListByProjectIdAsync(id, cancellationToken);
                    var signedQuotationAuthorizationDocument = projectDocuments.FirstOrDefault(x =>
                        string.Equals(x.DisplayName, "報價授權單-已簽核影本", StringComparison.OrdinalIgnoreCase));
                    ViewData["HasQuotationAuthorizationApprovalDocument"] = signedQuotationAuthorizationDocument?.CurrentVersionId != null ? "true" : "false";
                    ViewData["QuotationAuthorizationApprovalDocumentName"] = signedQuotationAuthorizationDocument?.DisplayName ?? string.Empty;

                    var bidCostAnalysis = workflowIndex.Forms
                        .Where(x => x.FormTypeCode == ProjectWorkflowFormTypes.BidCostAnalysis)
                        .OrderByDescending(x => x.VersionNo)
                        .FirstOrDefault();
                    ViewData["BidCostAnalysisFormId"] = bidCostAnalysis?.Id.ToString() ?? string.Empty;
                    ViewData["BidCostAnalysisStatusCode"] = bidCostAnalysis?.StatusCode ?? string.Empty;

                    var bidOpeningReport = workflowIndex.Forms
                        .Where(x => x.FormTypeCode == ProjectWorkflowFormTypes.BidOpeningReport || x.FormTypeCode == ProjectWorkflowFormTypes.BidClosingReport)
                        .OrderByDescending(x => x.VersionNo)
                        .FirstOrDefault();
                    ViewData["BidOpeningReportFormId"] = bidOpeningReport?.Id.ToString() ?? string.Empty;
                    ViewData["BidOpeningReportStatusCode"] = bidOpeningReport?.StatusCode ?? string.Empty;

                    var bidClosingNotice = workflowIndex.Forms
                        .Where(x => x.FormTypeCode == ProjectWorkflowFormTypes.BidClosingNotice)
                        .OrderByDescending(x => x.VersionNo)
                        .FirstOrDefault();
                    ViewData["BidClosingNoticeFormId"] = bidClosingNotice?.Id.ToString() ?? string.Empty;
                    ViewData["BidClosingNoticeStatusCode"] = bidClosingNotice?.StatusCode ?? string.Empty;
                    ViewBag.BidStatusLogs = await _projectService.GetStatusLogsAsync(id, 100, cancellationToken);
                }

                return model;
            }
            catch (KeyNotFoundException)
            {
                TempData["ProjectError"] = "找不到指定的專案資料。";
                return null;
            }
        }

        [Authorize(Policy = "Project.Projects.Create")]
        [HttpGet]
        public IActionResult Create()
        {
            return RedirectToAction(nameof(CreateFormal));
        }

        [Authorize(Policy = "Project.Projects.Create")]
        [HttpGet]
        public async Task<IActionResult> GetNextBidProjectNo(int? year, CancellationToken cancellationToken)
        {
            try
            {
                var targetYear = year.GetValueOrDefault(DateTime.Now.Year);
                var projectNo = await _projectService.GetNextBidProjectNoAsync(targetYear, cancellationToken);
                return Json(new { success = true, projectNo, year = targetYear });
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [Authorize(Policy = "Project.Projects.Create")]
        [HttpGet]
        public async Task<IActionResult> CreateBid(Guid? bidAgentWorkspaceId, CancellationToken cancellationToken)
        {
            var model = CreateDefaultProjectEditDto("BIDDING");
            if (bidAgentWorkspaceId.HasValue)
            {
                var workspace = await GetBidAgentWorkspaceAsync(bidAgentWorkspaceId.Value, cancellationToken);
                if (workspace != null && string.Equals(workspace.Status, "READY", StringComparison.OrdinalIgnoreCase))
                {
                    var draft = JsonSerializer.Deserialize<BidAgentDraftDto>(workspace.DraftJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (draft != null)
                    {
                        ApplyBidAgentDraft(model, draft);
                        await ApplyBidAgentPartyMatchesAsync(model, draft, cancellationToken);
                        await ApplyBidAgentGeocodeAsync(model, cancellationToken);
                    }
                    ViewData["BidAgentWorkspaceId"] = workspace.Id.ToString();
                    ViewData["BidAgentDurationMilliseconds"] = workspace.DurationMilliseconds;
                    ViewData["BidAgentEstimatedTwdCost"] = workspace.EstimatedTwdCost;
                    ViewData["BidAgentGenerateCostAnalysis"] = workspace.GenerateCostAnalysis ? "true" : "false";
                    var costDraft = JsonSerializer.Deserialize<BidAgentCostAnalysisDraftDto>(workspace.CostAnalysisJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    var readiness = BidAgentCostAnalysisReadiness.Normalize(costDraft?.Readiness, costDraft?.CanGenerate == true);
                    ViewData["BidAgentCanGenerateCostAnalysis"] = BidAgentCostAnalysisReadiness.CanCreateDraft(readiness) ? "true" : "false";
                    ViewData["BidAgentCostAnalysisReadiness"] = readiness;
                    ViewData["BidAgentMissingInformation"] = costDraft?.MissingInformation ?? new List<string>();
                }
                else
                {
                    TempData["ProjectError"] = "備標 Agent 草稿不存在、已逾期或已完成。";
                }
            }
            await PopulateLookupViewDataAsync(model, cancellationToken);
            return View(model);
        }

        [Authorize(Policy = "Project.Projects.Create")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateBid(ProjectEditDto model, Guid? bidAgentWorkspaceId, CancellationToken cancellationToken)
        {
            PrepareBidProjectForSave(model);
            SyncDerivedProjectYearForSave(model);

            if (!ModelState.IsValid)
            {
                if (bidAgentWorkspaceId.HasValue) ViewData["BidAgentWorkspaceId"] = bidAgentWorkspaceId.Value.ToString();
                await PopulateLookupViewDataAsync(model, cancellationToken);
                return View(model);
            }

            try
            {
                var workspace = bidAgentWorkspaceId.HasValue
                    ? await GetBidAgentWorkspaceAsync(bidAgentWorkspaceId.Value, cancellationToken)
                    : null;
                await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
                var id = await _projectService.CreateAsync(model, GetCurrentEmployeeId(), cancellationToken);

                var costDraftCreated = false;
                int? costAnalysisFormId = null;
                var transferredSourceObjects = new List<string>();
                try
                {
                    BidAgentCostAnalysisDraftDto? costDraft = null;
                    if (workspace != null)
                    {
                        costDraft = JsonSerializer.Deserialize<BidAgentCostAnalysisDraftDto>(workspace.CostAnalysisJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    }

                    if (workspace != null && workspace.GenerateCostAnalysis && costDraft != null)
                    {
                        // 439：成本分析數量以其關聯的原始 BOQ 明細為唯一來源。
                        // Agent 已在分析階段建立 BoqItemNos / BoqRefItemCodes；正式化前先依同單位明細重新加總，
                        // 440：相容舊 Workspace；正式化前再以 cmn.Unit 做一次 canonicalize。
                        await NormalizeBidDraftUnitsAsync(costDraft, id, cancellationToken);

                        // 486：成本分析分類層不再加總 BOQ 數量；數量 / 單價僅在標單明細呈現。

                        costDraft.Readiness = BidAgentCostAnalysisReadiness.Normalize(costDraft.Readiness, costDraft.CanGenerate);
                        costDraft.CanGenerate = BidAgentCostAnalysisReadiness.CanCreateDraft(costDraft.Readiness);
                        if (costDraft.CanGenerate)
                        {
                            costAnalysisFormId = await _projectWorkflowFormService.CreateBidCostAnalysisAgentDraftAsync(
                                id,
                                costDraft.EstimatedCostAmount,
                                costDraft.QuotationAmount ?? model.BidAmount,
                                BuildBidAgentCostAnalysisNotes(costDraft),
                                costDraft.Items.Select(x => new ProjectWorkflowCostItemEditDto
                                {
                                    ItemName = x.ItemName,
                                    Unit = x.Unit,
                                    Quantity = x.Quantity,
                                    UnitPrice = x.UnitPrice,
                                    SuggestedAmount = x.EstimatedAmount ?? (x.Quantity.HasValue && x.UnitPrice.HasValue ? x.Quantity.Value * x.UnitPrice.Value : null),
                                    Amount = x.EstimatedAmount ?? (x.Quantity.HasValue && x.UnitPrice.HasValue ? x.Quantity.Value * x.UnitPrice.Value : null),
                                    IsAmountManuallyDecided = false,
                                    Category = x.Category,
                                    SourceReference = x.SourceReference,
                                    Notes = BuildAdaptiveSourcingNotes(x)
                                }).ToList(),
                                GetCurrentEmployeeId(),
                                cancellationToken);
                            costDraftCreated = true;
                        }
                    }

                    // 430：標單明細獨立保存，不塞入工程投標成本分析表 PayloadJson。
                    if (costDraft?.BoqItems is { Count: > 0 })
                    {
                        var employeeId = GetCurrentEmployeeId();
                        var now = DateTime.UtcNow;
                        var boqRows = costDraft.BoqItems
                            .Where(x => !string.IsNullOrWhiteSpace(x.ItemName))
                            .Select((x, index) => new GTec.Domain.Entities.ProjectBidBoqItem
                            {
                                ProjectId = id,
                                ProjectWorkflowFormId = costAnalysisFormId,
                                SortOrder = index + 1,
                                ItemNo = x.ItemNo,
                                RefItemCode = x.RefItemCode,
                                SourceItemKey = x.SourceItemKey,
                                ItemKind = x.ItemKind,
                                PricingType = x.PricingType,
                                StructureType = x.StructureType,
                                HierarchyPath = x.HierarchyPath,
                                Specification = x.Specification,
                                SourceReference = x.SourceReference,
                                ItemName = x.ItemName!.Trim(),
                                Unit = x.Unit,
                                Quantity = x.Quantity,
                                Remark = x.Remark,
                                SourceFile = x.SourceFile,
                                IsActive = true,
                                CreatedAt = now,
                                CreatedById = employeeId
                            })
                            .ToList();
                        if (boqRows.Count > 0)
                        {
                            _db.ProjectBidBoqItems.AddRange(boqRows);
                            await _db.SaveChangesAsync(cancellationToken);

                            // 435: persist the mapping that was decided during the initial Agent analysis.
                            if (costAnalysisFormId.HasValue && costDraft?.Items is { Count: > 0 })
                            {
                                var mappings = BuildExclusiveBidCostMappings(
                                    id,
                                    costAnalysisFormId.Value,
                                    costDraft.Items,
                                    boqRows,
                                    now,
                                    employeeId);

                                if (mappings.Count > 0)
                                {
                                    _db.ProjectBidCostItemBoqItems.AddRange(mappings);
                                    await _db.SaveChangesAsync(cancellationToken);
                                }
                            }
                        }
                    }

                    if (workspace != null)
                    {
                        transferredSourceObjects = await TransferBidAgentSourceFilesToProjectAsync(workspace.Id, id, cancellationToken);
                        await CompleteBidAgentWorkspaceAsync(workspace.Id, id, cancellationToken);
                    }
                    await transaction.CommitAsync(cancellationToken);
                    if (workspace != null)
                        await CleanupConfirmedWorkspaceSourceFilesAsync(workspace.Id, transferredSourceObjects, cancellationToken);
                }
                catch (Exception finalizeEx)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    throw new InvalidOperationException("備標 Agent 正式化失敗，未寫入正式資料：" + finalizeEx.Message, finalizeEx);
                }

                TempData["ProjectSuccess"] = costDraftCreated
                    ? "備標案新增成功；工程投標成本分析表 V01 AI 初始草稿已同步建立。"
                    : "備標案新增成功。";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                if (bidAgentWorkspaceId.HasValue) ViewData["BidAgentWorkspaceId"] = bidAgentWorkspaceId.Value.ToString();
                await PopulateLookupViewDataAsync(model, cancellationToken);
                return View(model);
            }
        }

        [Authorize(Policy = "Project.Projects.Edit")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApplyBidAgentReanalysis(Guid bidAgentWorkspaceId, int projectId, CancellationToken cancellationToken)
        {
            try
            {
                var workspace = await GetBidAgentWorkspaceAsync(bidAgentWorkspaceId, cancellationToken)
                    ?? throw new InvalidOperationException("備標 Agent 分析工作不存在或已逾期。");
                if (!string.Equals(workspace.Status, "READY", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("只有 READY 的備標 Agent 分析結果可以套用。");

                var project = await _projectService.GetForEditAsync(projectId, cancellationToken);
                if (!string.Equals(project.ProjectStageCode, "BIDDING", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("只有備標中的案件可以重新執行 Agent 建立成本分析新版。");

                var lastCost = await _db.ProjectWorkflowForms.AsNoTracking()
                    .Where(x => x.ProjectId == projectId && x.FormTypeCode == ProjectWorkflowFormTypes.BidCostAnalysis && x.IsActive)
                    .OrderByDescending(x => x.VersionNo).FirstOrDefaultAsync(cancellationToken)
                    ?? throw new InvalidOperationException("尚未建立工程投標成本分析 V01。");
                if (!string.Equals(lastCost.StatusCode, ProjectWorkflowFormStatuses.Void, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("重新 Agent 前，上一個工程投標成本分析版本必須先作廢。");

                var draft = JsonSerializer.Deserialize<BidAgentDraftDto>(workspace.DraftJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                    ?? throw new InvalidOperationException("Agent 主檔分析結果無法讀取。");
                var costDraft = JsonSerializer.Deserialize<BidAgentCostAnalysisDraftDto>(workspace.CostAnalysisJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                    ?? throw new InvalidOperationException("Agent 成本分析結果無法讀取。");
                if (!workspace.GenerateCostAnalysis)
                    throw new InvalidOperationException("本次 Agent 未啟用工程投標成本分析。");

                // 外部招標來源欄位由最新文件更新；內部負責人、成本中心、權限與內部狀態均保留。
                ApplyBidAgentDraft(project, draft);
                await _projectService.UpdateAsync(project, GetCurrentEmployeeId(), cancellationToken);

                await NormalizeBidDraftUnitsAsync(costDraft, projectId, cancellationToken);
                // 486：成本分析分類層不再加總 BOQ 數量。

                var newFormId = await _projectWorkflowFormService.CreateBidCostAnalysisVersionAsync(projectId, GetCurrentEmployeeId(), cancellationToken);
                var edit = await _projectWorkflowFormService.GetForEditAsync(newFormId, cancellationToken)
                    ?? throw new InvalidOperationException("新版工程投標成本分析建立失敗。");
                edit.ProjectNoSnapshot = project.ProjectNo;
                edit.ProjectNameSnapshot = project.BidName ?? project.ProjectNameCN;
                edit.TenderAgencySnapshot = project.TenderAgency;
                edit.BidDate = project.BidDate;
                edit.BidDueDate = project.BidDueDate;
                edit.BidOpeningDate = project.BidOpeningDate;
                edit.BidAmount = project.BidAmount;
                edit.QuotationAmount = costDraft.QuotationAmount ?? project.BidAmount;
                edit.EstimatedCostAmount = costDraft.EstimatedCostAmount;
                edit.AddressSnapshot = project.Address;
                edit.Notes = BuildBidAgentCostAnalysisNotes(costDraft);
                edit.CostItems = costDraft.Items.Select(x => new ProjectWorkflowCostItemEditDto
                {
                    ItemName = x.ItemName,
                    Unit = x.Unit,
                    Quantity = x.Quantity,
                    UnitPrice = x.UnitPrice,
                    SuggestedAmount = x.EstimatedAmount ?? (x.Quantity.HasValue && x.UnitPrice.HasValue ? x.Quantity.Value * x.UnitPrice.Value : null),
                    Amount = x.EstimatedAmount ?? (x.Quantity.HasValue && x.UnitPrice.HasValue ? x.Quantity.Value * x.UnitPrice.Value : null),
                    IsAmountManuallyDecided = false,
                    Category = x.Category,
                    SourceReference = x.SourceReference,
                    Notes = BuildAdaptiveSourcingNotes(x)
                }).ToList();
                await _projectWorkflowFormService.SaveAsync(edit, GetCurrentEmployeeId(), cancellationToken);

                var formEntity = await _db.ProjectWorkflowForms.FirstAsync(x => x.Id == newFormId, cancellationToken);
                formEntity.VersionSource = "AGENT_REANALYSIS";

                var copiedMappings = _db.ProjectBidCostItemBoqItems.Where(x => x.ProjectWorkflowFormId == newFormId);
                _db.ProjectBidCostItemBoqItems.RemoveRange(copiedMappings);
                var copiedBoq = _db.ProjectBidBoqItems.Where(x => x.ProjectWorkflowFormId == newFormId);
                _db.ProjectBidBoqItems.RemoveRange(copiedBoq);
                await _db.SaveChangesAsync(cancellationToken);

                var now = DateTime.UtcNow;
                var employeeId = GetCurrentEmployeeId();
                var boqRows = costDraft.BoqItems.Where(x => !string.IsNullOrWhiteSpace(x.ItemName)).Select((x, index) => new GTec.Domain.Entities.ProjectBidBoqItem
                {
                    ProjectId = projectId, ProjectWorkflowFormId = newFormId, SortOrder = index + 1,
                    ItemNo = x.ItemNo, RefItemCode = x.RefItemCode, SourceItemKey = x.SourceItemKey, ItemKind = x.ItemKind,
                    PricingType = x.PricingType, StructureType = x.StructureType, HierarchyPath = x.HierarchyPath,
                    Specification = x.Specification, SourceReference = x.SourceReference, ItemName = x.ItemName!.Trim(),
                    Unit = x.Unit, Quantity = x.Quantity, Remark = x.Remark, SourceFile = x.SourceFile,
                    IsActive = true, CreatedAt = now, CreatedById = employeeId
                }).ToList();
                _db.ProjectBidBoqItems.AddRange(boqRows);
                await _db.SaveChangesAsync(cancellationToken);

                var mappings = BuildExclusiveBidCostMappings(
                    projectId,
                    newFormId,
                    costDraft.Items,
                    boqRows,
                    now,
                    employeeId);
                if (mappings.Count > 0) _db.ProjectBidCostItemBoqItems.AddRange(mappings);

                var transferredSourceObjects = await TransferBidAgentSourceFilesToProjectAsync(workspace.Id, projectId, cancellationToken);
                await CompleteBidAgentWorkspaceAsync(workspace.Id, projectId, cancellationToken);
                await _db.SaveChangesAsync(cancellationToken);
                await CleanupConfirmedWorkspaceSourceFilesAsync(workspace.Id, transferredSourceObjects, cancellationToken);

                return Json(new { success = true, redirectUrl = Url.Action("Form", "ProjectWorkflowForms", new { area = "Project", projectId, formTypeCode = ProjectWorkflowFormTypes.BidCostAnalysis, id = newFormId }) });
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        // 483: one BOQ row must belong to exactly one engineering cost category.
        // Match priority: SourceItemKey > ItemNo > RefItemCode. Once claimed, a BOQ row cannot be mapped again.
        private static List<GTec.Domain.Entities.ProjectBidCostItemBoqItem> BuildExclusiveBidCostMappings(
            int projectId,
            int formId,
            IReadOnlyList<BidAgentCostItemDraftDto> costItems,
            IReadOnlyList<GTec.Domain.Entities.ProjectBidBoqItem> boqRows,
            DateTime now,
            long? employeeId)
        {
            var result = new List<GTec.Domain.Entities.ProjectBidCostItemBoqItem>();
            var claimedBoqIds = new HashSet<long>();

            for (var pass = 0; pass < 3; pass++)
            {
                for (var costIndex = 0; costIndex < costItems.Count; costIndex++)
                {
                    var costItem = costItems[costIndex];
                    var sourceKeys = new HashSet<string>(costItem.BoqSourceItemKeys ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
                    var itemNos = new HashSet<string>(costItem.BoqItemNos ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
                    var refCodes = new HashSet<string>(costItem.BoqRefItemCodes ?? new List<string>(), StringComparer.OrdinalIgnoreCase);

                    IEnumerable<GTec.Domain.Entities.ProjectBidBoqItem> matchedRows = pass switch
                    {
                        0 => boqRows.Where(x => !claimedBoqIds.Contains(x.Id)
                            && !string.IsNullOrWhiteSpace(x.SourceItemKey)
                            && sourceKeys.Contains(x.SourceItemKey)),
                        1 => boqRows.Where(x => !claimedBoqIds.Contains(x.Id)
                            && !string.IsNullOrWhiteSpace(x.ItemNo)
                            && itemNos.Contains(x.ItemNo)),
                        _ => boqRows.Where(x => !claimedBoqIds.Contains(x.Id)
                            && !string.IsNullOrWhiteSpace(x.RefItemCode)
                            && refCodes.Contains(x.RefItemCode))
                    };

                    foreach (var row in matchedRows.OrderBy(x => x.SortOrder).ThenBy(x => x.Id))
                    {
                        if (!claimedBoqIds.Add(row.Id)) continue;
                        result.Add(new GTec.Domain.Entities.ProjectBidCostItemBoqItem
                        {
                            ProjectId = projectId,
                            ProjectWorkflowFormId = formId,
                            CostItemIndex = costIndex,
                            BoqItemId = row.Id,
                            AllocatedQuantity = row.Quantity,
                            CreatedAt = now,
                            CreatedById = employeeId
                        });
                    }
                }
            }

            return result;
        }

        private async Task NormalizeBidDraftUnitsAsync(BidAgentCostAnalysisDraftDto draft, int projectId, CancellationToken cancellationToken)
        {
            var cache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            async Task<string?> Resolve(string? raw)
            {
                if (string.IsNullOrWhiteSpace(raw)) return null;
                raw = raw.Trim();
                if (cache.TryGetValue(raw, out var existing)) return existing;
                var unit = await _unitMasterService.ResolveOrCreateAsync(raw, projectId, "BID_FORMALIZATION", cancellationToken);
                var code = unit?.UnitCode ?? throw new InvalidOperationException($"單位「{raw}」尚待人工確認，請於單位主檔設定正式英文代碼並啟用後再正式化。");
                cache[raw] = code;
                return code;
            }
            foreach (var item in draft.Items ?? new List<BidAgentCostItemDraftDto>()) item.Unit = await Resolve(item.Unit);
            foreach (var item in draft.BoqItems ?? new List<BidAgentBoqItemDraftDto>()) item.Unit = await Resolve(item.Unit);
        }

        [Authorize(Policy = "Project.Projects.Create")]
        [HttpGet]
        public async Task<IActionResult> CreateFormal(CancellationToken cancellationToken)
        {
            var model = CreateDefaultProjectEditDto("EXECUTING");
            await PopulateLookupViewDataAsync(model, cancellationToken);
            return View(model);
        }

        [Authorize(Policy = "Project.Projects.Create")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateFormal(ProjectEditDto model, CancellationToken cancellationToken)
        {
            PrepareFormalProjectForSave(model);
            SyncDerivedProjectYearForSave(model);

            if (!ModelState.IsValid)
            {
                await PopulateLookupViewDataAsync(model, cancellationToken);
                return View(model);
            }

            try
            {
                var id = await _projectService.CreateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "正式專案新增成功。";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateLookupViewDataAsync(model, cancellationToken);
                return View(model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.EditProject, ProjectResourceType.Project, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _projectService.GetForEditAsync(id, cancellationToken);
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ApplyProjectFormModeToViewData(model);
                return View(model);
            }
            catch (KeyNotFoundException)
            {
                TempData["ProjectError"] = "找不到指定的專案資料。";
                return RedirectToAction(nameof(Index));
            }
        }

        [ProjectPermission(ProjectPermissionCodes.EditProject, ProjectResourceType.Project, "id")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ProjectEditDto model, CancellationToken cancellationToken)
        {
            if (!model.Id.HasValue)
            {
                model.Id = id;
            }

            if (model.Id != id)
            {
                return BadRequest();
            }

            var originalProject = await _projectService.GetForEditAsync(id, cancellationToken);
            if (IsBidProjectStage(originalProject.ProjectStageCode))
            {
                PrepareBidProjectForSave(model, preserveStageCode: originalProject.ProjectStageCode);
            }
            else
            {
                PrepareFormalProjectForSave(model, preserveStageCode: originalProject.ProjectStageCode);
            }
            SyncDerivedProjectYearForSave(model);

            if (!ModelState.IsValid)
            {
                PreserveReadOnlyAmountSummary(model, originalProject);
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ApplyProjectFormModeToViewData(model);
                ViewBag.ProjectDetail = await _projectService.GetByIdAsync(id, cancellationToken);
                return View(model);
            }

            try
            {
                await _projectService.UpdateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案更新成功。";
                return RedirectToAction(nameof(Details), new { id = model.Id.Value });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                PreserveReadOnlyAmountSummary(model, originalProject);
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ApplyProjectFormModeToViewData(model);
                ViewBag.ProjectDetail = await _projectService.GetByIdAsync(id, cancellationToken);
                return View(model);
            }
        }

        [Authorize(Policy = "Project.Projects.Delete")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var dto = await _projectService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["ProjectError"] = "找不到指定的專案資料。";
                return RedirectToAction(nameof(Index));
            }

            return View(dto);
        }

        [Authorize(Policy = "Project.Projects.Delete")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            try
            {
                await _projectService.DeleteAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案已刪除。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index));
        }

        [ProjectPermission(ProjectPermissionCodes.ChangeProjectStatus, ProjectResourceType.Project, "id")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitBid(int id, CancellationToken cancellationToken)
        {
            return await ExecuteProjectStageWorkflowAsync(
                id,
                () => _projectService.SubmitBidAsync(id, GetCurrentEmployeeId(), cancellationToken),
                "已標記為已投標。");
        }

        [ProjectPermission(ProjectPermissionCodes.ConvertBidToFormal, ProjectResourceType.Project, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> ConvertBidToFormalProject(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _projectService.GetBidConversionForCreateAsync(id, cancellationToken);
                await PopulateBidConversionLookupViewDataAsync(model, cancellationToken);
                return View(model);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Details), new { id });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ConvertBidToFormal, ProjectResourceType.Project, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "model", ComparisonPropertyName = nameof(ProjectBidConversionEditDto.BidProjectId))]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConvertBidToFormalProject(int id, ProjectBidConversionEditDto model, CancellationToken cancellationToken)
        {
            if (model.BidProjectId <= 0)
            {
                model.BidProjectId = id;
            }

            if (model.BidProjectId != id)
            {
                return BadRequest();
            }

            if (!ModelState.IsValid)
            {
                await PopulateBidConversionLookupViewDataAsync(model, cancellationToken);
                return View(model);
            }

            try
            {
                var formalProjectId = await _projectService.ConvertBidToFormalProjectAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "已建立新的正式專案，原備標專案與轉換紀錄已保留。";
                return RedirectToAction(nameof(Overview), new { id = formalProjectId });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateBidConversionLookupViewDataAsync(model, cancellationToken);
                return View(model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ChangeProjectStatus, ProjectResourceType.Project, "id")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StartExecution(int id, CancellationToken cancellationToken)
        {
            return await ExecuteProjectStageWorkflowAsync(
                id,
                () => _projectService.StartExecutionAsync(id, GetCurrentEmployeeId(), cancellationToken),
                "已轉為執行中專案。");
        }

        private async Task<IActionResult> ExecuteProjectStageWorkflowAsync(int id, Func<Task> action, string successMessage)
        {
            try
            {
                await action();
                TempData["ProjectSuccess"] = successMessage;
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Overview), new { id });
        }

        private void SyncDerivedProjectYearForSave(ProjectEditDto model)
        {
            if (!ProjectNoYearResolver.TryResolveYear(model.ProjectNo, out var resolvedYear))
            {
                return;
            }

            model.Year = resolvedYear;
            ModelState.Remove(nameof(ProjectEditDto.Year));
        }

        private static void ApplyBidAgentDraft(ProjectEditDto model, BidAgentDraftDto draft)
        {
            model.BidNo = draft.BidNo;
            model.BidName = draft.BidName;
            model.ProjectNameCN = string.IsNullOrWhiteSpace(draft.ProjectNameCN) ? draft.BidName : draft.ProjectNameCN;
            model.ProjectDescription = draft.ProjectDescription;
            model.TenderAgency = draft.TenderAgency;
            model.BidDate = draft.BidDate;
            model.BidDueDate = draft.BidDueDate;
            model.BidOpeningDate = draft.BidOpeningDate;
            model.BidAmount = draft.BidAmount;
            model.Country = string.IsNullOrWhiteSpace(draft.Country) ? "台灣" : draft.Country;
            model.City = draft.City;
            model.District = draft.District;
            model.Address = draft.Address;
            model.Latitude = draft.Latitude;
            model.Longitude = draft.Longitude;
            model.ProjectItemSummary = draft.ProjectItemSummary;
        }

        private async Task ApplyBidAgentPartyMatchesAsync(ProjectEditDto model, BidAgentDraftDto draft, CancellationToken cancellationToken)
        {
            async Task<(long? Id, string? Warning)> MatchAsync(string? name, string label)
            {
                var normalized = (name ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(normalized)) return (null, null);
                var matches = await _db.Vendors.AsNoTracking()
                    .Where(x => x.IsActive && x.VendorName == normalized)
                    .Select(x => new { x.Id, x.VendorName })
                    .Take(2)
                    .ToListAsync(cancellationToken);
                if (matches.Count == 1) return (matches[0].Id, null);
                return (null, $"AI 辨識{label}：{normalized}；主檔無唯一完全符合資料，請人工選擇。" );
            }

            var owner = await MatchAsync(draft.OwnerName, "業主");
            var customer = await MatchAsync(draft.CustomerName, "客戶");
            model.OwnerID = owner.Id;
            model.OrdererID = customer.Id;
            var warnings = new[] { owner.Warning, customer.Warning }.Where(x => !string.IsNullOrWhiteSpace(x)).Cast<string>().ToList();
            ViewData["BidAgentPartyWarnings"] = warnings;
        }

        private async Task ApplyBidAgentGeocodeAsync(ProjectEditDto model, CancellationToken cancellationToken)
        {
            if (model.Latitude.HasValue && model.Longitude.HasValue) return;
            var address = (model.Address ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(address)) return;
            var apiKey = Environment.GetEnvironmentVariable("GOOGLE_MAPS_API_KEY") ?? _configuration["GoogleMaps:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey)) return;
            try
            {
                var url = "https://maps.googleapis.com/maps/api/geocode/json?address=" + Uri.EscapeDataString(address) + "&language=zh-TW&region=tw&key=" + Uri.EscapeDataString(apiKey);
                using var response = await _httpClientFactory.CreateClient().GetAsync(url, cancellationToken);
                if (!response.IsSuccessStatusCode) return;
                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                var root = doc.RootElement;
                if (!root.TryGetProperty("status", out var status) || status.GetString() != "OK" || !root.TryGetProperty("results", out var results) || results.GetArrayLength() == 0) return;
                var first = results[0]; var loc = first.GetProperty("geometry").GetProperty("location");
                model.Latitude = loc.GetProperty("lat").GetDouble(); model.Longitude = loc.GetProperty("lng").GetDouble();
                model.Address = first.TryGetProperty("formatted_address", out var fa) ? fa.GetString() ?? model.Address : model.Address;
                if (first.TryGetProperty("address_components", out var components))
                {
                    foreach (var c in components.EnumerateArray())
                    {
                        var name = c.GetProperty("long_name").GetString(); var types = c.GetProperty("types").EnumerateArray().Select(x => x.GetString() ?? "").ToArray();
                        if (types.Contains("administrative_area_level_1")) model.City ??= name;
                        if (types.Contains("administrative_area_level_3") || types.Contains("administrative_area_level_2")) model.District ??= name;
                        if (types.Contains("country")) model.Country ??= name;
                    }
                }
            }
            catch { /* Agent 預填定位失敗時保持 null，交由使用者按「定位」人工處理。 */ }
        }

        private static string BuildAdaptiveSourcingNotes(BidAgentCostItemDraftDto item)
        {
            var metadata = new
            {
                selectionType = item.SelectionType,
                suggestedBrand = item.SuggestedBrand,
                suggestedModel = item.SuggestedModel,
                specification = item.Specification,
                complianceStatus = item.ComplianceStatus,
                priceSourceName = item.PriceSourceName,
                priceSourceUrl = item.PriceSourceUrl,
                priceCheckedAt = item.PriceCheckedAt,
                alternativeProductsJson = item.AlternativeProductsJson,
                sourcesJson = item.SourcesJson,
                reviewStatus = "AI_SUGGESTION",
                reviewNote = (string?)null,
                researchHistoryJson = (string?)null
            };

            var hasMetadata = metadata.selectionType != null
                || metadata.suggestedBrand != null
                || metadata.suggestedModel != null
                || metadata.specification != null
                || metadata.complianceStatus != null
                || metadata.priceSourceName != null
                || metadata.priceSourceUrl != null
                || metadata.priceCheckedAt != null
                || metadata.alternativeProductsJson != null
                || metadata.sourcesJson != null;

            var humanNotes = item.Notes?.Trim() ?? string.Empty;
            if (!hasMetadata) return humanNotes;

            var json = JsonSerializer.Serialize(metadata);
            return $"[[ADAPTIVE_SOURCING]]{json}[[/ADAPTIVE_SOURCING]]{(string.IsNullOrWhiteSpace(humanNotes) ? string.Empty : Environment.NewLine + humanNotes)}";
        }

        private static string BuildBidAgentCostAnalysisNotes(BidAgentCostAnalysisDraftDto draft)
        {
            var readiness = BidAgentCostAnalysisReadiness.Normalize(draft.Readiness, draft.CanGenerate);
            var lines = new List<string>
            {
                "AI 初始草稿（由新增備標 Agent 產生，需人工確認）。",
                $"資料完整度：{readiness}"
            };
            if (!string.IsNullOrWhiteSpace(draft.Summary)) lines.Add("分析摘要：" + draft.Summary.Trim());
            if (!string.IsNullOrWhiteSpace(draft.Assumptions)) lines.Add("分析假設：" + draft.Assumptions.Trim());
            if (draft.MissingInformation?.Count > 0)
                lines.Add("待補資料：" + string.Join("、", draft.MissingInformation.Take(12)));
            if (draft.Items?.Count > 0)
            {
                lines.Add("主要工項：");
                foreach (var item in draft.Items.Take(20))
                    lines.Add($"- {item.ItemName ?? "未命名工項"} / {item.Quantity?.ToString("N2") ?? "-"} {item.Unit ?? ""} / {item.EstimatedAmount?.ToString("N0") ?? "-"}");
            }
            var text = string.Join(Environment.NewLine, lines);
            return text.Length <= 2000 ? text : text[..2000];
        }

        private async Task<BidAgentWorkspaceRecord?> GetBidAgentWorkspaceAsync(Guid id, CancellationToken cancellationToken)
        {
            var connection = _db.Database.GetDbConnection();
            var shouldClose = connection.State != ConnectionState.Open;
            if (shouldClose) await connection.OpenAsync(cancellationToken);
            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = @"SELECT [Id],[DraftJson],[CostAnalysisJson],[GenerateCostAnalysis],[Status],[DurationMilliseconds],[InputTokens],[OutputTokens],[EstimatedTwdCost],[Model] FROM [prj].[BidAgentWorkspace] WHERE [Id]=@Id AND [ExpiresAt]>SYSUTCDATETIME() AND ([CreatedBy]=@CreatedBy OR ([CreatedBy] IS NULL AND @CreatedBy IS NULL));";
                command.Parameters.Add(new SqlParameter("@Id", id));
                command.Parameters.Add(new SqlParameter("@CreatedBy", (object?)User.FindFirstValue(ClaimTypes.NameIdentifier) ?? DBNull.Value));
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken)) return null;
                return new BidAgentWorkspaceRecord
                {
                    Id = reader.GetGuid(0),
                    DraftJson = reader.GetString(1),
                    CostAnalysisJson = reader.GetString(2),
                    GenerateCostAnalysis = reader.GetBoolean(3),
                    Status = reader.GetString(4),
                    DurationMilliseconds = reader.GetInt64(5),
                    InputTokens = reader.GetInt64(6),
                    OutputTokens = reader.GetInt64(7),
                    EstimatedTwdCost = reader.IsDBNull(8) ? null : reader.GetDecimal(8),
                    Model = reader.IsDBNull(9) ? null : reader.GetString(9)
                };
            }
            catch (SqlException ex) when (ex.Number == 208 || ex.Number == 2760)
            {
                return null;
            }
            finally
            {
                if (shouldClose) await connection.CloseAsync();
            }
        }

        private async Task<List<string>> TransferBidAgentSourceFilesToProjectAsync(Guid workspaceId, int projectId, CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var links = new List<BidAgentWorkspaceFileRow>();
            var connection = _db.Database.GetDbConnection();
            var shouldClose = connection.State != ConnectionState.Open;
            if (shouldClose) await connection.OpenAsync(cancellationToken);
            try
            {
                await using var command = connection.CreateCommand();
                command.Transaction = _db.Database.CurrentTransaction?.GetDbTransaction();
                command.CommandText = @"SELECT [FileMasterId],[OriginalFileName] FROM [prj].[BidAgentWorkspaceFile] WHERE [WorkspaceId]=@WorkspaceId AND [TransferredProjectDocumentId] IS NULL ORDER BY [Id];";
                command.Parameters.Add(new SqlParameter("@WorkspaceId", workspaceId));
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                    links.Add(new BidAgentWorkspaceFileRow { FileMasterId = reader.GetInt32(0), OriginalFileName = reader.GetString(1) });
            }
            finally
            {
                if (shouldClose) await connection.CloseAsync();
            }

            var sourceObjects = new List<string>();
            foreach (var link in links)
            {
                var file = await _db.FileMasters.AsNoTracking().FirstOrDefaultAsync(x => x.Id == link.FileMasterId && x.IsActive && x.DeletedAt == null, cancellationToken)
                    ?? throw new InvalidOperationException($"找不到 Agent 原始檔案：{link.OriginalFileName}");
                var docId = await _projectDocumentService.CreateAsync(new ProjectDocumentEditDto
                {
                    ProjectId = projectId,
                    DocumentName = link.OriginalFileName,
                    DocumentCategory = "OWNER_DOCUMENT",
                    Description = "新增備標 Agent 原始來源文件",
                    SortOrder = 0
                }, userId, cancellationToken);
                var versionId = await _projectDocumentService.CreateVersionAsync(new ProjectDocumentVersionEditDto
                {
                    ProjectDocumentId = docId,
                    ProjectId = projectId,
                    VersionNo = "1.0",
                    ChangeSummary = "新增備標 Agent 原始上傳文件"
                }, userId, cancellationToken);
                // Bid Agent 原始來源檔在分析階段已經寫入 FileMaster / Storage。
                // 正式化時不可再經 UploadVersionFileAsync 重新上傳，因一般專案文件版本有 50 MB 上限；
                // 大型標案 ZIP/RAR/7Z 可能高達數 GB。這裡直接將既有 FileMaster 掛接到正式專案文件版本，
                // 同時把檔案的業務歸屬從暫存 Workspace 轉成 PROJECT_DOCUMENT_VERSION。
                var version = await _db.ProjectDocumentVersions
                    .Include(x => x.ProjectDocument)
                    .FirstOrDefaultAsync(x => x.Id == versionId && x.DeletedAt == null, cancellationToken)
                    ?? throw new InvalidOperationException($"找不到 Agent 來源文件版本：{link.OriginalFileName}");

                var trackedFile = await _db.FileMasters
                    .FirstOrDefaultAsync(x => x.Id == file.Id && x.IsActive && x.DeletedAt == null, cancellationToken)
                    ?? throw new InvalidOperationException($"找不到 Agent 原始檔案主檔：{link.OriginalFileName}");

                var priorCurrent = await _db.ProjectDocumentVersions
                    .Where(x => x.ProjectDocumentId == docId && x.Id != versionId && x.IsCurrent && x.DeletedAt == null)
                    .ToListAsync(cancellationToken);
                foreach (var prior in priorCurrent) prior.IsCurrent = false;

                version.FileMasterId = trackedFile.Id;
                version.IsCurrent = true;
                version.UpdatedAt = DateTime.UtcNow;
                version.UpdatedById = userId;
                version.ProjectDocument.CurrentVersionId = version.Id;
                version.ProjectDocument.CurrentVersionNo = version.VersionNo;
                version.ProjectDocument.UpdatedAt = DateTime.UtcNow;
                version.ProjectDocument.UpdatedById = userId;

                trackedFile.ModuleCode = "PROJECT";
                trackedFile.ReferenceType = "PROJECT_DOCUMENT_VERSION";
                trackedFile.StorageLifecycle = "FORMAL";
                trackedFile.ExpiresAt = null;
                trackedFile.PromotedAt = DateTime.UtcNow;
                trackedFile.LastAccessedAt = DateTime.UtcNow;
                trackedFile.ReferenceId = version.Id.ToString();
                trackedFile.FileCategory = version.ProjectDocument.DocumentCategory;
                trackedFile.VersionNo = version.VersionNo;
                trackedFile.Description = "新增備標 Agent 原始上傳文件";
                trackedFile.AccessScope = "INTERNAL";
                trackedFile.IsPublic = false;
                trackedFile.IsDownloadable = true;
                trackedFile.UpdatedAt = DateTime.UtcNow;
                trackedFile.UpdatedById = userId;

                await _db.SaveChangesAsync(cancellationToken);
                await _db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [prj].[BidAgentWorkspaceFile] SET [TransferredProjectDocumentId]={docId},[TransferredAt]=SYSUTCDATETIME() WHERE [WorkspaceId]={workspaceId} AND [FileMasterId]={file.Id};", cancellationToken);

                // 採用既有 Storage object，不加入 transferredSourceObjects，避免 Commit 後 Cleanup 刪除正式專案文件。
            }
            return sourceObjects;
        }

        private async Task CleanupConfirmedWorkspaceSourceFilesAsync(Guid workspaceId, IReadOnlyList<string> objectNames, CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            foreach (var objectName in objectNames)
            {
                try { await _fileStorageAppService.DeleteAsync(objectName, userId, cancellationToken); }
                catch { /* 正式專案文件已另存成功，來源暫存清理可由後續維運補做。 */ }
            }
        }

        [Authorize(Policy = "Project.Projects.Create")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteBidAgentDraft(Guid bidAgentWorkspaceId, CancellationToken cancellationToken)
        {
            var workspace = await GetBidAgentWorkspaceAsync(bidAgentWorkspaceId, cancellationToken);
            if (workspace == null || !string.Equals(workspace.Status, "READY", StringComparison.OrdinalIgnoreCase))
            {
                TempData["ProjectError"] = "Agent 草稿不存在、已逾期或已完成。";
                return RedirectToAction(nameof(Index), new { key = "project_sop_01", ProjectKindCode = "BID" });
            }
            var fileMasters = await _db.FileMasters.AsNoTracking()
                .Where(x => x.IsActive && x.ReferenceType == "BID_AGENT_WORKSPACE" && x.ReferenceId == bidAgentWorkspaceId.ToString())
                .Select(x => x.ObjectName).ToListAsync(cancellationToken);
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            foreach (var objectName in fileMasters)
            {
                try { await _fileStorageAppService.DeleteAsync(objectName, userId, cancellationToken); }
                catch { }
            }
            await _db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [prj].[BidAgentWorkspace] SET [Status]=N'DELETED',[DeletedAt]=SYSUTCDATETIME(),[DeletedBy]={userId},[UpdatedAt]=SYSUTCDATETIME() WHERE [Id]={bidAgentWorkspaceId};", cancellationToken);
            TempData["ProjectSuccess"] = "備標 Agent 草稿與暫存檔案已刪除；AI 使用量紀錄已保留。";
            return RedirectToAction(nameof(Index), new { key = "project_sop_01", ProjectKindCode = "BID" });
        }

        private sealed class BidAgentWorkspaceFileRow
        {
            public int FileMasterId { get; set; }
            public string OriginalFileName { get; set; } = string.Empty;
        }

        private async Task CompleteBidAgentWorkspaceAsync(Guid id, int projectId, CancellationToken cancellationToken)
        {
            var connection = _db.Database.GetDbConnection();
            var shouldClose = connection.State != ConnectionState.Open;
            if (shouldClose) await connection.OpenAsync(cancellationToken);
            try
            {
                await using var command = connection.CreateCommand();
                command.Transaction = _db.Database.CurrentTransaction?.GetDbTransaction();
                command.CommandText = @"UPDATE [prj].[BidAgentWorkspace] SET [Status]=N'CONFIRMED',[ProjectId]=@ProjectId,[UpdatedAt]=SYSUTCDATETIME() WHERE [Id]=@Id;";
                command.Parameters.Add(new SqlParameter("@Id", id));
                command.Parameters.Add(new SqlParameter("@ProjectId", projectId));
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            finally
            {
                if (shouldClose) await connection.CloseAsync();
            }
        }

        private static ProjectEditDto CreateDefaultProjectEditDto(string projectStageCode)
        {
            return new ProjectEditDto
            {
                Year = string.Empty,
                ProjectStageCode = projectStageCode,
                IsActive = true,
                ExchangeRate = 1.0m
            };
        }

        private static bool IsBidProjectStage(string? projectStageCode)
        {
            var code = (projectStageCode ?? string.Empty).Trim().ToUpperInvariant();

            return code == "BIDDING"
                   || code == "SUBMITTED"
                   || code == "AWARDED"
                   || code == "LOST"
                   || code == "CANCELLED"
                   || code == "CONVERTED";
        }

        private void ApplyProjectFormModeToViewData(ProjectEditDto model)
        {
            ViewData["ProjectFormMode"] = IsBidProjectStage(model.ProjectStageCode) ? "Bid" : "Formal";
        }


        private static void PreserveReadOnlyAmountSummary(ProjectEditDto target, ProjectEditDto source)
        {
            target.BudgetAmount = source.BudgetAmount;
            target.ContractAmountOrig = source.ContractAmountOrig;
            target.ContractAmountLocal = source.ContractAmountLocal;
            target.BudgetAmountSummary = source.BudgetAmountSummary;
            target.OriginalContractAmountSummary = source.OriginalContractAmountSummary;
            target.CurrentContractAmountSummary = source.CurrentContractAmountSummary;
            target.EffectiveContractCount = source.EffectiveContractCount;
            target.CurrentBudgetItemCount = source.CurrentBudgetItemCount;
            target.CurrentBudgetReference = source.CurrentBudgetReference;
            target.GrossMarginRate = source.GrossMarginRate;
        }

        private static void PrepareBidProjectForSave(ProjectEditDto model, string? preserveStageCode = null)
        {
            model.ProjectStageCode = string.IsNullOrWhiteSpace(preserveStageCode) ? "BIDDING" : preserveStageCode.Trim().ToUpperInvariant();
            model.RecognitionMethodID = null;
            model.StartDate = null;
            model.EndDate = null;
            model.ContractStartDate = null;
            model.ContractEndDate = null;
            model.WarrantyStartDate = null;
            model.WarrantyEndDate = null;
            model.ActualCompletionDate = null;
            model.AcceptanceDate = null;
            model.CloseDate = null;
            model.LatestRevisionDate = null;
            model.DurationDays = null;
            model.BudgetAmount = null;
            model.ContractAmountOrig = null;
            model.ContractAmountLocal = null;
            model.OriginalCurrencyID = null;
            model.ExchangeRate = 1.0m;
            model.GrossMarginRate = null;
            model.ProgressPercent = null;
            model.HasTempPower = false;
            model.HasTempWater = false;
            model.HasInsurance = false;
            model.HasConstPermit = false;
        }

        private static void PrepareFormalProjectForSave(ProjectEditDto model, string? preserveStageCode = null)
        {
            model.ProjectStageCode = string.IsNullOrWhiteSpace(preserveStageCode) ? "EXECUTING" : preserveStageCode.Trim().ToUpperInvariant();
            model.BidNo = null;
            model.TenderAgency = null;
            model.BidDate = null;
            model.BidDueDate = null;
            model.BidOpeningDate = null;
            model.BidAmount = null;
            model.BidResultCode = null;
            model.LostReason = null;
        }

        private async Task PopulateIndexLookupViewDataAsync(ProjectListFilterDto filter, CancellationToken cancellationToken)
        {
            ViewBag.ProjectYearOptions = await _projectService.GetProjectYearOptionsAsync(cancellationToken);

            ViewBag.ProjectStatusFilterOptions = ToSelectList(
                await _projectService.GetLookupOptionsAsync("PROJECT_STATUS", cancellationToken),
                filter.ProjectStatusID);

            ViewBag.ProjectStageFilterOptions = ToSelectListByCode(
                await _projectService.GetLookupOptionsAsync("PROJECT_STAGE", cancellationToken),
                filter.ProjectStageCode, true);

            ViewBag.SelectedOwnerVendor = filter.OwnerID.HasValue
                ? await _projectService.GetVendorLookupOptionByIdAsync(filter.OwnerID.Value, cancellationToken)
                : null;

            ViewBag.SelectedOrdererVendor = filter.OrdererID.HasValue
                ? await _projectService.GetVendorLookupOptionByIdAsync(filter.OrdererID.Value, cancellationToken)
                : null;
        }

        private async Task PopulateBidConversionLookupViewDataAsync(ProjectBidConversionEditDto model, CancellationToken cancellationToken)
        {
            ViewBag.ProjectStatusOptions = ToSelectList(
                await _projectService.GetLookupOptionsAsync("PROJECT_STATUS", cancellationToken),
                model.ProjectStatusID);

            ViewBag.VendorOptions = await BuildVendorOptionsAsync(new ProjectEditDto
            {
                OwnerID = model.OwnerID,
                OrdererID = model.OrdererID
            }, cancellationToken);

            ViewBag.EmployeeOptions = await BuildEmployeeOptionsAsync(new ProjectEditDto
            {
                ProjectManagerID = model.ProjectManagerID
            }, cancellationToken);
        }

        private async Task PopulateLookupViewDataAsync(ProjectEditDto model, CancellationToken cancellationToken)
        {
            ViewBag.ProjectStatusOptions = ToSelectList(
                await _projectService.GetLookupOptionsAsync("PROJECT_STATUS", cancellationToken),
                model.ProjectStatusID);

            var projectStageOptions = await _projectService.GetLookupOptionsAsync("PROJECT_STAGE", cancellationToken);
            if (IsBidProjectStage(model.ProjectStageCode))
            {
                var bidStageCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "BIDDING", "SUBMITTED", "AWARDED", "LOST", "CANCELLED", "CONVERTED"
                };
                projectStageOptions = projectStageOptions.Where(x => bidStageCodes.Contains(x.Code)).ToList();
            }

            ViewBag.ProjectStageOptions = ToSelectListByCode(
                projectStageOptions,
                model.ProjectStageCode, false);

            ViewBag.BidResultOptions = ToSelectListByCode(
                await _projectService.GetLookupOptionsAsync("PROJECT_BID_RESULT", cancellationToken),
                model.BidResultCode, true);

            ViewBag.ProjectTypeOptions = ToSelectList(
                await _projectService.GetLookupOptionsAsync("PROJECT_TYPE", cancellationToken),
                model.ProjectTypeID, true);

            ViewBag.RecognitionMethodOptions = ToSelectList(
                await _projectService.GetLookupOptionsAsync("RECOGNITION_METHOD", cancellationToken),
                model.RecognitionMethodID, true);

            ViewBag.CurrencyOptions = ToSelectList(
                await _projectService.GetLookupOptionsAsync("CURRENCY", cancellationToken),
                model.OriginalCurrencyID, true);

            ViewBag.VendorOptions = await BuildVendorOptionsAsync(model, cancellationToken);
            ViewBag.EmployeeOptions = await BuildEmployeeOptionsAsync(model, cancellationToken);
            ViewBag.DepartmentOptions = await BuildDepartmentOptionsAsync(model, cancellationToken);
        }

        private async Task<List<SelectListItem>> BuildVendorOptionsAsync(ProjectEditDto model, CancellationToken cancellationToken)
        {
            var vendorIds = new[]
                {
                    model.OwnerID,
                    model.OrdererID
                }
                .Where(x => x.HasValue && x.Value > 0)
                .Select(x => x!.Value)
                .Distinct()
                .ToList();

            var result = new List<SelectListItem>();

            foreach (var vendorId in vendorIds)
            {
                var vendor = await _projectService.GetVendorLookupOptionByIdAsync(vendorId, cancellationToken);

                if (vendor == null)
                {
                    continue;
                }

                result.Add(new SelectListItem
                {
                    Value = vendor.Id.ToString(),
                    Text = vendor.Name
                });
            }

            return result;
        }

        private async Task<List<SelectListItem>> BuildEmployeeOptionsAsync(ProjectEditDto model, CancellationToken cancellationToken)
        {
            var employeeIds = new[]
                {
                    model.ProjectManagerID,
                    model.SiteManagerID,
                    model.ProjectAssistantID,
                    model.ProjectEngineerID
                }
                .Where(x => x.HasValue && x.Value > 0)
                .Select(x => x!.Value)
                .Distinct()
                .ToList();

            var result = new List<SelectListItem>();

            foreach (var employeeId in employeeIds)
            {
                var employee = await _projectService.GetEmployeeLookupOptionByIdAsync(employeeId, cancellationToken);

                if (employee == null)
                {
                    continue;
                }

                result.Add(new SelectListItem
                {
                    Value = employee.Id.ToString(),
                    Text = employee.Name
                });
            }

            return result;
        }

        private async Task<List<SelectListItem>> BuildDepartmentOptionsAsync(ProjectEditDto model, CancellationToken cancellationToken)
        {
            var result = new List<SelectListItem>();
            var departmentCode = model.DepartmentID?.Trim();

            if (string.IsNullOrWhiteSpace(departmentCode))
            {
                return result;
            }

            var department = await _projectService.GetDepartmentLookupOptionByCodeAsync(departmentCode, cancellationToken);

            if (department == null)
            {
                result.Add(new SelectListItem
                {
                    Value = departmentCode,
                    Text = departmentCode
                });

                return result;
            }

            result.Add(new SelectListItem
            {
                Value = department.Code,
                Text = department.Name
            });

            return result;
        }

        private static List<SelectListItem> ToSelectList(IReadOnlyList<LookupOptionDto> items, int? selectedValue, bool includeEmpty = false)
        {
            var result = new List<SelectListItem>();
            if (includeEmpty)
            {
                result.Add(new SelectListItem { Value = string.Empty, Text = "請選擇" });
            }

            result.AddRange(items.Select(x => new SelectListItem
            {
                Value = x.Id.ToString(),
                Text = x.Name,
                Selected = selectedValue.HasValue && x.Id == selectedValue.Value
            }));

            return result;
        }

        private static List<SelectListItem> ToSelectListByCode(IReadOnlyList<LookupOptionDto> items, string? selectedCode, bool includeEmpty = false)
        {
            var result = new List<SelectListItem>();
            if (includeEmpty)
            {
                result.Add(new SelectListItem { Value = string.Empty, Text = "請選擇" });
            }

            var normalizedSelectedCode = selectedCode?.Trim();
            result.AddRange(items.Select(x => new SelectListItem
            {
                Value = x.Code,
                Text = x.Name,
                Selected = !string.IsNullOrWhiteSpace(normalizedSelectedCode) && string.Equals(x.Code, normalizedSelectedCode, StringComparison.OrdinalIgnoreCase)
            }));

            return result;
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

        private long? GetCurrentEmployeeId()
        {
            var rawEmployeeId = User.FindFirst("EmployeeID")?.Value ?? User.FindFirst("EmployeeId")?.Value;
            if (long.TryParse(rawEmployeeId, out var employeeId) && _db.Employees.AsNoTracking().Any(x => x.Id == employeeId))
                return employeeId;

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!string.IsNullOrWhiteSpace(userId))
            {
                var profileEmployeeId = _db.UserProfiles.AsNoTracking()
                    .Where(x => x.UserId == userId && x.IsActive)
                    .Select(x => (long?)x.EmployeeId)
                    .FirstOrDefault();
                if (profileEmployeeId.HasValue) return profileEmployeeId.Value;
            }

            var email = User.FindFirst(ClaimTypes.Email)?.Value ?? User.FindFirst("email")?.Value ?? User.Identity?.Name;
            if (!string.IsNullOrWhiteSpace(email))
                return _db.Employees.AsNoTracking().Where(x => x.Email == email && x.IsActive).Select(x => (long?)x.Id).FirstOrDefault();

            return null;
        }
    }
}
