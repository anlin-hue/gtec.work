using GTec.Application.Common.Authorization;
// 檔案路徑：GTec.Procurix.Web\Controllers\HomeController.cs

using GTec.Application.Masters;
using GTec.Application.Storage;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Procurix.Web.Models.Storage;
using GTec.Procurix.Web.Models.Home;
using GTec.Procurix.Web.Infrastructure.Mvc;
using GTec.Procurix.Web.Infrastructure;
using GTec.Procurix.Web.Authorization;
using GTec.Infrastructure.Persistence;
using GTec.Domain.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

namespace GTec.Procurix.Web.Controllers
{
    // 允許匿名存取，確保測試時不會被 Google 登入卡住
    [Authorize]
    //[AllowAnonymous]
    public class HomeController : Controller
    {
        private const int MaxUploadBytes = 50 * 1024 * 1024;
        private const string ProcurementLabPromptVersion = "PROC-LAB-V219";
        private const int ProcurementLabMasterSampleSize = 20;
        private static readonly HttpClient OpenAiApiTestHttpClient = new()
        {
            BaseAddress = new Uri("https://api.openai.com/"),
            Timeout = TimeSpan.FromSeconds(20)
        };

        private static readonly HttpClient OpenAiLabHttpClient = new()
        {
            BaseAddress = new Uri("https://api.openai.com/"),
            Timeout = TimeSpan.FromSeconds(120)
        };

        private static readonly HttpClient DeepSeekApiHttpClient = new()
        {
            BaseAddress = new Uri("https://api.deepseek.com/"),
            Timeout = TimeSpan.FromSeconds(120)
        };

        private static readonly HttpClient GeminiApiTestHttpClient = new()
        {
            BaseAddress = new Uri("https://generativelanguage.googleapis.com/"),
            Timeout = TimeSpan.FromSeconds(20)
        };

        private static readonly HttpClient FxRateHttpClient = new()
        {
            BaseAddress = new Uri("https://open.er-api.com/"),
            Timeout = TimeSpan.FromSeconds(8)
        };

        private readonly IConfiguration _configuration;
        private readonly ILogger<HomeController> _logger;
        private readonly IFileStorageAppService _fileStorageAppService;
        private readonly IGoogleWorkspaceEmployeeSource _googleWorkspaceEmployeeSource;
        private readonly StorageOptions _storageOptions;
        private readonly ApplicationDbContext _db;
        private readonly IProjectAuthorizationService _projectAuthorizationService;
        private readonly PdfPreviewStore _pdfPreviewStore;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public HomeController(
            IConfiguration configuration,
            ILogger<HomeController> logger,
            IFileStorageAppService fileStorageAppService,
            IGoogleWorkspaceEmployeeSource googleWorkspaceEmployeeSource,
            IOptions<StorageOptions> storageOptions,
            ApplicationDbContext db,
            IProjectAuthorizationService projectAuthorizationService,
            PdfPreviewStore pdfPreviewStore,
            IWebHostEnvironment webHostEnvironment)
        {
            _configuration = configuration;
            _logger = logger;
            _fileStorageAppService = fileStorageAppService;
            _googleWorkspaceEmployeeSource = googleWorkspaceEmployeeSource;
            _storageOptions = storageOptions.Value;
            _db = db;
            _projectAuthorizationService = projectAuthorizationService;
            _pdfPreviewStore = pdfPreviewStore;
            _webHostEnvironment = webHostEnvironment;
        }

        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var model = new HomeIndexViewModel
            {
                SystemVersion = ReadSystemVersion()
            };
            var now = DateTime.UtcNow;

            try
            {
                var heroSlides = await _db.HomeAnnouncements
                    .AsNoTracking()
                    .Where(x => x.IsActive && x.IsPublished && x.DisplayInHeroSlider)
                    .Where(x => x.PublishStartAt == null || x.PublishStartAt <= now)
                    .Where(x => x.PublishEndAt == null || x.PublishEndAt >= now)
                    .Where(x => x.HeroStartAt == null || x.HeroStartAt <= now)
                    .Where(x => x.HeroEndAt == null || x.HeroEndAt >= now)
                    .OrderBy(x => x.HeroSortOrder)
                    .ThenByDescending(x => x.PublishedAt)
                    .ThenByDescending(x => x.Id)
                    .Select(x => new HomeHeroSlideViewModel
                    {
                        Id = x.Id,
                        AnnouncementCode = x.AnnouncementCode,
                        SmallTitle = x.Subtitle ?? x.CategoryCode,
                        MainTitle = x.Title,
                        BodyText = x.Summary,
                        Point1 = x.Point1,
                        Point2 = x.Point2,
                        Point3 = x.Point3,
                        Point4 = x.Point4,
                        LinkText = x.LinkText,
                        LinkUrl = x.LinkUrl,
                        OpenInNewTab = x.OpenInNewTab,
                        ImagePath = x.ImagePath,
                        ImageDarkPath = x.ImageDarkPath
                    })
                    .ToListAsync(cancellationToken);

                if (heroSlides.Any())
                {
                    model.HeroSlides = heroSlides;
                }

                var noticeItems = await _db.HomeAnnouncements
                    .AsNoTracking()
                    .Where(x => x.IsActive && x.IsPublished && x.DisplayInNoticeBoard && x.IsPinned)
                    .Where(x => x.PublishStartAt == null || x.PublishStartAt <= now)
                    .Where(x => x.PublishEndAt == null || x.PublishEndAt >= now)
                    .Where(x => x.NoticeStartAt == null || x.NoticeStartAt <= now)
                    .Where(x => x.NoticeEndAt == null || x.NoticeEndAt >= now)
                    .Where(x => x.PinnedUntil == null || x.PinnedUntil >= now)
                    .OrderBy(x => x.PinnedSortOrder)
                    .ThenByDescending(x => x.PublishedAt)
                    .ThenByDescending(x => x.Id)
                    .Take(5)
                    .Select(x => new HomeNoticeItemViewModel
                    {
                        Id = x.Id,
                        CategoryCode = x.CategoryCode,
                        Title = x.Title,
                        Summary = x.Summary,
                        IconClass = x.IconClass,
                        IconToneClass = x.IconToneClass,
                        BadgeText = x.BadgeText,
                        BadgeClass = x.BadgeClass,
                        PublishedAt = x.PublishedAt
                    })
                    .ToListAsync(cancellationToken);

                if (noticeItems.Any())
                {
                    var noticeIds = noticeItems.Select(x => x.Id.ToString()).ToList();
                    var attachmentCounts = await _db.FileMasters
                        .AsNoTracking()
                        .Where(x => x.IsActive && x.ModuleCode == "HOME" && x.ReferenceType == "HOME_ANNOUNCEMENT" && x.FileCategory == "announcement-attachment" && noticeIds.Contains(x.ReferenceId))
                        .GroupBy(x => x.ReferenceId)
                        .Select(x => new { ReferenceId = x.Key, Count = x.Count() })
                        .ToDictionaryAsync(x => x.ReferenceId, x => x.Count, cancellationToken);

                    foreach (var item in noticeItems)
                    {
                        item.HasAttachments = attachmentCounts.ContainsKey(item.Id.ToString());
                    }

                    model.NoticeBoardItems = noticeItems;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "首頁公告資料表尚未建立或讀取失敗，首頁將使用預設公告文字。請執行 HomeAnnouncement migration。");
            }

            try
            {
                model.QuickLinks = await _db.HomeQuickLinks
                    .AsNoTracking()
                    .Where(x => x.IsActive && x.DisplayArea == "HOME_RIGHT")
                    .OrderBy(x => x.SortOrder)
                    .ThenBy(x => x.Id)
                    .Select(x => new HomeQuickLinkCardViewModel
                    {
                        Id = x.Id,
                        LinkCode = x.LinkCode,
                        Title = x.Title,
                        Subtitle = x.Subtitle,
                        LinkType = x.LinkType,
                        Url = x.Url,
                        FileMasterId = x.FileMasterId,
                        IconClass = x.IconClass,
                        IconToneClass = x.IconToneClass,
                        OpenInNewTab = x.OpenInNewTab
                    })
                    .ToListAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "首頁快速連結資料表尚未建立或讀取失敗，首頁右側快速連結將暫不顯示。請執行 HomeQuickLink migration。");
            }

            return View(model);
        }

        /// <summary>
        /// 測試頁入口。
        /// 可使用 /test 或 /Home/TestPages 進入。
        /// </summary>
        [HttpGet("/test")]
        [HttpGet("/Home/TestPages")]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public async Task<IActionResult> TestPages(CancellationToken cancellationToken)
        {
            var attachmentShareTest = await _db.FileMasters
                .AsNoTracking()
                .Where(x => x.IsActive && x.IsDownloadable)
                .Where(x => x.ModuleCode == "HOME"
                    && x.ReferenceType == "HOME_ANNOUNCEMENT"
                    && x.FileCategory == "announcement-attachment")
                .Where(x => _db.HomeAnnouncements.Any(a =>
                    a.Id.ToString() == x.ReferenceId
                    && a.IsActive
                    && a.IsPublished))
                .OrderBy(x => x.Id)
                .Select(x => new
                {
                    x.Id,
                    FileName = string.IsNullOrWhiteSpace(x.DisplayName) ? x.OriginalFileName : x.DisplayName
                })
                .FirstOrDefaultAsync(cancellationToken);

            ViewData["AttachmentShareTestId"] = attachmentShareTest?.Id;
            ViewData["AttachmentShareTestFileName"] = attachmentShareTest?.FileName;
            return View();
        }

        /// <summary>
        /// 系統完整測試 / 請採購全流程測試：End-to-End UAT 人工測試清單。
        /// </summary>
        [HttpGet("/test/system-complete")]
        [HttpGet("/test/system-complete/procurement")]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public IActionResult ProcurementEndToEndTest()
        {
            if (!SystemCompleteTestEnvironment.IsAllowed(_webHostEnvironment, Request, User))
                return Forbid();

            return View();
        }

        /// <summary>
        /// 系統完整測試 / 請採購測試資料：Scenario 共用入口。
        /// 198 起 S01～S15 共用 Scenario Framework；199 起擴充至 S01～S20；每個情境由 Scenario Definition 驅動，不複製 Controller/View/JS。
        /// </summary>
        [HttpGet("/test/system-complete/procurement/{scenarioCode}")]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public async Task<IActionResult> ProcurementEndToEndLab(string scenarioCode, CancellationToken cancellationToken)
        {
            if (!SystemCompleteTestEnvironment.IsAllowed(_webHostEnvironment, Request, User))
                return Forbid();

            if (!ProcurementLabScenarioCatalog.TryGet(scenarioCode, out var scenario) || !scenario.IsEnabled)
                return NotFound();

            var modelName = _configuration["OpenAI:LabModel"] ?? "gpt-5.6-terra";
            var apiKey = await ResolveOpenAiApiKey(diagnostic:true);
            var deepSeekModel = _configuration["DeepSeek:ChatModel"] ?? "deepseek-chat";
            var deepSeekApiKey = await ResolveDeepSeekApiKey(diagnostic:true);
            var version = ReadSystemVersion();
            var reusableCount = await GetReusableLabCountAsync(scenario.Code, cancellationToken);

            return View(new ProcurementLabPageViewModel
            {
                ScenarioCode = scenario.Code,
                ScenarioName = scenario.Name,
                ScenarioPurpose = scenario.Purpose,
                ScenarioEffect = scenario.Effect,
                ScenarioFlow = scenario.Flow,
                MinStepCount = scenario.MinStepCount,
                MaxStepCount = scenario.MaxStepCount,
                SystemVersion = version,
                IsOpenAiConfigured = !string.IsNullOrWhiteSpace(apiKey),
                OpenAiModel = modelName,
                IsDeepSeekConfigured = !string.IsNullOrWhiteSpace(deepSeekApiKey),
                DeepSeekModel = deepSeekModel,
                ReusableLabCount = reusableCount
            });
        }

        /// <summary>
        /// Scenario 共用 AI 測試資料產生入口。
        /// </summary>
        [HttpPost("/test/system-complete/procurement/{scenarioCode}/generate")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public async Task<IActionResult> GenerateProcurementEndToEndLab(string scenarioCode, [FromForm] string? provider, CancellationToken cancellationToken)
        {
            if (!SystemCompleteTestEnvironment.IsAllowed(_webHostEnvironment, Request, User))
                return Forbid();

            if (!ProcurementLabScenarioCatalog.TryGet(scenarioCode, out var scenario) || !scenario.IsEnabled)
                return NotFound(new { ok = false, message = "此測試情境尚未啟用。" });

            provider = string.Equals(provider, "deepseek", StringComparison.OrdinalIgnoreCase) ? "deepseek" : "openai";
            var apiKey = provider == "deepseek" ? await ResolveDeepSeekApiKey() : await ResolveOpenAiApiKey();
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                var providerName = provider == "deepseek" ? "DeepSeek" : "OpenAI";
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    ok = false,
                    message = $"尚未設定 {providerName} API Key。"
                });
            }

            try
            {
                var totalWatch = Stopwatch.StartNew();
                var prepareWatch = Stopwatch.StartNew();
                var context = await BuildLabContextAsync(scenario, cancellationToken);
                prepareWatch.Stop();

                ProcurementLabGenerationResult? lab = null;
                Exception? lastParseException = null;
                for (var attempt = 1; attempt <= 2; attempt++)
                {
                    try
                    {
                        lab = provider == "deepseek"
                            ? await GenerateLabWithDeepSeekAsync(apiKey, scenario, context, cancellationToken)
                            : await GenerateLabWithOpenAiAsync(apiKey, scenario, context, cancellationToken);
                        ValidateGeneratedLab(lab, scenario);
                        break;
                    }
                    catch (JsonException ex)
                    {
                        lastParseException = ex;
                        if (attempt == 2) throw;
                        _logger.LogWarning(ex, "{ScenarioCode} 測試資料第 {Attempt} 次 Parser 失敗，自動重試一次。", scenario.Code, attempt);
                    }
                    catch (InvalidOperationException ex) when (ex.Message.Contains("解析", StringComparison.OrdinalIgnoreCase) || ex.Message.Contains("步驟", StringComparison.OrdinalIgnoreCase))
                    {
                        lastParseException = ex;
                        if (attempt == 2) throw;
                        _logger.LogWarning(ex, "{ScenarioCode} 測試資料第 {Attempt} 次格式驗證失敗，自動重試一次。", scenario.Code, attempt);
                    }
                }

                if (lab is null) throw lastParseException ?? new InvalidOperationException("AI 測試資料建立失敗。");

                var rate = await GetUsdTwdRateAsync(cancellationToken);
                lab.Usage.PrepareDurationMs = prepareWatch.ElapsedMilliseconds;
                lab.Usage.ExchangeRateUsdTwd = rate;
                if (rate.HasValue && lab.Usage.EstimatedCostUsd.HasValue)
                    lab.Usage.EstimatedCostTwd = decimal.Round(lab.Usage.EstimatedCostUsd.Value * rate.Value, 2, MidpointRounding.AwayFromZero);
                totalWatch.Stop();
                lab.Usage.TotalDurationMs = totalWatch.ElapsedMilliseconds;

                var creatorName = User.Identity?.Name ?? User.FindFirstValue(ClaimTypes.Email) ?? User.FindFirstValue(ClaimTypes.Name) ?? "未知使用者";
                lab.Usage.CreatedByName = creatorName;
                var labId = await SaveLabPoolAsync(lab, User.FindFirstValue(ClaimTypes.NameIdentifier), creatorName, cancellationToken);
                lab.Usage.LabId = labId;
                lab.Usage.IsFromPool = false;

                var reusableLabCount = await GetReusableLabCountAsync(scenario.Code, cancellationToken);
                return Ok(new { ok = true, lab, reusableLabCount });
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return StatusCode(StatusCodes.Status504GatewayTimeout, new { ok = false, message = "建立測試資料逾時，請稍後再試。" });
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "{ScenarioCode} 測試資料 AI API 連線失敗。", scenario.Code);
                return StatusCode(StatusCodes.Status502BadGateway, new { ok = false, message = "無法連線至 AI API，測試資料未建立。" });
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "{ScenarioCode} 測試資料 AI 回傳格式無法解析。", scenario.Code);
                return StatusCode(StatusCodes.Status502BadGateway, new { ok = false, message = "AI 回傳資料格式不正確，測試資料未建立。" });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "{ScenarioCode} 測試資料建立失敗。", scenario.Code);
                return StatusCode(StatusCodes.Status502BadGateway, new { ok = false, message = ex.Message });
            }
        }







    private async Task<string?> ResolveRuntimeKeyAsync(string code,bool diagnostic=false)
    {
        var runtime=HttpContext.RequestServices.GetRequiredService<IAiProviderRuntimeResolver>();
        var p=await runtime.GetByCodeAsync(code,HttpContext.RequestAborted);
        var state=runtime.GetAvailabilityStatus(p);
        if(!state.Available) { if(diagnostic)return null;throw new InvalidOperationException(state.Reason); }
        return runtime.ResolveApiKey(p!);
    }
    private Task<string?> ResolveDeepSeekApiKey(bool diagnostic=false) => ResolveRuntimeKeyAsync("DEEPSEEK",diagnostic);
    private Task<string?> ResolveOpenAiApiKey(bool diagnostic=false) => ResolveRuntimeKeyAsync("OPENAI",diagnostic);

        private string ReadSystemVersion() => SystemVersionReader.Read();

        private static IReadOnlyList<ProcurementLabStepPlanItem> GetLockedStepPlan(ProcurementLabScenarioDefinition scenario)
        {
            // Scenario 的流程骨架由系統決定；AI 只負責填入人工 UAT 的操作內容與測試資料。
            if (string.Equals(scenario.Code, "S06", StringComparison.OrdinalIgnoreCase))
            {
                return new[]
                {
                    new ProcurementLabStepPlanItem { StepNo = 1, FlowNode = "多品項請購", Title = "建立三品項測試請購", Instruction = "建立同一張多品項請購，至少三個品項，後續必須能分輪、分商定案。" },
                    new ProcurementLabStepPlanItem { StepNo = 2, FlowNode = "第一輪部分品項定案", Title = "建立第一輪詢價並取得三家廠商報價", Instruction = "第一輪至少三家有效廠商報價，保留可比較的數量、單價與金額。" },
                    new ProcurementLabStepPlanItem { StepNo = 3, FlowNode = "第一輪部分品項定案", Title = "第一輪僅定案部分品項", Instruction = "第一輪只定案部分品項，至少保留一個品項未定案；驗證未定案品項可進下一輪。" },
                    new ProcurementLabStepPlanItem { StepNo = 4, FlowNode = "剩餘品項第二輪定案", Title = "建立第二輪詢價且只帶入未定案品項", Instruction = "第二輪不得再出現第一輪已定案品項，僅針對剩餘品項取得報價。" },
                    new ProcurementLabStepPlanItem { StepNo = 5, FlowNode = "剩餘品項第二輪定案", Title = "完成第二輪剩餘品項定案", Instruction = "完成剩餘品項定案並驗證每個品項只有一個有效定案來源。" },
                    new ProcurementLabStepPlanItem { StepNo = 6, FlowNode = "多 PO", Title = "依定案結果建立多張採購單", Instruction = "依不同得標廠商／品項建立對應多張 PO，驗證來源品項、數量、單價與金額。" },
                    new ProcurementLabStepPlanItem { StepNo = 7, FlowNode = "各自履約／付款", Title = "完成第一張採購單履約、驗收與付款", Instruction = "只完成第一張 PO 的履約與付款，並驗證整案尚不得結案。" },
                    new ProcurementLabStepPlanItem { StepNo = 8, FlowNode = "各自履約／付款", Title = "完成第二張採購單履約、驗收與付款", Instruction = "只完成第二張 PO 的履約與付款，並驗證剩餘有效履約物件仍阻擋整案結案。" },
                    new ProcurementLabStepPlanItem { StepNo = 9, FlowNode = "各自履約／付款", Title = "完成最後一張採購單履約、驗收與付款", Instruction = "完成最後一張 PO 的履約、驗收、請款與付款，確認所有有效 PO 均完成。" },
                    new ProcurementLabStepPlanItem { StepNo = 10, FlowNode = "整案結案", Title = "確認全部履約完成後整案結案", Instruction = "確認所有品項、PO、請款與付款均完成後再執行整案結案，並檢查上下游狀態與唯讀。" }
                };
            }

            return scenario.RequiredFlowNodes
                .Select((flowNode, index) => new ProcurementLabStepPlanItem
                {
                    StepNo = index + 1,
                    FlowNode = flowNode,
                    Title = flowNode,
                    Instruction = $"完成「{flowNode}」的人工 UAT 操作，列出實際輸入欄位、預期結果與狀態／資料檢查。"
                })
                .ToArray();
        }

        private async Task<object> BuildLabContextAsync(ProcurementLabScenarioDefinition scenario, CancellationToken cancellationToken)
        {
            // S01～S20 共用同一套 Lab Context；差異由 Scenario Definition 驅動。
            // 僅讀取 Master Data，不存取或異動正式採購交易資料。
            var costCenters = await GetActiveCostCentersForLabAsync(cancellationToken);
            var vendors = await GetActiveVendorsForLabAsync(cancellationToken);
            var units = await GetActiveUnitsForLabAsync(cancellationToken);
            var currencies = await GetActiveCurrenciesForLabAsync(cancellationToken);
            var projects = scenario.RequiresProject
                ? await GetActiveProjectsForLabAsync(cancellationToken)
                : new List<ProcurementLabProjectOption>();
            var companies = scenario.RequiresCompany
                ? await GetActiveCompaniesForLabAsync(cancellationToken)
                : new List<ProcurementLabMasterOption>();

            if (costCenters.Count == 0)
                throw new InvalidOperationException("目前沒有可用的成本中心，無法建立測試資料。");
            if (vendors.Count < 3)
                throw new InvalidOperationException("目前有效廠商少於 3 家，無法建立詢比議價測試資料。");
            if (units.Count == 0)
                throw new InvalidOperationException("目前沒有可用的單位主檔，無法建立測試資料。");
            if (currencies.Count == 0)
                throw new InvalidOperationException("目前沒有可用的幣別主檔，無法建立測試資料。");
            if (scenario.RequiresProject && projects.Count == 0)
                throw new InvalidOperationException($"{scenario.Code} 需要專案主檔，但目前沒有可用專案，無法建立測試資料。");
            if (scenario.RequiresCompany && companies.Count < 2)
                throw new InvalidOperationException($"{scenario.Code} 需要至少 2 筆有效公司主檔供公司／身分切換測試，但目前資料不足。");

            var workflowSignals = new
            {
                supportsNonProjectCostCenterRequest = true,
                supportsProjectRequest = true,
                supportsInquiryRounds = 3,
                supportsVendorQuotation = true,
                supportsComparisonAndAward = true,
                supportsProcurementRecommendation = true,
                supportsPurchaseOrder = true,
                supportsMultiplePurchaseOrders = true,
                supportsSplitPurchaseQuantity = true,
                supportsReceivingAndAcceptance = true,
                supportsPartialReceiving = true,
                supportsMultiplePaymentRequests = true,
                supportsPaidConfirmation = true,
                supportsSubcontractConversion = true,
                supportsMultipleValuations = true,
                supportsReturnAndResubmit = true,
                supportsPurchaseOrderVoidBeforePayment = true,
                supportsReleasedQuantityAfterVoid = true,
                supportsRetentionAndWithholding = true,
                supportsContractCloseChecklist = true,
                supportsValuationAmountBoundaryValidation = true,
                supportsCompanyIdentitySwitch = true,
                supportsMixedPoAndSubcontractStressFlow = true,
                supportsFinalClosure = true
            };

            var lockedStepPlan = GetLockedStepPlan(scenario);
            var baselineSeed = new
            {
                costCenter = costCenters.FirstOrDefault(),
                project = projects.FirstOrDefault(),
                company = companies.FirstOrDefault(),
                vendors = vendors.Take(3).ToArray(),
                unit = units.FirstOrDefault(),
                currency = currencies.FirstOrDefault(x => string.Equals(x.Code, "TWD", StringComparison.OrdinalIgnoreCase)) ?? currencies.FirstOrDefault()
            };

            return new
            {
                scenario = new
                {
                    code = scenario.Code,
                    category = scenario.Category,
                    name = scenario.Name,
                    purpose = scenario.Purpose,
                    expectedEffect = scenario.Effect,
                    fullFlow = scenario.Flow,
                    requiredFlowNodes = scenario.RequiredFlowNodes,
                    minStepCount = scenario.MinStepCount,
                    maxStepCount = scenario.MaxStepCount,
                    lockedStepCount = lockedStepPlan.Count,
                    lockedStepPlan
                },
                baselineSeed,
                generatedForDate = DateTimeOffset.Now.ToString("yyyy-MM-dd"),
                systemVersion = ReadSystemVersion(),
                masterData = new { costCenters, projects, companies, vendors, units, currencies },
                capabilities = workflowSignals,
                rules = new[]
                {
                    "Master Data 為目前有效主檔的固定排序抽樣，每類最多 20 筆；必須從提供清單選擇，不得自行捏造成本中心、專案、公司、廠商、單位或幣別。",
                    "baselineSeed 是本次 Scenario 的固定主檔基準；OpenAI 與 DeepSeek 必須優先使用同一組成本中心、專案、公司、廠商、單位與幣別，讓兩個 Provider 可公平比較。",
                    "lockedStepPlan 是系統鎖定的 UAT 流程骨架；AI 不得自行合併、拆分、新增、刪除或重新排序 Step。",
                    "輸出 Step 數必須精確等於 lockedStepCount；stepNo、flowNode 與 title 必須逐筆對應 lockedStepPlan。",
                    "測試金額、數量與日期可由 AI 合理產生，但必須符合 Scenario 的 Purpose、ExpectedEffect 與完整流程。",
                    "詢價若涉及競價，至少使用三家提供的有效廠商；得標廠商必須來自提供的有效廠商清單。",
                    "幣別優先使用系統基準幣別；若 TWD 有效則優先使用 TWD。",
                    "每個中間節點都要驗證不得提前結案；最後履約條件全部完成後才驗證最終結案與唯讀。",
                    "Lab 內容只作為人工 UAT 指引，不得要求系統自動新增或修改正式交易資料。",
                    "所有使用者畫面文字使用繁體中文業務名稱，不直接暴露資料庫欄位名或英文 Entity 名稱。",
                    "S16 必須包含未付款前作廢、作廢原因、有效已採量釋放、重新採購與新 PO；不得把已付款 PO 當作可直接作廢。",
                    "S17 必須實際安排保留款或暫扣款，先驗證未結清時結案失敗，再完成結清與完工付款後結案。",
                    "S18 至少安排 3 期估驗，包含一次超額估驗阻擋測試，最後累計估驗金額必須精準等於最終合約未稅金額。",
                    "S19 必須先使用提供的有效公司清單選擇與目前不同的公司／身分，再驗證請購與後續文件公司來源一致。",
                    "S20 必須同時覆蓋多品項、多廠商、分批採購、多輪詢價、一般 PO、下包合約、多次請款、多期估驗與最後整案結案，不得簡化成單一路徑。"
                }
            };
        }

        private Task<List<ProcurementLabMasterOption>> GetActiveCostCentersForLabAsync(CancellationToken cancellationToken)
        {
            return _db.CommonCodes
                .AsNoTracking()
                .Where(x => x.IsActive && x.CodeType == "COST_CENTER" && (x.CodeGroup == null || x.CodeGroup == "ACCOUNTING"))
                .OrderBy(x => x.Code)
                .Take(ProcurementLabMasterSampleSize)
                .Select(x => new ProcurementLabMasterOption
                {
                    Code = x.Code,
                    Name = x.Name,
                    Description = x.Description
                })
                .ToListAsync(cancellationToken);
        }

        private Task<List<ProcurementLabMasterOption>> GetActiveVendorsForLabAsync(CancellationToken cancellationToken)
        {
            return _db.Vendors
                .AsNoTracking()
                .Where(x => x.IsActive && x.VendorCode != null)
                .OrderBy(x => x.VendorCode)
                .Take(ProcurementLabMasterSampleSize)
                .Select(x => new ProcurementLabMasterOption
                {
                    Code = x.VendorCode!,
                    Name = x.ShortName == "" ? x.VendorName : x.ShortName,
                    Description = x.VendorName
                })
                .ToListAsync(cancellationToken);
        }

        private Task<List<ProcurementLabMasterOption>> GetActiveUnitsForLabAsync(CancellationToken cancellationToken)
        {
            return _db.Units
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.UnitCode)
                .Take(ProcurementLabMasterSampleSize)
                .Select(x => new ProcurementLabMasterOption
                {
                    Code = x.UnitCode,
                    Name = x.UnitName
                })
                .ToListAsync(cancellationToken);
        }

        private Task<List<ProcurementLabProjectOption>> GetActiveProjectsForLabAsync(CancellationToken cancellationToken)
        {
            return _db.Projects
                .AsNoTracking()
                .Where(x => x.IsActive && x.ProjectNo != null && x.ProjectNameCN != null)
                .OrderBy(x => x.ProjectNo)
                .Take(ProcurementLabMasterSampleSize)
                .Select(x => new ProcurementLabProjectOption
                {
                    Code = x.ProjectNo,
                    Name = x.ProjectNameCN,
                    Description = x.DepartmentID,
                    StageCode = x.ProjectStageCode
                })
                .ToListAsync(cancellationToken);
        }

        private Task<List<ProcurementLabMasterOption>> GetActiveCompaniesForLabAsync(CancellationToken cancellationToken)
        {
            return _db.Companies
                .AsNoTracking()
                .Where(x => x.IsActive && x.CompanyCode != null && x.CompanyName != null)
                .OrderBy(x => x.CompanyCode)
                .Take(ProcurementLabMasterSampleSize)
                .Select(x => new ProcurementLabMasterOption
                {
                    Code = x.CompanyCode,
                    Name = x.CompanyName,
                    Description = x.CompanyNameEn
                })
                .ToListAsync(cancellationToken);
        }

        private Task<List<ProcurementLabCurrencyOption>> GetActiveCurrenciesForLabAsync(CancellationToken cancellationToken)
        {
            return _db.Currencies
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderByDescending(x => x.IsBaseCurrency).ThenBy(x => x.CurrencyCode)
                .Take(ProcurementLabMasterSampleSize)
                .Select(x => new ProcurementLabCurrencyOption
                {
                    Code = x.CurrencyCode,
                    Name = x.CurrencyName,
                    Description = x.CurrencyNameEn,
                    DecimalPlaces = x.DecimalPlaces,
                    IsBase = x.IsBaseCurrency
                })
                .ToListAsync(cancellationToken);
        }

        private async Task<ProcurementLabGenerationResult> GenerateLabWithOpenAiAsync(
            string apiKey,
            ProcurementLabScenarioDefinition scenario,
            object context,
            CancellationToken cancellationToken)
        {
            var modelName = _configuration["OpenAI:LabModel"] ?? "gpt-5.6-terra";
            var contextJson = JsonSerializer.Serialize(context, new JsonSerializerOptions { WriteIndented = false });
            var lockedStepPlan = GetLockedStepPlan(scenario);
            var lockedStepPlanJson = JsonSerializer.Serialize(lockedStepPlan);

            var schema = new
            {
                type = "object",
                additionalProperties = false,
                required = new[] { "scenarioCode", "title", "generatedAt", "systemVersion", "baselineData", "steps" },
                properties = new
                {
                    scenarioCode = new { type = "string" },
                    title = new { type = "string" },
                    generatedAt = new { type = "string" },
                    systemVersion = new { type = "string" },
                    baselineData = new
                    {
                        type = "array",
                        items = new
                        {
                            type = "object",
                            additionalProperties = false,
                            required = new[] { "order", "label", "value" },
                            properties = new
                            {
                                order = new { type = "integer" },
                                label = new { type = "string" },
                                value = new { type = "string" }
                            }
                        }
                    },
                    steps = new
                    {
                        type = "array",
                        minItems = lockedStepPlan.Count,
                        maxItems = lockedStepPlan.Count,
                        items = new
                        {
                            type = "object",
                            additionalProperties = false,
                            required = new[] { "stepNo", "flowNode", "title", "operation", "operationSteps", "inputFields", "expectedResults", "dataChecks" },
                            properties = new
                            {
                                stepNo = new { type = "integer", minimum = 1, maximum = scenario.MaxStepCount },
                                flowNode = new { type = "string", @enum = scenario.RequiredFlowNodes.ToArray() },
                                title = new { type = "string" },
                                operation = new { type = "string" },
                                operationSteps = new { type = "array", minItems = 1, items = new { type = "string" } },
                                inputFields = new
                                {
                                    type = "array",
                                    items = new
                                    {
                                        type = "object",
                                        additionalProperties = false,
                                        required = new[] { "order", "label", "value" },
                                        properties = new
                                        {
                                            order = new { type = "integer" },
                                            label = new { type = "string" },
                                            value = new { type = "string" }
                                        }
                                    }
                                },
                                expectedResults = new { type = "array", items = new { type = "string" } },
                                dataChecks = new { type = "array", items = new { type = "string" } }
                            }
                        }
                    }
                }
            };

            var requestBody = new
            {
                model = modelName,
                store = false,
                max_output_tokens = 12000,
                instructions = $"你是企業採購系統 UAT 測試資料內容產生器。流程骨架由系統鎖定，AI 只能填寫每一步的 operation、operationSteps、inputFields、expectedResults、dataChecks 與 baselineData。不得自行改變 Step 數、順序、stepNo、flowNode 或 title。不得捏造不存在的主檔，不得要求直接修改資料庫，不得使用英文 Entity/欄位名稱作為使用者操作文字。輸出必須是繁體中文。固定 Step Plan：{lockedStepPlanJson}",
                input = $"請依以下目前系統資料產生 {scenario.Code} 最新測試資料。steps 必須精確依 fixed Step Plan 逐筆輸出；baselineSeed 的主檔選擇必須優先沿用，讓不同 AI Provider 產生結果可直接比較。每一步列出操作說明、可逐條執行的操作流程、實際要輸入的欄位、預期結果、狀態／資料檢查。operationSteps 必須是人工 UAT 可照著操作的具體步驟，例如「進入請購單清單」「點擊『新增請購單』」「輸入／選擇欄位」「點擊『儲存』」，不得只重述測試目的。不得建立或修改任何正式資料，只產生人工 UAT 指引。系統上下文：{contextJson}",
                text = new
                {
                    format = new
                    {
                        type = "json_schema",
                        name = $"procurement_{scenario.Code.ToLowerInvariant()}_lab",
                        strict = true,
                        schema
                    }
                }
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, "v1/responses");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            request.Headers.Add("X-Client-Request-Id", Guid.NewGuid().ToString());
            request.Content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json");

            var apiWatch = Stopwatch.StartNew();
            using var response = await OpenAiLabHttpClient.SendAsync(request, cancellationToken);
            var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
            apiWatch.Stop();

            if (!response.IsSuccessStatusCode)
            {
                var status = (int)response.StatusCode;
                var safeMessage = status switch
                {
                    401 => "OpenAI API Key 無效或未授權，測試資料未建立。",
                    403 => "OpenAI API Key 沒有目前模型或 API 的使用權限，測試資料未建立。",
                    429 => "OpenAI API 配額或速率限制已達上限，請稍後再試。",
                    _ => $"OpenAI API 回傳 HTTP {status}，測試資料未建立。"
                };
                throw new InvalidOperationException(safeMessage);
            }

            var parseWatch = Stopwatch.StartNew();
            using var root = JsonDocument.Parse(responseText);
            var usage = ExtractOpenAiUsage(root.RootElement, modelName);
            usage.Provider = "OpenAI";
            var outputText = ExtractOpenAiOutputText(root.RootElement);
            if (string.IsNullOrWhiteSpace(outputText))
            {
                throw new InvalidOperationException("OpenAI API 未回傳可用的測試資料內容，請重新建立。");
            }

            var lab = JsonSerializer.Deserialize<ProcurementLabGenerationResult>(outputText, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (lab is null)
            {
                throw new InvalidOperationException("AI 測試資料內容無法解析，請重新建立。");
            }

            lab.SystemVersion = ReadSystemVersion();
            lab.GeneratedAt = DateTimeOffset.Now.ToString("yyyy/MM/dd HH:mm:ss");
            parseWatch.Stop();
            usage.ApiDurationMs = apiWatch.ElapsedMilliseconds;
            usage.ParseDurationMs = parseWatch.ElapsedMilliseconds;
            lab.Usage = usage;
            return lab;
        }

        private async Task<ProcurementLabGenerationResult> GenerateLabWithDeepSeekAsync(
            string apiKey,
            ProcurementLabScenarioDefinition scenario,
            object context,
            CancellationToken cancellationToken)
        {
            var modelName = _configuration["DeepSeek:ChatModel"] ?? "deepseek-chat";
            var contextJson = JsonSerializer.Serialize(context);
            var lockedStepPlan = GetLockedStepPlan(scenario);
            var lockedStepPlanJson = JsonSerializer.Serialize(lockedStepPlan);
            var requiredNodesJson = JsonSerializer.Serialize(scenario.RequiredFlowNodes);
            var exampleFlowNode = scenario.RequiredFlowNodes.FirstOrDefault() ?? "流程節點";
            var jsonExample = JsonSerializer.Serialize(new
            {
                scenarioCode = scenario.Code,
                title = "測試資料標題",
                generatedAt = "",
                systemVersion = "",
                baselineData = new[]
                {
                    new { order = 1, label = "基準資料", value = "所有 value 一律輸出字串" }
                },
                steps = new[]
                {
                    new
                    {
                        stepNo = 1,
                        flowNode = exampleFlowNode,
                        title = "步驟標題",
                        operation = "操作說明",
                        operationSteps = new[] { "進入功能清單", "點擊『新增』", "依測試資料輸入欄位", "點擊『儲存』" },
                        inputFields = new[]
                        {
                            new { order = 1, label = "欄位名稱", value = "所有 value 一律輸出字串" }
                        },
                        expectedResults = new[] { "預期結果必須是字串" },
                        dataChecks = new[] { "資料檢查必須是字串" }
                    }
                }
            });

            var systemPrompt =
                $"你是企業採購系統 UAT 測試資料設計器。只依輸入的 Scenario、系統能力與 Master Data 產生可人工操作的測試資料。" +
                "不得捏造不存在的主檔，不得要求直接修改資料庫，不得使用英文 Entity/欄位名稱作為使用者操作文字。" +
                $"輸出必須是繁體中文，而且只輸出單一 JSON 物件。{scenario.Code} 必須精確產生 {lockedStepPlan.Count} 步。" +
                "流程骨架由系統鎖定；不得自行合併、拆分、新增、刪除或重新排序 Step。stepNo 必須逐筆依照 lockedStepPlan；flowNode、title 為相容輸出欄位，最終由系統以 lockedStepPlan 覆寫。" +
                "JSON 型別必須嚴格遵守：order、stepNo 是整數；其餘文字欄位一律是 JSON string；operationSteps、expectedResults、dataChecks 一律是 string array；operationSteps 至少 1 筆，且必須描述使用者實際點擊／輸入／選擇／儲存等操作。" +
                $"不要輸出 Markdown code fence、註解或 JSON 以外文字。JSON 格式範例：{jsonExample}";

            var userPrompt =
                $"請依以下目前系統資料產生 {scenario.Code} 最新測試資料。AI 只填入 baselineData 與每一步的 operation、operationSteps、inputFields、expectedResults、dataChecks；結構欄位必須服從系統固定骨架。" +
                $"lockedStepPlan={lockedStepPlanJson}；requiredFlowNodes={requiredNodesJson}；baselineSeed 必須優先沿用；系統上下文：{contextJson}";

            var requestBody = new
            {
                model = modelName,
                messages = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userPrompt }
                },
                response_format = new { type = "json_object" },
                max_tokens = 12000,
                temperature = 0.1
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            request.Content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json");

            var pricingTimeUtc = DateTimeOffset.UtcNow;
            var apiWatch = Stopwatch.StartNew();
            using var response = await DeepSeekApiHttpClient.SendAsync(request, cancellationToken);
            var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
            apiWatch.Stop();

            if (!response.IsSuccessStatusCode)
            {
                var status = (int)response.StatusCode;
                throw new InvalidOperationException(status switch
                {
                    401 => "DeepSeek API Key 無效或未授權，測試資料未建立。",
                    402 => "DeepSeek API 餘額不足，測試資料未建立。",
                    429 => "DeepSeek API 速率限制已達上限，請稍後再試。",
                    _ => $"DeepSeek API 回傳 HTTP {status}，測試資料未建立。"
                });
            }

            var parseWatch = Stopwatch.StartNew();
            using var root = JsonDocument.Parse(responseText);
            if (!root.RootElement.TryGetProperty("choices", out var choices)
                || choices.ValueKind != JsonValueKind.Array
                || choices.GetArrayLength() == 0)
            {
                throw new InvalidOperationException("DeepSeek API 未回傳 choices，測試資料未建立。");
            }

            var choice = choices[0];
            if (choice.TryGetProperty("finish_reason", out var finishReason)
                && string.Equals(finishReason.GetString(), "length", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("DeepSeek JSON 輸出因 Token 長度限制被截斷，請重新建立。");
            }

            if (!choice.TryGetProperty("message", out var message)
                || !message.TryGetProperty("content", out var content))
            {
                throw new InvalidOperationException("DeepSeek API 未回傳可用的測試資料內容。");
            }

            var outputText = content.ValueKind == JsonValueKind.String ? content.GetString() : content.GetRawText();
            if (string.IsNullOrWhiteSpace(outputText))
                throw new InvalidOperationException("DeepSeek API 未回傳可用的測試資料內容，請重新建立。");

            var lab = ParseDeepSeekLab(outputText);
            var usage = new ProcurementLabUsage
            {
                Provider = "DeepSeek",
                Model = modelName,
                PricingNote = "DeepSeek Token 用量依 API 回傳；實際費用以 DeepSeek 帳單為準。"
            };

            if (root.RootElement.TryGetProperty("usage", out var u))
            {
                if (u.TryGetProperty("prompt_tokens", out var pt) && pt.TryGetInt64(out var inputTokens)) usage.InputTokens = inputTokens;
                if (u.TryGetProperty("completion_tokens", out var ct) && ct.TryGetInt64(out var outputTokens)) usage.OutputTokens = outputTokens;
                if (u.TryGetProperty("total_tokens", out var tt) && tt.TryGetInt64(out var totalTokens)) usage.TotalTokens = totalTokens;
                if (u.TryGetProperty("prompt_cache_hit_tokens", out var hit) && hit.TryGetInt64(out var cachedTokens)) usage.CachedInputTokens = cachedTokens;
                if (u.TryGetProperty("completion_tokens_details", out var details)
                    && details.TryGetProperty("reasoning_tokens", out var rt)
                    && rt.TryGetInt64(out var reasoningTokens)) usage.ReasoningTokens = reasoningTokens;
            }

            var (estimatedCostUsd, pricingNote) = EstimateDeepSeekLabCost(
                modelName,
                usage.InputTokens,
                usage.CachedInputTokens,
                usage.OutputTokens,
                pricingTimeUtc);
            usage.EstimatedCostUsd = estimatedCostUsd;
            usage.PricingNote = pricingNote;

            lab.SystemVersion = ReadSystemVersion();
            lab.GeneratedAt = DateTimeOffset.Now.ToString("yyyy/MM/dd HH:mm:ss");
            parseWatch.Stop();
            usage.ApiDurationMs = apiWatch.ElapsedMilliseconds;
            usage.ParseDurationMs = parseWatch.ElapsedMilliseconds;
            lab.Usage = usage;
            return lab;
        }

        private static ProcurementLabGenerationResult ParseDeepSeekLab(string outputText)
        {
            var json = outputText.Trim();
            if (json.StartsWith("```", StringComparison.Ordinal))
            {
                var firstLineEnd = json.IndexOf('\n');
                if (firstLineEnd >= 0) json = json[(firstLineEnd + 1)..];
                var fenceIndex = json.LastIndexOf("```", StringComparison.Ordinal);
                if (fenceIndex >= 0) json = json[..fenceIndex];
                json = json.Trim();
            }

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new JsonException("DeepSeek Lab JSON root 必須是 object。");

            var result = new ProcurementLabGenerationResult
            {
                ScenarioCode = ReadJsonText(root, "scenarioCode"),
                Title = ReadJsonText(root, "title"),
                GeneratedAt = ReadJsonText(root, "generatedAt"),
                SystemVersion = ReadJsonText(root, "systemVersion")
            };

            if (root.TryGetProperty("baselineData", out var baselineData) && baselineData.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in baselineData.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    result.BaselineData.Add(new ProcurementLabBaselineItem
                    {
                        Order = ReadJsonInt(item, "order"),
                        Label = ReadJsonText(item, "label"),
                        Value = ReadJsonText(item, "value")
                    });
                }
            }

            if (root.TryGetProperty("steps", out var steps) && steps.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in steps.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    var step = new ProcurementLabStep
                    {
                        StepNo = ReadJsonInt(item, "stepNo"),
                        FlowNode = ReadJsonText(item, "flowNode"),
                        Title = ReadJsonText(item, "title"),
                        Operation = ReadJsonText(item, "operation")
                    };

                    if (item.TryGetProperty("inputFields", out var inputFields) && inputFields.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var field in inputFields.EnumerateArray())
                        {
                            if (field.ValueKind != JsonValueKind.Object) continue;
                            step.InputFields.Add(new ProcurementLabInputField
                            {
                                Order = ReadJsonInt(field, "order"),
                                Label = ReadJsonText(field, "label"),
                                Value = ReadJsonText(field, "value")
                            });
                        }
                    }

                    step.OperationSteps = ReadJsonStringArray(item, "operationSteps");
                    step.ExpectedResults = ReadJsonStringArray(item, "expectedResults");
                    step.DataChecks = ReadJsonStringArray(item, "dataChecks");
                    result.Steps.Add(step);
                }
            }

            return result;
        }

        private static string ReadJsonText(JsonElement parent, string propertyName)
        {
            if (!parent.TryGetProperty(propertyName, out var value)) return string.Empty;
            return value.ValueKind switch
            {
                JsonValueKind.String => value.GetString() ?? string.Empty,
                JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
                JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => value.GetRawText(),
                _ => value.GetRawText()
            };
        }

        private static int ReadJsonInt(JsonElement parent, string propertyName)
        {
            if (!parent.TryGetProperty(propertyName, out var value)) return 0;
            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)) return number;
            if (value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out number)) return number;
            return 0;
        }

        private static List<string> ReadJsonStringArray(JsonElement parent, string propertyName)
        {
            var result = new List<string>();
            if (!parent.TryGetProperty(propertyName, out var value)) return result;
            if (value.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in value.EnumerateArray())
                {
                    var text = item.ValueKind == JsonValueKind.String ? item.GetString() : item.GetRawText();
                    if (!string.IsNullOrWhiteSpace(text)) result.Add(text!);
                }
                return result;
            }
            var single = value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText();
            if (!string.IsNullOrWhiteSpace(single)) result.Add(single!);
            return result;
        }

        private static void ValidateGeneratedLab(ProcurementLabGenerationResult lab, ProcurementLabScenarioDefinition scenario)
        {
            if (!string.Equals(lab.ScenarioCode, scenario.Code, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("AI 產生的測試情境不正確，請重新建立。");

            var stepCount = lab.Steps.Count;
            var isLegacyS01 = string.Equals(scenario.Code, "S01", StringComparison.OrdinalIgnoreCase)
                && stepCount == 15
                && lab.Steps.All(x => string.IsNullOrWhiteSpace(x.FlowNode));
            var lockedStepPlan = GetLockedStepPlan(scenario);

            if (!isLegacyS01 && stepCount != lockedStepPlan.Count)
                throw new InvalidOperationException($"AI 產生的測試資料步驟數不正確，系統固定為 {lockedStepPlan.Count} 步。");

            if (lab.Steps.Select(x => x.StepNo).Distinct().Count() != stepCount)
                throw new InvalidOperationException("AI 產生的測試資料步驟編號重複，請重新建立。");

            for (var i = 1; i <= stepCount; i++)
            {
                var step = lab.Steps.SingleOrDefault(x => x.StepNo == i);
                // 216 起 Step Title / FlowNode 都屬於系統固定骨架，不應因 Provider 的標點、空白或文字差異判定失敗。
                // AI 只需要提供每一步的操作內容與測試資料。
                if (step is null || string.IsNullOrWhiteSpace(step.Operation))
                    throw new InvalidOperationException($"AI 產生的 Step {i:00} 操作內容不完整，請重新建立。");

                // 舊資料池沒有 operationSteps 時，以既有操作說明保留相容；新產生 Lab 會由 Schema/Prompt 強制提供逐條操作流程。
                if (step.OperationSteps is null || step.OperationSteps.Count == 0)
                    step.OperationSteps = new List<string> { step.Operation };
                step.OperationSteps = step.OperationSteps.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToList();
                if (step.OperationSteps.Count == 0)
                    throw new InvalidOperationException($"AI 產生的 Step {i:00} 操作流程不完整，請重新建立。");

                step.InputFields = step.InputFields.OrderBy(x => x.Order).ToList();
                for (var fieldIndex = 0; fieldIndex < step.InputFields.Count; fieldIndex++)
                    step.InputFields[fieldIndex].Order = fieldIndex + 1;
            }

            lab.Steps = lab.Steps.OrderBy(x => x.StepNo).ToList();

            if (!isLegacyS01)
            {
                for (var i = 0; i < lockedStepPlan.Count; i++)
                {
                    var expected = lockedStepPlan[i];
                    var step = lab.Steps[i];
                    if (step.StepNo != expected.StepNo)
                        throw new InvalidOperationException($"AI 產生的 Step 編號與系統固定骨架不一致，應為 Step {expected.StepNo:00}。");

                    // 結構欄位完全由系統接管。DeepSeek 可能把「／」輸出成「/」、加入空白或改寫標題；
                    // 這些欄位既然已由 lockedStepPlan 固定，就不應再拿 AI 回傳值做字串相等驗證。
                    step.StepNo = expected.StepNo;
                    step.FlowNode = expected.FlowNode;
                    step.Title = expected.Title;
                }
            }

            lab.BaselineData = lab.BaselineData.OrderBy(x => x.Order).ToList();
        }

        private async Task<decimal?> GetUsdTwdRateAsync(CancellationToken cancellationToken)
        {
            try
            {
                using var response = await FxRateHttpClient.GetAsync("v6/latest/USD", cancellationToken);
                if (!response.IsSuccessStatusCode) return null;
                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                if (doc.RootElement.TryGetProperty("rates", out var rates)
                    && rates.TryGetProperty("TWD", out var twd)
                    && twd.TryGetDecimal(out var rate)
                    && rate > 0)
                    return rate;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                _logger.LogInformation(ex, "USD/TWD 匯率查詢失敗，本次只顯示 USD 費用。");
            }
            return null;
        }

        private sealed record PooledLab(long Id, string LabJson);

        private async Task<int> GetReusableLabCountAsync(string scenarioCode, CancellationToken cancellationToken)
        {
            var connection = _db.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;
            if (shouldClose) await connection.OpenAsync(cancellationToken);
            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = @"SELECT COUNT(1) FROM [uat].[AiLabPool] WHERE [ScenarioCode]=@scenario AND [IsValid]=1;";
                command.Parameters.Add(new SqlParameter("@scenario", scenarioCode));
                return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
            }
            catch (SqlException ex) when (ex.Number == 208 || ex.Number == 2760)
            {
                _logger.LogInformation("AI Lab Pool 尚未建立，等待執行 174 T-SQL。");
                return 0;
            }
            finally
            {
                if (shouldClose) await connection.CloseAsync();
            }
        }

        private async Task<PooledLab?> GetRandomReusableLabAsync(string scenarioCode, CancellationToken cancellationToken)
        {
            var connection = _db.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;
            if (shouldClose) await connection.OpenAsync(cancellationToken);
            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = @"SELECT TOP (50) [Id], [LabJson], COALESCE(NULLIF([CreatedByName],N''), N'未知使用者') FROM [uat].[AiLabPool] WHERE [ScenarioCode]=@scenario AND [IsValid]=1 ORDER BY NEWID();";
                command.Parameters.Add(new SqlParameter("@scenario", scenarioCode));
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    var id = reader.GetInt64(0);
                    var json = reader.GetString(1);
                    var createdByName = reader.IsDBNull(2) ? "未知使用者" : reader.GetString(2);
                    try
                    {
                        var lab = JsonSerializer.Deserialize<ProcurementLabGenerationResult>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                        if (lab is null) continue;
                        if (!ProcurementLabScenarioCatalog.TryGet(scenarioCode, out var scenario)) continue;
                        ValidateGeneratedLab(lab, scenario);
                        lab.Usage.IsFromPool = true;
                        lab.Usage.LabId = id;
                        lab.Usage.CreatedByName = createdByName;
                        return new PooledLab(id, JsonSerializer.Serialize(lab, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
                    }
                    catch (JsonException)
                    {
                        continue;
                    }
                    catch (InvalidOperationException)
                    {
                        continue;
                    }
                }
                return null;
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

        private async Task<long> SaveLabPoolAsync(ProcurementLabGenerationResult lab, string? userId, string creatorName, CancellationToken cancellationToken)
        {
            var connection = _db.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;
            if (shouldClose) await connection.OpenAsync(cancellationToken);
            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = @"
INSERT INTO [uat].[AiLabPool]
([ScenarioCode],[SystemVersion],[PromptVersion],[Model],[LabJson],[InputTokens],[CachedInputTokens],[OutputTokens],[ReasoningTokens],[TotalTokens],[EstimatedCostUsd],[EstimatedCostTwd],[ExchangeRateUsdTwd],[PrepareDurationMs],[ApiDurationMs],[ParseDurationMs],[TotalDurationMs],[IsValid],[CreatedAt],[CreatedByUserId],[CreatedByName])
OUTPUT INSERTED.[Id]
VALUES
(@ScenarioCode,@SystemVersion,@PromptVersion,@Model,@LabJson,@InputTokens,@CachedInputTokens,@OutputTokens,@ReasoningTokens,@TotalTokens,@EstimatedCostUsd,@EstimatedCostTwd,@ExchangeRateUsdTwd,@PrepareDurationMs,@ApiDurationMs,@ParseDurationMs,@TotalDurationMs,1,SYSUTCDATETIME(),@CreatedByUserId,@CreatedByName);";
                command.Parameters.Add(new SqlParameter("@ScenarioCode", lab.ScenarioCode));
                command.Parameters.Add(new SqlParameter("@SystemVersion", lab.SystemVersion));
                command.Parameters.Add(new SqlParameter("@PromptVersion", ProcurementLabPromptVersion));
                command.Parameters.Add(new SqlParameter("@Model", lab.Usage.Model));
                command.Parameters.Add(new SqlParameter("@LabJson", JsonSerializer.Serialize(lab)));
                command.Parameters.Add(new SqlParameter("@InputTokens", lab.Usage.InputTokens));
                command.Parameters.Add(new SqlParameter("@CachedInputTokens", lab.Usage.CachedInputTokens));
                command.Parameters.Add(new SqlParameter("@OutputTokens", lab.Usage.OutputTokens));
                command.Parameters.Add(new SqlParameter("@ReasoningTokens", lab.Usage.ReasoningTokens));
                command.Parameters.Add(new SqlParameter("@TotalTokens", lab.Usage.TotalTokens));
                command.Parameters.Add(new SqlParameter("@EstimatedCostUsd", (object?)lab.Usage.EstimatedCostUsd ?? DBNull.Value));
                command.Parameters.Add(new SqlParameter("@EstimatedCostTwd", (object?)lab.Usage.EstimatedCostTwd ?? DBNull.Value));
                command.Parameters.Add(new SqlParameter("@ExchangeRateUsdTwd", (object?)lab.Usage.ExchangeRateUsdTwd ?? DBNull.Value));
                command.Parameters.Add(new SqlParameter("@PrepareDurationMs", lab.Usage.PrepareDurationMs));
                command.Parameters.Add(new SqlParameter("@ApiDurationMs", lab.Usage.ApiDurationMs));
                command.Parameters.Add(new SqlParameter("@ParseDurationMs", lab.Usage.ParseDurationMs));
                command.Parameters.Add(new SqlParameter("@TotalDurationMs", lab.Usage.TotalDurationMs));
                command.Parameters.Add(new SqlParameter("@CreatedByUserId", (object?)userId ?? DBNull.Value));
                command.Parameters.Add(new SqlParameter("@CreatedByName", creatorName));
                return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken));
            }
            finally
            {
                if (shouldClose) await connection.CloseAsync();
            }
        }


        [HttpGet("/test/system-complete/procurement/{scenarioCode}/pool")]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public async Task<IActionResult> ProcurementEndToEndLabPool(
            string scenarioCode,
            string? keyword,
            bool? enabled,
            int pageIndex = 1,
            int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            if (!SystemCompleteTestEnvironment.IsAllowed(_webHostEnvironment, Request, User))
                return Forbid();

            if (!ProcurementLabScenarioCatalog.TryGet(scenarioCode, out var scenario) || !scenario.IsEnabled)
                return NotFound();

            pageIndex = Math.Max(1, pageIndex);
            pageSize = pageSize is 10 or 20 or 50 or 100 ? pageSize : 20;
            keyword = (keyword ?? string.Empty).Trim();

            var rows = new List<ProcurementLabPoolRowViewModel>();
            var totalCount = 0;
            var enabledCount = 0;

            var connection = _db.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;
            if (shouldClose) await connection.OpenAsync(cancellationToken);
            try
            {
                await using (var countCommand = connection.CreateCommand())
                {
                    countCommand.CommandText = @"
SELECT COUNT(1)
FROM [uat].[AiLabPool] P
LEFT JOIN [dbo].[AspNetUsers] U ON U.[Id] = P.[CreatedByUserId]
WHERE P.[ScenarioCode]=@scenario
  AND (@enabled IS NULL OR P.[IsValid]=@enabled)
  AND (
      @keyword = N''
      OR CONVERT(NVARCHAR(30), P.[Id]) LIKE N'%' + @keyword + N'%'
      OR COALESCE(NULLIF(P.[CreatedByName],N''), U.[UserName], N'') LIKE N'%' + @keyword + N'%'
      OR P.[Model] LIKE N'%' + @keyword + N'%'
      OR P.[SystemVersion] LIKE N'%' + @keyword + N'%'
      OR P.[PromptVersion] LIKE N'%' + @keyword + N'%'
  );";
                    countCommand.Parameters.Add(new SqlParameter("@scenario", scenario.Code));
                    countCommand.Parameters.Add(new SqlParameter("@enabled", (object?)enabled ?? DBNull.Value));
                    countCommand.Parameters.Add(new SqlParameter("@keyword", keyword));
                    totalCount = Convert.ToInt32(await countCommand.ExecuteScalarAsync(cancellationToken));
                }

                await using (var enabledCommand = connection.CreateCommand())
                {
                    enabledCommand.CommandText = @"SELECT COUNT(1) FROM [uat].[AiLabPool] WHERE [ScenarioCode]=@scenario AND [IsValid]=1;";
                    enabledCommand.Parameters.Add(new SqlParameter("@scenario", scenario.Code));
                    enabledCount = Convert.ToInt32(await enabledCommand.ExecuteScalarAsync(cancellationToken));
                }

                var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
                if (pageIndex > totalPages) pageIndex = totalPages;
                var offset = (pageIndex - 1) * pageSize;

                await using var command = connection.CreateCommand();
                command.CommandText = @"
SELECT P.[Id],P.[SystemVersion],P.[PromptVersion],P.[Model],P.[TotalTokens],
       P.[EstimatedCostUsd],P.[EstimatedCostTwd],P.[IsValid],P.[CreatedAt],
       COALESCE(NULLIF(P.[CreatedByName],N''), U.[UserName], N'未知使用者') AS [CreatedByName]
FROM [uat].[AiLabPool] P
LEFT JOIN [dbo].[AspNetUsers] U ON U.[Id] = P.[CreatedByUserId]
WHERE P.[ScenarioCode]=@scenario
  AND (@enabled IS NULL OR P.[IsValid]=@enabled)
  AND (
      @keyword = N''
      OR CONVERT(NVARCHAR(30), P.[Id]) LIKE N'%' + @keyword + N'%'
      OR COALESCE(NULLIF(P.[CreatedByName],N''), U.[UserName], N'') LIKE N'%' + @keyword + N'%'
      OR P.[Model] LIKE N'%' + @keyword + N'%'
      OR P.[SystemVersion] LIKE N'%' + @keyword + N'%'
      OR P.[PromptVersion] LIKE N'%' + @keyword + N'%'
  )
ORDER BY P.[CreatedAt] DESC, P.[Id] DESC
OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY;";
                command.Parameters.Add(new SqlParameter("@scenario", scenario.Code));
                command.Parameters.Add(new SqlParameter("@enabled", (object?)enabled ?? DBNull.Value));
                command.Parameters.Add(new SqlParameter("@keyword", keyword));
                command.Parameters.Add(new SqlParameter("@offset", offset));
                command.Parameters.Add(new SqlParameter("@pageSize", pageSize));

                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    rows.Add(new ProcurementLabPoolRowViewModel
                    {
                        Id = reader.GetInt64(0),
                        SystemVersion = reader.GetString(1),
                        PromptVersion = reader.GetString(2),
                        Model = reader.GetString(3),
                        TotalTokens = reader.GetInt64(4),
                        EstimatedCostUsd = reader.IsDBNull(5) ? null : reader.GetDecimal(5),
                        EstimatedCostTwd = reader.IsDBNull(6) ? null : reader.GetDecimal(6),
                        IsEnabled = reader.GetBoolean(7),
                        CreatedAt = reader.GetDateTime(8).ToLocalTime(),
                        CreatedByName = reader.IsDBNull(9) ? "未知使用者" : reader.GetString(9)
                    });
                }
            }
            finally
            {
                if (shouldClose) await connection.CloseAsync();
            }

            return View("ProcurementEndToEndLabPool", new ProcurementLabPoolIndexViewModel
            {
                ScenarioCode = scenario.Code,
                ScenarioName = scenario.Name,
                Keyword = keyword,
                Enabled = enabled,
                PageIndex = pageIndex,
                PageSize = pageSize,
                TotalCount = totalCount,
                EnabledCount = enabledCount,
                Rows = rows
            });
        }

        [HttpGet("/test/system-complete/procurement/{scenarioCode}/pool/count")]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public async Task<IActionResult> GetProcurementEndToEndLabPoolCount(string scenarioCode, CancellationToken cancellationToken)
        {
            if (!SystemCompleteTestEnvironment.IsAllowed(_webHostEnvironment, Request, User))
                return Forbid();

            if (!ProcurementLabScenarioCatalog.TryGet(scenarioCode, out var scenario) || !scenario.IsEnabled)
                return NotFound(new { ok = false, message = "此測試情境尚未啟用。" });

            var count = await GetReusableLabCountAsync(scenario.Code, cancellationToken);
            return Ok(new { ok = true, count });
        }

        [HttpGet("/test/system-complete/procurement/{scenarioCode}/pool/list")]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public async Task<IActionResult> GetProcurementEndToEndLabPoolList(string scenarioCode, CancellationToken cancellationToken)
        {
            if (!SystemCompleteTestEnvironment.IsAllowed(_webHostEnvironment, Request, User))
                return Forbid();
            if (!ProcurementLabScenarioCatalog.TryGet(scenarioCode, out var scenario) || !scenario.IsEnabled)
                return NotFound(new { ok = false, message = "此測試情境尚未啟用。" });

            var connection = _db.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;
            if (shouldClose) await connection.OpenAsync(cancellationToken);
            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = @"
SELECT P.[Id],P.[SystemVersion],P.[PromptVersion],P.[Model],P.[InputTokens],P.[OutputTokens],P.[TotalTokens],
       P.[EstimatedCostUsd],P.[EstimatedCostTwd],P.[IsValid],P.[CreatedAt],
       COALESCE(NULLIF(P.[CreatedByName],N''), U.[UserName], N'未知使用者') AS [CreatedByName]
FROM [uat].[AiLabPool] P
LEFT JOIN [dbo].[AspNetUsers] U ON U.[Id] = P.[CreatedByUserId]
WHERE P.[ScenarioCode]=@scenario
ORDER BY P.[CreatedAt] DESC, P.[Id] DESC;";
                command.Parameters.Add(new SqlParameter("@scenario", scenario.Code));
                var rows = new List<object>();
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    rows.Add(new
                    {
                        id = reader.GetInt64(0),
                        systemVersion = reader.GetString(1),
                        promptVersion = reader.GetString(2),
                        model = reader.GetString(3),
                        inputTokens = reader.GetInt64(4),
                        outputTokens = reader.GetInt64(5),
                        totalTokens = reader.GetInt64(6),
                        estimatedCostUsd = reader.IsDBNull(7) ? (decimal?)null : reader.GetDecimal(7),
                        estimatedCostTwd = reader.IsDBNull(8) ? (decimal?)null : reader.GetDecimal(8),
                        isEnabled = reader.GetBoolean(9),
                        createdAt = reader.GetDateTime(10).ToLocalTime().ToString("yyyy/MM/dd HH:mm:ss"),
                        createdByName = reader.IsDBNull(11) ? "未知使用者" : reader.GetString(11)
                    });
                }
                return Ok(new { ok = true, rows });
            }
            finally { if (shouldClose) await connection.CloseAsync(); }
        }

        [HttpPost("/test/system-complete/procurement/{scenarioCode}/pool/{labId:long}/enabled")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public async Task<IActionResult> SetProcurementEndToEndLabPoolEnabled(string scenarioCode, long labId, [FromForm] bool enabled, CancellationToken cancellationToken)
        {
            if (!SystemCompleteTestEnvironment.IsAllowed(_webHostEnvironment, Request, User))
                return Forbid();
            if (!ProcurementLabScenarioCatalog.TryGet(scenarioCode, out var scenario) || !scenario.IsEnabled)
                return NotFound(new { ok = false, message = "此測試情境尚未啟用。" });

            var connection = _db.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;
            if (shouldClose) await connection.OpenAsync(cancellationToken);
            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = @"UPDATE [uat].[AiLabPool] SET [IsValid]=@enabled WHERE [Id]=@id AND [ScenarioCode]=@scenario; SELECT @@ROWCOUNT;";
                command.Parameters.Add(new SqlParameter("@enabled", enabled));
                command.Parameters.Add(new SqlParameter("@id", labId));
                command.Parameters.Add(new SqlParameter("@scenario", scenario.Code));
                var affected = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
                if (affected == 0) return NotFound(new { ok = false, message = "找不到指定的測試資料。" });
            }
            finally { if (shouldClose) await connection.CloseAsync(); }

            var count = await GetReusableLabCountAsync(scenario.Code, cancellationToken);
            return Ok(new { ok = true, count, enabled });
        }

        [HttpPost("/test/system-complete/procurement/{scenarioCode}/pool/random")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public async Task<IActionResult> RandomProcurementEndToEndLab(string scenarioCode, CancellationToken cancellationToken)
        {
            if (!SystemCompleteTestEnvironment.IsAllowed(_webHostEnvironment, Request, User))
                return Forbid();

            if (!ProcurementLabScenarioCatalog.TryGet(scenarioCode, out var scenario) || !scenario.IsEnabled)
                return NotFound(new { ok = false, message = "此測試情境尚未啟用。" });

            var pooled = await GetRandomReusableLabAsync(scenario.Code, cancellationToken);
            if (pooled is null) return NotFound(new { ok = false, message = "目前沒有可重複使用的有效測試資料，請建立最新測試資料。" });
            var lab = JsonSerializer.Deserialize<ProcurementLabGenerationResult>(pooled.LabJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return Ok(new { ok = true, lab });
        }

        [HttpPost("/test/system-complete/procurement/{scenarioCode}/pdf-preview")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        [RequestSizeLimit(30 * 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = 30 * 1024 * 1024)]
        public async Task<IActionResult> PreviewProcurementEndToEndLabPdf(string scenarioCode, IFormFile pdf, CancellationToken cancellationToken)
        {
            if (!SystemCompleteTestEnvironment.IsAllowed(_webHostEnvironment, Request, User))
                return Forbid();

            if (!ProcurementLabScenarioCatalog.TryGet(scenarioCode, out var scenario) || !scenario.IsEnabled)
                return NotFound(new { ok = false, message = "此測試情境尚未啟用。" });

            if (pdf is null || pdf.Length <= 0 || pdf.Length > 29 * 1024 * 1024)
                return BadRequest(new { ok = false, message = "PDF 檔案無效或超過 29MB。" });
            if (!string.Equals(pdf.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { ok = false, message = "只接受 PDF 預覽檔。" });

            await using var stream = new MemoryStream();
            await pdf.CopyToAsync(stream, cancellationToken);
            var fileName = $"{scenario.Code}-UAT-{DateTime.Now:yyyyMMdd-HHmmss}.pdf";
            var token = await _pdfPreviewStore.SaveBytesAsync(stream.ToArray(), fileName, User.FindFirstValue(ClaimTypes.NameIdentifier), cancellationToken);
            var viewerUrl = Url.Action("Index", "PdfViewer", new { token });
            return Ok(new { ok = true, viewerUrl });
        }

        private static ProcurementLabUsage ExtractOpenAiUsage(JsonElement root, string requestedModel)
        {
            long inputTokens = 0;
            long cachedInputTokens = 0;
            long outputTokens = 0;
            long reasoningTokens = 0;
            long totalTokens = 0;

            if (root.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
            {
                inputTokens = GetJsonInt64(usage, "input_tokens");
                outputTokens = GetJsonInt64(usage, "output_tokens");
                totalTokens = GetJsonInt64(usage, "total_tokens");

                if (usage.TryGetProperty("input_tokens_details", out var inputDetails) && inputDetails.ValueKind == JsonValueKind.Object)
                {
                    cachedInputTokens = GetJsonInt64(inputDetails, "cached_tokens");
                }

                if (usage.TryGetProperty("output_tokens_details", out var outputDetails) && outputDetails.ValueKind == JsonValueKind.Object)
                {
                    reasoningTokens = GetJsonInt64(outputDetails, "reasoning_tokens");
                }
            }

            var model = root.TryGetProperty("model", out var responseModel) && responseModel.ValueKind == JsonValueKind.String
                ? responseModel.GetString() ?? requestedModel
                : requestedModel;

            var (estimatedCostUsd, pricingNote) = EstimateOpenAiLabCost(model, inputTokens, cachedInputTokens, outputTokens);

            return new ProcurementLabUsage
            {
                Model = model,
                InputTokens = inputTokens,
                CachedInputTokens = cachedInputTokens,
                OutputTokens = outputTokens,
                ReasoningTokens = reasoningTokens,
                TotalTokens = totalTokens > 0 ? totalTokens : inputTokens + outputTokens,
                EstimatedCostUsd = estimatedCostUsd,
                PricingNote = pricingNote
            };
        }

        private static long GetJsonInt64(JsonElement parent, string propertyName)
        {
            return parent.TryGetProperty(propertyName, out var value) && value.TryGetInt64(out var result)
                ? result
                : 0;
        }

        private static (decimal? EstimatedCostUsd, string PricingNote) EstimateDeepSeekLabCost(
            string model,
            long inputTokens,
            long cachedInputTokens,
            long outputTokens,
            DateTimeOffset pricingTimeUtc)
        {
            // DeepSeek API 公開價格（2026-08-17 起，USD / 1M tokens）。
            // 高峰時段：01:00-04:00、06:00-10:00 UTC；其餘為離峰。
            // deepseek-chat / deepseek-reasoner 為舊別名，僅為相容既有設定，按 V4 Flash 費率估算。
            var normalizedModel = model.Trim().ToLowerInvariant();
            var isLegacyFlashAlias = normalizedModel is "deepseek-chat" or "deepseek-reasoner";
            var isFlash = normalizedModel.Contains("deepseek-v4-flash") || isLegacyFlashAlias;
            var isPro = normalizedModel.Contains("deepseek-v4-pro");

            if (!isFlash && !isPro)
            {
                return (null, "目前 DeepSeek 模型未設定費率，只顯示 API 實際回傳的 Token 用量。");
            }

            var hour = pricingTimeUtc.Hour;
            var isPeak = (hour >= 1 && hour < 4) || (hour >= 6 && hour < 10);

            decimal cachedInputRate;
            decimal uncachedInputRate;
            decimal outputRate;

            if (isPro)
            {
                cachedInputRate = isPeak ? 0.044m : 0.022m;
                uncachedInputRate = isPeak ? 1.32m : 0.66m;
                outputRate = isPeak ? 3.96m : 1.98m;
            }
            else
            {
                cachedInputRate = isPeak ? 0.014m : 0.007m;
                uncachedInputRate = isPeak ? 0.44m : 0.22m;
                outputRate = isPeak ? 1.32m : 0.66m;
            }

            var cached = Math.Clamp(cachedInputTokens, 0, inputTokens);
            var uncached = Math.Max(0, inputTokens - cached);
            var cost =
                ((cached * cachedInputRate) +
                 (uncached * uncachedInputRate) +
                 (outputTokens * outputRate)) / 1_000_000m;

            var periodText = isPeak ? "高峰" : "離峰";
            var aliasText = isLegacyFlashAlias ? "；舊模型名稱依 V4 Flash 費率估算" : string.Empty;
            return (decimal.Round(cost, 6, MidpointRounding.AwayFromZero),
                $"依 DeepSeek 2026/08/17 起公開 {periodText} 單價估算{aliasText}；實際帳單以 DeepSeek Usage / Billing 為準。");
        }

        private static (decimal? EstimatedCostUsd, string PricingNote) EstimateOpenAiLabCost(
            string model,
            long inputTokens,
            long cachedInputTokens,
            long outputTokens)
        {
            // OpenAI API 公開價格（2026-08-28，USD / 1M tokens）。
            // 只對目前 Lab 可設定的 GPT-5.6 系列估算；未知模型仍顯示實際 token 用量，不猜測費用。
            var normalizedModel = model.ToLowerInvariant();
            decimal inputRate;
            decimal cachedInputRate;
            decimal outputRate;

            if (normalizedModel.Contains("gpt-5.6-terra"))
            {
                inputRate = 2.00m;
                cachedInputRate = 0.20m;
                outputRate = 12.00m;
            }
            else if (normalizedModel.Contains("gpt-5.6-luna"))
            {
                inputRate = 0.20m;
                cachedInputRate = 0.02m;
                outputRate = 1.20m;
            }
            else if (normalizedModel.Contains("gpt-5.6-sol") || normalizedModel == "gpt-5.6")
            {
                inputRate = 4.00m;
                cachedInputRate = 0.40m;
                outputRate = 20.00m;
            }
            else
            {
                return (null, "目前模型未設定費率，只顯示 OpenAI API 實際回傳的 Token 用量。");
            }

            var cached = Math.Clamp(cachedInputTokens, 0, inputTokens);
            var uncached = Math.Max(0, inputTokens - cached);
            var multiplierInput = inputTokens > 272000 ? 2m : 1m;
            var multiplierOutput = inputTokens > 272000 ? 1.5m : 1m;

            var cost =
                ((uncached * inputRate * multiplierInput) +
                 (cached * cachedInputRate * multiplierInput) +
                 (outputTokens * outputRate * multiplierOutput)) / 1_000_000m;

            return (decimal.Round(cost, 6, MidpointRounding.AwayFromZero),
                "依 OpenAI API 2026/08/28 公開單價估算；實際帳單以 OpenAI Usage / Billing 為準。");
        }

        private static string? ExtractOpenAiOutputText(JsonElement root)
        {
            if (!root.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            foreach (var item in output.EnumerateArray())
            {
                if (!item.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var part in content.EnumerateArray())
                {
                    if (part.TryGetProperty("type", out var type)
                        && type.GetString() == "output_text"
                        && part.TryGetProperty("text", out var text))
                    {
                        return text.GetString();
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// 功能測試頁：以使用者當次貼入的 AI API Key 驗證 OpenAI / DeepSeek / Gemini 連線。
        /// API Key 不寫入設定、資料庫、Session 或 Log。
        /// </summary>
        [HttpPost("/test/ai-api")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public async Task<IActionResult> AiApiTest([FromForm] string? provider, [FromForm] string? apiKey, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return BadRequest(new { ok = false, message = "請先貼入 API Key。" });
            }

            apiKey = apiKey.Trim();
            if (apiKey.Length < 20)
            {
                return BadRequest(new { ok = false, message = "API Key 格式不正確。" });
            }

            provider = (provider ?? string.Empty).Trim().ToLowerInvariant();
            if (provider is not ("openai" or "deepseek" or "gemini")) provider = "openai";
            var providerName = provider switch
            {
                "deepseek" => "DeepSeek",
                "gemini" => "Gemini",
                _ => "OpenAI"
            };

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, provider switch
                {
                    "openai" => "v1/models",
                    "deepseek" => "models",
                    "gemini" => "v1beta/models",
                    _ => "v1/models"
                });

                HttpClient client;
                if (provider == "gemini")
                {
                    // Gemini 使用 x-goog-api-key，避免把 Key 放在 URL query string。
                    request.Headers.TryAddWithoutValidation("x-goog-api-key", apiKey);
                    client = GeminiApiTestHttpClient;
                }
                else
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                    client = provider == "deepseek" ? DeepSeekApiHttpClient : OpenAiApiTestHttpClient;
                }

                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    return Ok(new { ok = true, message = $"{providerName} API 測試成功" });
                }

                var statusCode = (int)response.StatusCode;
                var message = statusCode switch
                {
                    400 when provider == "gemini" => "API 測試失敗：Gemini API Key 或要求格式無效。",
                    401 => "API 測試失敗：API Key 無效或未授權。",
                    403 => "API 測試失敗：目前 API Key 沒有此 API 的存取權限。",
                    429 => "API 測試失敗：API 配額或速率限制已達上限。",
                    _ => $"API 測試失敗：{providerName} API 回傳 HTTP {statusCode}。"
                };

                return StatusCode(statusCode >= 400 && statusCode <= 599 ? statusCode : 502, new { ok = false, message });
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return StatusCode(StatusCodes.Status504GatewayTimeout, new { ok = false, message = "API 測試失敗：連線逾時。" });
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "AI API 功能測試連線失敗。");
                return StatusCode(StatusCodes.Status502BadGateway, new { ok = false, message = "API 測試失敗：無法連線到 AI API。" });
            }
        }

        /// <summary>
        /// 角色／群組與權限矩陣紀錄頁。
        /// </summary>
        [HttpGet("/test/group-permissions")]
        [HttpGet("/Home/GroupPermissionMatrix")]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public async Task<IActionResult> GroupPermissionMatrix(CancellationToken cancellationToken)
        {
            var roles = await _db.Roles
                .AsNoTracking()
                .OrderBy(x => x.Name)
                .Select(x => new GroupPermissionRoleViewModel
                {
                    Id = x.Id,
                    Name = x.Name ?? string.Empty,
                    UserCount = _db.Set<Microsoft.AspNetCore.Identity.IdentityUserRole<string>>()
                        .Count(ur => ur.RoleId == x.Id),
                    PermissionCount = _db.RolePermissions.Count(rp => rp.RoleId == x.Id)
                })
                .ToListAsync(cancellationToken);

            var permissions = await _db.Permissions
                .AsNoTracking()
                .OrderBy(x => x.ModuleCode)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.PermissionCode)
                .Select(x => new GroupPermissionItemViewModel
                {
                    Id = x.Id,
                    ModuleCode = x.ModuleCode,
                    PermissionCode = x.PermissionCode,
                    PermissionName = x.PermissionName,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive
                })
                .ToListAsync(cancellationToken);

            var assignedKeys = await _db.RolePermissions
                .AsNoTracking()
                .Select(x => x.RoleId + "|" + x.PermissionId)
                .ToListAsync(cancellationToken);

            return View(new GroupPermissionMatrixViewModel
            {
                Roles = roles,
                Permissions = permissions,
                AssignedKeys = assignedKeys.ToHashSet(StringComparer.OrdinalIgnoreCase)
            });
        }

        /// <summary>
        /// 238 專案功能權限、十二種 PROJECT_MEMBER_ROLE 矩陣、合約／請購資料範圍與財務敏感資料測試紀錄。
        /// 本頁用來驗證 238 矩陣、231 Seed／管理介面、234 User 僅清單政策、Own／Project 資料範圍及四項財務資料可見性。
        /// </summary>
        [HttpGet("/test/project-member-access")]
        [HttpGet("/Home/ProjectMemberAccessMatrix")]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public async Task<IActionResult> ProjectMemberAccessMatrix(CancellationToken cancellationToken)
        {
            var roleRows = await _db.CommonCodes
                .AsNoTracking()
                .Where(x => x.CodeType == "PROJECT_MEMBER_ROLE")
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name)
                .Select(x => new
                {
                    x.Id,
                    x.Code,
                    x.Name,
                    x.Description,
                    x.SortOrder,
                    x.IsActive,
                    MemberRecordCount = _db.ProjectMemberRoles.Count(r => r.MemberRoleId == x.Id && r.DeletedAt == null),
                    ActiveMemberRecordCount = _db.ProjectMemberRoles.Count(r => r.MemberRoleId == x.Id && r.IsActive && r.DeletedAt == null && r.ProjectMember.IsActive && r.ProjectMember.DeletedAt == null)
                })
                .ToListAsync(cancellationToken);

            var rolePermissionRows = await (
                from rolePermission in _db.ProjectMemberRolePermissions.AsNoTracking()
                join permission in _db.Permissions.AsNoTracking()
                    on rolePermission.PermissionId equals permission.Id
                where rolePermission.IsActive
                    && rolePermission.DeletedAt == null
                    && permission.IsActive
                select new
                {
                    rolePermission.MemberRoleId,
                    permission.PermissionCode
                })
                .ToListAsync(cancellationToken);

            var currentPermissionCodesByRole = rolePermissionRows
                .GroupBy(x => x.MemberRoleId)
                .ToDictionary(
                    x => x.Key,
                    x => x.Select(y => y.PermissionCode).ToHashSet(StringComparer.OrdinalIgnoreCase));

            var memberRoles = roleRows
                .Select(x =>
                {
                    var preset = ProjectMemberRolePermissionMatrix.Find(x.Code);
                    var presetSet = (preset?.PermissionCodes ?? Array.Empty<string>())
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);
                    var currentSet = currentPermissionCodesByRole.TryGetValue(x.Id, out var currentCodes)
                        ? currentCodes
                        : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                    return new ProjectMemberAccessRoleViewModel
                    {
                        Id = x.Id,
                        Code = x.Code,
                        Name = x.Name,
                        Description = x.Description,
                        SortOrder = x.SortOrder,
                        IsActive = x.IsActive,
                        MemberRecordCount = x.MemberRecordCount,
                        ActiveMemberRecordCount = x.ActiveMemberRecordCount,
                        PermissionSummary = preset?.Summary ?? "尚未定義 238 預設矩陣。",
                        GrantedPermissionCodes = currentSet.OrderBy(code => code).ToArray(),
                        PresetPermissionCodes = presetSet.OrderBy(code => code).ToArray(),
                        MissingPermissionCodes = presetSet.Except(currentSet, StringComparer.OrdinalIgnoreCase).OrderBy(code => code).ToArray(),
                        ExtraPermissionCodes = currentSet.Except(presetSet, StringComparer.OrdinalIgnoreCase).OrderBy(code => code).ToArray()
                    };
                })
                .ToList();

            var permissionCodes = ProjectPermissionCatalog.PermissionCodes.ToArray();
            var seededPermissionCodes = await _db.Permissions
                .AsNoTracking()
                .Where(x => permissionCodes.Contains(x.PermissionCode) && x.IsActive)
                .Select(x => x.PermissionCode)
                .ToListAsync(cancellationToken);

            var seededPermissionSet = seededPermissionCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var permissions = ProjectPermissionCatalog.MatrixPermissions
                .OrderBy(x => x.SortOrder)
                .Select(x => new ProjectPermissionMatrixColumnViewModel
                {
                    Id = x.Id,
                    Code = x.PermissionCode,
                    Name = x.PermissionName,
                    ShortName = x.ShortName,
                    GroupName = x.GroupName,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsExistingPermission = x.IsExistingPermission,
                    ExistsInDatabase = seededPermissionSet.Contains(x.PermissionCode)
                })
                .ToList();

            var totalMemberRecords = await _db.ProjectMembers
                .AsNoTracking()
                .CountAsync(x => x.DeletedAt == null, cancellationToken);

            var activeMemberRecords = await _db.ProjectMembers
                .AsNoTracking()
                .CountAsync(x => x.IsActive && x.DeletedAt == null, cancellationToken);

            var projectCount = await _db.Projects
                .AsNoTracking()
                .CountAsync(cancellationToken);

            return View(new ProjectMemberAccessMatrixViewModel
            {
                MemberRoles = memberRoles,
                Permissions = permissions,
                TotalMemberRecords = totalMemberRecords,
                ActiveMemberRecords = activeMemberRecords,
                ProjectCount = projectCount,
                SeededPermissionCount = permissions.Count(x => x.ExistsInDatabase),
                MatchingRoleCount = memberRoles.Count(x => x.MatchesPreset)
            });
        }

        /// <summary>
        /// 238 專案授權核心診斷：顯示 Site Role、ProjectMemberRole、合約／請購 Own／Project 資料範圍與最終有效權限來源。
        /// </summary>
        [HttpGet("/test/project-authorization")]
        [HttpGet("/Home/ProjectAuthorizationDiagnostics")]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public async Task<IActionResult> ProjectAuthorizationDiagnostics(
            string? userId,
            int? projectId,
            CancellationToken cancellationToken)
        {
            var users = await (
                from user in _db.Users.AsNoTracking()
                join profile in _db.UserProfiles.AsNoTracking()
                    on user.Id equals profile.UserId into profileJoin
                from profile in profileJoin.DefaultIfEmpty()
                join employee in _db.Employees.AsNoTracking()
                    on profile.EmployeeId equals employee.Id into employeeJoin
                from employee in employeeJoin.DefaultIfEmpty()
                orderby employee != null ? employee.DisplayName : (user.Email ?? user.UserName)
                select new ProjectAuthorizationUserOptionViewModel
                {
                    UserId = user.Id,
                    Email = user.Email ?? user.UserName ?? string.Empty,
                    DisplayName = profile != null && !string.IsNullOrWhiteSpace(profile.DisplayNameOverride)
                        ? profile.DisplayNameOverride!
                        : (employee != null ? employee.DisplayName : (user.Email ?? user.UserName ?? string.Empty)),
                    EmployeeId = profile != null ? profile.EmployeeId : null,
                    IsActive = profile == null || profile.IsActive
                })
                .ToListAsync(cancellationToken);

            var projects = await _db.Projects
                .AsNoTracking()
                .OrderByDescending(x => x.IsActive)
                .ThenByDescending(x => x.ProjectNo)
                .Select(x => new ProjectAuthorizationProjectOptionViewModel
                {
                    ProjectId = x.Id,
                    ProjectNo = x.ProjectNo,
                    ProjectName = x.ProjectNameCN,
                    IsActive = x.IsActive
                })
                .ToListAsync(cancellationToken);

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var selectedUserId = users.Any(x => x.UserId == userId)
                ? userId!
                : (users.Any(x => x.UserId == currentUserId) ? currentUserId : users.FirstOrDefault()?.UserId ?? string.Empty);

            var selectedProjectId = projects.Any(x => x.ProjectId == projectId)
                ? projectId!.Value
                : 0;

            if (selectedProjectId == 0 && !string.IsNullOrWhiteSpace(selectedUserId))
            {
                var employeeId = users.FirstOrDefault(x => x.UserId == selectedUserId)?.EmployeeId;
                if (employeeId.HasValue)
                {
                    selectedProjectId = await _db.ProjectMembers
                        .AsNoTracking()
                        .Where(x => x.EmployeeId == employeeId.Value && x.DeletedAt == null)
                        .OrderByDescending(x => x.IsActive)
                        .ThenByDescending(x => x.Id)
                        .Select(x => x.ProjectId)
                        .FirstOrDefaultAsync(cancellationToken);
                }
            }

            if (selectedProjectId == 0)
            {
                selectedProjectId = projects.FirstOrDefault()?.ProjectId ?? 0;
            }

            var snapshot = await _projectAuthorizationService.EvaluateAsync(
                selectedUserId,
                selectedProjectId,
                cancellationToken);

            var contractDataScope = ResolveDataScope(
                snapshot,
                ProjectPermissionCodes.ViewContracts,
                ProjectPermissionCodes.ViewOwnContracts,
                ProjectPermissionCodes.ViewProjectContracts);
            var purchaseRequestDataScope = ResolveDataScope(
                snapshot,
                ProjectPermissionCodes.ViewPurchaseRequests,
                ProjectPermissionCodes.ViewOwnPurchaseRequests,
                ProjectPermissionCodes.ViewProjectPurchaseRequests);

            var permissionRows = ProjectPermissionCatalog.MatrixPermissions
                .OrderBy(x => x.SortOrder)
                .Select(permission => new ProjectAuthorizationPermissionRowViewModel
                {
                    Id = permission.Id,
                    GroupName = permission.GroupName,
                    PermissionCode = permission.PermissionCode,
                    PermissionName = permission.PermissionName,
                    GrantedBySystemRole = snapshot.GlobalPermissionCodes.Contains(permission.PermissionCode),
                    GrantedByProjectRole = snapshot.ProjectPermissionSources.ContainsKey(permission.PermissionCode),
                    IsEffective = snapshot.HasPermission(permission.PermissionCode),
                    Sources = snapshot.GetPermissionSources(permission.PermissionCode)
                })
                .ToList();

            return View(new ProjectAuthorizationDiagnosticsViewModel
            {
                SelectedUserId = selectedUserId,
                SelectedProjectId = selectedProjectId,
                Users = users,
                Projects = projects,
                Snapshot = snapshot,
                ContractDataScope = contractDataScope,
                PurchaseRequestDataScope = purchaseRequestDataScope,
                Permissions = permissionRows
            });
        }

        private static ProjectDataScope ResolveDataScope(
            ProjectAuthorizationSnapshot snapshot,
            string basePermissionCode,
            string ownPermissionCode,
            string projectPermissionCode)
        {
            if (!snapshot.HasPermission(basePermissionCode))
            {
                return ProjectDataScope.None;
            }

            if (snapshot.IsSystemAdministrator || snapshot.GlobalPermissionCodes.Contains(basePermissionCode))
            {
                return ProjectDataScope.All;
            }

            if (snapshot.HasPermission(projectPermissionCode))
            {
                return ProjectDataScope.Project;
            }

            return snapshot.HasPermission(ownPermissionCode)
                ? ProjectDataScope.Own
                : ProjectDataScope.None;
        }

        /// <summary>
        /// 【終極診斷連結】/Home/ListDatabases
        /// </summary>
        [HttpGet]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public async Task<IActionResult> ListDatabases()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== [GTec] Cloud Run 網路深度診斷報告 ===");
            sb.AppendLine($"- 診斷時間: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine("--------------------------------------------------");

            string? connString = _configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrEmpty(connString))
            {
                sb.AppendLine("❌ 錯誤: 無法讀取連線字串 (請檢查 Secret Manager 注入設定)");
                return Content(sb.ToString(), "text/plain; charset=utf-8");
            }

            SqlConnectionStringBuilder builder;
            try
            {
                builder = new SqlConnectionStringBuilder(connString);
                string rawSource = builder.DataSource;
                string ip = rawSource.Split(',')[0].Split('\\')[0].Trim();
                int port = rawSource.Contains(",") ? int.Parse(rawSource.Split(',')[1]) : 1433;

                sb.AppendLine("### [第一階段] 連線字串解析 ###");
                sb.AppendLine($"- 目標 IP: {ip}");
                sb.AppendLine($"- 目標 Port: {port}");
                sb.AppendLine($"- 資料庫: {builder.InitialCatalog}");
                sb.AppendLine($"- 使用者: {builder.UserID}");
                sb.AppendLine($"- TrustCert: {builder.TrustServerCertificate}");
                sb.AppendLine($"- Encrypt: {builder.Encrypt}");

                sb.AppendLine("\n### [第二階段] 原生 TCP Socket 測試 (排除 SQL 驅動) ###");
                try
                {
                    using (var tcpClient = new TcpClient())
                    {
                        sb.AppendLine($"正在嘗試 TCP 握手 {ip}:{port} ...");
                        var connectTask = tcpClient.ConnectAsync(ip, port);

                        if (await Task.WhenAny(connectTask, Task.Delay(3000)) == connectTask)
                        {
                            await connectTask;
                            sb.AppendLine("✅ [成功] TCP Socket 已通！(VPC 連接器與網路路徑完全正確)");
                        }
                        else
                        {
                            sb.AppendLine("❌ [失敗] TCP 連線超時！(封包無法到達該 IP，請檢查 VPC 路由)");
                        }
                    }
                }
                catch (Exception ex)
                {
                    sb.AppendLine($"❌ [跳過] TCP 測試發生錯誤: {ex.Message}");
                }

                sb.AppendLine("\n### [第三階段] SQL Client 正式連線測試 ###");
                using (var connection = new SqlConnection(connString))
                {
                    try
                    {
                        sb.AppendLine("執行 connection.OpenAsync()...");
                        await connection.OpenAsync();
                        sb.AppendLine("✅ [成功] SQL 連線已開啟！");

                        using (var command = new SqlCommand("SELECT name FROM sys.databases WHERE database_id > 4", connection))
                        {
                            using (var reader = await command.ExecuteReaderAsync())
                            {
                                sb.AppendLine("資料庫清單:");
                                while (await reader.ReadAsync())
                                {
                                    sb.AppendLine($"- {reader["name"]}");
                                }
                            }
                        }
                    }
                    catch (SqlException ex)
                    {
                        sb.AppendLine($"❌ SQL 錯誤 (Error {ex.Number}): {ex.Message}");

                        if (ex.Number == 35)
                        {
                            sb.AppendLine("\n💡 [提示] Error 35 通常代表路由不通。");
                            sb.AppendLine("請檢查 Cloud Run 的『網路連線』設定，確認『流量轉送』是否為『所有流量』或『僅限私人 IP』。");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine($"❌ 系統級錯誤: {ex.Message}");
            }

            return Content(sb.ToString(), "text/plain; charset=utf-8");
        }


        /// <summary>
        /// Google Workspace 網域授權 / Domain-Wide Delegation / ADC 診斷。
        /// 只讀取 Directory API 使用者清單，不會寫入 org.Employee。
        /// </summary>
        [HttpGet]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public async Task<IActionResult> GoogleWorkspaceDomainAuthTest(CancellationToken cancellationToken)
        {
            var sb = new StringBuilder();
            var section = _configuration.GetSection("GoogleWorkspace");

            sb.AppendLine("=== [GTec] Google Workspace 網域認證診斷報告 ===");
            sb.AppendLine($"- 診斷時間: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"- 執行環境: {Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "未設定"}");
            sb.AppendLine("--------------------------------------------------");
            sb.AppendLine("### [第一階段] GoogleWorkspace 設定檢查 ###");
            sb.AppendLine($"- AdminEmail: {MaskEmail(section["AdminEmail"])}");
            sb.AppendLine($"- CustomerId: {section["CustomerId"] ?? "未設定"}");
            sb.AppendLine($"- Domain: {section["Domain"] ?? "未設定"}");
            sb.AppendLine($"- OrgUnitPath: {(string.IsNullOrWhiteSpace(section["OrgUnitPath"]) ? "未限制" : section["OrgUnitPath"])}");
            sb.AppendLine($"- IncludeSuspendedUsers: {section["IncludeSuspendedUsers"] ?? "未設定"}");
            sb.AppendLine($"- ServiceAccountEmail: {(string.IsNullOrWhiteSpace(section["ServiceAccountEmail"]) ? "未設定，將嘗試由 Cloud Run Metadata Server 取得" : section["ServiceAccountEmail"])}");
            sb.AppendLine($"- ServiceAccountKeyPath: {(string.IsNullOrWhiteSpace(section["ServiceAccountKeyPath"]) ? "空白 / Keyless" : "已設定")}");
            sb.AppendLine($"- ServiceAccountJson: {(string.IsNullOrWhiteSpace(section["ServiceAccountJson"]) ? "空白 / Keyless" : "已設定")}");

            sb.AppendLine();
            sb.AppendLine("### [第二階段] Directory API 讀取測試 ###");
            sb.AppendLine("正在呼叫 Google Admin SDK Directory API users.list ...");

            try
            {
                var employees = await _googleWorkspaceEmployeeSource.GetEmployeesAsync(cancellationToken);

                sb.AppendLine("✅ [成功] Google Workspace 網域認證成功，Directory API 使用者清單可讀取。");
                sb.AppendLine($"- 讀取筆數: {employees.Count}");

                if (employees.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("### [第三階段] 前 10 筆使用者摘要 ###");

                    foreach (var employee in employees.Take(10))
                    {
                        sb.AppendLine($"- {employee.DisplayName} | {MaskEmail(employee.Email)} | OrgUnit={employee.GwsOrgUnitPath ?? ""} | Suspended={employee.IsSuspended}");
                    }
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("❌ [失敗] Google Workspace 網域認證或 Directory API 呼叫失敗。");
                sb.AppendLine($"- 錯誤類型: {ex.GetType().FullName}");
                sb.AppendLine($"- 錯誤訊息: {GetFullExceptionMessage(ex)}");
                sb.AppendLine();
                sb.AppendLine("### 常見原因 ###");
                sb.AppendLine("1. Cloud Run 尚未綁定正確的執行服務帳戶。");
                sb.AppendLine("2. Google Admin Console 尚未對該服務帳戶 Client ID 開啟 Domain-Wide Delegation scope。");
                sb.AppendLine("3. GoogleWorkspace:AdminEmail 不是具有查詢 Directory API 權限的管理員帳號。");
                sb.AppendLine("4. 服務帳戶缺少 iam.serviceAccounts.signJwt 權限，無法使用 IAM Credentials signJwt。");
                sb.AppendLine("5. 尚未啟用 IAM Credentials API 或 Admin SDK API。");
            }

            return Content(sb.ToString(), "text/plain; charset=utf-8");
        }

        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public IActionResult KtuiTest()
        {
            return View();
        }

        [HttpGet]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public async Task<IActionResult> Storage(string? prefix, CancellationToken cancellationToken)
        {
            var resolvedPrefix = ResolvePrefix(prefix);
            var model = await BuildStorageViewModelAsync(resolvedPrefix, null, null, cancellationToken);

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public async Task<IActionResult> StorageUpload(IFormFile? file, string? prefix, CancellationToken cancellationToken)
        {
            var resolvedPrefix = ResolvePrefix(prefix);

            if (file == null || file.Length == 0)
            {
                var emptyModel = await BuildStorageViewModelAsync(
                    resolvedPrefix,
                    null,
                    "請選擇要上傳的檔案。",
                    cancellationToken);

                return View("Storage", emptyModel);
            }

            if (file.Length > MaxUploadBytes)
            {
                var sizeModel = await BuildStorageViewModelAsync(
                    resolvedPrefix,
                    null,
                    "單檔上傳大小不可超過 50 MB。",
                    cancellationToken);

                return View("Storage", sizeModel);
            }

            try
            {
                await using var stream = file.OpenReadStream();

                var result = await _fileStorageAppService.UploadAsync(
                    new FileUploadRequestDto
                    {
                        Content = stream,
                        OriginalFileName = file.FileName,
                        ContentType = file.ContentType,
                        FileSizeBytes = file.Length,
                        Prefix = resolvedPrefix,
                        ModuleCode = "HOME",
                        ReferenceType = "HOME_TEST",
                        ReferenceId = "HOME-TEST",
                        FileCategory = "TEST",
                        Description = "Home StorageUpload 測試上傳",
                        UserId = GetCurrentUserId()
                    },
                    cancellationToken);

                var model = await BuildStorageViewModelAsync(
                    resolvedPrefix,
                    $"已上傳：{result.OriginalFileName}",
                    null,
                    cancellationToken);

                return View("Storage", model);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Upload file to Cloud Storage and FileMaster failed.");

                var model = await BuildStorageViewModelAsync(
                    resolvedPrefix,
                    null,
                    $"上傳失敗：{ex.ToUserMessage()}",
                    cancellationToken);

                return View("Storage", model);
            }
        }

        [HttpGet]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public async Task<IActionResult> StorageDownload(string objectName, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(objectName))
            {
                return BadRequest("objectName 不可為空。");
            }

            try
            {
                var result = await _fileStorageAppService.DownloadAsync(
                    objectName,
                    GetCurrentUserId(),
                    GetClientIpAddress(),
                    Request.Headers.UserAgent.ToString(),
                    cancellationToken);

                return File(result.Content, result.ContentType, result.FileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Download file failed. ObjectName: {ObjectName}", objectName);
                return BadRequest(ex.ToUserMessage("下載失敗，請稍後再試。"));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public async Task<IActionResult> StorageDelete(string objectName, string? prefix, CancellationToken cancellationToken)
        {
            var resolvedPrefix = ResolvePrefix(prefix);

            if (string.IsNullOrWhiteSpace(objectName))
            {
                var invalidModel = await BuildStorageViewModelAsync(
                    resolvedPrefix,
                    null,
                    "objectName 不可為空。",
                    cancellationToken);

                return View("Storage", invalidModel);
            }

            try
            {
                await _fileStorageAppService.DeleteAsync(
                    objectName,
                    GetCurrentUserId(),
                    cancellationToken);

                var model = await BuildStorageViewModelAsync(
                    resolvedPrefix,
                    $"已刪除：{Path.GetFileName(objectName)}",
                    null,
                    cancellationToken);

                return View("Storage", model);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Delete file failed. ObjectName: {ObjectName}", objectName);

                var model = await BuildStorageViewModelAsync(
                    resolvedPrefix,
                    null,
                    $"刪除失敗：{ex.ToUserMessage()}",
                    cancellationToken);

                return View("Storage", model);
            }
        }

        private async Task<CloudStorageHomeViewModel> BuildStorageViewModelAsync(
            string prefix,
            string? statusMessage,
            string? errorMessage,
            CancellationToken cancellationToken)
        {
            var bucketExists = await _fileStorageAppService.BucketExistsAsync(cancellationToken);

            var objects = bucketExists
                ? await _fileStorageAppService.ListAsync(prefix, 100, cancellationToken)
                : Array.Empty<FileStorageListItemDto>();

            return new CloudStorageHomeViewModel
            {
                ProjectId = _storageOptions.ProjectId,
                BucketName = _storageOptions.BucketName,
                EnvironmentPrefix = _storageOptions.EnvironmentPrefix,
                Prefix = prefix,
                BucketExists = bucketExists,
                Objects = objects,
                StatusMessage = statusMessage,
                ErrorMessage = errorMessage
            };
        }

        private string ResolvePrefix(string? prefix)
        {
            if (!string.IsNullOrWhiteSpace(prefix))
            {
                return NormalizePrefix(prefix);
            }

            var environmentPrefix = string.IsNullOrWhiteSpace(_storageOptions.EnvironmentPrefix)
                ? "prod"
                : _storageOptions.EnvironmentPrefix.Trim('/');

            return $"{environmentPrefix}/home-test/";
        }

        private static string NormalizePrefix(string prefix)
        {
            var value = prefix.Trim().Replace("\\", "/");

            while (value.Contains("//", StringComparison.Ordinal))
            {
                value = value.Replace("//", "/", StringComparison.Ordinal);
            }

            value = value.TrimStart('/');

            if (!value.EndsWith("/", StringComparison.Ordinal))
            {
                value += "/";
            }

            return value;
        }

        private string? GetCurrentUserId()
        {
            if (User?.Identity?.IsAuthenticated != true)
            {
                return null;
            }

            return User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User.FindFirstValue("sub")
                ?? User.FindFirstValue(ClaimTypes.Email);
        }

        private string? GetClientIpAddress()
        {
            var forwardedFor = Request.Headers["X-Forwarded-For"].FirstOrDefault();

            if (!string.IsNullOrWhiteSpace(forwardedFor))
            {
                return forwardedFor.Split(',')[0].Trim();
            }

            return HttpContext.Connection.RemoteIpAddress?.ToString();
        }


        private static string MaskEmail(string? email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return "未設定";
            }

            var normalized = email.Trim();
            var atIndex = normalized.IndexOf('@');

            if (atIndex <= 1)
            {
                return normalized;
            }

            var local = normalized[..atIndex];
            var domain = normalized[(atIndex + 1)..];
            var visiblePrefix = local.Length <= 2 ? local[..1] : local[..Math.Min(3, local.Length)];

            return $"{visiblePrefix}***@{domain}";
        }

        private static string GetFullExceptionMessage(Exception ex)
        {
            var messages = new List<string>();
            var current = ex;

            while (current != null)
            {
                if (!string.IsNullOrWhiteSpace(current.Message))
                {
                    messages.Add(current.Message);
                }

                current = current.InnerException;
            }

            return string.Join(" | ", messages.Distinct());
        }

        [AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return RedirectToAction("StatusCodePage", "Error", new { statusCode = StatusCodes.Status500InternalServerError });
        }
    }
}