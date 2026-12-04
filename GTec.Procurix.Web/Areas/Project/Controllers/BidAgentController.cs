using System.Data;
using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using GTec.Infrastructure.Persistence;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Application.Masters;
using System.Text.RegularExpressions;
using GTec.Procurix.Web.Areas.Project.Models;
using GTec.Procurix.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SharpCompress.Archives;

namespace GTec.Procurix.Web.Areas.Project.Controllers;

[Area("Project")]
[Authorize(Policy = "Project.Projects.Create")]
[Route("Project/[controller]/[action]")]
public class BidAgentController : Controller
{
    private static readonly HttpClient DeepSeekClient = new()
    {
        BaseAddress = new Uri("https://api.deepseek.com/"),
        Timeout = TimeSpan.FromMinutes(10)
    };

    private static readonly HttpClient PublicTenderClient = CreatePublicTenderClient();
    private static readonly HttpClient GeminiClient = new() { Timeout = TimeSpan.FromMinutes(3) };

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".docx", ".odt", ".ods", ".xlsx", ".xml", ".txt", ".csv", ".tkn", ".jpg", ".jpeg", ".png", ".gif", ".webp", ".zip", ".rar", ".7z"
    };

    private readonly ApplicationDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly ILogger<BidAgentController> _logger;
    private readonly IFileStorageAppService _fileStorageAppService;
    private readonly ICloudStorageService _cloudStorageService;
    private readonly IWebHostEnvironment _environment;
    private readonly IUnitMasterService _unitMasterService;

    private const long SmallUploadLimitBytes = 100L * 1024 * 1024;
    private const long LargeUploadLimitBytes = 5L * 1024 * 1024 * 1024;

    public BidAgentController(ApplicationDbContext db, IConfiguration configuration, ILogger<BidAgentController> logger, IFileStorageAppService fileStorageAppService, ICloudStorageService cloudStorageService, IWebHostEnvironment environment, IUnitMasterService unitMasterService)
    {
        _db = db;
        _configuration = configuration;
        _logger = logger;
        _fileStorageAppService = fileStorageAppService;
        _cloudStorageService = cloudStorageService;
        _environment = environment;
        _unitMasterService = unitMasterService;
    }

    [HttpGet]
    public IActionResult Index(string? key)
    {
        return RedirectToAction("Index", "Projects", new { area = "Project", ProjectKindCode = "BID", key = string.IsNullOrWhiteSpace(key) ? "project_bid_management" : key });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PrepareLargeUpload([FromBody] BidAgentLargeUploadPrepareRequest request, CancellationToken cancellationToken)
    {
        if (request.Files == null || request.Files.Count == 0)
            return BadRequest(new { message = "請至少選擇一個大型標案檔案。" });

        var total = request.Files.Sum(x => Math.Max(0, x.Size));
        if (total <= SmallUploadLimitBytes)
            return BadRequest(new { message = "100 MB 以下請使用一般上傳流程。" });
        if (total > LargeUploadLimitBytes)
            return BadRequest(new { message = "單次大型標案原始檔案總量不可超過 5 GB。" });

        var invalid = request.Files.FirstOrDefault(x => !AllowedExtensions.Contains(Path.GetExtension(x.Name ?? string.Empty)));
        if (invalid != null)
            return BadRequest(new { message = $"不支援檔案格式：{invalid.Name}" });

        var sessionId = Guid.NewGuid().ToString("N");

        // Local Development: large files stream directly to a local temp folder. This avoids
        // requiring a Cloud Storage signed-URL provider merely to test 500 MB / 1 GB+ tenders.
        if (_environment.IsDevelopment())
        {
            var sessionRoot = GetLocalLargeUploadSessionRoot(sessionId);
            Directory.CreateDirectory(sessionRoot);
            var uploads = request.Files.Select(file =>
            {
                var originalName = Path.GetFileName(file.Name ?? "upload.bin");
                var ext = Path.GetExtension(originalName).ToLowerInvariant();
                var objectName = $"{Guid.NewGuid():N}{ext}";
                var contentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType.Trim();
                return new
                {
                    originalName,
                    objectName,
                    contentType,
                    size = file.Size,
                    uploadUrl = Url.Action(nameof(UploadLargeLocal), "BidAgent", new { area = "Project", sessionId, objectName })
                };
            }).ToList();
            return Ok(new { success = true, mode = "local-stream", sessionId, uploads });
        }

        var expires = TimeSpan.FromMinutes(30);
        var cloudUploads = new List<object>();
        try
        {
            foreach (var file in request.Files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var originalName = Path.GetFileName(file.Name ?? "upload.bin");
                var ext = Path.GetExtension(originalName).ToLowerInvariant();
                var contentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType.Trim();
                var objectName = $"bid-agent/staging/{sessionId}/{Guid.NewGuid():N}{ext}";
                var signedUrl = await _cloudStorageService.CreateV4UploadSignedUrlCompatAsync(objectName, contentType, expires, cancellationToken);
                cloudUploads.Add(new { originalName, objectName, contentType, size = file.Size, signedUrl });
            }
            return Ok(new { success = true, mode = "cloud-signed", sessionId, expiresMinutes = (int)expires.TotalMinutes, uploads = cloudUploads });
        }
        catch (NotSupportedException ex)
        {
            return StatusCode(409, new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Prepare large bid-agent upload failed.");
            return StatusCode(500, new { message = $"大型標案直傳初始化失敗：{ex.Message}" });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [DisableRequestSizeLimit]
    public async Task<IActionResult> UploadLargeLocal(string sessionId, string objectName, CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
            return NotFound();
        if (!IsValidLargeUploadSessionId(sessionId) || !IsValidLocalLargeUploadObjectName(objectName))
            return BadRequest(new { message = "大型本機上傳工作識別不合法。" });

        var contentLength = Request.ContentLength;
        if (contentLength.HasValue && (contentLength.Value <= 0 || contentLength.Value > LargeUploadLimitBytes))
            return BadRequest(new { message = "大型檔案大小不合法或超過 5 GB。" });

        var sessionRoot = GetLocalLargeUploadSessionRoot(sessionId);
        if (!Directory.Exists(sessionRoot))
            return BadRequest(new { message = "大型本機上傳工作已失效，請重新選擇檔案。" });

        var targetPath = Path.Combine(sessionRoot, objectName);
        long written = 0;
        try
        {
            await using var output = new FileStream(targetPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1024 * 1024, useAsync: true);
            var buffer = new byte[1024 * 1024];
            while (true)
            {
                var read = await Request.Body.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
                if (read == 0) break;
                written += read;
                if (written > LargeUploadLimitBytes)
                    throw new InvalidDataException("大型檔案超過 5 GB 上限。");
                await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            }
            await output.FlushAsync(cancellationToken);
            if (contentLength.HasValue && written != contentLength.Value)
                throw new InvalidDataException($"大型檔案傳輸不完整（預期 {contentLength.Value:N0} bytes，實際 {written:N0} bytes）。");

            return Ok(new { success = true, size = written });
        }
        catch (Exception ex)
        {
            try { if (System.IO.File.Exists(targetPath)) System.IO.File.Delete(targetPath); } catch { }
            _logger.LogWarning(ex, "Local large upload failed for session {SessionId}/{ObjectName}", sessionId, objectName);
            return StatusCode(500, new { message = $"大型本機串流上傳失敗：{ex.Message}" });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AnalyzeLarge([FromBody] BidAgentLargeUploadAnalyzeRequest request, CancellationToken cancellationToken)
    {
        if (request.Files == null || request.Files.Count == 0)
            return BadRequest(new BidAgentAnalyzeResultViewModel { Message = "大型上傳工作沒有任何檔案。" });

        var total = request.Files.Sum(x => Math.Max(0, x.Size));
        if (total > LargeUploadLimitBytes)
            return BadRequest(new BidAgentAnalyzeResultViewModel { Message = "單次大型標案原始檔案總量不可超過 5 GB。" });

        var isLocal = string.Equals(request.Mode, "local-stream", StringComparison.OrdinalIgnoreCase);
        if (isLocal && (!_environment.IsDevelopment() || !IsValidLargeUploadSessionId(request.SessionId)))
            return BadRequest(new BidAgentAnalyzeResultViewModel { Message = "大型本機上傳工作識別不合法。" });

        var tempRoot = Path.Combine(Path.GetTempPath(), "gtec-bid-agent-large", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        var streams = new List<FileStream>();
        var formFiles = new List<IFormFile>();
        try
        {
            var index = 0;
            foreach (var item in request.Files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var originalName = Path.GetFileName(item.OriginalName ?? $"upload-{++index}.bin");
                var ext = Path.GetExtension(originalName).ToLowerInvariant();
                if (!AllowedExtensions.Contains(ext))
                    return BadRequest(new BidAgentAnalyzeResultViewModel { Message = $"不支援檔案格式：{originalName}" });

                var tempPath = Path.Combine(tempRoot, $"{index:D4}_{Guid.NewGuid():N}{ext}");
                if (isLocal)
                {
                    if (!IsValidLocalLargeUploadObjectName(item.ObjectName))
                        return BadRequest(new BidAgentAnalyzeResultViewModel { Message = "大型本機上傳檔案識別不合法。" });
                    var sourcePath = Path.Combine(GetLocalLargeUploadSessionRoot(request.SessionId), item.ObjectName!);
                    if (!System.IO.File.Exists(sourcePath))
                        return BadRequest(new BidAgentAnalyzeResultViewModel { Message = $"找不到已上傳的大型檔案：{originalName}" });
                    System.IO.File.Move(sourcePath, tempPath, overwrite: false);
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(item.ObjectName) || !item.ObjectName.StartsWith($"bid-agent/staging/{request.SessionId}/", StringComparison.Ordinal))
                        return BadRequest(new BidAgentAnalyzeResultViewModel { Message = "大型上傳工作檔案識別不合法。" });
                    await using var output = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1024 * 1024, useAsync: true);
                    await _cloudStorageService.DownloadToCompatAsync(item.ObjectName, output, cancellationToken);
                }

                var actualLength = new FileInfo(tempPath).Length;
                if (item.Size > 0 && actualLength != item.Size)
                    return BadRequest(new BidAgentAnalyzeResultViewModel { Message = $"大型上傳檔案大小驗證失敗：{originalName}" });

                var input = new FileStream(tempPath, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, useAsync: true);
                streams.Add(input);
                formFiles.Add(new FormFile(input, 0, actualLength, "files", originalName)
                {
                    Headers = new HeaderDictionary(),
                    ContentType = string.IsNullOrWhiteSpace(item.ContentType) ? "application/octet-stream" : item.ContentType
                });
                index++;
            }

            HttpContext.Items["BidAgentLargeUploadValidated"] = true;
            return await Analyze(formFiles, request.GenerateCostAnalysis, cancellationToken);
        }
        finally
        {
            foreach (var stream in streams) await stream.DisposeAsync();
            if (!isLocal)
            {
                foreach (var item in request.Files)
                {
                    try { if (!string.IsNullOrWhiteSpace(item.ObjectName)) await _cloudStorageService.DeleteAsync(item.ObjectName, CancellationToken.None); }
                    catch (Exception ex) { _logger.LogWarning(ex, "Failed to delete bid-agent staging object {ObjectName}", item.ObjectName); }
                }
            }
            else
            {
                try { var sessionRoot = GetLocalLargeUploadSessionRoot(request.SessionId); if (Directory.Exists(sessionRoot)) Directory.Delete(sessionRoot, recursive: true); } catch { }
            }
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    private static bool IsValidLargeUploadSessionId(string? sessionId)
        => !string.IsNullOrWhiteSpace(sessionId) && Regex.IsMatch(sessionId, "^[a-fA-F0-9]{32}$", RegexOptions.CultureInvariant);

    private static bool IsValidLocalLargeUploadObjectName(string? objectName)
        => !string.IsNullOrWhiteSpace(objectName)
           && string.Equals(Path.GetFileName(objectName), objectName, StringComparison.Ordinal)
           && Regex.IsMatch(objectName, "^[a-fA-F0-9]{32}\\.[A-Za-z0-9]{1,10}$", RegexOptions.CultureInvariant);

    private static string GetLocalLargeUploadSessionRoot(string sessionId)
        => Path.Combine(Path.GetTempPath(), "gtec-bid-agent-upload", sessionId);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelWorkspace([FromBody] BidAgentCancelWorkspaceRequest request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        // 尚未進入 AnalyzeLarge 前的 staging 也必須清掉。
        if (!string.IsNullOrWhiteSpace(request.SessionId) && IsValidLargeUploadSessionId(request.SessionId))
        {
            if (string.Equals(request.Mode, "local-stream", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var root = GetLocalLargeUploadSessionRoot(request.SessionId);
                    if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
                }
                catch (Exception ex) { _logger.LogWarning(ex, "Failed to cleanup local Bid Agent staging {SessionId}", request.SessionId); }
            }
            else
            {
                foreach (var objectName in request.ObjectNames ?? new List<string>())
                {
                    if (string.IsNullOrWhiteSpace(objectName) || !objectName.StartsWith($"bid-agent/staging/{request.SessionId}/", StringComparison.Ordinal)) continue;
                    try { await _cloudStorageService.DeleteAsync(objectName, CancellationToken.None); }
                    catch (Exception ex) { _logger.LogWarning(ex, "Failed to cleanup cloud Bid Agent staging {ObjectName}", objectName); }
                }
            }
        }

        if (request.WorkspaceId.HasValue)
        {
            var id = request.WorkspaceId.Value;
            var files = await _db.FileMasters
                .Where(x => x.IsActive && x.ReferenceType == "BID_AGENT_WORKSPACE" && x.ReferenceId == id.ToString())
                .ToListAsync(cancellationToken);
            foreach (var file in files)
            {
                try { await _fileStorageAppService.DeleteAsync(file.ObjectName, userId, CancellationToken.None); }
                catch (Exception ex) { _logger.LogWarning(ex, "Failed to delete cancelled Bid Agent temp file {ObjectName}", file.ObjectName); }
                file.IsActive = false;
                file.StorageLifecycle = "DELETED";
                file.DeletedAt = DateTime.UtcNow;
                file.UpdatedAt = DateTime.UtcNow;
            }

            await _db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [prj].[BidAgentWorkspaceFile] WHERE [WorkspaceId]={id};", CancellationToken.None);

            // 459：使用者取消代表放棄本次 Agent 草稿。Workspace 本身就是暫存資料，
            // 不再保留 DraftJson / CostAnalysisJson / FileNamesJson 的空殼紀錄；
            // AI Usage Log 仍獨立保留，供 Token / 費用 / 稽核追蹤。
            await _db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [prj].[BidAgentWorkspace] WHERE [Id]={id};", CancellationToken.None);
            await _db.SaveChangesAsync(CancellationToken.None);
        }

        return Ok(new
        {
            success = true,
            workspaceDeleted = request.WorkspaceId.HasValue,
            stagingDeleted = !string.IsNullOrWhiteSpace(request.SessionId)
        });
    }

    public sealed class BidAgentCancelWorkspaceRequest
    {
        public Guid? WorkspaceId { get; set; }
        public string? SessionId { get; set; }
        public string? Mode { get; set; }
        public List<string> ObjectNames { get; set; } = new();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResearchCostItem([FromBody] BidAgentCostItemResearchRequest request, CancellationToken cancellationToken)
    {
        if (request.ProjectId <= 0 || string.IsNullOrWhiteSpace(request.ItemName))
            return BadRequest(new { message = "缺少備標專案或成本項目資料。" });

        var apiKey = await ResolveDeepSeekApiKey();
        if (string.IsNullOrWhiteSpace(apiKey))
            return StatusCode(503, new { message = "DeepSeek API Key 尚未設定。" });

        var project = await _db.Projects.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.ProjectId && x.IsActive, cancellationToken);
        if (project == null)
            return NotFound(new { message = "找不到指定的備標專案。" });

        var mode = (request.ResearchMode ?? "FULL").Trim().ToUpperInvariant();
        if (mode is not ("FULL" or "PRICE_ONLY" or "SELECTION_ONLY"))
            mode = "FULL";

        var item = new BidAgentCostItemDraftDto
        {
            ItemName = request.ItemName?.Trim(),
            Unit = request.Unit?.Trim(),
            Quantity = request.Quantity,
            UnitPrice = request.UnitPrice,
            EstimatedAmount = request.Quantity.HasValue && request.UnitPrice.HasValue
                ? request.Quantity.Value * request.UnitPrice.Value
                : null,
            Category = request.Category?.Trim(),
            SourceReference = request.SourceReference?.Trim(),
            SelectionType = request.SelectionType?.Trim(),
            SuggestedBrand = request.SuggestedBrand?.Trim(),
            SuggestedModel = request.SuggestedModel?.Trim(),
            Specification = request.Specification?.Trim(),
            ComplianceStatus = request.ComplianceStatus?.Trim(),
            PriceSourceName = request.PriceSourceName?.Trim(),
            PriceSourceUrl = request.PriceSourceUrl?.Trim(),
            PriceCheckedAt = request.PriceCheckedAt?.Trim(),
            AlternativeProductsJson = request.AlternativeProductsJson?.Trim(),
            SourcesJson = request.SourcesJson?.Trim(),
            Notes = $"[單項研究模式:{mode}] {request.Notes}".Trim()
        };

        var costAnalysis = new BidAgentCostAnalysisDraftDto
        {
            CanGenerate = true,
            Readiness = BidAgentCostAnalysisReadiness.Draftable,
            Items = new List<BidAgentCostItemDraftDto> { item }
        };

        var bid = new BidAgentDraftDto
        {
            CaseType = BidAgentCaseTypes.Other,
            BidNo = project.BidNo,
            BidName = project.BidName,
            ProjectNameCN = project.ProjectNameCN,
            ProjectDescription = project.ProjectDescription,
            TenderAgency = project.TenderAgency,
            BidDate = project.BidDate,
            BidDueDate = project.BidDueDate,
            BidOpeningDate = project.BidOpeningDate,
            BidAmount = project.BidAmount,
            Country = project.Country,
            City = project.City,
            District = project.District,
            Address = project.Address,
            ProjectItemSummary = project.ProjectItemSummary
        };

        var twdRate = _configuration.GetValue<decimal?>("AiPricing:UsdTwdRate") ?? 31.5m;
        var workspaceId = Guid.NewGuid();
        var specificationAssessment = AssessSpecificationCompleteness(
            item, request.OriginalSpecification?.Trim(), request.UserSupplementalInstruction?.Trim());

        // 359: Single-item research has its own lightweight pipeline.
        // It must never reuse the whole-bid adaptive research prompt/schema.
        var call = await ResearchSingleCostItemAsync(
            apiKey, bid, item, mode,
            request.OriginalSpecification?.Trim(),
            request.UserSupplementalInstruction?.Trim(),
            request.ExistingSelections,
            workspaceId, twdRate, cancellationToken);

        var result = item;
        return Ok(new
        {
            ok = true,
            item = new
            {
                result.ItemName,
                result.Unit,
                result.Quantity,
                result.UnitPrice,
                result.EstimatedAmount,
                result.Category,
                result.SelectionType,
                result.SuggestedBrand,
                result.SuggestedModel,
                result.Specification,
                result.ComplianceStatus,
                result.PriceSourceName,
                result.PriceSourceUrl,
                result.PriceCheckedAt,
                result.AlternativeProductsJson,
                result.SourcesJson,
                result.SourceReference,
                notes = result.Notes
            },
            researchRun = new
            {
                runId = workspaceId,
                executedAt = DateTimeOffset.Now,
                researchMode = mode,
                provider = call.Provider,
                model = call.Model ?? (_configuration["DeepSeek:BidAgentWebSearchModel"] ?? _configuration["DeepSeek:BidAgentModel"] ?? "deepseek-v4-flash"),
                inputTokens = call.InputTokens,
                outputTokens = call.OutputTokens,
                cachedInputTokens = call.CachedInputTokens,
                durationMilliseconds = call.DurationMilliseconds,
                estimatedUsdCost = call.EstimatedUsd,
                estimatedTwdCost = call.EstimatedUsd.HasValue
                    ? (decimal?)decimal.Round(call.EstimatedUsd.Value * twdRate, 2, MidpointRounding.AwayFromZero)
                    : null,
                webSearchRequested = call.WebSearchRequested,
                webSearchExecuted = call.WebSearchExecuted,
                webSearchCallCount = call.WebSearchCallCount,
                searchSourceCount = call.SearchSourceCount,
                searchSourceUrls = call.SearchSourceUrls,
                searchDomains = call.SearchDomains,
                webSearchStatus = call.WebSearchStatus,
                resultStatus = call.ResultStatus,
                failureReason = call.FailureReason,
                specificationCompletenessScore = specificationAssessment.Score,
                missingRequirements = specificationAssessment.MissingRequirements,
                specificationRequirementSummary = specificationAssessment.RequirementSummary,
                jsonRepairUsed = call.JsonRepairUsed,
                rawOutputPreview = call.RawOutputPreview,
                diagnosticDetails = call.DiagnosticDetails,
                researchType = result.SelectionType,
                suggestedBrand = result.SuggestedBrand,
                suggestedModel = result.SuggestedModel,
                specification = result.Specification,
                complianceStatus = result.ComplianceStatus,
                unitPrice = result.UnitPrice,
                priceSourceName = result.PriceSourceName,
                priceSourceUrl = result.PriceSourceUrl,
                priceCheckedAt = result.PriceCheckedAt,
                sourcesJson = result.SourcesJson,
                alternativeProductsJson = result.AlternativeProductsJson,
                summary = BuildSingleItemResearchRunSummary(result, mode, call)
            }
        });
    }

    private static string BuildSingleItemResearchRunSummary(
        BidAgentCostItemDraftDto result,
        string mode,
        BidAgentWebPriceSearchCall call)
    {
        var parts = new List<string>
        {
            mode == "PRICE_ONLY" ? "Agent 重新查價" : mode == "SELECTION_ONLY" ? "Agent 重新選型" : "Agent 完整研究"
        };

        var product = string.Join(" ", new[] { result.SuggestedBrand, result.SuggestedModel }
            .Where(x => !string.IsNullOrWhiteSpace(x)));
        if (!string.IsNullOrWhiteSpace(product)) parts.Add($"建議：{product}");
        if (!string.IsNullOrWhiteSpace(result.ComplianceStatus)) parts.Add($"符合度：{result.ComplianceStatus}");
        if (result.UnitPrice.HasValue) parts.Add($"參考單價：NT$ {result.UnitPrice.Value:N2}");
        if (!string.IsNullOrWhiteSpace(result.PriceSourceName)) parts.Add($"價格來源：{result.PriceSourceName}");
        if (!string.IsNullOrWhiteSpace(call.FailureReason)) parts.Add($"結果：{call.FailureReason}");
        else if (!result.UnitPrice.HasValue && mode == "PRICE_ONLY") parts.Add("結果：未取得可靠可比公開價格，待正式詢價或人工確認");

        return string.Join("；", parts);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(SmallUploadLimitBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = SmallUploadLimitBytes)]
    public async Task<IActionResult> Analyze(List<IFormFile>? files, bool generateCostAnalysis, CancellationToken cancellationToken)
    {
        if (files == null || files.Count == 0)
            return BadRequest(new BidAgentAnalyzeResultViewModel { Message = "請至少上傳一個備標相關檔案。" });

        var invalid = files.FirstOrDefault(x => !AllowedExtensions.Contains(Path.GetExtension(x.FileName)));
        if (invalid != null)
            return BadRequest(new BidAgentAnalyzeResultViewModel { Message = $"不支援檔案格式：{invalid.FileName}" });

        var isValidatedLargeUpload = HttpContext.Items.ContainsKey("BidAgentLargeUploadValidated");
        if (!isValidatedLargeUpload && files.Sum(x => x.Length) > SmallUploadLimitBytes)
            return BadRequest(new BidAgentAnalyzeResultViewModel { Message = "100 MB 以上請使用大型標案直傳流程。" });
        if (files.Sum(x => x.Length) > LargeUploadLimitBytes)
            return BadRequest(new BidAgentAnalyzeResultViewModel { Message = "單次大型標案原始檔案總量不可超過 5 GB。" });

        var apiKey = await ResolveDeepSeekApiKey();
        if (string.IsNullOrWhiteSpace(apiKey))
            return StatusCode(503, new BidAgentAnalyzeResultViewModel { Message = "DeepSeek API Key 尚未設定。" });

        var sw = Stopwatch.StartNew();
        var tempRoot = Path.Combine(Path.GetTempPath(), "gtec-bid-agent", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        AgentFilePreparationResult? diagnosticPreparation = null;
        var diagnosticParsedFileCount = 0;
        var diagnosticFailedFileCount = 0;
        var diagnosticImageFileCount = 0;
        var diagnosticVisionPageCount = 0;
        long diagnosticExtractedCharacters = 0;
        BidAgentRetrievalResult? diagnosticRetrieval = null;
        var diagnosticStage = "PREPARE_FILES";
        int? diagnosticHttpStatusCode = null;
        string? diagnosticRequestId = null;
        string? diagnosticFinishReason = null;
        int? diagnosticRound = null;
        try
        {
            var preparation = await PrepareAgentFilesAsync(files, tempRoot, cancellationToken);
            diagnosticPreparation = preparation;
            diagnosticStage = "EXTRACT_DOCUMENTS";
            var prepared = preparation.Files;
            if (prepared.Count == 0)
                return BadRequest(new BidAgentAnalyzeResultViewModel { Message = "上傳內容中沒有可供 Agent 分析的支援檔案。" });

            var extracted = new StringBuilder();
            var imageParts = new List<object>();
            var documentNames = prepared.Select(x => x.DisplayName).ToList();
            var parsedFileCount = 0;
            var failedFileCount = 0;
            var imageFileCount = 0;
            var visionPageCount = 0;
            long extractedTextCharacters = 0;
            var structuredTenderItems = new List<StructuredTenderPayItem>();

            foreach (var file in prepared)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var ext = Path.GetExtension(file.DisplayName).ToLowerInvariant();
                if (ext is ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp")
                {
                    imageFileCount++;
                    diagnosticImageFileCount = imageFileCount;
                    parsedFileCount++;
                    diagnosticParsedFileCount = parsedFileCount;
                    var manifestItem = preparation.Manifest.FirstOrDefault(x => string.Equals(x.Path, file.DisplayName, StringComparison.OrdinalIgnoreCase));
                    if (manifestItem != null) manifestItem.Status = "IMAGE_READY";
                    var bytes = await System.IO.File.ReadAllBytesAsync(file.TempPath, cancellationToken);
                    var mime = ext switch
                    {
                        ".png" => "image/png",
                        ".gif" => "image/gif",
                        ".webp" => "image/webp",
                        _ => "image/jpeg"
                    };
                    imageParts.Add(new
                    {
                        type = "image_url",
                        image_url = new { url = $"data:{mime};base64,{Convert.ToBase64String(bytes)}", detail = "high" }
                    });
                }
                else
                {
                    try
                    {
                        var text = await ExtractTextAsync(file.TempPath, file.DisplayName, cancellationToken);
                        if (ext == ".xml")
                        {
                            var parsedTenderItems = TryExtractStructuredTenderPayItems(file.TempPath, file.DisplayName);
                            if (parsedTenderItems.Count > 0)
                                structuredTenderItems.AddRange(parsedTenderItems);
                        }
                        parsedFileCount++;
                        diagnosticParsedFileCount = parsedFileCount;
                        extractedTextCharacters += text.Length;
                        diagnosticExtractedCharacters = extractedTextCharacters;
                        var manifestItem = preparation.Manifest.FirstOrDefault(x => string.Equals(x.Path, file.DisplayName, StringComparison.OrdinalIgnoreCase));
                        if (manifestItem != null)
                        {
                            manifestItem.Status = "PARSED";
                            manifestItem.ExtractedCharacters = text.Length;
                        }
                        extracted.AppendLine($"\n===== FILE: {file.DisplayName} =====\n{text}");
                        if (ext == ".pdf" && text.Trim().Length < 500)
                        {
                            foreach (var pageImage in await RenderPdfPagesAsync(file.TempPath, 8, cancellationToken))
                            {
                                visionPageCount++;
                                diagnosticVisionPageCount = visionPageCount;
                                imageParts.Add(new
                            {
                                type = "image_url",
                                image_url = new { url = $"data:image/jpeg;base64,{Convert.ToBase64String(pageImage)}", detail = "high" }
                            });
                            }
                            extracted.AppendLine("[此 PDF 文字層不足，系統已將前 8 頁轉為圖片交由 DeepSeek Vision 分析。]");
                        }
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        failedFileCount++;
                        diagnosticFailedFileCount = failedFileCount;
                        var manifestItem = preparation.Manifest.FirstOrDefault(x => string.Equals(x.Path, file.DisplayName, StringComparison.OrdinalIgnoreCase));
                        if (manifestItem != null)
                        {
                            manifestItem.Status = "PARSE_FAILED";
                            manifestItem.Note = ex.Message;
                        }
                        preparation.Warnings.Add($"解析失敗：{file.DisplayName}（{ex.Message}）");
                    }
                }
            }

            const int maxChars = 220_000;
            var fullExtractedText = extracted.ToString();
            diagnosticStage = "RETRIEVAL";
            var retrieval = BuildBidAgentRetrieval(fullExtractedText, generateCostAnalysis, maxChars);
            diagnosticRetrieval = retrieval;
            var extractedText = retrieval.Text;
            var agentTextTruncated = retrieval.SelectedCharacters < fullExtractedText.Length;

            var prompt = BuildPrompt(generateCostAnalysis, documentNames, extractedText);
            var content = new List<object> { new { type = "text", text = prompt } };
            content.AddRange(imageParts);

            var hasImages = imageParts.Count > 0;
            var model = hasImages
                ? (_configuration["DeepSeek:VisionModel"] ?? "deepseek-v4-flash-vision-exp")
                : (_configuration["DeepSeek:BidAgentModel"] ?? "deepseek-v4-flash");
            object userContent = hasImages ? content : prompt;
            var workspaceId = Guid.NewGuid();
            var twdRate = _configuration.GetValue<decimal?>("AiPricing:UsdTwdRate") ?? 31.5m;

            diagnosticStage = "INITIAL_ANALYSIS";
            const int initialMaxAttempts = 2;
            string output = string.Empty;
            string finishReason = string.Empty;
            string? initialRequestId = null;
            int initialHttpStatusCode = 0;
            long initialInputTokens = 0;
            long initialOutputTokens = 0;
            long initialCachedTokens = 0;
            long initialDurationMilliseconds = 0;
            decimal initialUsdValue = 0m;
            var initialAllCostsKnown = true;
            var initialAttemptCount = 0;
            var initialDiagnostics = new List<string>();

            for (var initialAttempt = 1; initialAttempt <= initialMaxAttempts; initialAttempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                initialAttemptCount = initialAttempt;
                diagnosticRound = initialAttempt;

                var initialCallSw = Stopwatch.StartNew();
                var body = JsonSerializer.Serialize(new
                {
                    model,
                    messages = new object[]
                    {
                        new { role = "system", content = StrictExtractionSystemPrompt },
                        new { role = "user", content = userContent }
                    },
                    response_format = new { type = "json_object" },
                    temperature = 0.0,
                    max_tokens = 12000
                });

                using var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                request.Content = new StringContent(body, Encoding.UTF8, "application/json");

                using var response = await DeepSeekClient.SendAsync(request, cancellationToken);
                var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
                initialCallSw.Stop();

                initialHttpStatusCode = (int)response.StatusCode;
                initialRequestId = response.Headers.TryGetValues("x-request-id", out var initialRequestIds)
                    ? initialRequestIds.FirstOrDefault()
                    : null;
                diagnosticHttpStatusCode = initialHttpStatusCode;
                diagnosticRequestId = initialRequestId;

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning(
                        "Bid Agent initial analysis failed. Attempt={Attempt}/{MaxAttempts}, Status={Status}, RequestId={RequestId}, Body={Body}",
                        initialAttempt, initialMaxAttempts, initialHttpStatusCode, initialRequestId, BuildDiagnosticPreview(responseText));

                    if (initialAttempt < initialMaxAttempts && IsRetryableDeepSeekStatus(initialHttpStatusCode))
                    {
                        initialDiagnostics.Add($"第 {initialAttempt} 次 HTTP {initialHttpStatusCode}，已自動重試");
                        continue;
                    }

                    throw new InvalidOperationException(
                        $"DeepSeek 分析失敗（HTTP {initialHttpStatusCode}；RequestId={initialRequestId ?? "-"}）。");
                }

                JsonDocument root;
                try
                {
                    root = JsonDocument.Parse(responseText);
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning(ex,
                        "Bid Agent initial analysis returned non-JSON response. Attempt={Attempt}/{MaxAttempts}, RequestId={RequestId}, Body={Body}",
                        initialAttempt, initialMaxAttempts, initialRequestId, BuildDiagnosticPreview(responseText));

                    initialDiagnostics.Add($"第 {initialAttempt} 次 HTTP 200 但回應不是合法 JSON");

                    if (initialAttempt < initialMaxAttempts)
                        continue;

                    throw new InvalidOperationException(
                        $"DeepSeek 初始分析回應格式異常；已重試 {initialAttemptCount} 次仍失敗。RequestId={initialRequestId ?? "-"}。");
                }

                using (root)
                {
                    var usage = root.RootElement.TryGetProperty("usage", out var usageElement) ? usageElement : default;
                    var attemptInputTokens = GetLong(usage, "prompt_tokens");
                    var attemptOutputTokens = GetLong(usage, "completion_tokens");
                    var attemptCachedTokens = usage.ValueKind == JsonValueKind.Object
                        && usage.TryGetProperty("prompt_cache_hit_tokens", out var cacheEl)
                            ? cacheEl.GetInt64()
                            : 0;

                    var attemptUsd = EstimateDeepSeekCostUsd(
                        model,
                        attemptInputTokens,
                        attemptCachedTokens,
                        attemptOutputTokens,
                        DateTimeOffset.UtcNow);
                    decimal? attemptTwd = attemptUsd.HasValue
                        ? decimal.Round(attemptUsd.Value * twdRate, 2, MidpointRounding.AwayFromZero)
                        : null;

                    // Every successful paid API response is logged immediately, including an empty-content attempt.
                    await AiUsageLogWriter.WriteAsync(
                        _db, User, "DeepSeek", model,
                        initialAttempt == 1 ? "BID_AGENT_ANALYSIS" : "BID_AGENT_ANALYSIS_EMPTY_RETRY",
                        initialAttempt == 1 ? "新增備標 Agent 文件分析" : "新增備標 Agent 文件分析空回應重試",
                        attemptInputTokens, attemptOutputTokens, attemptCachedTokens,
                        attemptUsd, twdRate, attemptTwd, initialCallSw.ElapsedMilliseconds, true,
                        entityType: "BID_AGENT_WORKSPACE",
                        entityId: workspaceId.ToString(),
                        workspaceId: workspaceId,
                        httpStatusCode: initialHttpStatusCode,
                        requestId: initialRequestId,
                        cancellationToken: cancellationToken);

                    initialInputTokens += attemptInputTokens;
                    initialOutputTokens += attemptOutputTokens;
                    initialCachedTokens += attemptCachedTokens;
                    initialDurationMilliseconds += initialCallSw.ElapsedMilliseconds;

                    if (attemptUsd.HasValue)
                        initialUsdValue += attemptUsd.Value;
                    else
                        initialAllCostsKnown = false;

                    if (!root.RootElement.TryGetProperty("choices", out var choices)
                        || choices.ValueKind != JsonValueKind.Array
                        || choices.GetArrayLength() == 0)
                    {
                        initialDiagnostics.Add(
                            $"第 {initialAttempt} 次 HTTP 200，但 choices 為空；RequestId={initialRequestId ?? "-"}；Token={attemptInputTokens + attemptOutputTokens}");

                        _logger.LogWarning(
                            "Bid Agent initial analysis returned no choices. Attempt={Attempt}/{MaxAttempts}, RequestId={RequestId}, InputTokens={InputTokens}, OutputTokens={OutputTokens}, Body={Body}",
                            initialAttempt, initialMaxAttempts, initialRequestId, attemptInputTokens, attemptOutputTokens, BuildDiagnosticPreview(responseText));

                        if (initialAttempt < initialMaxAttempts)
                            continue;

                        break;
                    }

                    var choice = choices.EnumerateArray().First();
                    finishReason = GetFinishReason(choice);
                    diagnosticFinishReason = finishReason;

                    output = choice.TryGetProperty("message", out var message)
                        && message.ValueKind == JsonValueKind.Object
                        && message.TryGetProperty("content", out var contentElement)
                        && contentElement.ValueKind == JsonValueKind.String
                            ? contentElement.GetString() ?? string.Empty
                            : string.Empty;

                    if (!string.IsNullOrWhiteSpace(output))
                        break;

                    initialDiagnostics.Add(
                        $"第 {initialAttempt} 次 HTTP 200 但 content 空白；finish_reason={finishReason}; RequestId={initialRequestId ?? "-"}；Token={attemptInputTokens + attemptOutputTokens}");

                    _logger.LogWarning(
                        "Bid Agent initial analysis returned empty content. Attempt={Attempt}/{MaxAttempts}, FinishReason={FinishReason}, RequestId={RequestId}, InputTokens={InputTokens}, OutputTokens={OutputTokens}, Body={Body}",
                        initialAttempt, initialMaxAttempts, finishReason, initialRequestId,
                        attemptInputTokens, attemptOutputTokens, BuildDiagnosticPreview(responseText));
                }

                if (initialAttempt < initialMaxAttempts)
                    continue;
            }

            decimal? initialUsd = initialAllCostsKnown ? initialUsdValue : null;

            if (string.IsNullOrWhiteSpace(output))
            {
                var diagnosticText = initialDiagnostics.Count > 0
                    ? string.Join("；", initialDiagnostics)
                    : $"HTTP={initialHttpStatusCode}；finish_reason={finishReason}；RequestId={initialRequestId ?? "-"}";

                throw new InvalidOperationException(
                    $"DeepSeek 未回傳可用的分析結果；已自動重試 {initialAttemptCount} 次。{diagnosticText}");
            }

            BidAgentJsonRepairCall? jsonRepair = null;
            BidAgentAnalysisEnvelope? envelope = null;
            if (!string.Equals(finishReason, "length", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    envelope = JsonSerializer.Deserialize<BidAgentAnalysisEnvelope>(StripCodeFence(output), new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning(ex, "Bid Agent initial response returned invalid JSON; attempting repair. FinishReason={FinishReason}", finishReason);
                }
            }

            if (string.Equals(finishReason, "length", StringComparison.OrdinalIgnoreCase) || envelope == null)
            {
                diagnosticStage = "JSON_REPAIR";
                jsonRepair = await RepairBidAgentJsonAsync(apiKey, model, output, workspaceId, twdRate, cancellationToken);
                output = jsonRepair.Output;
                envelope = JsonSerializer.Deserialize<BidAgentAnalysisEnvelope>(StripCodeFence(output), new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                }) ?? throw new InvalidOperationException("DeepSeek JSON 修復後仍無法解析。");
            }

            envelope.Bid ??= new BidAgentDraftDto();
            envelope.CostAnalysis ??= new BidAgentCostAnalysisDraftDto();
            envelope.CostAnalysis.Items ??= new List<BidAgentCostItemDraftDto>();
            envelope.CostAnalysis.MissingInformation ??= new List<string>();

            // 461：結構化標單 BOQ 與成本分析維持「來源明細 / 成本明細」雙層資料。
            // BoqItems 永遠保留 XML 原始明細；結構化標單存在時，成本分析也必須逐筆涵蓋
            // 所有應計成本 BOQ，再以 Category 做工程成本分類，而不是以少量 AI 摘要取代原始工項。
            envelope.CostAnalysis.BoqItems ??= new List<BidAgentBoqItemDraftDto>();
            if (generateCostAnalysis && structuredTenderItems.Count > 0)
            {
                // 451：結構化 BOQ 與 Agent 成本項目在建立 Mapping 之前先統一 cmn.Unit。
                // 這可避免「M2 / ㎡ / 平方公尺」等同義單位因原始寫法不同而被錯誤視為不同單位。
                await NormalizeAnalysisUnitsBeforeMappingAsync(envelope.CostAnalysis, structuredTenderItems, cancellationToken);

                envelope.CostAnalysis.BoqItems = structuredTenderItems
                    .Select((x, index) => new BidAgentBoqItemDraftDto
                    {
                        ItemNo = x.ItemNo,
                        RefItemCode = x.RefItemCode,
                        SourceItemKey = x.SourceItemKey,
                        ItemKind = x.ItemKind,
                        PricingType = InferStructuredPricingType(x),
                        StructureType = string.IsNullOrWhiteSpace(x.HierarchyPath) ? "FLAT" : "HIERARCHICAL",
                        ItemName = x.Description,
                        Unit = x.Unit,
                        Quantity = x.Quantity,
                        Specification = x.Remark,
                        SourceReference = x.SourceFile,
                        Remark = x.Remark,
                        SourceFile = x.SourceFile,
                        CostCategory = x.CostCategory,
                        HierarchyPath = x.HierarchyPath
                    })
                    .ToList();

                // 461：結構化 PCCES / ETenderSheet 先以 XML 原始 BOQ 為唯一明細來源，
                // 每一筆應計成本 BOQ 都建立一筆成本分析明細；Category 僅代表「工程成本分類」，
                // 不代表採購包、詢價包或分包策略。分包留待得標後專案預算／採購規劃階段處理。
                //
                // 這裡不再拿 AI 最多 40 筆摘要去反向猜 1,000+ 筆 BOQ Mapping，
                // 因為那會造成「成本分析看似完整、實際 Coverage 很低」的錯覺。
                // AI 初始 items 僅作規格／說明補強，XML ItemNo/Unit/Quantity/Hierarchy 才是正式骨架。
                MergeStructuredTenderItems(envelope.CostAnalysis, structuredTenderItems);
                ApplyMappedBoqDerivedQuantities(envelope.CostAnalysis);
            }
            else if (generateCostAnalysis)
            {
                // 490：不是每一種標案都有 XML / ODS 結構化 BOQ。
                // 若 Agent 已從招標文件辨識出明確工項，則以成本分析 Items 建立「文件解析明細」作為 fallback，
                // 讓財物採購、資訊設備、勞務／總價型標案仍可進入標單明細估價；不冒充原始 BOQ。
                BuildDocumentExtractedBoqFallback(envelope.CostAnalysis);
                await NormalizeCostAnalysisUnitsAsync(envelope.CostAnalysis, cancellationToken);
            }

            // 425：大型標案改採 retrieval-first。全部文件仍完整解壓與抽取，
            // 但主 Agent 僅接收與備標欄位／成本分析高度相關的 Chunk，避免把 80 萬字以上內容逐輪硬塞入模型。
            var agentRoundCount = 1;
            long agentProcessedCharacters = retrieval.SelectedCharacters;
            initialUsd = initialAllCostsKnown ? initialUsdValue : null;

            diagnosticStage = "MISSING_FIELD_RETRY";
            // 302：第一輪後先套 deterministic / 公開標案補值，再依「必查欄位」進行最多兩輪 targeted retry。
            ApplyDeterministicBidFallbacks(envelope.Bid, fullExtractedText, documentNames);
            await EnrichGovernmentTenderFromPublicWebAsync(envelope.Bid, fullExtractedText, cancellationToken);
            NormalizeBidNames(envelope.Bid);

            long inputTokens = initialInputTokens + (jsonRepair?.InputTokens ?? 0);
            long outputTokens = initialOutputTokens + (jsonRepair?.OutputTokens ?? 0);
            long cachedTokens = initialCachedTokens + (jsonRepair?.CachedInputTokens ?? 0);
            var repairUsd = jsonRepair == null ? null : EstimateDeepSeekCostUsd(model, jsonRepair.InputTokens, jsonRepair.CachedInputTokens, jsonRepair.OutputTokens, DateTimeOffset.UtcNow);
            decimal totalUsdValue = (initialUsd ?? 0m) + (repairUsd ?? 0m);
            var allCostsKnown = initialUsd.HasValue && (jsonRepair == null || repairUsd.HasValue);
            var retryCount = 0;
            var caseProfile = ResolveCaseProfile(envelope.Bid, extractedText);
            var lastMissingCount = GetMissingRequiredBidFields(envelope.Bid, caseProfile).Count;

            for (var retryNo = 1; retryNo <= 2 && lastMissingCount > 0; retryNo++)
            {
                var missingBefore = GetMissingRequiredBidFields(envelope.Bid, caseProfile);
                var retry = await RetryMissingBidFieldsAsync(apiKey, model, userContent, output, envelope.Bid, missingBefore, retryNo, workspaceId, twdRate, cancellationToken);
                if (retry == null) break;

                retryCount++;
                inputTokens += retry.InputTokens;
                outputTokens += retry.OutputTokens;
                cachedTokens += retry.CachedInputTokens;
                var retryUsd = EstimateDeepSeekCostUsd(model, retry.InputTokens, retry.CachedInputTokens, retry.OutputTokens, DateTimeOffset.UtcNow);
                if (retryUsd.HasValue) totalUsdValue += retryUsd.Value; else allCostsKnown = false;

                MergeMissingBidFields(envelope.Bid, retry.Bid);
                ApplyDeterministicBidFallbacks(envelope.Bid, fullExtractedText, documentNames);
                await EnrichGovernmentTenderFromPublicWebAsync(envelope.Bid, fullExtractedText, cancellationToken);
                NormalizeBidNames(envelope.Bid);

                var missingAfter = GetMissingRequiredBidFields(envelope.Bid, caseProfile).Count;
                if (missingAfter >= lastMissingCount) break; // 沒有改善就停止，避免無效重複花費。
                lastMissingCount = missingAfter;
            }

            // 414：初始備標 Agent 必須把原始招標／邀標文件中的「各工項詳細規格」寫入 CostAnalysis.Items[].Specification。
            // 第一輪若只建立工項骨架、Specification 空白或只有「詳附件」之類引用，則追加一輪文件內規格對應擷取。
            // 此階段只讀使用者上傳文件，不做 Web Search、不選型、不查價，也不得自行補規格。
            if (generateCostAnalysis && envelope.CostAnalysis.Items.Count > 0)
            {
                diagnosticStage = "SPECIFICATION_RETRIEVAL";
                var specificationSource = BuildCostSpecificationRetrieval(fullExtractedText, envelope.CostAnalysis.Items, 200_000);
                var specificationEnrichment = await EnrichCostItemSpecificationsAsync(
                    apiKey, model, specificationSource.Text, envelope.CostAnalysis.Items, workspaceId, twdRate, cancellationToken);
                if (specificationEnrichment != null)
                {
                    inputTokens += specificationEnrichment.InputTokens;
                    outputTokens += specificationEnrichment.OutputTokens;
                    cachedTokens += specificationEnrichment.CachedInputTokens;
                    var specificationUsd = EstimateDeepSeekCostUsd(
                        model, specificationEnrichment.InputTokens, specificationEnrichment.CachedInputTokens,
                        specificationEnrichment.OutputTokens, DateTimeOffset.UtcNow);
                    if (specificationUsd.HasValue) totalUsdValue += specificationUsd.Value; else allCostsKnown = false;
                    MergeCostItemSpecifications(envelope.CostAnalysis.Items, specificationEnrichment.Items);
                }

                // 491：490 的 DOCUMENT_EXTRACTED 明細是在規格補強前建立；
                // 規格補強完成後必須回寫到來源明細，否則 Agent 查價 Modal 只會看到工項名稱。
                SyncDocumentExtractedBoqMetadata(envelope.CostAnalysis);
            }

            var missingBidFields = GetMissingRequiredBidFields(envelope.Bid, caseProfile);
            var completedRequiredFieldCount = CountCompletedFields(envelope.Bid, caseProfile.CriticalFields);
            var completedApplicableFieldCount = CountCompletedFields(envelope.Bid, caseProfile.ApplicableFields);
            var businessReadinessScore = caseProfile.CriticalFields.Length == 0
                ? 100
                : (int)Math.Round(completedRequiredFieldCount * 100d / caseProfile.CriticalFields.Length, MidpointRounding.AwayFromZero);
            var extractionCompletenessScore = caseProfile.ApplicableFields.Length == 0
                ? 100
                : (int)Math.Round(completedApplicableFieldCount * 100d / caseProfile.ApplicableFields.Length, MidpointRounding.AwayFromZero);
            var completenessScore = extractionCompletenessScore;

            if (!generateCostAnalysis)
            {
                envelope.CostAnalysis = new BidAgentCostAnalysisDraftDto
                {
                    CanGenerate = false,
                    Readiness = BidAgentCostAnalysisReadiness.Insufficient
                };
            }
            else
            {
                envelope.CostAnalysis.Readiness = BidAgentCostAnalysisReadiness.Normalize(
                    envelope.CostAnalysis.Readiness,
                    envelope.CostAnalysis.CanGenerate);
                envelope.CostAnalysis.CanGenerate = BidAgentCostAnalysisReadiness.CanCreateDraft(envelope.CostAnalysis.Readiness);

                // 363：整份文件分析只建立成本骨架，不做產品選型、不做市場查價、也不啟動付費 Web Search。
                // 價格研究一律移到成本清單建立後，由使用者依單項需求手動執行 Agent 重新選型／重新查價。
                foreach (var costItem in envelope.CostAnalysis.Items)
                {
                    costItem.UnitPrice = null;
                    costItem.EstimatedAmount = null;
                }
                envelope.CostAnalysis.EstimatedCostAmount = null;
                // 招標預算屬標案原始資料，不是 Agent 市場成本／建議報價；成本骨架建立時必須保留。
                envelope.CostAnalysis.QuotationAmount = envelope.Bid.BidAmount.HasValue && envelope.Bid.BidAmount.Value > 0m
                    ? envelope.Bid.BidAmount
                    : envelope.CostAnalysis.QuotationAmount;
            }

            // 440：Agent 分析完成、Workspace 寫入前即統一 Unit。
            // 已知別名正規化至 cmn.Unit.UnitCode；主檔不存在時自動擴充，避免裸 Unit 字串進入正式流程。
            BidAgentValidationSummaryViewModel? costValidation = null;
            BidAgentGeminiValidationViewModel? geminiValidation = null;
            if (generateCostAnalysis)
            {
                await NormalizeCostAnalysisUnitsAsync(envelope.CostAnalysis, cancellationToken);

                // 456: deterministic validation must run before the second-model verifier.
                // Exact duplicate cost items that point to the same BOQ set are merged so the same quantity/cost
                // cannot be counted twice merely because the LLM returned duplicate rows.
                DeduplicateExactCostAnalysisItems(envelope.CostAnalysis);
                ApplyMappedBoqDerivedQuantities(envelope.CostAnalysis);
                costValidation = ValidateCostAnalysis(envelope.CostAnalysis);
                geminiValidation = await VerifyCostAnalysisWithGeminiAsync(
                    envelope.Bid, envelope.CostAnalysis, costValidation, workspaceId, twdRate, cancellationToken);
            }

            sw.Stop();
            decimal? usd = allCostsKnown ? totalUsdValue : null;
            decimal? twd = usd.HasValue ? decimal.Round(usd.Value * twdRate, 2, MidpointRounding.AwayFromZero) : null;
            var sourceFiles = await UploadWorkspaceSourceFilesAsync(workspaceId, files, cancellationToken);

            try
            {
                await SaveWorkspaceAsync(new BidAgentWorkspaceRecord
                {
                    Id = workspaceId,
                    DraftJson = JsonSerializer.Serialize(envelope.Bid),
                    CostAnalysisJson = JsonSerializer.Serialize(envelope.CostAnalysis),
                    GenerateCostAnalysis = generateCostAnalysis,
                    Status = "READY",
                    DurationMilliseconds = sw.ElapsedMilliseconds,
                    InputTokens = inputTokens,
                    OutputTokens = outputTokens,
                    EstimatedTwdCost = twd,
                    Model = model
                }, prepared.Count, documentNames, cancellationToken);
                await SaveWorkspaceSourceFileLinksAsync(workspaceId, sourceFiles, cancellationToken);

            }
            catch
            {
                await CleanupUploadedWorkspaceFilesAsync(sourceFiles, cancellationToken);
                throw;
            }

            return Ok(new BidAgentAnalyzeResultViewModel
            {
                Success = true,
                WorkspaceId = workspaceId,
                FileCount = prepared.Count,
                DurationMilliseconds = sw.ElapsedMilliseconds,
                InputTokens = inputTokens,
                OutputTokens = outputTokens,
                EstimatedTwdCost = twd,
                Model = model,
                GenerateCostAnalysis = generateCostAnalysis,
                CanGenerateCostAnalysis = envelope.CostAnalysis.CanGenerate,
                CostAnalysisReadiness = envelope.CostAnalysis.Readiness,
                MissingInformation = envelope.CostAnalysis.MissingInformation ?? new(),
                CaseTypeCode = caseProfile.Code,
                CaseTypeName = caseProfile.Name,
                CompletenessScore = completenessScore,
                ExtractionCompletenessScore = extractionCompletenessScore,
                BusinessReadinessScore = businessReadinessScore,
                RequiredFieldCount = caseProfile.CriticalFields.Length,
                CompletedRequiredFieldCount = completedRequiredFieldCount,
                ApplicableFieldCount = caseProfile.ApplicableFields.Length,
                CompletedApplicableFieldCount = completedApplicableFieldCount,
                RetryCount = retryCount,
                MissingBidFields = missingBidFields.Select(x => x.Label).ToList(),
                CostAnalysisValidation = costValidation,
                GeminiValidation = geminiValidation,
                OriginalUploadBytes = preparation.OriginalUploadBytes,
                ExpandedBytes = preparation.ExpandedBytes,
                ManifestFileCount = preparation.ManifestFileCount,
                SupportedFileCount = preparation.SupportedFileCount,
                ParsedFileCount = parsedFileCount,
                SkippedFileCount = preparation.SkippedFileCount,
                FailedFileCount = failedFileCount,
                ArchiveFileCount = preparation.ArchiveFileCount,
                ArchiveOpenedCount = preparation.ArchiveOpenedCount,
                NestedArchiveCount = preparation.NestedArchiveCount,
                ImageFileCount = imageFileCount,
                VisionPageCount = visionPageCount,
                ExtractedTextCharacters = extractedTextCharacters,
                AgentTextCharacters = agentProcessedCharacters,
                AgentTextTruncated = agentTextTruncated,
                AgentRoundCount = agentRoundCount,
                AgentProcessingCompleted = true,
                RetrievalTotalChunks = retrieval.TotalChunks,
                RetrievalSelectedChunks = retrieval.SelectedChunks,
                RetrievalCharacters = retrieval.SelectedCharacters,
                RetrievalQuerySummary = retrieval.QuerySummary,
                RetrievalCompleted = true,
                ExtractionWarnings = preparation.Warnings.Take(100).ToList(),
                FileManifest = preparation.Manifest.Take(500).ToList()
            });
        }
        catch (InvalidDataException ex)
        {
            sw.Stop();
            return BadRequest(new BidAgentAnalyzeResultViewModel { Message = ex.Message });
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            sw.Stop();
            _logger.LogError(ex, "Bid Agent analysis failed. Stage={Stage}", diagnosticStage);
            var errorCode = ResolveBidAgentErrorCode(ex);
            var prep = diagnosticPreparation;
            return StatusCode(500, new BidAgentAnalyzeResultViewModel
            {
                Success = false,
                Message = ex.Message,
                ErrorCode = errorCode,
                ErrorStage = diagnosticStage,
                DurationMilliseconds = sw.ElapsedMilliseconds,
                OriginalUploadBytes = prep?.OriginalUploadBytes ?? files.Sum(x => x.Length),
                ExpandedBytes = prep?.ExpandedBytes ?? 0,
                ManifestFileCount = prep?.ManifestFileCount ?? 0,
                SupportedFileCount = prep?.SupportedFileCount ?? 0,
                ParsedFileCount = diagnosticParsedFileCount,
                SkippedFileCount = prep?.SkippedFileCount ?? 0,
                FailedFileCount = diagnosticFailedFileCount,
                ArchiveFileCount = prep?.ArchiveFileCount ?? 0,
                ArchiveOpenedCount = prep?.ArchiveOpenedCount ?? 0,
                NestedArchiveCount = prep?.NestedArchiveCount ?? 0,
                ImageFileCount = diagnosticImageFileCount,
                VisionPageCount = diagnosticVisionPageCount,
                ExtractedTextCharacters = diagnosticExtractedCharacters,
                RetrievalTotalChunks = diagnosticRetrieval?.TotalChunks ?? 0,
                RetrievalSelectedChunks = diagnosticRetrieval?.SelectedChunks ?? 0,
                RetrievalCharacters = diagnosticRetrieval?.SelectedCharacters ?? 0,
                RetrievalQuerySummary = diagnosticRetrieval?.QuerySummary,
                RetrievalCompleted = diagnosticRetrieval != null,
                ErrorRound = diagnosticRound,
                HttpStatusCode = diagnosticHttpStatusCode,
                RequestId = diagnosticRequestId,
                FinishReason = diagnosticFinishReason,
                DiagnosticPreview = BuildDiagnosticPreview(ex.ToString()),
                ExtractionWarnings = prep?.Warnings.Take(100).ToList() ?? new(),
                FileManifest = prep?.Manifest.Take(500).ToList() ?? new()
            });
        }
        finally
        {
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
        }
    }

    private sealed record AgentInputFile(string DisplayName, string TempPath, long Length);

    private sealed class AgentFilePreparationResult
    {
        public List<AgentInputFile> Files { get; } = new();
        public long OriginalUploadBytes { get; set; }
        public long ExpandedBytes { get; set; }
        public int ManifestFileCount { get; set; }
        public int SupportedFileCount { get; set; }
        public int SkippedFileCount { get; set; }
        public int ArchiveFileCount { get; set; }
        public int ArchiveOpenedCount { get; set; }
        public int NestedArchiveCount { get; set; }
        public List<BidAgentManifestItemViewModel> Manifest { get; } = new();
        public List<string> Warnings { get; } = new();
    }


    private sealed record BidAgentRetrievalResult(
        string Text, int TotalChunks, int SelectedChunks, long SelectedCharacters, string QuerySummary);

    private static BidAgentRetrievalResult BuildBidAgentRetrieval(string fullText, bool generateCostAnalysis, int maxChars)
    {
        var queries = new List<string>
        {
            "標案編號 案號 採購案號 招標案號",
            "標案名稱 工程名稱 採購名稱 招標機關 業主 客戶",
            "投標截止 截標 開標日期 開標時間 領標",
            "預算金額 採購金額 招標預算 預估金額 底價",
            "工程地址 履約地點 交貨地點 工期 履約期限",
            "規格 技術規範 最低功能需求 設備規格 材料規格",
            "數量表 詳細價目表 單價分析 資源統計 工程數量"
        };
        if (generateCostAnalysis)
        {
            queries.Add("成本分析 工項 項次 品項 單位 數量 單價 報價");
            queries.Add("施工規範 工法 品牌 同等品 保固 驗收 教育訓練 維護");
        }
        return BuildRetrieval(fullText, queries, maxChars);
    }

    private static BidAgentRetrievalResult BuildCostSpecificationRetrieval(
        string fullText, IReadOnlyList<BidAgentCostItemDraftDto> items, int maxChars)
    {
        var queries = new List<string>
        {
            "規格 技術規範 最低功能需求 材料規範 施工規範 附件 項次",
            "尺寸 容量 效能 數量 單位 品牌 同等品 保固 驗收"
        };
        foreach (var item in items.Take(60))
        {
            if (!string.IsNullOrWhiteSpace(item.ItemName)) queries.Add(item.ItemName!);
            if (!string.IsNullOrWhiteSpace(item.SourceReference)) queries.Add(item.SourceReference!);
        }
        return BuildRetrieval(fullText, queries, maxChars);
    }

    private static BidAgentRetrievalResult BuildRetrieval(string fullText, IReadOnlyList<string> queries, int maxChars)
    {
        if (string.IsNullOrWhiteSpace(fullText))
            return new BidAgentRetrievalResult(string.Empty, 0, 0, 0, string.Join("｜", queries));

        const int chunkSize = 6000;
        const int overlap = 500;
        var chunks = new List<(int Index, string Text, int Score)>();
        var source = fullText.Replace("\r\n", "\n");
        var terms = queries
            .SelectMany(q => Regex.Split(q, @"[\s、，,；;／/\|]+"))
            .Select(x => x.Trim())
            .Where(x => x.Length >= 2)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var index = 0;
        for (var start = 0; start < source.Length; start += Math.Max(1, chunkSize - overlap))
        {
            var len = Math.Min(chunkSize, source.Length - start);
            var text = source.Substring(start, len);
            var score = 0;
            foreach (var term in terms)
            {
                var pos = 0;
                var hits = 0;
                while ((pos = text.IndexOf(term, pos, StringComparison.OrdinalIgnoreCase)) >= 0 && hits < 6)
                {
                    hits++;
                    pos += term.Length;
                }
                score += hits * (term.Length >= 6 ? 4 : term.Length >= 4 ? 3 : 2);
            }
            if (text.Contains("===== FILE:", StringComparison.OrdinalIgnoreCase)) score += 2;
            chunks.Add((index++, text, score));
            if (start + len >= source.Length) break;
        }

        var ranked = chunks
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Index)
            .ToList();
        var selected = new List<(int Index, string Text, int Score)>();
        var selectedChars = 0;
        foreach (var chunk in ranked)
        {
            if (selectedChars >= maxChars) break;
            if (chunk.Score <= 0 && selected.Count >= 6) continue;
            var remaining = maxChars - selectedChars;
            if (remaining <= 0) break;
            var text = chunk.Text.Length <= remaining ? chunk.Text : chunk.Text[..remaining];
            selected.Add((chunk.Index, text, chunk.Score));
            selectedChars += text.Length;
        }

        if (selected.Count == 0)
        {
            var fallback = source.Length <= maxChars ? source : source[..maxChars];
            return new BidAgentRetrievalResult(fallback, chunks.Count, fallback.Length > 0 ? 1 : 0, fallback.Length, string.Join("｜", queries));
        }

        selected = selected.OrderBy(x => x.Index).ToList();
        var sb = new StringBuilder();
        sb.AppendLine("[425 Retrieval：以下為從完整標案文件檢索出的高相關片段；未出現在片段中的資料不得猜測。]");
        foreach (var chunk in selected)
        {
            sb.AppendLine($"\n===== RETRIEVED CHUNK {chunk.Index + 1} / SCORE {chunk.Score} =====");
            sb.AppendLine(chunk.Text);
        }
        return new BidAgentRetrievalResult(sb.ToString(), chunks.Count, selected.Count, selectedChars, string.Join("｜", queries));
    }

    private static string ResolveBidAgentErrorCode(Exception ex)
    {
        var message = ex.Message ?? string.Empty;
        if (message.Contains("Token 上限", StringComparison.OrdinalIgnoreCase) || message.Contains("截斷", StringComparison.OrdinalIgnoreCase))
            return message.Contains("修復", StringComparison.OrdinalIgnoreCase) ? "JSON_REPAIR_TRUNCATED" : "OUTPUT_TRUNCATED";
        if (message.Contains("JSON", StringComparison.OrdinalIgnoreCase)) return "JSON_INVALID";
        if (message.Contains("context", StringComparison.OrdinalIgnoreCase)) return "CONTEXT_LIMIT";
        if (message.Contains("HTTP", StringComparison.OrdinalIgnoreCase)) return "API_HTTP_ERROR";
        if (message.Contains("壓縮", StringComparison.OrdinalIgnoreCase) || message.Contains("archive", StringComparison.OrdinalIgnoreCase)) return "ARCHIVE_FAILED";
        if (message.Contains("解析", StringComparison.OrdinalIgnoreCase)) return "FILE_PARSE_FAILED";
        return "AGENT_EXECUTION_FAILED";
    }

    private const string StrictExtractionSystemPrompt = "你是工程、設備、材料、服務與詢價案件的備標資料擷取 Agent，不是摘要 Agent。只根據使用者提供的證據填值，不可猜測。固定 JSON Schema 中的每一個 key 都必須回傳；找不到必須明確回 null，不得省略 key。不得用看似合理的值補空白。輸出只能是合法 JSON。";

    private sealed record BidField(string Key, string Label);
    private sealed record BidCaseProfile(string Code, string Name, BidField[] CriticalFields, BidField[] ApplicableFields);

    private static readonly BidField BidNoField = new("bidNo", "標案編號");
    private static readonly BidField BidNameField = new("bidName", "案件／標案名稱");
    private static readonly BidField TenderAgencyField = new("tenderAgency", "招標／採購機關");
    private static readonly BidField CustomerField = new("customerName", "客戶／發包對象");
    private static readonly BidField DueDateField = new("bidDueDate", "投標／報價截止日");
    private static readonly BidField OpeningDateField = new("bidOpeningDate", "開標日期");
    private static readonly BidField AmountField = new("bidAmount", "預算／預估投標金額");
    private static readonly BidField AddressField = new("address", "工程／履約／交貨地址");
    private static readonly BidField SummaryField = new("projectItemSummary", "工作範圍／品項規格摘要");

    private static readonly Dictionary<string, BidCaseProfile> BidCaseProfiles = new(StringComparer.OrdinalIgnoreCase)
    {
        [BidAgentCaseTypes.GovernmentConstruction] = new(BidAgentCaseTypes.GovernmentConstruction, "政府工程",
            new[] { BidNoField, BidNameField, TenderAgencyField, DueDateField, OpeningDateField, AmountField, AddressField, SummaryField },
            new[] { BidNoField, BidNameField, TenderAgencyField, DueDateField, OpeningDateField, AmountField, AddressField, SummaryField, CustomerField }),
        [BidAgentCaseTypes.GovernmentGoods] = new(BidAgentCaseTypes.GovernmentGoods, "政府財物採購",
            new[] { BidNoField, BidNameField, TenderAgencyField, DueDateField, OpeningDateField, AmountField, SummaryField },
            new[] { BidNoField, BidNameField, TenderAgencyField, DueDateField, OpeningDateField, AmountField, AddressField, SummaryField, CustomerField }),
        [BidAgentCaseTypes.GovernmentServices] = new(BidAgentCaseTypes.GovernmentServices, "政府勞務採購",
            new[] { BidNoField, BidNameField, TenderAgencyField, DueDateField, OpeningDateField, SummaryField },
            new[] { BidNoField, BidNameField, TenderAgencyField, DueDateField, OpeningDateField, AmountField, AddressField, SummaryField, CustomerField }),
        [BidAgentCaseTypes.PrivateConstruction] = new(BidAgentCaseTypes.PrivateConstruction, "民間工程",
            new[] { BidNameField, CustomerField, AddressField, SummaryField },
            new[] { BidNoField, BidNameField, CustomerField, DueDateField, AmountField, AddressField, SummaryField }),
        [BidAgentCaseTypes.EquipmentProcurement] = new(BidAgentCaseTypes.EquipmentProcurement, "設備採購",
            new[] { BidNameField, SummaryField },
            new[] { BidNoField, BidNameField, CustomerField, DueDateField, AmountField, AddressField, SummaryField }),
        [BidAgentCaseTypes.MaterialProcurement] = new(BidAgentCaseTypes.MaterialProcurement, "材料採購",
            new[] { SummaryField },
            new[] { BidNoField, BidNameField, CustomerField, DueDateField, AmountField, AddressField, SummaryField }),
        [BidAgentCaseTypes.MaintenanceService] = new(BidAgentCaseTypes.MaintenanceService, "維修保養",
            new[] { BidNameField, SummaryField },
            new[] { BidNoField, BidNameField, CustomerField, DueDateField, AmountField, AddressField, SummaryField }),
        [BidAgentCaseTypes.ConsultingService] = new(BidAgentCaseTypes.ConsultingService, "顧問／技術服務",
            new[] { BidNameField, SummaryField },
            new[] { BidNoField, BidNameField, CustomerField, DueDateField, AmountField, AddressField, SummaryField }),
        [BidAgentCaseTypes.GeneralRfq] = new(BidAgentCaseTypes.GeneralRfq, "一般詢價／邀標",
            new[] { SummaryField },
            new[] { BidNoField, BidNameField, CustomerField, DueDateField, AmountField, AddressField, SummaryField }),
        [BidAgentCaseTypes.Other] = new(BidAgentCaseTypes.Other, "其他",
            new[] { SummaryField },
            new[] { BidNoField, BidNameField, CustomerField, DueDateField, AmountField, AddressField, SummaryField })
    };

    private sealed record BidAgentContinuationCall(
        BidAgentAnalysisEnvelope Envelope,
        long InputTokens,
        long OutputTokens,
        long CachedInputTokens,
        long DurationMilliseconds,
        decimal? EstimatedUsd);

    private sealed record BidAgentRetryCall(
        BidAgentDraftDto Bid,
        long InputTokens,
        long OutputTokens,
        long CachedInputTokens,
        long DurationMilliseconds,
        int HttpStatusCode,
        string? RequestId);

    private sealed record BidAgentJsonRepairCall(
        string Output,
        long InputTokens,
        long OutputTokens,
        long CachedInputTokens,
        long DurationMilliseconds,
        int HttpStatusCode,
        string? RequestId)
    {
        public string? RawResponse { get; init; }
        public string? ErrorMessage { get; init; }
    }

    private sealed record BidAgentWebPriceSearchCall(
        long InputTokens,
        long OutputTokens,
        long CachedInputTokens,
        long DurationMilliseconds,
        decimal? EstimatedUsd)
    {
        public string Provider { get; init; } = "DeepSeek";
        public string? Model { get; init; }
        public bool WebSearchRequested { get; init; } = true;
        public bool WebSearchExecuted { get; init; } = true;
        public int WebSearchCallCount { get; init; }
        public int SearchSourceCount { get; init; }
        public IReadOnlyList<string> SearchSourceUrls { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> SearchDomains { get; init; } = Array.Empty<string>();
        public string WebSearchStatus { get; init; } = "UNCONFIRMED";
        public string ResultStatus { get; init; } = "COMPLETED";
        public string? FailureReason { get; init; }
        public bool JsonRepairUsed { get; init; }
        public string? RawOutputPreview { get; init; }
        public string? DiagnosticDetails { get; init; }
    }

    private sealed record DeepSeekWebSearchDiagnostics(
        bool Requested,
        int CallCount,
        IReadOnlyList<string> SourceUrls,
        IReadOnlyList<string> Domains)
    {
        public bool Executed => CallCount > 0;
        public int SourceCount => SourceUrls.Count;
        public string Status => Executed ? "CONFIRMED" : Requested ? "REQUESTED_NOT_OBSERVED" : "NOT_REQUESTED";
    }

    private sealed class BidAgentSingleItemResearchResult
    {
        public string? SelectionType { get; set; }
        public string? RequirementSummary { get; set; }
        public string? SuggestedBrand { get; set; }
        public string? SuggestedModel { get; set; }
        public string? Specification { get; set; }
        public string? ComplianceStatus { get; set; }
        public decimal? UnitPrice { get; set; }
        public string? PriceCurrency { get; set; }
        public string? Category { get; set; }
        public string? PriceSourceName { get; set; }
        public string? PriceSourceUrl { get; set; }
        public string? PriceAsOf { get; set; }
        public string? SourceReference { get; set; }
        public List<BidAgentSelectionCandidate> Candidates { get; set; } = new();
        public List<BidAgentAlternativeProduct> AlternativeProducts { get; set; } = new();
        public List<BidAgentResearchSource> Sources { get; set; } = new();
        public string? Notes { get; set; }
    }

    private sealed class BidAgentWebPriceEnvelope
    {
        public List<BidAgentWebPriceItem> Items { get; set; } = new();
    }

    private sealed class BidAgentSelectionCandidate
    {
        public string? Brand { get; set; }
        public string? Model { get; set; }
        public string? Specification { get; set; }
        public string? ComplianceStatus { get; set; }
        public decimal? UnitPrice { get; set; }
        public string? PriceCurrency { get; set; }
        public string? SourceName { get; set; }
        public string? SourceUrl { get; set; }
        public string? PriceAsOf { get; set; }
        public string? Reason { get; set; }
    }

    private sealed class BidAgentAlternativeProduct
    {
        public string? Brand { get; set; }
        public string? Model { get; set; }
        public string? Specification { get; set; }
        public string? ComplianceStatus { get; set; }
        public decimal? UnitPrice { get; set; }
        public string? PriceCurrency { get; set; }
        public string? SourceName { get; set; }
        public string? SourceUrl { get; set; }
        public string? Reason { get; set; }
    }

    private sealed class BidAgentResearchSource
    {
        public string? SourceType { get; set; }
        public string? SourceName { get; set; }
        public string? SourceUrl { get; set; }
        public decimal? UnitPrice { get; set; }
        public string? PriceAsOf { get; set; }
        public string? Notes { get; set; }
    }

    private sealed class BidAgentCandidatePriceEvidenceEnvelope
    {
        public List<BidAgentCandidatePriceEvidence> Prices { get; set; } = new();
    }

    private sealed class BidAgentCandidatePriceEvidence
    {
        public string? Brand { get; set; }
        public string? Model { get; set; }
        public decimal? UnitPrice { get; set; }
        public string? PriceCurrency { get; set; }
        public string? SourceName { get; set; }
        public string? SourceUrl { get; set; }
        public string? PriceAsOf { get; set; }
        public string? PriceType { get; set; }
        public string? EvidenceSummary { get; set; }
    }

    private sealed class BidAgentWebPriceItem
    {
        public int ItemIndex { get; set; }
        public string? SelectionType { get; set; }
        public string? SuggestedBrand { get; set; }
        public string? SuggestedModel { get; set; }
        public string? Specification { get; set; }
        public string? ComplianceStatus { get; set; }
        public decimal? UnitPrice { get; set; }
        public string? Category { get; set; }
        public string? PriceSourceName { get; set; }
        public string? PriceSourceUrl { get; set; }
        public string? SourceReference { get; set; }
        public string? PriceAsOf { get; set; }
        public List<BidAgentAlternativeProduct> AlternativeProducts { get; set; } = new();
        public List<BidAgentResearchSource> Sources { get; set; } = new();
        public string? Notes { get; set; }
    }

    private static DeepSeekWebSearchDiagnostics AnalyzeDeepSeekWebSearchResponse(JsonElement root, bool requested)
    {
        var callCount = 0;
        var urls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        static bool TryNormalizeHttpUrl(string? raw, out string normalized)
        {
            normalized = string.Empty;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            if (!Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var uri)) return false;
            if (uri.Scheme is not ("http" or "https")) return false;
            normalized = uri.ToString();
            return true;
        }

        void Walk(JsonElement element, bool insideOutput)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    if (insideOutput
                        && element.TryGetProperty("type", out var typeElement)
                        && typeElement.ValueKind == JsonValueKind.String
                        && string.Equals(typeElement.GetString(), "web_search_call", StringComparison.OrdinalIgnoreCase))
                        callCount++;

                    foreach (var prop in element.EnumerateObject())
                    {
                        var name = prop.Name;
                        var value = prop.Value;
                        if (insideOutput
                            && value.ValueKind == JsonValueKind.String
                            && (name.Equals("url", StringComparison.OrdinalIgnoreCase)
                                || name.Equals("source_url", StringComparison.OrdinalIgnoreCase)
                                || name.Equals("sourceUrl", StringComparison.OrdinalIgnoreCase)))
                        {
                            if (TryNormalizeHttpUrl(value.GetString(), out var normalized))
                                urls.Add(normalized);
                        }
                        Walk(value, insideOutput);
                    }
                    break;
                case JsonValueKind.Array:
                    foreach (var child in element.EnumerateArray()) Walk(child, insideOutput);
                    break;
            }
        }

        if (root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("output", out var output)
            && output.ValueKind == JsonValueKind.Array)
            Walk(output, true);

        var domains = urls
            .Select(x => Uri.TryCreate(x, UriKind.Absolute, out var u) ? u.Host : null)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? x[4..] : x)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new DeepSeekWebSearchDiagnostics(
            requested, callCount, urls.Take(50).ToArray(), domains);
    }

    private static string BuildWebSearchDiagnosticSummary(DeepSeekWebSearchDiagnostics diagnostic)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Web Search Requested: {(diagnostic.Requested ? "Yes" : "No")}");
        sb.AppendLine($"Web Search Executed (response observed): {(diagnostic.Executed ? "Yes" : "No")}");
        sb.AppendLine($"Web Search Status: {diagnostic.Status}");
        sb.AppendLine($"Web Search Call Count: {diagnostic.CallCount}");
        sb.AppendLine($"Search Source Count: {diagnostic.SourceCount}");
        if (diagnostic.Domains.Count > 0)
            sb.AppendLine($"Search Domains: {string.Join(", ", diagnostic.Domains.Take(12))}");
        if (diagnostic.SourceUrls.Count > 0)
        {
            sb.AppendLine("Search Source URLs:");
            foreach (var url in diagnostic.SourceUrls.Take(12)) sb.AppendLine($"- {url}");
        }
        return sb.ToString().TrimEnd();
    }

    private static void TryAttachSearchSourcesToCandidates(
        BidAgentSingleItemResearchResult result,
        DeepSeekWebSearchDiagnostics diagnostic)
    {
        result.Sources ??= new List<BidAgentResearchSource>();
        foreach (var url in diagnostic.SourceUrls)
        {
            if (result.Sources.Any(x => string.Equals(x.SourceUrl, url, StringComparison.OrdinalIgnoreCase))) continue;
            var sourceName = Uri.TryCreate(url, UriKind.Absolute, out var sourceUri)
                ? sourceUri.Host.Replace("www.", string.Empty, StringComparison.OrdinalIgnoreCase)
                : "Web Search";
            result.Sources.Add(new BidAgentResearchSource
            {
                SourceType = "WEB_SEARCH",
                SourceName = sourceName,
                SourceUrl = url,
                Notes = "DeepSeek Responses API Web Search 回傳來源"
            });
        }

        if (diagnostic.SourceUrls.Count == 0 || result.Candidates.Count == 0) return;

        static string NormalizeToken(string? value)
            => Regex.Replace((value ?? string.Empty).ToLowerInvariant(), "[^a-z0-9]+", string.Empty);

        foreach (var candidate in result.Candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate.SourceUrl)) continue;
            var brand = NormalizeToken(candidate.Brand);
            var model = NormalizeToken(candidate.Model);
            if (string.IsNullOrWhiteSpace(brand) && string.IsNullOrWhiteSpace(model)) continue;

            string? matched = null;
            foreach (var url in diagnostic.SourceUrls)
            {
                var compact = NormalizeToken(url);
                var modelMatch = !string.IsNullOrWhiteSpace(model) && compact.Contains(model, StringComparison.Ordinal);
                var brandMatch = !string.IsNullOrWhiteSpace(brand) && compact.Contains(brand, StringComparison.Ordinal);
                if (modelMatch || brandMatch)
                {
                    matched = url;
                    if (modelMatch) break;
                }
            }

            if (matched == null) continue;
            candidate.SourceUrl = matched;
            if (string.IsNullOrWhiteSpace(candidate.SourceName)
                && Uri.TryCreate(matched, UriKind.Absolute, out var uri))
                candidate.SourceName = uri.Host.Replace("www.", string.Empty, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static string CombineDiagnostics(params string?[] parts)
        => string.Join("\n\n", parts.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()));

    private sealed record DeepSeekStreamingSearchResult(
        string OutputText,
        JsonDocument? FinalResponse,
        DeepSeekWebSearchDiagnostics Diagnostics,
        string RawEventPreview,
        int HttpStatusCode,
        string? RequestId,
        long DurationMilliseconds);

    // 413: DeepSeek server-side web_search 與結構化 JSON 輸出解耦，並依標準 SSE frame 捕捉工具事件。
    // 第一輪只負責「真的搜尋 + 留下價格證據」，使用 stream 直接觀察 web_search_call SSE；
    // 第二輪再把證據文字正規化成 GTec JSON。避免模型在同一輪同時搜尋、選型、查價、組 JSON 時遺失價格/來源。
    private async Task<DeepSeekStreamingSearchResult> SendDeepSeekStreamingWebSearchAsync(
        string apiKey,
        string model,
        string instructions,
        object input,
        int maxOutputTokens,
        CancellationToken cancellationToken)
    {
        var body = JsonSerializer.Serialize(new
        {
            model,
            instructions,
            input = JsonSerializer.Serialize(input),
            tools = new object[] { new { type = "web_search" } },
            tool_choice = new { type = "web_search" },
            reasoning = new { effort = "none" },
            stream = true,
            max_output_tokens = maxOutputTokens
        });

        var sw = Stopwatch.StartNew();
        using var request = new HttpRequestMessage(HttpMethod.Post, "responses");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await DeepSeekClient.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var requestId = response.Headers.TryGetValues("x-request-id", out var requestIds)
            ? requestIds.FirstOrDefault()
            : null;

        if (!response.IsSuccessStatusCode)
        {
            var errorText = await response.Content.ReadAsStringAsync(cancellationToken);
            sw.Stop();
            return new DeepSeekStreamingSearchResult(
                string.Empty, null,
                new DeepSeekWebSearchDiagnostics(true, 0, Array.Empty<string>(), Array.Empty<string>()),
                BuildDiagnosticPreview(errorText, 12000), (int)response.StatusCode, requestId, sw.ElapsedMilliseconds);
        }

        var output = new StringBuilder();
        var rawPreview = new StringBuilder();
        var urls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var searchCallIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        JsonDocument? finalResponse = null;

        static void CollectUrls(JsonElement element, HashSet<string> found)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var prop in element.EnumerateObject())
                    {
                        if (prop.Value.ValueKind == JsonValueKind.String
                            && (prop.Name.Equals("url", StringComparison.OrdinalIgnoreCase)
                                || prop.Name.Equals("source_url", StringComparison.OrdinalIgnoreCase)
                                || prop.Name.Equals("sourceUrl", StringComparison.OrdinalIgnoreCase)))
                        {
                            var raw = prop.Value.GetString();
                            if (Uri.TryCreate(raw, UriKind.Absolute, out var uri)
                                && uri.Scheme is "http" or "https")
                                found.Add(uri.ToString());
                        }
                        CollectUrls(prop.Value, found);
                    }
                    break;
                case JsonValueKind.Array:
                    foreach (var child in element.EnumerateArray()) CollectUrls(child, found);
                    break;
            }
        }

        // 413: 依 DeepSeek Responses API 的標準 SSE frame 解析，不再只看 data: 單行。
        // DeepSeek 會送 event: <type> + data: <json>，data JSON 雖通常也帶 type，
        // 但實務上不能依賴它一定存在；多行 data 亦必須合併後再解析。
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        string? sseEventName = null;
        var sseData = new StringBuilder();

        void ProcessSseFrame(string? eventName, string rawData)
        {
            if (string.IsNullOrWhiteSpace(rawData)) return;
            var data = rawData.Trim();
            if (data.Length == 0 || data == "[DONE]") return;

            if (rawPreview.Length < 32000)
            {
                if (!string.IsNullOrWhiteSpace(eventName)) rawPreview.Append("event: ").AppendLine(eventName);
                rawPreview.Append("data: ").AppendLine(data.Length > 6000 ? data[..6000] : data);
            }

            JsonDocument evt;
            try { evt = JsonDocument.Parse(data); }
            catch (JsonException) { return; }

            using (evt)
            {
                var root = evt.RootElement;
                CollectUrls(root, urls);
                var payloadType = root.TryGetProperty("type", out var typeEl) && typeEl.ValueKind == JsonValueKind.String
                    ? typeEl.GetString()
                    : null;
                var type = !string.IsNullOrWhiteSpace(payloadType) ? payloadType : eventName;

                // DeepSeek 官方 Streaming 規格：web_search_call 可能以專用 status event，
                // 也可能透過 output_item.added/done 中的 item.type=web_search_call 出現。
                if (!string.IsNullOrWhiteSpace(type)
                    && type.StartsWith("response.web_search_call.", StringComparison.OrdinalIgnoreCase))
                {
                    var callId = root.TryGetProperty("item_id", out var itemId) && itemId.ValueKind == JsonValueKind.String
                        ? itemId.GetString()
                        : root.TryGetProperty("id", out var idEl) && idEl.ValueKind == JsonValueKind.String
                            ? idEl.GetString()
                            : null;
                    searchCallIds.Add(!string.IsNullOrWhiteSpace(callId) ? callId! : $"event-{type}");
                }

                if (string.Equals(type, "response.output_item.added", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(type, "response.output_item.done", StringComparison.OrdinalIgnoreCase))
                {
                    if (root.TryGetProperty("item", out var itemEl)
                        && itemEl.ValueKind == JsonValueKind.Object
                        && itemEl.TryGetProperty("type", out var itemType)
                        && itemType.ValueKind == JsonValueKind.String
                        && string.Equals(itemType.GetString(), "web_search_call", StringComparison.OrdinalIgnoreCase))
                    {
                        var callId = itemEl.TryGetProperty("id", out var idEl) && idEl.ValueKind == JsonValueKind.String
                            ? idEl.GetString()
                            : null;
                        searchCallIds.Add(!string.IsNullOrWhiteSpace(callId) ? callId! : $"item-{searchCallIds.Count + 1}");
                        CollectUrls(itemEl, urls);
                    }
                }

                if (string.Equals(type, "response.output_text.delta", StringComparison.OrdinalIgnoreCase)
                    && root.TryGetProperty("delta", out var delta)
                    && delta.ValueKind == JsonValueKind.String)
                    output.Append(delta.GetString());

                if (string.Equals(type, "response.output_text.done", StringComparison.OrdinalIgnoreCase)
                    && output.Length == 0
                    && root.TryGetProperty("text", out var doneText)
                    && doneText.ValueKind == JsonValueKind.String)
                    output.Append(doneText.GetString());

                if ((string.Equals(type, "response.completed", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(type, "response.incomplete", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(type, "response.failed", StringComparison.OrdinalIgnoreCase))
                    && root.TryGetProperty("response", out var responseEl)
                    && responseEl.ValueKind == JsonValueKind.Object)
                {
                    finalResponse?.Dispose();
                    finalResponse = JsonDocument.Parse(responseEl.GetRawText());
                    CollectUrls(responseEl, urls);
                    if (output.Length == 0)
                    {
                        var completedText = ExtractResponsesOutputText(responseEl);
                        if (!string.IsNullOrWhiteSpace(completedText)) output.Append(completedText);
                    }
                    var completedDiag = AnalyzeDeepSeekWebSearchResponse(responseEl, requested: true);
                    foreach (var u in completedDiag.SourceUrls) urls.Add(u);
                    if (completedDiag.CallCount > 0)
                    {
                        for (var i = 0; i < completedDiag.CallCount; i++)
                            searchCallIds.Add($"completed-{i + 1}");
                    }
                }
            }
        }

        while (true)
        {
            var line = await reader.ReadLineAsync(cancellationToken);
            if (line == null)
            {
                if (sseData.Length > 0) ProcessSseFrame(sseEventName, sseData.ToString());
                break;
            }

            // 空白行代表一個 SSE frame 結束。
            if (line.Length == 0)
            {
                if (sseData.Length > 0) ProcessSseFrame(sseEventName, sseData.ToString());
                sseEventName = null;
                sseData.Clear();
                continue;
            }

            if (line.StartsWith("event:", StringComparison.OrdinalIgnoreCase))
            {
                sseEventName = line[6..].Trim();
                continue;
            }

            if (line.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                if (sseData.Length > 0) sseData.Append('\n');
                sseData.Append(line[5..].TrimStart());
            }
        }
        sw.Stop();

        var domains = urls
            .Select(x => Uri.TryCreate(x, UriKind.Absolute, out var u) ? u.Host : null)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? x[4..] : x)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var diagnostics = new DeepSeekWebSearchDiagnostics(
            true, searchCallIds.Count, urls.Take(100).ToArray(), domains);
        return new DeepSeekStreamingSearchResult(
            output.ToString(), finalResponse, diagnostics, rawPreview.ToString().Trim(),
            (int)response.StatusCode, requestId, sw.ElapsedMilliseconds);
    }

    private async Task<BidAgentCandidatePriceEvidenceEnvelope?> NormalizePriceEvidenceAsync(
        string apiKey,
        string model,
        string evidenceText,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(evidenceText)) return null;
        var instructions = """
        你是價格證據正規化器。只能依據輸入的「市場搜尋證據」整理資料，不可自行搜尋、補價或虛構來源。
        對每個品牌/型號，優先選同型號新品或正式市場價格；若只有多個市場錨點，可依輸入證據中的估算結論保留 ESTIMATED。
        sourceUrl 必須逐字來自輸入證據。只輸出合法 JSON object。
        JSON：
        {"prices":[{"brand":null,"model":null,"unitPrice":null,"priceCurrency":null,"sourceName":null,"sourceUrl":null,"priceAsOf":null,"priceType":"VERIFIED_NEW|MARKET_REFERENCE|ESTIMATED|UNKNOWN","evidenceSummary":null}]}
        """;
        var body = JsonSerializer.Serialize(new
        {
            model,
            instructions,
            input = evidenceText,
            tool_choice = "none",
            reasoning = new { effort = "none" },
            text = new { format = new { type = "json_object" } },
            max_output_tokens = 2200
        });
        using var request = new HttpRequestMessage(HttpMethod.Post, "responses");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await DeepSeekClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode) return null;
        var raw = await response.Content.ReadAsStringAsync(cancellationToken);
        try
        {
            using var root = JsonDocument.Parse(raw);
            var text = ExtractResponsesOutputText(root.RootElement);
            if (string.IsNullOrWhiteSpace(text)) return null;
            return JsonSerializer.Deserialize<BidAgentCandidatePriceEvidenceEnvelope>(text,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (JsonException) { return null; }
    }

    private async Task<string?> EnrichMissingCandidatePricesAsync(
        string apiKey,
        string model,
        BidAgentSingleItemResearchResult result,
        BidAgentCostItemDraftDto item,
        string mode,
        decimal twdRate,
        Guid workspaceId,
        CancellationToken cancellationToken)
    {
        var targets = result.Candidates
            .Where(x => !x.UnitPrice.HasValue && !string.IsNullOrWhiteSpace(x.Brand) && !string.IsNullOrWhiteSpace(x.Model))
            .Take(3)
            .Select(x => new
            {
                brand = x.Brand,
                model = x.Model,
                specification = x.Specification,
                currentSourceUrl = x.SourceUrl
            })
            .ToArray();
        if (targets.Length == 0) return null;

        var searchPrompt = """
        你是投標成本分析的「市場價格搜尋 Agent」。本輪只蒐集價格證據，不重新選型，也不要輸出結構化 JSON。
        必須使用 web_search。每個候選都以品牌 + Exact Model/SKU 為主鍵，至少嘗試下列查詢意圖：
        1) exact model price / USD / TWD；2) exact model MSRP / list price；3) exact model new / reseller / distributor；
        4) 若新品不足，再查 New Old Stock / refurbished / used；5) successor / replacement / 同系列相近 SKU 僅作估算錨點。
        不要只查台灣。全球公開市場皆可，台灣來源優先但不得因台灣無牌價就停止。
        看到搜尋結果卡、經銷商頁、B2B、政府契約、二手市場有「明確價格」都要記錄；二手價需標示 USED/REFURBISHED，不可冒充新品。
        對每個型號盡量列出 2~5 筆證據。每筆必須包含：品牌、Exact Model/SKU、價格數值、幣別、NEW/MSRP/B2B/NOS/USED/REFURBISHED/REPLACEMENT 類型、來源名稱、完整 URL、查價日期/頁面日期（若有）。
        若搜尋證據足以推估但沒有直接新品價，可在最後寫一行「ESTIMATE」並列估算 TWD、至少兩個錨點與方法。
        不可使用招標預算或底價倒推。不要回答「需正式詢價」後就停止；先完成上述放寬搜尋。
        輸出純文字證據清單即可，URL 請保持原樣。
        """;

        var payload = new
        {
            researchMode = mode,
            itemName = item.ItemName,
            quantity = item.Quantity,
            selectionType = item.SelectionType,
            candidates = targets
        };

        var search = await SendDeepSeekStreamingWebSearchAsync(
            apiKey, model, searchPrompt, payload, 3600, cancellationToken);
        try
        {
            if (search.HttpStatusCode < 200 || search.HttpStatusCode >= 300)
                return $"第二階段價格證據搜尋 HTTP {search.HttpStatusCode}";
            if (string.IsNullOrWhiteSpace(search.OutputText))
                return CombineDiagnostics(
                    "第二階段價格證據搜尋沒有 output_text。",
                    BuildWebSearchDiagnosticSummary(search.Diagnostics),
                    search.RawEventPreview);

            var envelope = await NormalizePriceEvidenceAsync(
                apiKey, model, search.OutputText, cancellationToken);
            if (envelope?.Prices == null || envelope.Prices.Count == 0)
                return CombineDiagnostics(
                    "第二階段已取得搜尋文字，但價格證據正規化後為 0 筆。",
                    BuildWebSearchDiagnosticSummary(search.Diagnostics),
                    $"Price Evidence Preview:\n{BuildDiagnosticPreview(search.OutputText, 10000)}");

            foreach (var evidence in envelope.Prices)
            {
                var candidate = result.Candidates.FirstOrDefault(x => IsSameExactModel(x.Model, evidence.Model));
                if (candidate == null) continue;

                if (evidence.UnitPrice.HasValue && evidence.UnitPrice.Value > 0)
                {
                    candidate.UnitPrice = evidence.UnitPrice;
                    candidate.PriceCurrency = NullIfWhiteSpace(evidence.PriceCurrency) ?? "TWD";
                    candidate.SourceName = NullIfWhiteSpace(evidence.SourceName) ?? candidate.SourceName;
                    candidate.SourceUrl = NullIfWhiteSpace(evidence.SourceUrl) ?? candidate.SourceUrl;
                    candidate.PriceAsOf = NullIfWhiteSpace(evidence.PriceAsOf) ?? candidate.PriceAsOf;
                    if (!string.IsNullOrWhiteSpace(evidence.EvidenceSummary))
                        candidate.Reason = AppendResearchNote(candidate.Reason, $"價格證據：{evidence.EvidenceSummary}");
                }
                else if (string.IsNullOrWhiteSpace(candidate.SourceUrl) && !string.IsNullOrWhiteSpace(evidence.SourceUrl))
                {
                    candidate.SourceUrl = evidence.SourceUrl;
                    candidate.SourceName = NullIfWhiteSpace(evidence.SourceName) ?? candidate.SourceName;
                }
            }

            // 搜尋流本身若帶回可辨識來源，也併入 Research Sources，供診斷與人工追查。
            TryAttachSearchSourcesToCandidates(result, search.Diagnostics);
            NormalizeSingleItemPricesToTwd(result, twdRate);

            long inputTokens = 0, outputTokens = 0, cachedTokens = 0;
            if (search.FinalResponse != null)
            {
                var root = search.FinalResponse.RootElement;
                var usage = root.TryGetProperty("usage", out var usageElement) ? usageElement : default;
                inputTokens = GetLong(usage, "input_tokens");
                outputTokens = GetLong(usage, "output_tokens");
                if (usage.ValueKind == JsonValueKind.Object
                    && usage.TryGetProperty("input_tokens_details", out var details)
                    && details.ValueKind == JsonValueKind.Object)
                    cachedTokens = GetLong(details, "cached_tokens");
            }
            var usd = EstimateDeepSeekCostUsd(model, inputTokens, cachedTokens, outputTokens, DateTimeOffset.UtcNow);
            decimal? twd = usd.HasValue ? decimal.Round(usd.Value * twdRate, 2, MidpointRounding.AwayFromZero) : null;
            await AiUsageLogWriter.WriteAsync(
                _db, User, "DeepSeek", model,
                "BID_AGENT_PRICE_EVIDENCE",
                "備標 Agent 第二階段市場價格證據搜尋",
                inputTokens, outputTokens, cachedTokens, usd, twdRate, twd,
                search.DurationMilliseconds, true,
                entityType: "BID_AGENT_WORKSPACE",
                entityId: workspaceId.ToString(), workspaceId: workspaceId,
                httpStatusCode: search.HttpStatusCode,
                requestId: search.RequestId,
                cancellationToken: cancellationToken);

            return CombineDiagnostics(
                "415 Price Evidence Binding: 已使用 Exact Model/SKU 正規化綁價；禁止同品牌不同型號互相套價。",
                BuildWebSearchDiagnosticSummary(search.Diagnostics),
                $"Price Evidence Preview:\n{BuildDiagnosticPreview(search.OutputText, 10000)}");
        }
        finally
        {
            search.FinalResponse?.Dispose();
        }
    }

    private async Task<BidAgentWebPriceSearchCall> ResearchSingleCostItemAsync(
        string apiKey,
        BidAgentDraftDto bid,
        BidAgentCostItemDraftDto item,
        string mode,
        string? originalSpecification,
        string? userSupplementalInstruction,
        IReadOnlyList<BidAgentExistingSelectionDto>? requestExistingSelectionsForPrompt,
        Guid workspaceId,
        decimal twdRate,
        CancellationToken cancellationToken)
    {
        var model = _configuration["DeepSeek:BidAgentWebSearchModel"]
                    ?? _configuration["DeepSeek:BidAgentModel"]
                    ?? "deepseek-v4-flash";
        if (model.Contains("vision", StringComparison.OrdinalIgnoreCase)) model = "deepseek-v4-flash";

        item.SelectionType = string.IsNullOrWhiteSpace(item.SelectionType)
            ? GuessAdaptiveSelectionType(item)
            : item.SelectionType.Trim().ToUpperInvariant();

        var requirementCheck = EvaluateSingleItemResearchReadiness(
            item, mode, originalSpecification, userSupplementalInstruction);
        if (!requirementCheck.Ready)
        {
            item.ComplianceStatus = "UNKNOWN";
            item.UnitPrice = mode == "SELECTION_ONLY" ? item.UnitPrice : null;
            item.EstimatedAmount = item.Quantity.HasValue && item.UnitPrice.HasValue
                ? item.Quantity.Value * item.UnitPrice.Value
                : null;

            var reason = $"{requirementCheck.MissingReason}\n未啟動 Web Search，避免在規格不足時產生低可信度候選與無效 Token／費用。";
            item.Notes = AppendResearchNote(item.Notes, reason);

            return new BidAgentWebPriceSearchCall(0, 0, 0, 0, 0m)
            {
                Model = model,
                WebSearchRequested = false,
                WebSearchExecuted = false,
                WebSearchStatus = "NOT_REQUESTED",
                ResultStatus = "NEED_SPECIFICATION",
                FailureReason = reason,
                JsonRepairUsed = false
            };
        }

        // 412: PRICE_ONLY 已有人工確認的品牌/型號時，直接進入 Exact Model/SKU 價格證據流程。
        // 不再先跑一次「選型 + JSON」再期待模型保留相同型號，避免重新查價被系列名稱、例如型號或候選重選干擾。
        if (string.Equals(mode, "PRICE_ONLY", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(item.SuggestedBrand)
            && !string.IsNullOrWhiteSpace(item.SuggestedModel))
        {
            var exactResult = new BidAgentSingleItemResearchResult
            {
                SelectionType = item.SelectionType,
                RequirementSummary = requirementCheck.RequirementSummary,
                Category = item.Category,
                SuggestedBrand = item.SuggestedBrand,
                SuggestedModel = item.SuggestedModel,
                Specification = item.Specification,
                ComplianceStatus = NullIfWhiteSpace(item.ComplianceStatus) ?? "UNKNOWN",
                UnitPrice = null,
                PriceCurrency = null,
                PriceSourceName = item.PriceSourceName,
                PriceSourceUrl = item.PriceSourceUrl,
                PriceAsOf = item.PriceCheckedAt,
                SourceReference = item.SourceReference,
                Notes = $"PRICE_ONLY Exact Model 查價：{item.SuggestedBrand} {item.SuggestedModel}",
                Candidates = new List<BidAgentSelectionCandidate>
                {
                    new()
                    {
                        Brand = item.SuggestedBrand,
                        Model = item.SuggestedModel,
                        Specification = item.Specification,
                        ComplianceStatus = NullIfWhiteSpace(item.ComplianceStatus) ?? "UNKNOWN",
                        SourceName = item.PriceSourceName,
                        SourceUrl = item.PriceSourceUrl,
                        PriceAsOf = item.PriceCheckedAt,
                        Reason = "品牌／型號已由人工確認，本次僅重新查價，不重新選型。"
                    }
                }
            };

            var priceEvidenceDiagnostic = await EnrichMissingCandidatePricesAsync(
                apiKey, model, exactResult, item, mode, twdRate, workspaceId, cancellationToken);

            NormalizeSingleItemSelectionCandidates(exactResult, exactResult.SelectionType, mode);
            ApplySingleItemResearchResult(item, exactResult, mode);

            var priceFound = exactResult.UnitPrice.HasValue && exactResult.UnitPrice.Value > 0;
            return new BidAgentWebPriceSearchCall(0, 0, 0, 0, null)
            {
                Model = model,
                WebSearchRequested = true,
                // 第二階段 Search 的細節已完整寫在 DiagnosticDetails 與 BID_AGENT_PRICE_EVIDENCE Usage Log。
                WebSearchExecuted = priceFound,
                WebSearchStatus = priceFound ? "PRICE_EVIDENCE_FOUND" : "PRICE_EVIDENCE_NOT_FOUND",
                ResultStatus = priceFound ? "COMPLETED_PRICE_ONLY" : "COMPLETED_PRICE_ONLY_NO_PRICE",
                FailureReason = null,
                JsonRepairUsed = false,
                RawOutputPreview = null,
                DiagnosticDetails = CombineDiagnostics(
                    $"415 PRICE_ONLY Exact Model/SKU：{item.SuggestedBrand} {item.SuggestedModel}",
                    priceEvidenceDiagnostic)
            };
        }

        var systemPrompt = $$"""
        你是工程採購研究 Agent。你的工作是針對「單一成本項目」做選型與查價。

        固定規則：
        1. 優先提供 3 個最佳實際候選；若可靠且規格可比的候選不足 3 個才可少於 3 個，不得為湊滿數量加入低可信度或規格不符資料。
        2. 每個候選必須包含品牌、型號（產品/軟體適用）、關鍵規格、技術符合度與推薦理由；必須主動嘗試取得公開參考價格、原始幣別、價格來源名稱、來源 URL、查價日期。若搜尋工具未回傳可驗證來源或價格，可為 null，但不得虛構。
        3. 本功能用於「投標成本分析」，價格目標是取得可供成本估算使用的市場成本，不是只接受原廠正式牌價。必須主動查價，且 unitPrice=null 必須是最後手段。查價順序：同型號新品公開售價／MSRP/List Price／授權代理經銷／可信 B2B → 海外新品／New Old Stock → 政府決標或契約單價 → 同型號 Refurbished/Used（僅作估算錨點）→ successor / replacement model → 同系列同級規格 SKU。只要取得 1 筆可直接驗證、規格與計價單位可比的新品或正式市場價格，即可填 unitPrice 並保留原始幣別與來源；若沒有直接可用價格，應盡量蒐集至少 2 個合理市場錨點後估算，sourceName="DeepSeek 市場估算"、sourceUrl=null、priceCurrency="TWD"，reason 說明錨點、估算方式與「待正式詢價確認」。只有完成上述放寬搜尋後仍無合理判斷基準時才可 unitPrice=null。禁止使用招標預算、底價或投標上限倒推。
        4. 優先台灣可購買、原廠、台灣代理／經銷或可信 B2B 來源。
        5. 技術符合度優先於最低價格。正式技術規格優先於使用者品牌偏好或補充條件。
        6. 不得虛構品牌、型號、規格、價格、來源或網址。
        7. 價格必須保留原始數值與原始幣別。不要自行換算匯率；系統後端會統一換算成 TWD。
        8. PRODUCT / SOFTWARE_LICENSE 候選必須有 brand、model。sourceUrl 應優先回傳可查證的原廠／代理／可信來源；若本次 Web Search 回傳未提供可追溯 URL，可為 null，但不得自行拼接或虛構網址。
        9. MATERIAL_RATE / CONSTRUCTION_RATE / LABOR_RATE / SERVICE_RATE 可沒有 brand/model，但必須有 specification，以及 sourceName 或 sourceUrl。
        10. 使用者補充條件是本次研究偏好／限制，不是已證實事實；可包含品牌指定、品牌偏好、排除品牌、功能、規格、供應條件等自然語言。
        11. 若正式規格與使用者補充條件皆空白，但工項名稱足以辨識採購標的，仍必須依工項名稱、分類、單位、數量與專案情境主動研究合理候選；不得因缺少補充條件而拒絕研究。未知的 Port 數、容量、效能、尺寸等技術條件應標示為 UNKNOWN／待人工確認，不得自行假定為正式需求。
        12. 如果是 PRICE_ONLY，代表品牌／型號已由人工選定；不得重新選型。必須以 currentBrand + currentModel + Exact SKU/Part Number 為主鍵重新查價，規格只作交叉驗證。
        13. PRICE_ONLY 查價是成本分析的第二階段深度查價，必須比第一次選型更積極放寬來源。依序搜尋 Exact SKU 新品、MSRP/List Price、授權代理／經銷、可信 B2B、海外新品、New Old Stock、政府決標／契約，再以 Refurbished／Used 作估算錨點，並主動查 successor / replacement model 與同系列相近 SKU。不得因台灣代理未公開牌價就直接停止。二手／整新品價格不得直接當新品正式成本，但可作估算上下界或折價基準。
        14. PRICE_ONLY 若沒有同型號可驗證新品價格，不得立即回 null；至少再執行一輪放寬查價，搜尋 successor / replacement model、同系列相近規格 SKU 與市場錨點。若取得 1 筆高可信、可比的新品／正式市場價格，可直接作為市場參考單價；否則應以至少 2 個合理錨點估算，unitPrice 填 TWD 估算單價、priceCurrency="TWD"、sourceName="DeepSeek 市場估算"、sourceUrl=null，reason 列出主要錨點、估算方式與「待正式詢價確認」。
        15. PRICE_ONLY 只有在完成 Exact SKU、同系列／替代型號、B2B／海外、政府契約與二手錨點等放寬搜尋後，仍只有 1 個弱參考、結果彼此矛盾、無法判斷新品/二手或無法確認同級性時，才允許 unitPrice=null 並交由人工編輯。
        16. 系統會另外計算 specificationCompletenessScore 與 missingRequirements；規格完整度不足時仍可做「初步候選」，但不得把未知條件自行補成已證實規格。完整度越低，complianceStatus 越應保守使用 UNKNOWN／PARTIAL；只有已提供的關鍵規格確實符合時才可標 MATCH。
        17. 對正式 specification 中明示的介面型態、埠數、速率、容量、Forwarding Rate、協定、HA、電源、尺寸等「硬性條件」必須逐條比對。任一硬性數值或介面型態明確不符時不得標 MATCH，且不得把該候選列為 Agent 建議第一順位；不可用「功能類似」「同系列」「可由架構彌補」取代招標硬條件。
        18. existingSelections 是本張成本分析表其他工項已選擇的設備。不同工項若正式規格有實質差異，應優先選擇各自真正符合的 Exact Model/SKU，不要因品牌偏好或系列相近而重複使用同一型號。只有同一 Exact Model 確實逐條符合兩個工項的全部硬性規格時才可重複，且 reason 必須明確說明為何同一型號同時符合。
        19. PRODUCT 候選必須盡量回傳 Exact Model/SKU，不得只寫「系列」「例如 XXX」「實際 SKU 待確認」。若規格足以鎖定產品但無法確認 Exact SKU，應將 complianceStatus 標 UNKNOWN 並在 reason 說明，不能當第一順位正式建議。
        20. 只回傳合法 JSON；不要 Markdown、不要額外說明、不要輸出思考過程。

        JSON 格式：
        {
          "selectionType":"PRODUCT|MATERIAL_RATE|CONSTRUCTION_RATE|LABOR_RATE|SERVICE_RATE|SOFTWARE_LICENSE|FORMAL_QUOTE_REQUIRED|OTHER",
          "requirementSummary":null,
          "candidates":[
            {
              "brand":null,
              "model":null,
              "specification":null,
              "complianceStatus":"MATCH|PARTIAL|UNKNOWN|NOT_APPLICABLE",
              "unitPrice":null,
              "priceCurrency":null,
              "sourceName":null,
              "sourceUrl":null,
              "priceAsOf":null,
              "reason":null
            }
          ],
          "category":null,
          "notes":null
        }
        """;

        // Keep the user/context payload compact. Do not send bid budget, bottom price,
        // workflow instructions, or unrelated project fields into a single-item search.
        var researchInput = new
        {
            researchMode = mode,
            project = new
            {
                bidNo = bid.BidNo,
                projectName = bid.ProjectNameCN ?? bid.BidName,
                tenderAgency = bid.TenderAgency,
                location = string.Join(" ", new[] { bid.City, bid.District, bid.Address }
                    .Where(x => !string.IsNullOrWhiteSpace(x)))
            },
            item = new
            {
                itemName = item.ItemName,
                category = item.Category,
                unit = item.Unit,
                quantity = item.Quantity,
                selectionType = item.SelectionType,
                currentBrand = item.SuggestedBrand,
                currentModel = item.SuggestedModel,
                formalSpecification = string.IsNullOrWhiteSpace(originalSpecification)
                    ? item.Specification
                    : originalSpecification,
                userSupplementalInstruction,
                sourceReference = item.SourceReference,
                notes = RemoveBudgetAndCeilingHints(item.Notes),
                specificationCompletenessScore = requirementCheck.CompletenessScore,
                missingRequirements = requirementCheck.MissingRequirements
            },
            existingSelections = (requestExistingSelectionsForPrompt ?? Array.Empty<BidAgentExistingSelectionDto>())
                .Where(x => !string.IsNullOrWhiteSpace(x.Brand) || !string.IsNullOrWhiteSpace(x.Model))
                .Take(20)
                .Select(x => new
                {
                    itemName = x.ItemName,
                    brand = x.Brand,
                    model = x.Model,
                    specification = x.Specification,
                    complianceStatus = x.ComplianceStatus,
                    unitPrice = x.UnitPrice
                })
                .ToArray()
        };

        var body = JsonSerializer.Serialize(new
        {
            model,
            instructions = systemPrompt,
            input = JsonSerializer.Serialize(researchInput),
            tools = new object[] { new { type = "web_search" } },
            tool_choice = new { type = "web_search" },
            reasoning = new
            {
                effort = "none"
            },
            text = new
            {
                format = new
                {
                    type = "json_object"
                }
            },
            max_output_tokens = 3600
        });

        var sw = Stopwatch.StartNew();
        string responseText;
        using var request = new HttpRequestMessage(HttpMethod.Post, "responses");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");

        HttpResponseMessage response;
        try
        {
            response = await DeepSeekClient.SendAsync(request, cancellationToken);
            responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            sw.Stop();
            return new BidAgentWebPriceSearchCall(0, 0, 0, sw.ElapsedMilliseconds, 0m)
            {
                Model = model,
                WebSearchRequested = true,
                WebSearchExecuted = false,
                WebSearchStatus = "REQUESTED_NOT_OBSERVED",
                ResultStatus = "CANCELED",
                FailureReason = "使用者取消 Agent 研究。"
            };
        }

        using (response)
        {
            sw.Stop();
            var requestId = response.Headers.TryGetValues("x-request-id", out var requestIds)
                ? requestIds.FirstOrDefault()
                : null;

            if (!response.IsSuccessStatusCode)
            {
                var failure = $"單筆 Agent Web Search 失敗（HTTP {(int)response.StatusCode}）。";
                _logger.LogWarning("Single-item procurement Agent failed {Status}: {Body}",
                    (int)response.StatusCode, BuildDiagnosticPreview(responseText, 12000));

                return new BidAgentWebPriceSearchCall(0, 0, 0, sw.ElapsedMilliseconds, 0m)
                {
                    Model = model,
                    WebSearchRequested = true,
                    WebSearchExecuted = false,
                    WebSearchStatus = "REQUESTED_NOT_OBSERVED",
                    ResultStatus = "API_ERROR",
                    FailureReason = failure,
                    DiagnosticDetails = BuildSingleItemAgentDiagnostic(
                        model, "responses", (int)response.StatusCode, requestId,
                        failure, null, BuildDiagnosticPreview(responseText, 12000))
                };
            }

            JsonDocument root;
            try
            {
                root = JsonDocument.Parse(responseText);
            }
            catch (JsonException ex)
            {
                return new BidAgentWebPriceSearchCall(0, 0, 0, sw.ElapsedMilliseconds, 0m)
                {
                    Model = model,
                    WebSearchRequested = true,
                    WebSearchExecuted = false,
                    WebSearchStatus = "REQUESTED_NOT_OBSERVED",
                    ResultStatus = "RESPONSE_PARSE_ERROR",
                    FailureReason = "DeepSeek HTTP 200，但 Responses API 回傳內容不是合法 JSON。",
                    DiagnosticDetails = BuildSingleItemAgentDiagnostic(
                        model, "responses", (int)response.StatusCode, requestId,
                        ex.Message, null, BuildDiagnosticPreview(responseText, 12000))
                };
            }

            using (root)
            {
                var webSearchDiagnostic = AnalyzeDeepSeekWebSearchResponse(root.RootElement, requested: true);
                var webSearchDiagnosticText = BuildWebSearchDiagnosticSummary(webSearchDiagnostic);
                _logger.LogInformation(
                    "Bid Agent single-item Web Search diagnostics: Requested={Requested}, Executed={Executed}, CallCount={CallCount}, SourceCount={SourceCount}, Domains={Domains}",
                    webSearchDiagnostic.Requested, webSearchDiagnostic.Executed, webSearchDiagnostic.CallCount,
                    webSearchDiagnostic.SourceCount, string.Join(",", webSearchDiagnostic.Domains));

                var responseStatus = root.RootElement.TryGetProperty("status", out var statusElement)
                    && statusElement.ValueKind == JsonValueKind.String
                    ? statusElement.GetString()
                    : null;
                var incompleteReason = root.RootElement.TryGetProperty("incomplete_details", out var incompleteElement)
                    && incompleteElement.ValueKind == JsonValueKind.Object
                    && incompleteElement.TryGetProperty("reason", out var reasonElement)
                    && reasonElement.ValueKind == JsonValueKind.String
                    ? reasonElement.GetString()
                    : null;

                var usage = root.RootElement.TryGetProperty("usage", out var usageElement)
                    ? usageElement
                    : default;
                var inputTokens = GetLong(usage, "input_tokens");
                var outputTokens = GetLong(usage, "output_tokens");
                long cachedTokens = 0;
                if (usage.ValueKind == JsonValueKind.Object
                    && usage.TryGetProperty("input_tokens_details", out var details)
                    && details.ValueKind == JsonValueKind.Object)
                    cachedTokens = GetLong(details, "cached_tokens");

                var usd = EstimateDeepSeekCostUsd(
                    model, inputTokens, cachedTokens, outputTokens, DateTimeOffset.UtcNow);
                decimal? twd = usd.HasValue
                    ? decimal.Round(usd.Value * twdRate, 2, MidpointRounding.AwayFromZero)
                    : null;

                // Record successful paid response immediately after token extraction,
                // before output parsing, candidate validation, or persistence.
                await AiUsageLogWriter.WriteAsync(
                    _db, User, "DeepSeek", model,
                    "BID_AGENT_SINGLE_ITEM_RESEARCH",
                    mode == "PRICE_ONLY" ? "備標 Agent 單筆重新查價" : "備標 Agent 單筆建議",
                    inputTokens, outputTokens, cachedTokens, usd, twdRate, twd,
                    sw.ElapsedMilliseconds, true,
                    entityType: "BID_AGENT_WORKSPACE",
                    entityId: workspaceId.ToString(),
                    workspaceId: workspaceId,
                    httpStatusCode: (int)response.StatusCode,
                    requestId: requestId,
                    cancellationToken: cancellationToken);

                if (string.Equals(responseStatus, "incomplete", StringComparison.OrdinalIgnoreCase))
                {
                    var reasonText = string.Equals(incompleteReason, "max_output_tokens", StringComparison.OrdinalIgnoreCase)
                        ? "DeepSeek 回應因 max_output_tokens 截斷，尚未產生完整 JSON。"
                        : $"DeepSeek Responses API 回應未完成（{incompleteReason ?? "unknown"}）。";

                    return new BidAgentWebPriceSearchCall(
                        inputTokens, outputTokens, cachedTokens, sw.ElapsedMilliseconds, usd)
                    {
                        Model = model,
                        WebSearchRequested = true,
                        WebSearchExecuted = webSearchDiagnostic.Executed,
                        WebSearchCallCount = webSearchDiagnostic.CallCount,
                        SearchSourceCount = webSearchDiagnostic.SourceCount,
                        SearchSourceUrls = webSearchDiagnostic.SourceUrls,
                        SearchDomains = webSearchDiagnostic.Domains,
                        WebSearchStatus = webSearchDiagnostic.Status,
                        ResultStatus = "INCOMPLETE_RESPONSE",
                        FailureReason = reasonText,
                        RawOutputPreview = BuildRawOutputPreview(responseText),
                        DiagnosticDetails = CombineDiagnostics(
                            webSearchDiagnosticText,
                            BuildSingleItemAgentDiagnostic(
                                model, "responses", (int)response.StatusCode, requestId,
                                reasonText, null, BuildDiagnosticPreview(responseText, 12000)))
                    };
                }

                var outputText = ExtractResponsesOutputText(root.RootElement);
                if (string.IsNullOrWhiteSpace(outputText))
                {
                    return new BidAgentWebPriceSearchCall(
                        inputTokens, outputTokens, cachedTokens, sw.ElapsedMilliseconds, usd)
                    {
                        Model = model,
                        WebSearchRequested = true,
                        WebSearchExecuted = webSearchDiagnostic.Executed,
                        WebSearchCallCount = webSearchDiagnostic.CallCount,
                        SearchSourceCount = webSearchDiagnostic.SourceCount,
                        SearchSourceUrls = webSearchDiagnostic.SourceUrls,
                        SearchDomains = webSearchDiagnostic.Domains,
                        WebSearchStatus = webSearchDiagnostic.Status,
                        ResultStatus = "PARSE_EMPTY",
                        FailureReason = "DeepSeek Responses API 沒有取得可用 JSON Output；請查看 Web Search 診斷狀態。",
                        RawOutputPreview = BuildRawOutputPreview(responseText),
                        DiagnosticDetails = CombineDiagnostics(
                            webSearchDiagnosticText,
                            BuildSingleItemAgentDiagnostic(
                                model, "responses", (int)response.StatusCode, requestId,
                                "找不到可用 output_text。", null, BuildDiagnosticPreview(responseText, 12000)))
                    };
                }

                var rawPreview = BuildRawOutputPreview(outputText);
                var parsed = TryParseSingleItemResearchResult(outputText);
                if (parsed == null)
                {
                    return new BidAgentWebPriceSearchCall(
                        inputTokens, outputTokens, cachedTokens, sw.ElapsedMilliseconds, usd)
                    {
                        Model = model,
                        WebSearchRequested = true,
                        WebSearchExecuted = webSearchDiagnostic.Executed,
                        WebSearchCallCount = webSearchDiagnostic.CallCount,
                        SearchSourceCount = webSearchDiagnostic.SourceCount,
                        SearchSourceUrls = webSearchDiagnostic.SourceUrls,
                        SearchDomains = webSearchDiagnostic.Domains,
                        WebSearchStatus = webSearchDiagnostic.Status,
                        ResultStatus = "DIRECT_JSON_PARSE_ERROR",
                        FailureReason = "DeepSeek JSON Output 無法解析為候選資料；請查看 Web Search 診斷狀態。",
                        RawOutputPreview = rawPreview,
                        DiagnosticDetails = CombineDiagnostics(
                            webSearchDiagnosticText,
                            BuildSingleItemAgentDiagnostic(
                                model, "responses", (int)response.StatusCode, requestId,
                                "GTec Parser 無法解析 Direct JSON Output。",
                                rawPreview, BuildDiagnosticPreview(responseText, 12000)))
                    };
                }

                parsed.SelectionType = NullIfWhiteSpace(parsed.SelectionType) ?? item.SelectionType;
                TryAttachSearchSourcesToCandidates(parsed, webSearchDiagnostic);
                NormalizeSingleItemPricesToTwd(parsed, twdRate);
                NormalizeSingleItemSelectionCandidates(parsed, parsed.SelectionType, mode);
                RemoveCrossItemDuplicateModels(
                    parsed, item.ItemName,
                    string.IsNullOrWhiteSpace(originalSpecification) ? item.Specification : originalSpecification,
                    requestExistingSelectionsForPrompt);

                // 410: 第一階段已完成選型但仍缺價格時，自動再跑一輪「Exact Model / SKU 價格證據搜尋」。
                // 這是成本分析的市場價格補強，不重新選型，也不要求使用者再按一次。
                string? priceEvidenceDiagnostic = null;
                if (IsProductLikeSelectionType(parsed.SelectionType)
                    && parsed.Candidates.Any(x => !x.UnitPrice.HasValue))
                {
                    priceEvidenceDiagnostic = await EnrichMissingCandidatePricesAsync(
                        apiKey, model, parsed, item, mode, twdRate, workspaceId, cancellationToken);
                    NormalizeSingleItemSelectionCandidates(parsed, parsed.SelectionType, mode);
                    RemoveCrossItemDuplicateModels(
                        parsed, item.ItemName,
                        string.IsNullOrWhiteSpace(originalSpecification) ? item.Specification : originalSpecification,
                        requestExistingSelectionsForPrompt);
                }

                if (parsed.Candidates.Count == 0)
                {
                    return new BidAgentWebPriceSearchCall(
                        inputTokens, outputTokens, cachedTokens, sw.ElapsedMilliseconds, usd)
                    {
                        Model = model,
                        WebSearchRequested = true,
                        WebSearchExecuted = webSearchDiagnostic.Executed,
                        WebSearchCallCount = webSearchDiagnostic.CallCount,
                        SearchSourceCount = webSearchDiagnostic.SourceCount,
                        SearchSourceUrls = webSearchDiagnostic.SourceUrls,
                        SearchDomains = webSearchDiagnostic.Domains,
                        WebSearchStatus = webSearchDiagnostic.Status,
                        ResultStatus = "NO_EVIDENCE",
                        FailureReason = string.Equals(mode, "PRICE_ONLY", StringComparison.OrdinalIgnoreCase)
                            ? "重新查價已完成，但 DeepSeek 未回傳目前已選定的品牌／型號結果；請保留原選型並改由人工輸入價格或再次查價。"
                            : IsProductLikeSelectionType(parsed.SelectionType)
                                ? "Agent 未取得具備品牌與型號的有效候選。"
                                : "Agent 未取得可用候選／行情資料。",
                        RawOutputPreview = rawPreview,
                        DiagnosticDetails = CombineDiagnostics(
                            webSearchDiagnosticText,
                            BuildSingleItemAgentDiagnostic(
                                model, "responses", (int)response.StatusCode, requestId,
                                "Direct JSON 已解析，但候選驗證後為 0 筆。",
                                rawPreview, BuildDiagnosticPreview(responseText, 12000)))
                    };
                }

                ApplySingleItemResearchResult(item, parsed, mode);

                return new BidAgentWebPriceSearchCall(
                    inputTokens, outputTokens, cachedTokens, sw.ElapsedMilliseconds, usd)
                {
                    Model = model,
                    WebSearchRequested = true,
                    WebSearchExecuted = webSearchDiagnostic.Executed,
                    WebSearchCallCount = webSearchDiagnostic.CallCount,
                    SearchSourceCount = webSearchDiagnostic.SourceCount,
                    SearchSourceUrls = webSearchDiagnostic.SourceUrls,
                    SearchDomains = webSearchDiagnostic.Domains,
                    WebSearchStatus = webSearchDiagnostic.Status,
                    ResultStatus = webSearchDiagnostic.Executed ? "COMPLETED_DIRECT_JSON" : "COMPLETED_SEARCH_UNCONFIRMED",
                    FailureReason = null,
                    JsonRepairUsed = false,
                    RawOutputPreview = rawPreview,
                    DiagnosticDetails = CombineDiagnostics(webSearchDiagnosticText, priceEvidenceDiagnostic)
                };
            }
        }
    }

    private static string BuildSingleItemAgentDiagnostic(
        string model,
        string endpoint,
        int? httpStatus,
        string? requestId,
        string? error,
        string? stage1Preview,
        string? providerRawResponse)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Model: {model}");
        sb.AppendLine($"Endpoint: {endpoint}");
        sb.AppendLine($"HTTP Status: {(httpStatus.HasValue ? httpStatus.Value.ToString() : "-")}");
        sb.AppendLine($"Request ID: {requestId ?? "-"}");
        if (!string.IsNullOrWhiteSpace(error))
        {
            sb.AppendLine();
            sb.AppendLine("Error:");
            sb.AppendLine(error);
        }
        if (!string.IsNullOrWhiteSpace(stage1Preview))
        {
            sb.AppendLine();
            sb.AppendLine("Agent Output Preview:");
            sb.AppendLine(stage1Preview);
        }
        if (!string.IsNullOrWhiteSpace(providerRawResponse))
        {
            sb.AppendLine();
            sb.AppendLine("DeepSeek Raw Response:");
            sb.AppendLine(providerRawResponse);
        }
        return sb.ToString().Trim();
    }

    private sealed record SingleItemResearchReadiness(
        bool Ready,
        string MissingReason,
        string RequirementSummary,
        int CompletenessScore,
        List<string> MissingRequirements);

    private static SingleItemResearchReadiness EvaluateSingleItemResearchReadiness(
        BidAgentCostItemDraftDto item,
        string mode,
        string? originalSpecification,
        string? userSupplementalInstruction)
    {
        var spec = (item.Specification ?? string.Empty).Trim();
        var originalSpec = (originalSpecification ?? string.Empty).Trim();
        var supplemental = (userSupplementalInstruction ?? string.Empty).Trim();
        var itemName = (item.ItemName ?? string.Empty).Trim();
        var hasMeaningfulItemName = HasMeaningfulResearchItemName(itemName);
        var assessment = AssessSpecificationCompleteness(item, originalSpecification, userSupplementalInstruction);

        if (mode == "PRICE_ONLY")
        {
            var hasIdentity = !string.IsNullOrWhiteSpace(item.SuggestedBrand)
                              && !string.IsNullOrWhiteSpace(item.SuggestedModel);
            var hasUsefulSpec = spec.Length >= 3 || originalSpec.Length >= 3 || supplemental.Length >= 3;
            if (!hasIdentity && !hasUsefulSpec)
                return new(false,
                    "尚未指定品牌／型號，且沒有足夠規格可確保查到的是同一產品或可比產品",
                    assessment.RequirementSummary,
                    assessment.Score,
                    assessment.MissingRequirements);
        }

        // 404: 規格完整度不足不再直接阻擋。只要工項名稱足以辨識採購標的，
        // 仍可執行初步研究，但將完整度與缺漏項目回傳 UI，讓使用者決定是否補充後重跑。
        // 只有「設備／材料／其他」等無法辨識實際採購標的的名稱才阻擋。
        if (!hasMeaningfulItemName && spec.Length < 3 && originalSpec.Length < 3 && supplemental.Length < 3)
        {
            return new(false,
                $"工項名稱不足以辨識實際採購標的，且目前沒有可用規格或補充條件。\n建議補充：{string.Join("、", assessment.MissingRequirements)}",
                assessment.RequirementSummary,
                assessment.Score,
                assessment.MissingRequirements);
        }

        return new(true,
            string.Empty,
            assessment.RequirementSummary,
            assessment.Score,
            assessment.MissingRequirements);
    }

    private sealed record SpecificationCompletenessAssessment(
        int Score,
        string RequirementSummary,
        List<string> MissingRequirements);

    private static SpecificationCompletenessAssessment AssessSpecificationCompleteness(
        BidAgentCostItemDraftDto item,
        string? originalSpecification,
        string? userSupplementalInstruction)
    {
        var itemName = (item.ItemName ?? string.Empty).Trim();
        var text = string.Join("\n", new[]
        {
            itemName,
            originalSpecification,
            item.Specification,
            userSupplementalInstruction,
            RemoveBudgetAndCeilingHints(item.Notes),
            item.SourceReference
        }.Where(x => !string.IsNullOrWhiteSpace(x)));

        var missing = new List<string>();
        var meaningfulName = HasMeaningfulResearchItemName(itemName);
        var baseScore = meaningfulName ? 20 : 0;

        static bool Has(string source, string pattern) => Regex.IsMatch(source, pattern, RegexOptions.IgnoreCase);

        int score;
        var categoryText = $"{item.ItemName} {item.Category} {item.SelectionType}";

        if (Has(categoryText, @"(交換器|switch)"))
        {
            var checks = new (string Label, int Weight, string Pattern)[]
            {
                ("Port 介面型態／Port 數與速率", 15, @"((\d+)\s*[x×]\s*.*(SFP|RJ45|BASE-T|GbE)|Port\s*數|埠數|SFP\+?|SFP28|RJ45|10/25G|1/10/25G)"),
                ("Uplink 數量與速率", 15, @"(uplink|上行|QSFP|QSFP28|40G|100G)"),
                ("Switching Capacity", 10, @"(Switching\s*Capacity|交換容量|切換容量|Tbps)"),
                ("Forwarding Rate", 10, @"(Forwarding\s*Rate|封包轉送率|轉送率|Bpps|Mpps)"),
                ("L2/L3 與 Routing Protocol", 10, @"(L2|L3|VLAN|STP|LACP|OSPF|BGP|ECMP|Static\s*Route|靜態路由)"),
                ("HA／Stacking", 10, @"(HA|Stack|Stacking|MLAG|vPC|Virtual\s*Chassis|MC-LAG|高可用|雙機)"),
                ("電源備援", 10, @"(雙電源|1\+1|Redundant|Hot[- ]?swappable|熱插拔|電源備援)"),
            };
            score = baseScore;
            foreach (var c in checks)
            {
                if (Has(text, c.Pattern)) score += c.Weight;
                else missing.Add(c.Label);
            }
        }
        else if (Has(categoryText, @"(路由器|router)"))
        {
            var checks = new (string Label, int Weight, string Pattern)[]
            {
                ("WAN/LAN Port 數與速率", 20, @"(WAN|LAN|RJ45|SFP|GbE|Port|埠)"),
                ("吞吐量／Routing Performance", 15, @"(吞吐|Throughput|Gbps|Mbps)"),
                ("IPsec／VPN 效能", 10, @"(IPsec|VPN)"),
                ("Routing Protocol", 10, @"(BGP|OSPF|Static\s*Route|靜態路由)"),
                ("SD-WAN／功能需求", 10, @"(SD-WAN|QoS|NetFlow|防火牆)"),
                ("擴充槽／模組", 5, @"(NIM|SM|slot|插槽|擴充)"),
                ("電源備援／機架尺寸", 10, @"(雙電源|Redundant|1U|2U|機架|rack)"),
            };
            score = baseScore;
            foreach (var c in checks) { if (Has(text, c.Pattern)) score += c.Weight; else missing.Add(c.Label); }
        }
        else if (Has(categoryText, @"(砂|沙|土|骨材|aggregate)"))
        {
            var checks = new (string Label, int Weight, string Pattern)[]
            {
                ("材料種類／用途", 20, @"(海砂|河砂|砂|沙|土|骨材|級配|回填|混凝土)"),
                ("產地／來源限制", 15, @"(產地|來源|北海岸|海砂|河砂|料源)"),
                ("粒徑／級配", 15, @"(粒徑|級配|mm|篩)"),
                ("含泥量／氯離子／含鹽量", 15, @"(含泥|氯離子|含鹽|鹽分)"),
                ("數量／單位", 5, @"(m3|m³|噸|kg|立方|數量|單位)"),
                ("交貨地點／檢驗規範", 10, @"(交貨|地點|檢驗|CNS|規範)"),
            };
            score = baseScore;
            foreach (var c in checks) { if (Has(text, c.Pattern)) score += c.Weight; else missing.Add(c.Label); }
        }
        else
        {
            // Generic research item: reward explicit specification text and measurable/technical constraints.
            score = baseScore;
            var specText = string.Join(" ", new[] { originalSpecification, item.Specification, userSupplementalInstruction }
                .Where(x => !string.IsNullOrWhiteSpace(x)));
            if (specText.Length >= 10) score += 25; else missing.Add("基本規格／材質／型號或服務範圍");
            var technicalTokenCount = Regex.Matches(text,
                @"(Gbps|Mbps|kVA|kW|BTU|RT|mm|cm|inch|吋|mm2|mm²|V|A|Hz|IP\d+|CNS|ASTM|型號|材質|尺寸|容量|效能|保固|年)",
                RegexOptions.IgnoreCase).Count;
            score += Math.Min(35, technicalTokenCount * 7);
            if (technicalTokenCount == 0) missing.Add("可量化技術條件／尺寸／容量／性能");
            if (!Has(text, @"(交貨|施工|安裝|保固|地點|服務範圍|數量|單位)"))
                missing.Add("交付／施工／保固或供應條件");
            else score += 20;
        }

        score = Math.Clamp(score, 0, 100);
        var summary = !string.IsNullOrWhiteSpace(userSupplementalInstruction)
            ? userSupplementalInstruction!.Trim()
            : !string.IsNullOrWhiteSpace(item.Specification)
                ? item.Specification!.Trim()
                : !string.IsNullOrWhiteSpace(originalSpecification)
                    ? originalSpecification!.Trim()
                    : itemName;

        return new(score, summary, missing.Distinct(StringComparer.OrdinalIgnoreCase).ToList());
    }

    private static bool RequiresSpecificationForReliableSelection(BidAgentCostItemDraftDto item)
    {
        var text = $"{item.ItemName} {item.Category} {item.SelectionType}";
        return Regex.IsMatch(text,
            @"(交換器|switch|路由器|router|防火牆|firewall|伺服器|server|儲存|storage|UPS|不斷電|變壓器|發電機|空調|冷氣|chiller|泵|pump|電纜|cable|光纖|fiber|管材|管線|鋼材|砂|沙|土|骨材|aggregate|混凝土|concrete)",
            RegexOptions.IgnoreCase);
    }

    private static string BuildRequiredSpecificationGuidance(BidAgentCostItemDraftDto item)
    {
        var text = $"{item.ItemName} {item.Category} {item.SelectionType}";

        if (Regex.IsMatch(text, @"(交換器|switch)", RegexOptions.IgnoreCase))
            return "Port 數、Port 速率、Uplink 規格、L2/L3 功能、交換容量／封包轉送率、PoE（如需）、電源備援、機架尺寸，以及 VXLAN／EVPN／MACsec 等必要功能";

        if (Regex.IsMatch(text, @"(路由器|router)", RegexOptions.IgnoreCase))
            return "WAN/LAN Port 數與速率、吞吐量、IPsec/VPN 效能、路由協定（如 BGP/OSPF）、SD-WAN、擴充槽、電源備援與機架尺寸";

        if (Regex.IsMatch(text, @"(防火牆|firewall)", RegexOptions.IgnoreCase))
            return "防火牆吞吐量、Threat/NGFW 吞吐量、VPN/IPsec 效能、介面數與速率、同時連線數、HA、授權年限與資安功能";

        if (Regex.IsMatch(text, @"(砂|沙|土|骨材|aggregate)", RegexOptions.IgnoreCase))
            return "材料種類／用途、產地或來源限制（例如北海岸海砂）、粒徑／級配、含泥量、氯離子／含鹽量等品質標準、數量單位、交貨地點與必要檢驗規範";

        if (Regex.IsMatch(text, @"(電纜|cable|光纖|fiber)", RegexOptions.IgnoreCase))
            return "材質與芯數／對數、線徑或截面積、傳輸等級／速率、屏蔽方式、阻燃／耐燃等級、長度／包裝單位、認證與施工環境";

        if (Regex.IsMatch(text, @"(空調|冷氣|chiller)", RegexOptions.IgnoreCase))
            return "冷房能力（kW／RT／BTU）、型式、能效、電源、冷媒、室內外機配置、環境條件、控制／備援需求與安裝限制";

        if (Regex.IsMatch(text, @"(UPS|不斷電)", RegexOptions.IgnoreCase))
            return "容量（kVA/kW）、輸入／輸出電壓與相數、備援架構、電池備援時間、效率、通訊介面、機架型式與保固需求";

        if (Regex.IsMatch(text, @"(變壓器|發電機)", RegexOptions.IgnoreCase))
            return "額定容量、一次／二次電壓、相數、頻率、效率／損失、絕緣或冷卻方式、環境條件、保護功能與認證標準";

        if (Regex.IsMatch(text, @"(管材|管線)", RegexOptions.IgnoreCase))
            return "材質、口徑、厚度／Schedule、耐壓等級、接合方式、長度、表面處理、適用介質與檢驗／認證標準";

        if (Regex.IsMatch(text, @"(鋼材|steel)", RegexOptions.IgnoreCase))
            return "鋼種／材質牌號、型式、尺寸／厚度、強度等級、表面處理、數量單位、產地／認證與交貨地點";

        return "用途、材質／品牌或型號（如有）、尺寸／容量／效能、數量單位、品質或認證標準、施工／交貨地點，以及任何指定或排除條件";
    }

    private static bool HasMeaningfulResearchItemName(string? itemName)
    {
        var value = (itemName ?? string.Empty).Trim();
        if (value.Length < 2) return false;

        // Generic labels do not identify what the Agent should research. Keep this
        // intentionally narrow: a descriptive name such as「伺服器網路交換器設備」
        // must pass even when no formal specification has been entered.
        var normalized = Regex.Replace(value, @"[\s　/_\-]+", string.Empty);
        return !Regex.IsMatch(normalized,
            @"^(其他)?(設備|材料|物料|工程|施工|服務|軟體|硬體|器材|機具|耗材|雜項|項目|一式)$",
            RegexOptions.IgnoreCase);
    }

    private static string RemoveBudgetAndCeilingHints(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes)) return string.Empty;
        var parts = Regex.Split(notes, @"[；;\r\n]+")
            .Select(x => x.Trim())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Where(x => !Regex.IsMatch(x, @"(預算|底價|上限|不得超過|含稅小計|投標金額)", RegexOptions.IgnoreCase))
            .ToList();
        return string.Join("；", parts);
    }

    private static string AppendResearchNote(string? notes, string message)
    {
        var clean = string.IsNullOrWhiteSpace(notes) ? string.Empty : notes.Trim();
        if (clean.Contains(message, StringComparison.Ordinal)) return clean;
        return string.IsNullOrWhiteSpace(clean) ? message : $"{clean}；{message}";
    }

    private static BidAgentSingleItemResearchResult? TryParseSingleItemResearchResult(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        foreach (var candidate in BuildAdaptiveJsonCandidates(raw))
        {
            try
            {
                using var doc = JsonDocument.Parse(candidate);
                var root = doc.RootElement;

                if (root.ValueKind == JsonValueKind.Object)
                {
                    foreach (var wrapper in new[] { "data", "result", "research", "output" })
                    {
                        if (TryGetPropertyIgnoreCase(root, wrapper, out var nested)
                            && nested.ValueKind == JsonValueKind.Object)
                            root = nested;
                    }

                    if (TryGetPropertyIgnoreCase(root, "items", out var items)
                        && items.ValueKind == JsonValueKind.Array
                        && items.GetArrayLength() > 0)
                        root = items.EnumerateArray().First();

                    var result = JsonSerializer.Deserialize<BidAgentSingleItemResearchResult>(root.GetRawText(), options);
                    if (result != null
                        && (!string.IsNullOrWhiteSpace(result.SelectionType)
                            || !string.IsNullOrWhiteSpace(result.SuggestedBrand)
                            || !string.IsNullOrWhiteSpace(result.Specification)
                            || !string.IsNullOrWhiteSpace(result.ComplianceStatus)
                            || !string.IsNullOrWhiteSpace(result.Notes)
                            || (result.Candidates?.Count ?? 0) > 0
                            || (result.Sources?.Count ?? 0) > 0))
                        return result;
                }
            }
            catch (JsonException)
            {
                // Local salvage candidates exhausted before using an AI JSON repair call.
            }
        }
        return null;
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in element.EnumerateObject())
            {
                if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = prop.Value;
                    return true;
                }
            }
        }
        value = default;
        return false;
    }

    private static void NormalizeSingleItemPricesToTwd(BidAgentSingleItemResearchResult result, decimal usdTwdRate)
    {
        static string NormalizeCurrency(string? value)
        {
            var currency = (value ?? string.Empty).Trim().ToUpperInvariant();
            return currency switch
            {
                "NTD" or "NT$" or "TWD" => "TWD",
                "US$" or "USD$" or "USD" => "USD",
                _ => currency
            };
        }

        static decimal? Convert(decimal? price, string? currency, decimal usdRate, out string normalizedCurrency, out string? conversionNote)
        {
            normalizedCurrency = NormalizeCurrency(currency);
            conversionNote = null;
            if (!price.HasValue || price.Value <= 0) return null;

            if (normalizedCurrency == "TWD")
                return decimal.Round(price.Value, 2, MidpointRounding.AwayFromZero);

            if (string.IsNullOrWhiteSpace(normalizedCurrency))
            {
                conversionNote = "來源價格未標示幣別，為避免誤把外幣當成新台幣，本次不寫入參考單價。";
                return null;
            }

            if (normalizedCurrency == "USD")
            {
                var twd = decimal.Round(price.Value * usdRate, 2, MidpointRounding.AwayFromZero);
                conversionNote = $"原價 USD {price.Value:N2}，依系統匯率 1 USD = NT$ {usdRate:N4} 換算為 NT$ {twd:N2}。";
                normalizedCurrency = "TWD";
                return twd;
            }

            conversionNote = $"來源價格幣別為 {normalizedCurrency}，系統目前沒有該幣別換算率，因此未寫入新台幣參考單價。";
            return null;
        }

        result.UnitPrice = Convert(result.UnitPrice, result.PriceCurrency, usdTwdRate, out var resultCurrency, out var resultNote);
        result.PriceCurrency = resultCurrency;
        if (!string.IsNullOrWhiteSpace(resultNote))
            result.Notes = string.IsNullOrWhiteSpace(result.Notes) ? resultNote : $"{result.Notes} {resultNote}";

        foreach (var candidate in result.Candidates ?? new List<BidAgentSelectionCandidate>())
        {
            candidate.UnitPrice = Convert(candidate.UnitPrice, candidate.PriceCurrency, usdTwdRate, out var currency, out var note);
            candidate.PriceCurrency = currency;
            if (!string.IsNullOrWhiteSpace(note))
                candidate.Reason = string.IsNullOrWhiteSpace(candidate.Reason) ? note : $"{candidate.Reason} {note}";
        }

        foreach (var alternative in result.AlternativeProducts ?? new List<BidAgentAlternativeProduct>())
        {
            alternative.UnitPrice = Convert(alternative.UnitPrice, alternative.PriceCurrency, usdTwdRate, out var currency, out _);
            alternative.PriceCurrency = currency;
        }
    }

    private static string NormalizeModelIdentity(string? value)
        => Regex.Replace((value ?? string.Empty).ToLowerInvariant(), "[^a-z0-9]+", string.Empty);

    private static bool IsSameExactModel(string? left, string? right)
    {
        var a = NormalizeModelIdentity(left);
        var b = NormalizeModelIdentity(right);
        if (a.Length < 5 || b.Length < 5) return false;
        if (a == b || a.Contains(b, StringComparison.Ordinal) || b.Contains(a, StringComparison.Ordinal)) return true;

        var min = Math.Min(a.Length, b.Length);
        for (var len = min; len >= 7; len--)
        {
            if (a.EndsWith(b[^len..], StringComparison.Ordinal) || b.EndsWith(a[^len..], StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    private static void RemoveCrossItemDuplicateModels(
        BidAgentSingleItemResearchResult result,
        string? currentItemName,
        string? currentSpecification,
        IReadOnlyList<BidAgentExistingSelectionDto>? existingSelections)
    {
        if (result.Candidates == null || result.Candidates.Count == 0 || existingSelections == null || existingSelections.Count == 0)
            return;

        static string NormText(string? value)
            => Regex.Replace((value ?? string.Empty).ToLowerInvariant(), @"\s+", " ").Trim();

        bool MateriallyDifferent(BidAgentExistingSelectionDto existing)
        {
            var currentName = NormText(currentItemName);
            var otherName = NormText(existing.ItemName);
            if (!string.IsNullOrWhiteSpace(currentName) && !string.IsNullOrWhiteSpace(otherName) && currentName == otherName)
                return false;

            var currentSpec = NormText(currentSpecification);
            var otherSpec = NormText(existing.Specification);
            if (!string.IsNullOrWhiteSpace(currentSpec) && !string.IsNullOrWhiteSpace(otherSpec))
                return !string.Equals(currentSpec, otherSpec, StringComparison.OrdinalIgnoreCase);

            // 工項名稱不同且至少一方缺規格時，不武斷刪除；交由 Agent 的 UNKNOWN/PARTIAL 判斷。
            return false;
        }

        var filtered = result.Candidates.Where(candidate =>
        {
            var duplicate = existingSelections.FirstOrDefault(existing =>
                IsSameExactModel(existing.Model, candidate.Model)
                && (string.IsNullOrWhiteSpace(existing.Brand)
                    || string.IsNullOrWhiteSpace(candidate.Brand)
                    || string.Equals(NormalizeModelIdentity(existing.Brand), NormalizeModelIdentity(candidate.Brand), StringComparison.Ordinal)));
            return duplicate == null || !MateriallyDifferent(duplicate);
        }).ToList();

        if (filtered.Count == result.Candidates.Count) return;
        result.Candidates = filtered;

        if (filtered.Count == 0)
        {
            result.SuggestedBrand = null;
            result.SuggestedModel = null;
            result.UnitPrice = null;
            result.PriceCurrency = null;
            result.PriceSourceName = null;
            result.PriceSourceUrl = null;
            result.PriceAsOf = null;
            return;
        }

        var primary = filtered[0];
        result.SuggestedBrand = primary.Brand;
        result.SuggestedModel = primary.Model;
        result.Specification = primary.Specification ?? result.Specification;
        result.ComplianceStatus = primary.ComplianceStatus ?? result.ComplianceStatus;
        result.UnitPrice = primary.UnitPrice;
        result.PriceCurrency = primary.PriceCurrency;
        result.PriceSourceName = primary.SourceName;
        result.PriceSourceUrl = primary.SourceUrl;
        result.PriceAsOf = primary.PriceAsOf;
    }

    private static bool IsProductLikeSelectionType(string? selectionType)
        => string.Equals(selectionType, "PRODUCT", StringComparison.OrdinalIgnoreCase)
           || string.Equals(selectionType, "SOFTWARE_LICENSE", StringComparison.OrdinalIgnoreCase);

    private static void NormalizeSingleItemSelectionCandidates(
        BidAgentSingleItemResearchResult result,
        string? selectionType,
        string? mode)
    {
        result.Candidates ??= new List<BidAgentSelectionCandidate>();
        var productLike = IsProductLikeSelectionType(selectionType ?? result.SelectionType);

        var priceOnly = string.Equals(mode, "PRICE_ONLY", StringComparison.OrdinalIgnoreCase);

        bool Valid(BidAgentSelectionCandidate x)
        {
            if (productLike)
            {
                var hasIdentity = !string.IsNullOrWhiteSpace(x.Brand) && !string.IsNullOrWhiteSpace(x.Model);
                if (!hasIdentity) return false;

                // 406: sourceUrl 不再作為刪除 PRODUCT 候選的必要條件。
                // 品牌＋型號成立即可保留候選；有 URL 標示為已驗證來源，沒有 URL 則保留為來源待驗證。
                // PRICE_ONLY 亦同，避免 DeepSeek 已回傳合理品牌／型號卻被 Validator 全部剔除。
                return true;
            }

            return !string.IsNullOrWhiteSpace(x.Specification)
                   && (!string.IsNullOrWhiteSpace(x.SourceUrl) || !string.IsNullOrWhiteSpace(x.SourceName));
        }

        var valid = result.Candidates
            .Where(Valid)
            .GroupBy(x => $"{x.Brand?.Trim()}|{x.Model?.Trim()}|{x.SourceUrl?.Trim()}", StringComparer.OrdinalIgnoreCase)
            .Select(x => x.First())
            .Take(3)
            .ToList();

        // Backward compatibility for a valid legacy single-result response.
        if (valid.Count == 0)
        {
            var legacy = new BidAgentSelectionCandidate
            {
                Brand = result.SuggestedBrand,
                Model = result.SuggestedModel,
                Specification = result.Specification,
                ComplianceStatus = result.ComplianceStatus,
                UnitPrice = result.UnitPrice,
                PriceCurrency = result.PriceCurrency,
                SourceName = result.PriceSourceName,
                SourceUrl = result.PriceSourceUrl,
                PriceAsOf = result.PriceAsOf,
                Reason = result.Notes
            };
            if (Valid(legacy)) valid.Add(legacy);
        }

        // Accept valid legacy alternatives as additional candidates.
        foreach (var alt in result.AlternativeProducts ?? new List<BidAgentAlternativeProduct>())
        {
            if (valid.Count >= 3) break;
            var candidate = new BidAgentSelectionCandidate
            {
                Brand = alt.Brand,
                Model = alt.Model,
                Specification = alt.Specification,
                ComplianceStatus = alt.ComplianceStatus,
                UnitPrice = alt.UnitPrice,
                PriceCurrency = alt.PriceCurrency,
                SourceName = alt.SourceName,
                SourceUrl = alt.SourceUrl
            };
            if (!Valid(candidate)) continue;
            if (valid.Any(x => string.Equals(x.Brand, candidate.Brand, StringComparison.OrdinalIgnoreCase)
                               && string.Equals(x.Model, candidate.Model, StringComparison.OrdinalIgnoreCase)))
                continue;
            valid.Add(candidate);
        }

        result.Candidates = valid;

        if (valid.Count == 0) return;

        var primary = valid[0];
        result.SuggestedBrand = primary.Brand;
        result.SuggestedModel = primary.Model;
        result.Specification = primary.Specification ?? result.Specification;
        result.ComplianceStatus = primary.ComplianceStatus ?? result.ComplianceStatus;
        result.UnitPrice = primary.UnitPrice;
        result.PriceCurrency = primary.PriceCurrency;
        result.PriceSourceName = primary.SourceName;
        result.PriceSourceUrl = primary.SourceUrl;
        result.PriceAsOf = primary.PriceAsOf;
        if (!string.IsNullOrWhiteSpace(primary.Reason))
            result.Notes = primary.Reason;

        result.AlternativeProducts = valid.Skip(1).Select(x => new BidAgentAlternativeProduct
        {
            Brand = x.Brand,
            Model = x.Model,
            Specification = x.Specification,
            ComplianceStatus = x.ComplianceStatus,
            UnitPrice = x.UnitPrice,
            PriceCurrency = x.PriceCurrency,
            SourceName = x.SourceName,
            SourceUrl = x.SourceUrl,
            Reason = x.Reason
        }).ToList();

        var candidateSources = valid
            .Where(x => !string.IsNullOrWhiteSpace(x.SourceName) || !string.IsNullOrWhiteSpace(x.SourceUrl))
            .Select(x => new BidAgentResearchSource
            {
                SourceType = productLike ? "PRODUCT_CANDIDATE" : "RESEARCH_CANDIDATE",
                SourceName = x.SourceName,
                SourceUrl = x.SourceUrl,
                UnitPrice = x.UnitPrice,
                PriceAsOf = x.PriceAsOf,
                Notes = x.Reason
            });

        result.Sources = (result.Sources ?? new List<BidAgentResearchSource>())
            .Concat(candidateSources)
            .Where(x => !string.IsNullOrWhiteSpace(x.SourceName) || !string.IsNullOrWhiteSpace(x.SourceUrl))
            .GroupBy(x => $"{x.SourceUrl?.Trim()}|{x.SourceName?.Trim()}", StringComparer.OrdinalIgnoreCase)
            .Select(x => x.First())
            .Take(5)
            .ToList();
    }

    private static void ApplySingleItemResearchResult(
        BidAgentCostItemDraftDto item,
        BidAgentSingleItemResearchResult result,
        string mode)
    {
        item.SelectionType = NullIfWhiteSpace(result.SelectionType) ?? item.SelectionType;
        item.Category = NullIfWhiteSpace(result.Category) ?? item.Category;
        item.SuggestedBrand = NullIfWhiteSpace(result.SuggestedBrand);
        item.SuggestedModel = NullIfWhiteSpace(result.SuggestedModel);
        item.Specification = NullIfWhiteSpace(result.Specification) ?? item.Specification;
        item.ComplianceStatus = NullIfWhiteSpace(result.ComplianceStatus) ?? "UNKNOWN";
        item.PriceSourceName = NullIfWhiteSpace(result.PriceSourceName);
        item.PriceSourceUrl = NullIfWhiteSpace(result.PriceSourceUrl);
        item.PriceCheckedAt = NullIfWhiteSpace(result.PriceAsOf);
        item.SourceReference = NullIfWhiteSpace(result.SourceReference) ?? item.SourceReference;

        result.AlternativeProducts ??= new List<BidAgentAlternativeProduct>();
        result.Sources ??= new List<BidAgentResearchSource>();
        item.AlternativeProductsJson = result.AlternativeProducts.Count > 0
            ? JsonSerializer.Serialize(result.AlternativeProducts.Take(3))
            : null;
        item.SourcesJson = result.Sources.Count > 0
            ? JsonSerializer.Serialize(result.Sources.Take(5))
            : null;

        if (result.UnitPrice.HasValue && result.UnitPrice.Value > 0)
        {
            item.UnitPrice = decimal.Round(result.UnitPrice.Value, 2, MidpointRounding.AwayFromZero);
            item.EstimatedAmount = item.Quantity.HasValue
                ? decimal.Round(item.Quantity.Value * item.UnitPrice.Value, 2, MidpointRounding.AwayFromZero)
                : item.UnitPrice;
        }
        else if (mode == "PRICE_ONLY")
        {
            item.UnitPrice = null;
            item.EstimatedAmount = null;
        }

        if (!string.IsNullOrWhiteSpace(result.Notes))
            item.Notes = AppendResearchNote(item.Notes, result.Notes.Trim());
    }

    private async Task<BidAgentJsonRepairCall?> NormalizeSingleItemResearchJsonAsync(
        string apiKey,
        string model,
        string researchNarrative,
        Guid workspaceId,
        decimal twdRate,
        CancellationToken cancellationToken)
    {
        var source = researchNarrative.Length > 18000 ? researchNarrative[..18000] : researchNarrative;
        var prompt = $$"""
        你是 GTec.Procurix 的「單筆採購研究結果 Normalizer」。
        上一階段已完成 Web Search。你現在只負責把既有研究內容整理成固定 JSON。

        嚴格禁止：
        - 不得重新搜尋網路。
        - 不得新增原文沒有的品牌、型號、規格、價格、來源或 URL。
        - 不得用常識補齊缺漏資料。
        - 不得把使用者的輸入規格本身誤當成候選產品。
        - 不得輸出超過 3 個 candidates。

        候選規則：
        - PRODUCT / SOFTWARE_LICENSE：有效候選必須有 brand、model、sourceUrl；缺任一項不要放進 candidates。
        - MATERIAL_RATE / CONSTRUCTION_RATE / LABOR_RATE / SERVICE_RATE：可沒有 brand/model，但至少要有 specification 或 sourceName，且必須有 sourceName 或 sourceUrl。
        - 若只有 1～2 個有效候選，就只輸出 1～2 個。
        - 技術符合度優先；不得為湊滿 3 筆加入不符合規格或低可信度資料。
        - sourceUrl 必須直接來自原始研究內容，不能自行拼網址。
        - 若研究原文已有可驗證公開價格，unitPrice 使用原始來源數值、priceCurrency 使用原始幣別（例如 TWD、USD）。
        - 若研究原文明確提供「DeepSeek 市場估算」數值與估算依據，可保留該估算，sourceName 必須為「DeepSeek 市場估算」、sourceUrl=null、priceCurrency="TWD"；不得由 Normalizer 自己創造估算。
        - 若原文既沒有可靠公開價格，也沒有具體市場估算數值，unitPrice=null、priceCurrency=null。
        - 公開來源外幣不得由 Normalizer 自行換算；系統會在 JSON 解析後統一換算成新台幣。

        只輸出以下 JSON object，不要 Markdown、不要說明：

        {
          "selectionType": "PRODUCT|MATERIAL_RATE|CONSTRUCTION_RATE|LABOR_RATE|SERVICE_RATE|SOFTWARE_LICENSE|FORMAL_QUOTE_REQUIRED|OTHER",
          "requirementSummary": null,
          "candidates": [
            {
              "brand": null,
              "model": null,
              "specification": null,
              "complianceStatus": "MATCH|PARTIAL|UNKNOWN|NOT_APPLICABLE",
              "unitPrice": null,
              "priceCurrency": null,
              "sourceName": null,
              "sourceUrl": null,
              "priceAsOf": null,
              "reason": null
            }
          ],
          "suggestedBrand": null,
          "suggestedModel": null,
          "specification": null,
          "complianceStatus": "MATCH|PARTIAL|UNKNOWN|NOT_APPLICABLE",
          "unitPrice": null,
          "priceCurrency": null,
          "category": null,
          "priceSourceName": null,
          "priceSourceUrl": null,
          "priceAsOf": null,
          "sourceReference": null,
          "alternativeProducts": [],
          "sources": [],
          "notes": null
        }

        已完成的 Web Search 研究內容：
        {{source}}
        """;

        var sw = Stopwatch.StartNew();
        var body = JsonSerializer.Serialize(new
        {
            model,
            messages = new object[]
            {
                new { role = "system", content = "只整理既有研究結果成 JSON，不做搜尋、不增加資料。" },
                new { role = "user", content = prompt }
            },
            response_format = new { type = "json_object" },
            temperature = 0.0,
            max_tokens = 2200
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await DeepSeekClient.SendAsync(request, cancellationToken);
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        sw.Stop();

        if (!response.IsSuccessStatusCode)
        {
            var requestId = response.Headers.TryGetValues("x-request-id", out var ids) ? ids.FirstOrDefault() : null;
            _logger.LogWarning("Single-item Agent normalizer failed {Status}: {Body}",
                (int)response.StatusCode, responseText);
            return new BidAgentJsonRepairCall(
                string.Empty, 0, 0, 0, sw.ElapsedMilliseconds, (int)response.StatusCode, requestId)
            {
                RawResponse = BuildDiagnosticPreview(responseText, 12000),
                ErrorMessage = $"Normalizer HTTP {(int)response.StatusCode} {response.ReasonPhrase}"
            };
        }

        JsonDocument root;
        try
        {
            root = JsonDocument.Parse(responseText);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Single-item Agent normalizer returned non-JSON HTTP body: {Body}",
                BuildDiagnosticPreview(responseText));
            var requestId = response.Headers.TryGetValues("x-request-id", out var ids) ? ids.FirstOrDefault() : null;
            return new BidAgentJsonRepairCall(
                string.Empty, 0, 0, 0, sw.ElapsedMilliseconds, (int)response.StatusCode, requestId)
            {
                RawResponse = BuildDiagnosticPreview(responseText, 12000),
                ErrorMessage = $"Normalizer HTTP body JSON Parse Error: {ex.Message}"
            };
        }

        using (root)
        {
        var usage = root.RootElement.TryGetProperty("usage", out var usageElement) ? usageElement : default;
        var inputTokens = GetLong(usage, "prompt_tokens");
        var outputTokens = GetLong(usage, "completion_tokens");
        var cachedTokens = usage.ValueKind == JsonValueKind.Object
            && usage.TryGetProperty("prompt_cache_hit_tokens", out var cacheEl)
            ? cacheEl.GetInt64()
            : 0;

        var requestId = response.Headers.TryGetValues("x-request-id", out var ids) ? ids.FirstOrDefault() : null;
        var usd = EstimateDeepSeekCostUsd(model, inputTokens, cachedTokens, outputTokens, DateTimeOffset.UtcNow);
        decimal? twd = usd.HasValue ? decimal.Round(usd.Value * twdRate, 2, MidpointRounding.AwayFromZero) : null;

        // Successful paid normalization is logged immediately before any downstream parsing/persistence.
        await AiUsageLogWriter.WriteAsync(
            _db, User, "DeepSeek", model,
            "BID_AGENT_SINGLE_ITEM_NORMALIZE",
            "備標 Agent 單筆研究結果 Normalize",
            inputTokens, outputTokens, cachedTokens, usd, twdRate, twd,
            sw.ElapsedMilliseconds, true,
            entityType: "BID_AGENT_WORKSPACE",
            entityId: workspaceId.ToString(),
            workspaceId: workspaceId,
            httpStatusCode: (int)response.StatusCode,
            requestId: requestId,
            cancellationToken: cancellationToken);

        if (!root.RootElement.TryGetProperty("choices", out var choices)
            || choices.ValueKind != JsonValueKind.Array
            || choices.GetArrayLength() == 0)
            return new BidAgentJsonRepairCall(
                string.Empty, inputTokens, outputTokens, cachedTokens, sw.ElapsedMilliseconds,
                (int)response.StatusCode, requestId)
            {
                RawResponse = BuildDiagnosticPreview(responseText, 12000),
                ErrorMessage = "Normalizer 回應找不到 choices[0]。"
            };

        var choice = choices.EnumerateArray().First();
        var output = choice.TryGetProperty("message", out var message)
            && message.TryGetProperty("content", out var content)
            && content.ValueKind == JsonValueKind.String
                ? content.GetString()
                : null;

        if (string.IsNullOrWhiteSpace(output))
            return new BidAgentJsonRepairCall(
                string.Empty, inputTokens, outputTokens, cachedTokens, sw.ElapsedMilliseconds,
                (int)response.StatusCode, requestId)
            {
                RawResponse = BuildDiagnosticPreview(responseText, 12000),
                ErrorMessage = $"Normalizer content 為空。finish_reason={GetJsonString(choice, "finish_reason") ?? "-"}"
            };

        return new BidAgentJsonRepairCall(
            output,
            inputTokens,
            outputTokens,
            cachedTokens,
            sw.ElapsedMilliseconds,
            (int)response.StatusCode,
            requestId)
        {
            RawResponse = BuildDiagnosticPreview(responseText, 12000)
        };
        }
    }

    private static string? GetJsonString(JsonElement element, string propertyName)
        => element.ValueKind == JsonValueKind.Object
           && element.TryGetProperty(propertyName, out var value)
           && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private async Task<BidAgentWebPriceSearchCall?> EnrichCostItemsWithWebPricesAsync(
        string apiKey,
        BidAgentDraftDto bid,
        BidAgentCostAnalysisDraftDto costAnalysis,
        Guid workspaceId,
        decimal twdRate,
        CancellationToken cancellationToken,
        string? tenderSourceText = null)
    {
        var sourceItems = costAnalysis.Items
            .Select((x, index) => new
            {
                itemIndex = index,
                itemName = x.ItemName,
                category = x.Category,
                unit = x.Unit,
                quantity = x.Quantity,
                sourceReference = x.SourceReference,
                notes = x.Notes
            })
            .Where(x => !string.IsNullOrWhiteSpace(x.itemName))
            .Take(60)
            .ToList();
        if (sourceItems.Count == 0) return null;

        // 347: adaptive sourcing must see the actual tender requirements, not only the cost-item names.
        // Keep the context bounded to avoid wasting tokens: collect nearby passages for each item keyword,
        // plus a small head/tail fallback so general mandatory conditions remain visible.
        var researchSourceContext = BuildAdaptiveResearchSourceContext(tenderSourceText, sourceItems.Select(x => x.itemName).ToList());

        var model = _configuration["DeepSeek:BidAgentWebSearchModel"]
                    ?? _configuration["DeepSeek:BidAgentModel"]
                    ?? "deepseek-v4-flash";
        if (model.Contains("vision", StringComparison.OrdinalIgnoreCase)) model = "deepseek-v4-flash";

        var today = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd");
        var searchPrompt = $$"""
        你是 GTec.Procurix 的「備標選型與成本研究 Agent」。現在日期 {{today}}。
        你必須依案件與每個成本項目的實際性質彈性研究，不可把所有項目都硬套成「產品品牌／型號」。

        案件類型：{{bid.CaseType ?? "OTHER"}}
        案件：{{bid.ProjectNameCN ?? bid.BidName ?? "未命名案件"}}
        案號：{{bid.BidNo ?? "未提供"}}
        招標／發包單位：{{bid.TenderAgency ?? bid.CustomerName ?? bid.OwnerName ?? "未提供"}}
        履約地點：{{bid.Address ?? bid.City ?? bid.Country ?? "未提供"}}
        工作摘要：{{bid.ProjectItemSummary ?? "未提供"}}

        待研究成本項目 JSON：
        {{JsonSerializer.Serialize(sourceItems)}}

        【招標文件技術需求摘錄】
        {{(string.IsNullOrWhiteSpace(researchSourceContext) ? "未取得原始文件摘錄；只能依現有成本項目與已保存規格研究，不得臆測。" : researchSourceContext)}}

        【採購人員工作流程】
        你不是單純的搜尋引擎，你要像一位實際負責備標採購的採購人員，逐項完成：
        A. 先確認「現在到底要買／估的是什麼」：讀工項名稱、類別、單位、數量、來源依據、既有規格與招標文件摘錄。
        B. 抽出最低必要條件：功能、容量、介面、協定、材質、尺寸、認證、保固、交付／安裝條件；禁止先猜品牌型號再倒推規格。
        C. 判斷研究型態：PRODUCT / MATERIAL_RATE / CONSTRUCTION_RATE / LABOR_RATE / SERVICE_RATE / SOFTWARE_LICENSE / FORMAL_QUOTE_REQUIRED。
        D. 如果是 PRODUCT / SOFTWARE_LICENSE：
           1) 先找原廠官方規格頁；
           2) 再找台灣代理／經銷／可信 B2B；
           3) 必要時補政府決標／契約或其他可追溯市場證據；
           4) 最多提出 3 個候選方案；
           5) 逐一比對必要規格，技術符合度優先於最低價格。
        E. 如果是材料／施工／人力／服務：
           以可比的單位行情、工程單價、服務費率或公開契約為主，不硬找品牌型號。
        F. 查價時要找「同規格、同單位、可合理比較」的價格；同一商品若有多來源，優先保留 2～5 個可追溯來源，不要只留一個模糊摘要。
        G. 如果公開價格不足：
           先放寬查價來源與可比市場錨點，成本分析以取得「可用市場成本」為優先；有 1 筆高可信可比新品／正式市場價即可採用，有至少 2 個合理錨點即可估算。完成放寬搜尋仍無法合理判斷時，才標記 FORMAL_QUOTE_REQUIRED 或 unitPrice=null，同時保留已查到的規格、候選方案、來源與「為何不能定價」。
        H. 最終輸出要能讓採購人員直接判斷：
           - 建議採用什麼
           - 為什麼符合
           - 參考價格多少
           - 價格從哪裡來
           - 還有哪些風險／缺口
           - 是否需要正式向廠商詢價

        【核心原則】
        1. 每個 itemIndex 必須原樣回傳，不可新增、刪除或重新排序成本項目。
        2. 先判斷成本項目屬性，再決定研究方式：
           - PRODUCT：可明確選型的設備、機具、成品、零組件。
           - MATERIAL_RATE：鋼材、電纜、管材、水泥、耗材等，以規格／材質／單位行情為主，品牌可為 null。
           - CONSTRUCTION_RATE：土建、機電、安裝、施工工項，以工料單價、公共工程價格、歷史決標或可信市場單價為主。
           - LABOR_RATE：人工、技師、專業人員，以工時／工日／人月市場行情為主。
           - SERVICE_RATE：維護、顧問、設計、檢測、訓練、運輸等服務行情。
           - SOFTWARE_LICENSE：軟體、雲端、訂閱、授權；需辨識授權方式、期間、使用者／設備數。
           - FORMAL_QUOTE_REQUIRED：客製、一式、規格不明、無可靠公開比較資料，必須正式詢價。
           - OTHER：確實無法歸類時才使用。
        3. 公開或民間案件都適用。不得因為案件不是政府採購就強迫使用政府決標資料；應依案件性質選擇可信來源。
        4. 若文件明確指定品牌／型號且不允許同等品，只研究指定品，不得自行推薦替代品牌。
        5. 若文件允許「或同等品」，可以找主要建議方案與最多 3 個替代方案，但每一個方案都必須有可查證規格來源。
        6. 若文件沒有指定品牌，PRODUCT 類型應先從招標需求抽出最低必要規格，再找實際存在且規格相符的品牌／型號；不得先猜型號再倒推規格。
        7. complianceStatus 僅可使用：
           - MATCH：公開資料可合理確認符合主要必要規格。
           - PARTIAL：只確認部分規格，仍有重要項目待確認。
           - UNKNOWN：公開資料不足，不能確認。
           - NOT_APPLICABLE：材料行情、施工、人力、服務等不適用產品符合度。
        8. specification 填「與本成本項目相關的關鍵規格」，不可貼整篇型錄。
        9. 價格來源優先順序依項目彈性選擇：原廠、代理／經銷、政府公開決標／契約、可信 B2B、公開電商、工程價格資料、公開服務費率。來源必須可追溯。
        10. unitPrice 的目的為成本分析市場參考成本。優先使用規格、計價單位與來源可合理比較的公開市場價格；1 筆高可信、可比的新品／正式市場價格即可直接採用。若同型號沒有公開售價，必須先擴大到海外新品、NOS、政府契約、successor/replacement、同系列同級 SKU，並可把 Refurbished/Used 作估算錨點；取得至少 2 個合理市場錨點時回傳 AI 市場估算價。估算時 priceSourceName 必須為「DeepSeek 市場估算」、priceSourceUrl=null，並在 notes 說明估算依據及待正式詢價確認。只有完成上述搜尋仍沒有足夠判斷基準才可 null。禁止使用招標預算、底價、投標上限倒推成本。
        11. unitPrice 統一回傳新臺幣市場參考價。若來源是外幣，只有在可合理換算時才填，並在 notes 註明原幣別與換算依據；不確定則 null。
        12. priceSourceName / priceSourceUrl 優先填「實際採用價格」的主要來源；sourceReference 可補最多 3 個規格／行情來源。
        13. priceAsOf 使用 yyyy-MM-dd；來源無日期時用查詢日 {{today}}，並在 notes 註明為查詢日。
        14. 網路價格與 AI 市場估算一律只是「市場參考價，待正式詢價確認」。若 selectionType=FORMAL_QUOTE_REQUIRED，unitPrice 必須 null。
        15. suggestedBrand / suggestedModel 只適用有明確產品／軟體方案的項目；材料、施工、人力、一般服務不需要硬填品牌與型號。
        16. category 依實際成本性質回填，可使用：設備、材料、施工、人力、軟體、設計、維護、服務、訓練、保固、運輸、其他。
        17. alternativeProducts 只有在確實存在可替代產品／方案時回傳；其他類型回空陣列。
        18. sources 回傳本項實際查證過且有助於選型／行情／價格判斷的來源，最多 5 筆。sourceType 可使用 ORIGINAL_MANUFACTURER、AGENT_DISTRIBUTOR、GOVERNMENT_AWARD、B2B、ECOMMERCE、ENGINEERING_RATE、SERVICE_RATE、MANUAL_QUOTE、OTHER。
        19. 若 priceSourceName / priceSourceUrl 有值，該主要價格來源也應包含在 sources 中；不得只回一個無法追溯的摘要字串。
        20. 若成本項目 notes 含 `[單項研究模式:PRICE_ONLY]`：
            - 把自己當作已經拿到指定品項的採購人員；
            - 優先保留既有品牌／型號／規格；
            - 搜尋原廠、台灣代理／經銷、B2B／公開通路、政府決標等至少 2 類來源；
            - 只在規格與計價單位可比時填 unitPrice；
            - 找不到同型號可靠公開價格時，不得立即回 null；先放寬搜尋海外新品、NOS、政府契約、successor/replacement、同系列同級 SKU，Refurbished/Used 僅作錨點。1 筆高可信可比新品／正式市場價可直接採用；否則至少 2 個合理市場錨點可回傳「DeepSeek 市場估算」。完成放寬搜尋仍沒有足夠基準才回 null 並明確說明「需正式詢價」；不可換成另一個便宜但不同規格的產品。
        21. 若成本項目 notes 含 `[單項研究模式:SELECTION_ONLY]`：
            - 把自己當作收到需求規格、正在找適用品項的採購人員；
            - 先抽最低必要規格，再搜尋品牌／型號；
            - 最多比較 3 個實際存在的候選方案；
            - 回傳各方案規格符合度、差異、來源；
            - 有可信可比價格可直接回傳；沒有同型號公開牌價時，先放寬到海外新品、NOS、政府契約、successor/replacement、同系列同級 SKU。1 筆高可信可比新品／正式市場價可直接採用；沒有直接價格時，取得至少 2 個合理市場錨點即可回傳「DeepSeek 市場估算」；只有完成放寬搜尋仍不足以合理估算時才保持 null。
        22. 若成本項目 notes 含 `[單項研究模式:FULL]`，依「採購人員工作流程」完整做需求理解 → 選型／行情分類 → 查證 → 查價 → 風險與正式詢價判斷。
        23. 即使找不到可靠公開價格，也必須完成研究分類：selectionType 不得因「無價格」而留空；PRODUCT / SOFTWARE_LICENSE 項目應在有足夠文件規格時回傳可查證候選品牌／型號與 specification，價格可為 null。
        24. 若公開資料不足以確認品牌／型號，仍需回傳 selectionType、complianceStatus=UNKNOWN、從招標文件抽出的 specification，並在 notes 說明缺少哪一類公開證據。不得因找不到價格而把整筆研究結果留白。
        25. FORMAL_QUOTE_REQUIRED 代表「需要正式詢價」，不是「沒有研究」。仍須保留已查到的規格基準、研究來源與原因。
        26. 不得虛構品牌、型號、規格、價格、網址或來源。找不到可靠證據就回 null / UNKNOWN / 空陣列。
        """;

        var schema = new
        {
            type = "object",
            additionalProperties = false,
            properties = new
            {
                items = new
                {
                    type = "array",
                    items = new
                    {
                        type = "object",
                        additionalProperties = false,
                        properties = new
                        {
                            itemIndex = new { type = "integer" },
                            selectionType = new { type = new[] { "string", "null" } },
                            suggestedBrand = new { type = new[] { "string", "null" } },
                            suggestedModel = new { type = new[] { "string", "null" } },
                            specification = new { type = new[] { "string", "null" } },
                            complianceStatus = new { type = new[] { "string", "null" } },
                            unitPrice = new { type = new[] { "number", "null" } },
                            category = new { type = new[] { "string", "null" } },
                            priceSourceName = new { type = new[] { "string", "null" } },
                            priceSourceUrl = new { type = new[] { "string", "null" } },
                            sourceReference = new { type = new[] { "string", "null" } },
                            priceAsOf = new { type = new[] { "string", "null" } },
                            alternativeProducts = new
                            {
                                type = "array",
                                items = new
                                {
                                    type = "object",
                                    additionalProperties = false,
                                    properties = new
                                    {
                                        brand = new { type = new[] { "string", "null" } },
                                        model = new { type = new[] { "string", "null" } },
                                        specification = new { type = new[] { "string", "null" } },
                                        complianceStatus = new { type = new[] { "string", "null" } },
                                        unitPrice = new { type = new[] { "number", "null" } },
                                        sourceName = new { type = new[] { "string", "null" } },
                                        sourceUrl = new { type = new[] { "string", "null" } }
                                    },
                                    required = new[] { "brand", "model", "specification", "complianceStatus", "unitPrice", "sourceName", "sourceUrl" }
                                }
                            },
                            sources = new
                            {
                                type = "array",
                                items = new
                                {
                                    type = "object",
                                    additionalProperties = false,
                                    properties = new
                                    {
                                        sourceType = new { type = new[] { "string", "null" } },
                                        sourceName = new { type = new[] { "string", "null" } },
                                        sourceUrl = new { type = new[] { "string", "null" } },
                                        unitPrice = new { type = new[] { "number", "null" } },
                                        priceAsOf = new { type = new[] { "string", "null" } },
                                        notes = new { type = new[] { "string", "null" } }
                                    },
                                    required = new[] { "sourceType", "sourceName", "sourceUrl", "unitPrice", "priceAsOf", "notes" }
                                }
                            },
                            notes = new { type = new[] { "string", "null" } }
                        },
                        required = new[]
                        {
                            "itemIndex", "selectionType", "suggestedBrand", "suggestedModel", "specification", "complianceStatus",
                            "unitPrice", "category", "priceSourceName", "priceSourceUrl", "sourceReference", "priceAsOf",
                            "alternativeProducts", "sources", "notes"
                        }
                    }
                }
            },
            required = new[] { "items" }
        };

        var body = JsonSerializer.Serialize(new
        {
            model,
            instructions = "依案件與成本項目彈性執行產品選型、規格比對、材料/施工/人力/服務/軟體行情研究與市場查價。不得虛構品牌、型號、規格、價格或來源；不適用產品選型的項目不得硬填品牌型號。輸出必須符合指定 JSON Schema。",
            input = searchPrompt,
            tools = new object[] { new { type = "web_search" } },
            tool_choice = new { type = "web_search" },
            text = new
            {
                format = new
                {
                    type = "json_schema",
                    name = "bid_adaptive_sourcing_research",
                    schema
                }
            },
            temperature = 0.0,
            max_output_tokens = 12000
        });

        var callSw = Stopwatch.StartNew();
        HttpResponseMessage? response = null;
        string responseText;
        var usedJsonObjectFallback = false;

        try
        {
            using (var request = new HttpRequestMessage(HttpMethod.Post, "responses"))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                request.Content = new StringContent(body, Encoding.UTF8, "application/json");
                try
                {
                    response = await DeepSeekClient.SendAsync(request, cancellationToken);
                    responseText = await response.Content.ReadAsStringAsync(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    callSw.Stop();
                    _logger.LogInformation("Bid Agent adaptive sourcing request canceled by user/request abort.");
                    return new BidAgentWebPriceSearchCall(0, 0, 0, callSw.ElapsedMilliseconds, null)
                    {
                        Model = model,
                        WebSearchExecuted = true,
                        ResultStatus = "CANCELED",
                        FailureReason = "使用者取消 Agent 研究。"
                    };
                }
            }

            // 349: Some DeepSeek Responses deployments/models may reject a complex JSON Schema even though
            // web_search itself is available. Retry the SAME web-search task using json_object output instead
            // of silently abandoning research. This still forces server-side web_search.
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Bid Agent adaptive sourcing structured search failed {Status}: {Body}; retrying with json_object output.",
                    (int)response.StatusCode, responseText);

                response.Dispose();
                usedJsonObjectFallback = true;

                var fallbackBody = JsonSerializer.Serialize(new
                {
                    model,
                    instructions = "依案件與成本項目執行實際網路搜尋，完成產品選型、規格比對與市場查價。一定要先使用 web_search；找不到可靠價格可以回 null，但不得省略 selectionType/specification/complianceStatus/notes。只輸出 JSON object，頂層格式為 {\"items\":[...]}。",
                    input = searchPrompt + """

【輸出 JSON 格式】
{
  "items": [
    {
      "itemIndex": 0,
      "selectionType": "PRODUCT|MATERIAL_RATE|CONSTRUCTION_RATE|LABOR_RATE|SERVICE_RATE|SOFTWARE_LICENSE|FORMAL_QUOTE_REQUIRED|OTHER",
      "suggestedBrand": null,
      "suggestedModel": null,
      "specification": null,
      "complianceStatus": "MATCH|PARTIAL|UNKNOWN|NOT_APPLICABLE",
      "unitPrice": null,
      "category": null,
      "priceSourceName": null,
      "priceSourceUrl": null,
      "sourceReference": null,
      "priceAsOf": null,
      "alternativeProducts": [],
      "sources": [],
      "notes": null
    }
  ]
}
每個輸入 itemIndex 都必須回傳。不得用標案預算、底價或上限倒推成本。
""",
                    tools = new object[] { new { type = "web_search" } },
                    tool_choice = new { type = "web_search" },
                    text = new
                    {
                        format = new
                        {
                            type = "json_object"
                        }
                    },
                    temperature = 0.0,
                    max_output_tokens = 12000
                });

                using var fallbackRequest = new HttpRequestMessage(HttpMethod.Post, "responses");
                fallbackRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                fallbackRequest.Content = new StringContent(fallbackBody, Encoding.UTF8, "application/json");
                try
                {
                    response = await DeepSeekClient.SendAsync(fallbackRequest, cancellationToken);
                    responseText = await response.Content.ReadAsStringAsync(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    callSw.Stop();
                    _logger.LogInformation("Bid Agent adaptive sourcing compatibility retry canceled by user/request abort.");
                    return new BidAgentWebPriceSearchCall(0, 0, 0, callSw.ElapsedMilliseconds, null)
                    {
                        Model = model,
                        WebSearchExecuted = true,
                        ResultStatus = "CANCELED",
                        FailureReason = "使用者取消 Agent 研究。"
                    };
                }
            }

            callSw.Stop();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Bid Agent adaptive sourcing web search failed after retry {Status}: {Body}",
                    (int)response.StatusCode, responseText);
                ApplyAdaptiveResearchFallback(costAnalysis,
                    $"AI Web Research 呼叫失敗（HTTP {(int)response.StatusCode}）；已保留研究分類與文件規格基準，請查看 AI Usage / 應用程式 Log 後重試。");
                var failure = $"選型／市場行情研究 API 失敗（HTTP {(int)response.StatusCode}），未取得網路查價結果。";
                costAnalysis.MissingInformation.Add(failure);
                return new BidAgentWebPriceSearchCall(0, 0, 0, callSw.ElapsedMilliseconds, null)
                {
                    Model = model,
                    WebSearchExecuted = true,
                    ResultStatus = "API_ERROR",
                    FailureReason = failure
                };
            }
        }
        finally
        {
            // response is disposed after its body is consumed/parsing is complete below.
        }

        using var root = JsonDocument.Parse(responseText);
        var usage = root.RootElement.TryGetProperty("usage", out var usageElement) ? usageElement : default;
        var inputTokens = GetLong(usage, "input_tokens");
        var outputTokens = GetLong(usage, "output_tokens");
        long cachedTokens = 0;
        if (usage.ValueKind == JsonValueKind.Object
            && usage.TryGetProperty("input_tokens_details", out var details)
            && details.ValueKind == JsonValueKind.Object)
            cachedTokens = GetLong(details, "cached_tokens");

        var usd = EstimateDeepSeekCostUsd(model, inputTokens, cachedTokens, outputTokens, DateTimeOffset.UtcNow);
        decimal? twd = usd.HasValue ? decimal.Round(usd.Value * twdRate, 2, MidpointRounding.AwayFromZero) : null;
        var requestId = response.Headers.TryGetValues("x-request-id", out var ids) ? ids.FirstOrDefault() : null;

        // Keep the historical action code for reporting continuity; change the display name to the broader adaptive research purpose.
        await AiUsageLogWriter.WriteAsync(_db, User, "DeepSeek", model, "BID_AGENT_WEB_PRICE_SEARCH",
            usedJsonObjectFallback ? "備標 Agent 選型／市場行情研究（JSON 相容重試）" : "備標 Agent 選型／市場行情研究",
            inputTokens, outputTokens, cachedTokens, usd, twdRate, twd, callSw.ElapsedMilliseconds, true,
            entityType: "BID_AGENT_WORKSPACE", entityId: workspaceId.ToString(), workspaceId: workspaceId,
            httpStatusCode: (int)response.StatusCode, requestId: requestId,
            cancellationToken: cancellationToken);

        var outputText = ExtractResponsesOutputText(root.RootElement);
        response.Dispose();
        if (string.IsNullOrWhiteSpace(outputText))
        {
            ApplyAdaptiveResearchFallback(costAnalysis, "AI Web Research 已執行，但未回傳可解析的研究內容；已保留文件規格基準，價格待人工確認或正式詢價。");
            costAnalysis.MissingInformation.Add("選型／市場行情研究未回傳可解析結果；已保留研究分類與文件規格基準，請人工確認或正式詢價。");
            return new BidAgentWebPriceSearchCall(inputTokens, outputTokens, cachedTokens, callSw.ElapsedMilliseconds, usd)
            {
                Model = model,
                WebSearchExecuted = true,
                ResultStatus = "PARSE_EMPTY",
                FailureReason = costAnalysis.MissingInformation.LastOrDefault()
            };
        }

        BidAgentWebPriceEnvelope? prices = null;
        var rawOutputPreview = BuildRawOutputPreview(outputText);
        var jsonRepairUsed = false;
        long repairInputTokens = 0;
        long repairOutputTokens = 0;
        long repairCachedTokens = 0;
        long repairDurationMilliseconds = 0;
        decimal? repairUsd = null;

        if (!TryParseAdaptiveResearchEnvelope(outputText, out prices))
        {
            _logger.LogWarning("Bid Agent adaptive sourcing returned non-standard/invalid JSON; attempting low-cost JSON-only repair. Preview={Preview}",
                rawOutputPreview);

            try
            {
                var repaired = await RepairAdaptiveResearchJsonAsync(
                    apiKey, model, outputText, workspaceId, twdRate, cancellationToken);

                if (repaired != null)
                {
                    jsonRepairUsed = true;
                    repairInputTokens = repaired.InputTokens;
                    repairOutputTokens = repaired.OutputTokens;
                    repairCachedTokens = repaired.CachedInputTokens;
                    repairDurationMilliseconds = repaired.DurationMilliseconds;
                    repairUsd = EstimateDeepSeekCostUsd(model, repaired.InputTokens, repaired.CachedInputTokens, repaired.OutputTokens, DateTimeOffset.UtcNow);

                    if (!TryParseAdaptiveResearchEnvelope(repaired.Output, out prices))
                        prices = null;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Bid Agent adaptive sourcing JSON-only repair failed.");
            }
        }

        if (prices == null)
        {
            ApplyAdaptiveResearchFallback(costAnalysis, "AI Web Research 已執行，但研究結果格式異常；本地相容解析與低成本 JSON 修復後仍無法解析。已保留文件規格基準，價格待人工確認或正式詢價。");
            costAnalysis.MissingInformation.Add("選型／市場行情研究結果格式異常；本地相容解析與低成本 JSON 修復皆失敗，請人工確認或正式詢價。");

            return new BidAgentWebPriceSearchCall(
                inputTokens + repairInputTokens,
                outputTokens + repairOutputTokens,
                cachedTokens + repairCachedTokens,
                callSw.ElapsedMilliseconds + repairDurationMilliseconds,
                (usd ?? 0m) + (repairUsd ?? 0m))
            {
                Model = model,
                WebSearchExecuted = true,
                ResultStatus = "PARSE_ERROR",
                FailureReason = costAnalysis.MissingInformation.LastOrDefault(),
                JsonRepairUsed = jsonRepairUsed,
                RawOutputPreview = rawOutputPreview
            };
        }

        var pricedCount = 0;
        var researchedCount = 0;
        foreach (var price in prices?.Items ?? new())
        {
            if (price.ItemIndex < 0 || price.ItemIndex >= costAnalysis.Items.Count) continue;

            var item = costAnalysis.Items[price.ItemIndex];
            item.Category = NullIfWhiteSpace(price.Category) ?? item.Category;
            item.SelectionType = NullIfWhiteSpace(price.SelectionType);
            item.SuggestedBrand = NullIfWhiteSpace(price.SuggestedBrand);
            item.SuggestedModel = NullIfWhiteSpace(price.SuggestedModel);
            item.Specification = NullIfWhiteSpace(price.Specification);
            item.ComplianceStatus = NullIfWhiteSpace(price.ComplianceStatus);
            item.PriceSourceName = NullIfWhiteSpace(price.PriceSourceName);
            item.PriceSourceUrl = NullIfWhiteSpace(price.PriceSourceUrl);
            item.PriceCheckedAt = NullIfWhiteSpace(price.PriceAsOf);
            item.AlternativeProductsJson = price.AlternativeProducts.Count > 0
                ? JsonSerializer.Serialize(price.AlternativeProducts.Take(3))
                : null;
            item.SourcesJson = price.Sources.Count > 0
                ? JsonSerializer.Serialize(price.Sources.Take(5))
                : (!string.IsNullOrWhiteSpace(price.PriceSourceName) || !string.IsNullOrWhiteSpace(price.PriceSourceUrl)
                    ? JsonSerializer.Serialize(new[]
                    {
                        new BidAgentResearchSource
                        {
                            SourceType = "OTHER",
                            SourceName = price.PriceSourceName,
                            SourceUrl = price.PriceSourceUrl,
                            UnitPrice = price.UnitPrice,
                            PriceAsOf = price.PriceAsOf,
                            Notes = "主要價格來源"
                        }
                    })
                    : null);

            if (!string.IsNullOrWhiteSpace(price.SourceReference))
            {
                item.SourceReference = price.SourceReference.Trim();
            }
            else if (!string.IsNullOrWhiteSpace(price.PriceSourceName) || !string.IsNullOrWhiteSpace(price.PriceSourceUrl))
            {
                item.SourceReference = string.Join(" ", new[] { price.PriceSourceName, price.PriceSourceUrl }.Where(x => !string.IsNullOrWhiteSpace(x)));
            }

            if (!string.IsNullOrWhiteSpace(item.SelectionType)
                || !string.IsNullOrWhiteSpace(item.Specification)
                || !string.IsNullOrWhiteSpace(item.SuggestedBrand)
                || !string.IsNullOrWhiteSpace(item.PriceSourceUrl))
            {
                researchedCount++;
            }

            if (!string.Equals(item.SelectionType, "FORMAL_QUOTE_REQUIRED", StringComparison.OrdinalIgnoreCase)
                && price.UnitPrice.HasValue && price.UnitPrice.Value > 0)
            {
                item.UnitPrice = decimal.Round(price.UnitPrice.Value, 2, MidpointRounding.AwayFromZero);
                if (item.Quantity.HasValue && item.Quantity.Value > 0)
                    item.EstimatedAmount = decimal.Round(item.Quantity.Value * item.UnitPrice.Value, 2, MidpointRounding.AwayFromZero);
                else if (string.Equals(item.Unit?.Trim(), "式", StringComparison.OrdinalIgnoreCase))
                    item.EstimatedAmount = item.UnitPrice;
                pricedCount++;
            }
            else if (string.Equals(item.SelectionType, "FORMAL_QUOTE_REQUIRED", StringComparison.OrdinalIgnoreCase))
            {
                item.UnitPrice = null;
                item.EstimatedAmount = null;
            }

            var notes = new List<string>();
            if (!string.IsNullOrWhiteSpace(price.Notes)) notes.Add(price.Notes.Trim());
            if (!string.IsNullOrWhiteSpace(price.PriceAsOf)) notes.Add($"查價日期：{price.PriceAsOf.Trim()}");
            if (price.UnitPrice.HasValue && price.UnitPrice.Value > 0
                && !string.Equals(item.SelectionType, "FORMAL_QUOTE_REQUIRED", StringComparison.OrdinalIgnoreCase)
                && !notes.Any(x => x.Contains("待正式詢價確認", StringComparison.Ordinal)))
            {
                notes.Insert(0, "市場參考價，待正式詢價確認");
            }
            if (string.Equals(item.SelectionType, "FORMAL_QUOTE_REQUIRED", StringComparison.OrdinalIgnoreCase)
                && !notes.Any(x => x.Contains("正式詢價", StringComparison.Ordinal)))
            {
                notes.Insert(0, "此項目缺乏可靠公開可比價格，需正式詢價");
            }

            if (notes.Count > 0)
                item.Notes = string.Join("；", notes.Distinct());
        }

        foreach (var item in costAnalysis.Items)
        {
            if (string.IsNullOrWhiteSpace(item.SelectionType))
                ApplyAdaptiveResearchFallback(item, "AI Web Research 未提供此工項的完整分類結果；已依成本類別與工項名稱保留研究分類，待人工確認。");
        }

        var pricedAmounts = costAnalysis.Items.Where(x => x.EstimatedAmount.HasValue && x.EstimatedAmount.Value > 0).ToList();
        var priceableItems = costAnalysis.Items.Where(x => !string.IsNullOrWhiteSpace(x.ItemName)).ToList();
        if (priceableItems.Count > 0 && pricedAmounts.Count == priceableItems.Count)
            costAnalysis.EstimatedCostAmount = decimal.Round(pricedAmounts.Sum(x => x.EstimatedAmount!.Value), 2, MidpointRounding.AwayFromZero);
        else
            costAnalysis.EstimatedCostAmount = null; // 部分項目缺價時不可把已查到的小計冒充完整預估成本。

        if (researchedCount == 0)
            costAnalysis.MissingInformation.Add("本次未取得足夠的選型／市場行情證據；成本明細已保留，請正式詢價或人工確認。");
        else if (pricedCount == 0)
            costAnalysis.MissingInformation.Add($"已研究 {researchedCount}/{priceableItems.Count} 項規格／行情，但尚無足夠可靠價格可形成成本；請正式詢價。");
        else if (pricedCount < priceableItems.Count)
            costAnalysis.MissingInformation.Add($"已取得 {pricedCount}/{priceableItems.Count} 項市場參考價；其餘項目保留選型／規格研究結果並待正式詢價。");

        return new BidAgentWebPriceSearchCall(
            inputTokens + repairInputTokens,
            outputTokens + repairOutputTokens,
            cachedTokens + repairCachedTokens,
            callSw.ElapsedMilliseconds + repairDurationMilliseconds,
            (usd ?? 0m) + (repairUsd ?? 0m))
        {
            Model = model,
            WebSearchExecuted = true,
            ResultStatus = researchedCount > 0 ? (jsonRepairUsed ? "COMPLETED_REPAIRED" : "COMPLETED") : "NO_EVIDENCE",
            FailureReason = researchedCount > 0 ? null : costAnalysis.MissingInformation.LastOrDefault(),
            JsonRepairUsed = jsonRepairUsed,
            RawOutputPreview = rawOutputPreview
        };
    }

    private static bool TryParseAdaptiveResearchEnvelope(string? raw, out BidAgentWebPriceEnvelope? envelope)
    {
        envelope = null;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        foreach (var candidate in BuildAdaptiveJsonCandidates(raw))
        {
            try
            {
                using var doc = JsonDocument.Parse(candidate);
                var root = doc.RootElement;

                if (root.ValueKind == JsonValueKind.Array)
                {
                    var items = JsonSerializer.Deserialize<List<BidAgentWebPriceItem>>(root.GetRawText(), options);
                    if (items != null)
                    {
                        envelope = new BidAgentWebPriceEnvelope { Items = items };
                        NormalizeAdaptiveResearchEnvelope(envelope);
                        return true;
                    }
                }

                if (root.ValueKind != JsonValueKind.Object) continue;

                // First try the expected envelope directly; PropertyNameCaseInsensitive handles Items/items.
                var directEnvelope = JsonSerializer.Deserialize<BidAgentWebPriceEnvelope>(root.GetRawText(), options);
                if (directEnvelope?.Items != null && directEnvelope.Items.Count > 0)
                {
                    NormalizeAdaptiveResearchEnvelope(directEnvelope);
                    envelope = directEnvelope;
                    return true;
                }

                foreach (var wrapper in new[] { "data", "result", "research", "output" })
                {
                    if (!root.TryGetProperty(wrapper, out var nested)) continue;

                    if (nested.ValueKind == JsonValueKind.Object && nested.TryGetProperty("items", out _))
                    {
                        envelope = JsonSerializer.Deserialize<BidAgentWebPriceEnvelope>(nested.GetRawText(), options);
                        if (envelope != null)
                        {
                            NormalizeAdaptiveResearchEnvelope(envelope);
                            return true;
                        }
                    }

                    if (nested.ValueKind == JsonValueKind.Array)
                    {
                        var items = JsonSerializer.Deserialize<List<BidAgentWebPriceItem>>(nested.GetRawText(), options);
                        if (items != null)
                        {
                            envelope = new BidAgentWebPriceEnvelope { Items = items };
                            NormalizeAdaptiveResearchEnvelope(envelope);
                            return true;
                        }
                    }
                }

                // Single-item responses are accepted for the single-item Agent.
                if (root.TryGetProperty("itemIndex", out _)
                    || root.TryGetProperty("selectionType", out _)
                    || root.TryGetProperty("suggestedBrand", out _))
                {
                    var single = JsonSerializer.Deserialize<BidAgentWebPriceItem>(root.GetRawText(), options);
                    if (single != null)
                    {
                        envelope = new BidAgentWebPriceEnvelope { Items = new List<BidAgentWebPriceItem> { single } };
                        NormalizeAdaptiveResearchEnvelope(envelope);
                        return true;
                    }
                }
            }
            catch (JsonException)
            {
                // Try the next local candidate before spending money on an AI repair call.
            }
        }

        return false;
    }

    private static void NormalizeAdaptiveResearchEnvelope(BidAgentWebPriceEnvelope envelope)
    {
        envelope.Items ??= new List<BidAgentWebPriceItem>();
        foreach (var item in envelope.Items)
        {
            item.AlternativeProducts ??= new List<BidAgentAlternativeProduct>();
            item.Sources ??= new List<BidAgentResearchSource>();
        }
    }

    private static IEnumerable<string> BuildAdaptiveJsonCandidates(string raw)
    {
        var stripped = StripCodeFence(raw).Trim();
        if (!string.IsNullOrWhiteSpace(stripped)) yield return stripped;

        var firstObject = stripped.IndexOf('{');
        var lastObject = stripped.LastIndexOf('}');
        if (firstObject >= 0 && lastObject > firstObject)
            yield return stripped[firstObject..(lastObject + 1)];

        var firstArray = stripped.IndexOf('[');
        var lastArray = stripped.LastIndexOf(']');
        if (firstArray >= 0 && lastArray > firstArray)
            yield return stripped[firstArray..(lastArray + 1)];
    }

    private static string BuildRawOutputPreview(string raw)
    {
        var text = Regex.Replace((raw ?? string.Empty).Trim(), @"\s+", " ");
        const int max = 1800;
        return text.Length <= max ? text : text[..max] + "…";
    }

    private async Task<BidAgentJsonRepairCall?> RepairAdaptiveResearchJsonAsync(
        string apiKey,
        string model,
        string malformedJson,
        Guid workspaceId,
        decimal twdRate,
        CancellationToken cancellationToken)
    {
        // JSON-only salvage. Never web-search again and never re-analyze the tender.
        var source = malformedJson.Length > 24000 ? malformedJson[..24000] : malformedJson;
        var prompt = $$"""
        你是 JSON 修復器。只修復下列「已完成 Web Search 的採購研究結果」格式，不得重新搜尋網路、不得補充新事實、不得更換品牌型號、不得猜價格。

        請輸出唯一合法 JSON object，格式固定為：
        {
          "items": [
            {
              "itemIndex": 0,
              "selectionType": null,
              "suggestedBrand": null,
              "suggestedModel": null,
              "specification": null,
              "complianceStatus": null,
              "unitPrice": null,
              "category": null,
              "priceSourceName": null,
              "priceSourceUrl": null,
              "sourceReference": null,
              "priceAsOf": null,
              "alternativeProducts": [],
              "sources": [],
              "notes": null
            }
          ]
        }

        僅把輸入中可以恢復的資料放回正確欄位；無法恢復就 null 或 []。
        不要 Markdown，不要說明。

        待修復內容：
        {{source}}
        """;

        var sw = Stopwatch.StartNew();
        var body = JsonSerializer.Serialize(new
        {
            model,
            messages = new object[]
            {
                new { role = "system", content = "你是嚴格的 JSON 格式修復器，只能修復既有資料，禁止重新研究。" },
                new { role = "user", content = prompt }
            },
            response_format = new { type = "json_object" },
            temperature = 0.0,
            max_tokens = 3500
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await DeepSeekClient.SendAsync(request, cancellationToken);
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        sw.Stop();

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Bid Agent adaptive JSON repair failed {Status}: {Body}", (int)response.StatusCode, responseText);
            return null;
        }

        using var root = JsonDocument.Parse(responseText);
        var usage = root.RootElement.TryGetProperty("usage", out var usageElement) ? usageElement : default;
        var inputTokens = GetLong(usage, "prompt_tokens");
        var outputTokens = GetLong(usage, "completion_tokens");
        var cachedTokens = usage.ValueKind == JsonValueKind.Object
            && usage.TryGetProperty("prompt_cache_hit_tokens", out var cacheEl)
            ? cacheEl.GetInt64()
            : 0;

        var requestId = response.Headers.TryGetValues("x-request-id", out var ids) ? ids.FirstOrDefault() : null;
        var usd = EstimateDeepSeekCostUsd(model, inputTokens, cachedTokens, outputTokens, DateTimeOffset.UtcNow);
        decimal? twd = usd.HasValue
            ? decimal.Round(usd.Value * twdRate, 2, MidpointRounding.AwayFromZero)
            : null;

        await AiUsageLogWriter.WriteAsync(
            _db, User, "DeepSeek", model,
            "BID_AGENT_ADAPTIVE_JSON_REPAIR", "備標 Agent 選型／查價 JSON 格式修復",
            inputTokens, outputTokens, cachedTokens, usd, twdRate, twd,
            sw.ElapsedMilliseconds, true,
            entityType: "BID_AGENT_WORKSPACE",
            entityId: workspaceId.ToString(),
            workspaceId: workspaceId,
            httpStatusCode: (int)response.StatusCode,
            requestId: requestId,
            cancellationToken: cancellationToken);

        var choice = root.RootElement.GetProperty("choices")[0];
        var output = choice.GetProperty("message").GetProperty("content").GetString();
        if (string.IsNullOrWhiteSpace(output)) return null;

        return new BidAgentJsonRepairCall(
            output,
            inputTokens,
            outputTokens,
            cachedTokens,
            sw.ElapsedMilliseconds,
            (int)response.StatusCode,
            requestId);
    }

    private async Task NormalizeAnalysisUnitsBeforeMappingAsync(
        BidAgentCostAnalysisDraftDto costAnalysis,
        IReadOnlyList<StructuredTenderPayItem> structuredItems,
        CancellationToken cancellationToken)
    {
        var cache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        async Task<string?> Resolve(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            raw = raw.Trim();
            if (cache.TryGetValue(raw, out var existing)) return existing;

            var unit = await _unitMasterService.ResolveOrCreateAsync(raw, null, "BID_AGENT", cancellationToken);
            var code = unit?.UnitCode ?? raw;
            cache[raw] = code;
            return code;
        }

        foreach (var item in costAnalysis.Items ?? new List<BidAgentCostItemDraftDto>())
            item.Unit = await Resolve(item.Unit);

        foreach (var row in structuredItems)
            row.Unit = await Resolve(row.Unit);
    }

    private async Task NormalizeCostAnalysisUnitsAsync(BidAgentCostAnalysisDraftDto costAnalysis, CancellationToken cancellationToken)
    {
        var cache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        async Task<string?> Resolve(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            raw = raw.Trim();
            if (cache.TryGetValue(raw, out var existing)) return existing;
            var unit = await _unitMasterService.ResolveOrCreateAsync(raw, null, "BID_AGENT", cancellationToken);
            var code = unit?.UnitCode ?? raw;
            cache[raw] = code;
            return code;
        }

        foreach (var item in costAnalysis.Items ?? new List<BidAgentCostItemDraftDto>())
            item.Unit = await Resolve(item.Unit);
        foreach (var item in costAnalysis.BoqItems ?? new List<BidAgentBoqItemDraftDto>())
            item.Unit = await Resolve(item.Unit);
    }

    private static void BuildDocumentExtractedBoqFallback(BidAgentCostAnalysisDraftDto costAnalysis)
    {
        costAnalysis.Items ??= new List<BidAgentCostItemDraftDto>();
        costAnalysis.BoqItems ??= new List<BidAgentBoqItemDraftDto>();

        // 結構化 BOQ 或 Agent 已明確回傳 BoqItems 時，不覆蓋既有來源明細。
        if (costAnalysis.BoqItems.Count > 0 || costAnalysis.Items.Count == 0) return;

        var rows = new List<BidAgentBoqItemDraftDto>();
        for (var i = 0; i < costAnalysis.Items.Count; i++)
        {
            var item = costAnalysis.Items[i];
            if (string.IsNullOrWhiteSpace(item.ItemName)) continue;

            // 至少要有可追溯的工項資訊；完全只有分類名稱、沒有數量／單位／來源／規格時，
            // 視為成本骨架，不強行製造明細。
            var hasDocumentDetail = item.Quantity.HasValue
                                    || !string.IsNullOrWhiteSpace(item.Unit)
                                    || !string.IsNullOrWhiteSpace(item.SourceReference)
                                    || !string.IsNullOrWhiteSpace(item.Specification);
            if (!hasDocumentDetail) continue;

            var itemNo = $"DOC-{rows.Count + 1:0000}";
            var sourceKey = $"DOCUMENT_EXTRACTED:{rows.Count + 1:0000}";
            rows.Add(new BidAgentBoqItemDraftDto
            {
                ItemNo = itemNo,
                SourceItemKey = sourceKey,
                ItemKind = "DOCUMENT_EXTRACTED",
                PricingType = InferDocumentPricingType(item),
                StructureType = "FLAT",
                ItemName = item.ItemName.Trim(),
                Unit = item.Unit,
                Quantity = item.Quantity,
                Specification = item.Specification,
                SourceReference = item.SourceReference,
                Remark = BuildDocumentExtractedRemark(item.Specification, item.SourceReference),
                SourceFile = string.IsNullOrWhiteSpace(item.SourceReference)
                    ? null
                    : (item.SourceReference.Length <= 500 ? item.SourceReference : item.SourceReference[..500]),
                CostCategory = item.Category
            });

            // 讓正式化時可建立 ProjectBidCostItemBoqItem 1:1 Mapping。
            item.BoqItemNos = new List<string> { itemNo };
            item.BoqSourceItemKeys = new List<string> { sourceKey };
            item.BoqRefItemCodes ??= new List<string>();
        }

        if (rows.Count > 0)
            costAnalysis.BoqItems = rows;
    }


    private static void SyncDocumentExtractedBoqMetadata(BidAgentCostAnalysisDraftDto costAnalysis)
    {
        if (costAnalysis.BoqItems == null || costAnalysis.BoqItems.Count == 0) return;
        foreach (var item in costAnalysis.Items ?? new List<BidAgentCostItemDraftDto>())
        {
            var itemNos = new HashSet<string>(item.BoqItemNos ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            var sourceKeys = new HashSet<string>(item.BoqSourceItemKeys ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            foreach (var row in costAnalysis.BoqItems.Where(x =>
                         string.Equals(x.ItemKind, "DOCUMENT_EXTRACTED", StringComparison.OrdinalIgnoreCase) &&
                         ((!string.IsNullOrWhiteSpace(x.ItemNo) && itemNos.Contains(x.ItemNo)) ||
                          (!string.IsNullOrWhiteSpace(x.SourceItemKey) && sourceKeys.Contains(x.SourceItemKey)))))
            {
                row.Specification = item.Specification;
                row.SourceReference = item.SourceReference;
                row.PricingType = InferDocumentPricingType(item);
                row.StructureType ??= "FLAT";
                row.Remark = BuildDocumentExtractedRemark(item.Specification, item.SourceReference);
            }
        }
    }

    private static string InferStructuredPricingType(StructuredTenderPayItem item)
    {
        var text = string.Join(" ", new[] { item.ItemKind, item.Description, item.Remark }
            .Where(x => !string.IsNullOrWhiteSpace(x))).ToUpperInvariant();
        if (text.Contains("暫列") || text.Contains("PROVISIONAL") || text.Contains("ALLOWANCE")) return "PROVISIONAL_SUM";
        if (text.Contains("百分比") || text.Contains("%") || text.Contains("PERCENT")) return "PERCENTAGE";
        if (!item.Quantity.HasValue && string.IsNullOrWhiteSpace(item.Unit)) return "TOTAL_PRICE";
        return "ITEMIZED";
    }

    private static string InferDocumentPricingType(BidAgentCostItemDraftDto item)
    {
        var text = string.Join(" ", new[] { item.ItemName, item.Category, item.Specification, item.Notes }
            .Where(x => !string.IsNullOrWhiteSpace(x))).ToUpperInvariant();
        if (text.Contains("暫列") || text.Contains("PROVISIONAL") || text.Contains("ALLOWANCE")) return "PROVISIONAL_SUM";
        if (text.Contains("百分比") || text.Contains("%") || text.Contains("PERCENT")) return "PERCENTAGE";
        if (!item.Quantity.HasValue && string.IsNullOrWhiteSpace(item.Unit)) return "TOTAL_PRICE";
        return "ITEMIZED";
    }

    private static string BuildDocumentExtractedRemark(string? specification, string? sourceReference)
    {
        var parts = new List<string> { "由招標文件解析建立；非 XML / ODS 原始 BOQ。" };
        if (!string.IsNullOrWhiteSpace(specification)) parts.Add("原始規格：" + specification.Trim());
        if (!string.IsNullOrWhiteSpace(sourceReference)) parts.Add("來源：" + sourceReference.Trim());
        return string.Join("\n", parts);
    }

    private static string NormalizeValidationText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value.Trim().ToUpperInvariant())
        {
            if (char.IsLetterOrDigit(ch) || (ch >= '\u4e00' && ch <= '\u9fff')) sb.Append(ch);
        }
        return sb.ToString();
    }

    private static string BuildMappingSetKey(BidAgentCostItemDraftDto item)
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var no in item.BoqItemNos ?? new List<string>())
            if (!string.IsNullOrWhiteSpace(no)) keys.Add("N:" + no.Trim());
        foreach (var code in item.BoqRefItemCodes ?? new List<string>())
            if (!string.IsNullOrWhiteSpace(code)) keys.Add("C:" + code.Trim());
        foreach (var sourceKey in item.BoqSourceItemKeys ?? new List<string>())
            if (!string.IsNullOrWhiteSpace(sourceKey)) keys.Add("K:" + sourceKey.Trim());
        return string.Join("|", keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
    }

    private static void DeduplicateExactCostAnalysisItems(BidAgentCostAnalysisDraftDto costAnalysis)
    {
        costAnalysis.Items ??= new List<BidAgentCostItemDraftDto>();
        if (costAnalysis.Items.Count < 2) return;

        var kept = new List<BidAgentCostItemDraftDto>(costAnalysis.Items.Count);
        var byKey = new Dictionary<string, BidAgentCostItemDraftDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in costAnalysis.Items)
        {
            var mappingKey = BuildMappingSetKey(item);
            if (string.IsNullOrWhiteSpace(mappingKey))
            {
                kept.Add(item);
                continue;
            }

            var key = $"{NormalizeValidationText(item.ItemName)}::{NormalizeValidationText(item.Unit)}::{mappingKey}";
            if (!byKey.TryGetValue(key, out var existing))
            {
                byKey[key] = item;
                kept.Add(item);
                continue;
            }

            // Preserve useful metadata from the duplicate row without double-counting the BOQ mapping.
            existing.Specification ??= item.Specification;
            existing.Category ??= item.Category;
            existing.SourceReference ??= item.SourceReference;
            existing.Notes = string.Join("；", new[] { existing.Notes, item.Notes }
                .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase));
            existing.UnitPrice ??= item.UnitPrice;
            existing.EstimatedAmount ??= item.EstimatedAmount;
        }
        costAnalysis.Items = kept;
    }

    private static bool IsEligibleBoqForCoverage(BidAgentBoqItemDraftDto row)
    {
        if (string.IsNullOrWhiteSpace(row.ItemName)) return false;
        var kind = (row.ItemKind ?? string.Empty).Trim().ToLowerInvariant();
        return kind is not "mainitem" and not "subtotal" and not "formula";
    }

    private static BidAgentValidationSummaryViewModel ValidateCostAnalysis(BidAgentCostAnalysisDraftDto costAnalysis)
    {
        var result = new BidAgentValidationSummaryViewModel();
        var items = costAnalysis.Items ?? new List<BidAgentCostItemDraftDto>();
        var boq = costAnalysis.BoqItems ?? new List<BidAgentBoqItemDraftDto>();
        result.CostItemCount = items.Count;
        result.BoqItemCount = boq.Count;
        result.EligibleBoqItemCount = boq.Count(IsEligibleBoqForCoverage);
        result.CostCategoryCount = items
            .Select(x => x.Category?.Trim())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();

        var owners = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);
        var mappedBoqKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var duplicateCostKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenCostKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string BoqKey(BidAgentBoqItemDraftDto row)
            => !string.IsNullOrWhiteSpace(row.ItemNo) ? "N:" + row.ItemNo.Trim()
             : !string.IsNullOrWhiteSpace(row.SourceItemKey) ? "K:" + row.SourceItemKey.Trim()
             : !string.IsNullOrWhiteSpace(row.RefItemCode) ? "C:" + row.RefItemCode.Trim()
             : $"X:{NormalizeValidationText(row.ItemName)}:{NormalizeValidationText(row.Unit)}:{row.Quantity}";

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var mappingSet = BuildMappingSetKey(item);
            var exactKey = $"{NormalizeValidationText(item.ItemName)}::{NormalizeValidationText(item.Unit)}::{mappingSet}";
            if (!string.IsNullOrWhiteSpace(mappingSet) && !seenCostKeys.Add(exactKey)) duplicateCostKeys.Add(exactKey);

            var nos = new HashSet<string>(item.BoqItemNos ?? new(), StringComparer.OrdinalIgnoreCase);
            var sourceKeys = new HashSet<string>(item.BoqSourceItemKeys ?? new(), StringComparer.OrdinalIgnoreCase);
            var codes = new HashSet<string>(item.BoqRefItemCodes ?? new(), StringComparer.OrdinalIgnoreCase);
            var matched = ResolveMappedBoqRows(item, boq);

            foreach (var row in matched)
            {
                var k = BoqKey(row);
                mappedBoqKeys.Add(k);
                if (!owners.TryGetValue(k, out var set)) owners[k] = set = new HashSet<int>();
                set.Add(i);
            }

            var units = matched.Select(x => NormalizeValidationText(x.Unit)).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var quantities = matched.Where(x => x.Quantity.HasValue).Select(x => x.Quantity!.Value).ToList();
            if (quantities.Count > 0 && units.Count <= 1 && item.Quantity.HasValue)
            {
                var sum = quantities.Sum();
                if (Math.Abs(sum - item.Quantity.Value) > 0.0001m)
                {
                    result.QuantityMismatchCount++;
                    result.Warnings.Add($"成本項目「{item.ItemName}」數量 {item.Quantity:N4} 與 BOQ 加總 {sum:N4} 不一致。");
                }
            }
        }

        result.DuplicateCostItemCount = duplicateCostKeys.Count;
        result.DuplicateBoqMappingCount = owners.Count(x => x.Value.Count > 1);
        result.MappedBoqItemCount = mappedBoqKeys.Count;
        result.UnmappedBoqItemCount = Math.Max(0, result.EligibleBoqItemCount - result.MappedBoqItemCount);
        result.CoveragePercent = result.EligibleBoqItemCount == 0 ? 100m
            : decimal.Round(result.MappedBoqItemCount * 100m / result.EligibleBoqItemCount, 2);

        if (result.DuplicateCostItemCount > 0)
            result.Warnings.Add($"仍有 {result.DuplicateCostItemCount} 組完全重複成本項目。 ");
        if (result.DuplicateBoqMappingCount > 0)
            result.Warnings.Add($"有 {result.DuplicateBoqMappingCount} 筆 BOQ 同時被多個成本項目引用，請確認是否為刻意分攤。 ");
        if (result.UnmappedBoqItemCount > 0)
            result.Warnings.Add($"仍有 {result.UnmappedBoqItemCount:N0} 筆應納入成本分析的 BOQ 未有明確去向；成本分析不得視為完整。");
        return result;
    }



    private (decimal InputPer1MUsd, decimal OutputPer1MUsd)? ResolveGeminiStandardPricing(string model)
    {
        if (model.Contains("gemini-3.5-flash", StringComparison.OrdinalIgnoreCase))
        {
            var input = _configuration.GetValue<decimal?>("AiPricing:Gemini35FlashInputPer1MUsd") ?? 1.50m;
            var output = _configuration.GetValue<decimal?>("AiPricing:Gemini35FlashOutputPer1MUsd") ?? 9.00m;
            return (input, output);
        }

        if (model.Contains("gemini-3.1-flash-lite", StringComparison.OrdinalIgnoreCase))
        {
            var input = _configuration.GetValue<decimal?>("AiPricing:Gemini31FlashLiteInputPer1MUsd") ?? 0.25m;
            var output = _configuration.GetValue<decimal?>("AiPricing:Gemini31FlashLiteOutputPer1MUsd") ?? 1.50m;
            return (input, output);
        }

        var genericInput = _configuration.GetValue<decimal?>("AiPricing:GeminiInputPer1MUsd");
        var genericOutput = _configuration.GetValue<decimal?>("AiPricing:GeminiOutputPer1MUsd");
        return genericInput.HasValue && genericOutput.HasValue ? (genericInput.Value, genericOutput.Value) : null;
    }

    private async Task<BidAgentGeminiValidationViewModel> VerifyCostAnalysisWithGeminiAsync(
        BidAgentDraftDto bid,
        BidAgentCostAnalysisDraftDto costAnalysis,
        BidAgentValidationSummaryViewModel systemValidation,
        Guid workspaceId,
        decimal twdRate,
        CancellationToken cancellationToken)
    {
        var enabled = _configuration.GetValue("Gemini:Enabled", true);
        var result = new BidAgentGeminiValidationViewModel { Enabled = enabled };
        if (!enabled) return result;

        var apiKey = await ResolveGeminiApiKey();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            result.ErrorMessage = "Gemini API Key 尚未設定；已略過第二模型驗算。";
            return result;
        }

        var model = _configuration["Gemini:BidCostValidationModel"] ?? _configuration["Gemini:Model"] ?? "gemini-3.5-flash";
        result.Model = model;
        var unmappedSample = (costAnalysis.BoqItems ?? new())
            .Where(IsEligibleBoqForCoverage)
            .Where(row => !(costAnalysis.Items ?? new()).Any(item =>
                (!string.IsNullOrWhiteSpace(row.ItemNo) && (item.BoqItemNos ?? new()).Contains(row.ItemNo, StringComparer.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(row.SourceItemKey) && (item.BoqSourceItemKeys ?? new()).Contains(row.SourceItemKey, StringComparer.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(row.RefItemCode) && (item.BoqRefItemCodes ?? new()).Contains(row.RefItemCode, StringComparer.OrdinalIgnoreCase))))
            .Take(120)
            .Select(x => new { x.ItemNo, x.RefItemCode, x.ItemName, x.Unit, x.Quantity, x.ItemKind })
            .ToList();

        var compact = new
        {
            project = new { bid.BidNo, bid.BidName, bid.ProjectNameCN, bid.BidAmount },
            systemValidation,
            costItems = (costAnalysis.Items ?? new()).Take(120).Select((x, i) => new
            {
                index = i + 1, x.ItemName, x.Unit, x.Quantity, x.Category,
                boqItemNos = (x.BoqItemNos ?? new()).Take(80),
                boqSourceItemKeys = (x.BoqSourceItemKeys ?? new()).Take(80),
                boqRefItemCodes = (x.BoqRefItemCodes ?? new()).Take(80)
            }),
            unmappedBoqSample = unmappedSample
        };

        var prompt = """
你是工程投標成本分析的第二模型驗算器。DeepSeek 已完成主分析，系統也已先做 deterministic 驗算。
你的工作只做交叉驗證，不得改資料、不得估價格。
請檢查：
1. 是否仍有語意上重複的成本項目（名稱略不同但其實同一工項）。
2. 是否有不合理的 BOQ 重複歸類或不同規格被誤合併。
3. 所有應納入成本分析的 BOQ 是否都有明確成本分類；未分類／未 Mapping 是否仍包含重要成本。工程成本分類不等於分包策略，不要提出分包商或包件切法。
4. Unit 與數量邏輯是否合理。
5. 回傳 JSON：riskLevel(LOW/MEDIUM/HIGH)、summary、warnings(string[])、recommendations(string[])。
不要輸出 Markdown，不要重算或改寫成本項目，只指出風險與建議。

資料：
""" + JsonSerializer.Serialize(compact);

        var body = new
        {
            contents = new[] { new { role = "user", parts = new[] { new { text = prompt } } } },
            generationConfig = new { temperature = 0.1, responseMimeType = "application/json" }
        };

        var started = Stopwatch.StartNew();
        long inputTokens = 0, outputTokens = 0, thinkingTokens = 0;
        int? httpStatus = null;
        string? error = null;
        try
        {
            string? raw = null;
            HttpResponseMessage? finalResponse = null;
            var candidates = new[] { model, "gemini-3.5-flash", "gemini-3.1-flash-lite" }
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            foreach (var candidate in candidates)
            {
                var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(candidate)}:generateContent?key={Uri.EscapeDataString(apiKey)}";
                using var request = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
                };
                var response = await GeminiClient.SendAsync(request, cancellationToken);
                var responseRaw = await response.Content.ReadAsStringAsync(cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    finalResponse = response;
                    raw = responseRaw;
                    model = candidate;
                    result.Model = candidate;
                    break;
                }
                httpStatus = (int)response.StatusCode;
                // 新建立的 Gemini 專案可能無法使用舊 2.5 型號；404 時自動改用目前 GA / Lite。
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    response.Dispose();
                    continue;
                }
                response.Dispose();
                throw new InvalidOperationException($"Gemini 驗算失敗（HTTP {httpStatus}）：{BuildDiagnosticPreview(responseRaw, 1200)}");
            }
            if (finalResponse == null || raw == null)
                throw new InvalidOperationException($"Gemini 驗算失敗（HTTP {httpStatus ?? 404}）：設定模型無法使用，請至 API Lab 確認可用 Model。");
            using (finalResponse)
            {
                using var doc = JsonDocument.Parse(raw);
                var root = doc.RootElement;
            if (root.TryGetProperty("usageMetadata", out var usage))
            {
                if (usage.TryGetProperty("promptTokenCount", out var p)) inputTokens = p.GetInt64();
                if (usage.TryGetProperty("candidatesTokenCount", out var c)) outputTokens = c.GetInt64();
                if (usage.TryGetProperty("thoughtsTokenCount", out var t)) thinkingTokens = t.GetInt64();
            }
            var text = root.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString() ?? "{}";
            using var parsed = JsonDocument.Parse(StripCodeFence(text));
            var pr = parsed.RootElement;
            result.RiskLevel = pr.TryGetProperty("riskLevel", out var risk) ? risk.GetString() : null;
            result.Summary = pr.TryGetProperty("summary", out var summary) ? summary.GetString() : null;
            if (pr.TryGetProperty("warnings", out var warnings) && warnings.ValueKind == JsonValueKind.Array)
                result.Warnings = warnings.EnumerateArray().Select(x => x.GetString()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).Take(30).ToList();
            if (pr.TryGetProperty("recommendations", out var recommendations) && recommendations.ValueKind == JsonValueKind.Array)
                result.Recommendations = recommendations.EnumerateArray().Select(x => x.GetString()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).Take(30).ToList();
                result.Success = true;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            error = ex.Message;
            result.ErrorMessage = ex.Message;
            _logger.LogWarning(ex, "Gemini bid cost validation failed; main Bid Agent result will be kept. WorkspaceId={WorkspaceId}", workspaceId);
        }
        finally
        {
            started.Stop();
            result.InputTokens = inputTokens;
            result.OutputTokens = outputTokens;
            result.ThinkingTokens = thinkingTokens;
            decimal? usd = null;
            var pricing = ResolveGeminiStandardPricing(model);
            if (pricing.HasValue)
            {
                var billableOutputTokens = outputTokens + thinkingTokens;
                usd = inputTokens * pricing.Value.InputPer1MUsd / 1_000_000m
                    + billableOutputTokens * pricing.Value.OutputPer1MUsd / 1_000_000m;
                usd = decimal.Round(usd.Value, 6, MidpointRounding.AwayFromZero);
            }
            result.EstimatedUsdCost = usd;
            result.EstimatedTwdCost = usd.HasValue ? decimal.Round(usd.Value * twdRate, 2, MidpointRounding.AwayFromZero) : null;
            try
            {
                // AiUsageLog.OutputTokens uses the billable Gemini output token count (visible output + thinking),
                // so TotalCostUsd / TotalCostTwd and TotalTokens remain aligned with Google's billing basis.
                await AiUsageLogWriter.WriteAsync(_db, User, "Gemini", model, "BID_AGENT_VALIDATION", "CROSS_VALIDATE_COST_ANALYSIS",
                    inputTokens, outputTokens + thinkingTokens, 0, usd, twdRate, result.EstimatedTwdCost, started.ElapsedMilliseconds,
                    result.Success, entityType: "BID_AGENT_WORKSPACE", entityId: workspaceId.ToString(), workspaceId: workspaceId,
                    httpStatusCode: httpStatus, errorMessage: error, cancellationToken: cancellationToken);
            }
            catch (Exception logEx) { _logger.LogWarning(logEx, "Failed to write Gemini usage log."); }
        }
        return result;
    }


    private async Task<string?> ResolveRuntimeKeyAsync(string code)
    {
        var runtime=HttpContext.RequestServices.GetRequiredService<IAiProviderRuntimeResolver>();
        var p=await runtime.GetByCodeAsync(code,HttpContext.RequestAborted);
        var state=runtime.GetAvailabilityStatus(p);
        if(!state.Available)throw new InvalidOperationException(state.Reason);
        return runtime.ResolveApiKey(p!);
    }
    private Task<string?> ResolveDeepSeekApiKey() => ResolveRuntimeKeyAsync("DEEPSEEK");
    private Task<string?> ResolveGeminiApiKey() => ResolveRuntimeKeyAsync("GEMINI");

    private static void ApplyAdaptiveResearchFallback(BidAgentCostAnalysisDraftDto costAnalysis, string reason)
    {
        foreach (var item in costAnalysis.Items)
            ApplyAdaptiveResearchFallback(item, reason);
    }

    private static void ApplyAdaptiveResearchFallback(BidAgentCostItemDraftDto item, string reason)
    {
        if (string.IsNullOrWhiteSpace(item.SelectionType))
            item.SelectionType = GuessAdaptiveSelectionType(item);

        if (string.IsNullOrWhiteSpace(item.ComplianceStatus))
            item.ComplianceStatus = item.SelectionType is "PRODUCT" or "SOFTWARE_LICENSE"
                ? "UNKNOWN"
                : "NOT_APPLICABLE";

        if (string.IsNullOrWhiteSpace(item.Specification))
        {
            var basis = new[] { item.SourceReference, item.Notes }
                .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
            item.Specification = string.IsNullOrWhiteSpace(basis)
                ? $"依招標文件之「{item.ItemName ?? "未命名工項"}」需求確認；公開研究未取得足夠可驗證規格。"
                : basis!.Trim();
        }

        if (string.Equals(item.SelectionType, "FORMAL_QUOTE_REQUIRED", StringComparison.OrdinalIgnoreCase))
        {
            item.UnitPrice = null;
            item.EstimatedAmount = null;
        }

        var notes = new List<string>();
        if (!string.IsNullOrWhiteSpace(item.Notes)) notes.Add(item.Notes.Trim());
        if (!string.IsNullOrWhiteSpace(reason) && !notes.Any(x => x.Contains(reason, StringComparison.Ordinal)))
            notes.Add(reason);
        item.Notes = string.Join("；", notes.Distinct());
    }

    private static string GuessAdaptiveSelectionType(BidAgentCostItemDraftDto item)
    {
        var text = $"{item.Category} {item.ItemName}".ToUpperInvariant();

        if (text.Contains("軟體") || text.Contains("授權") || text.Contains("LICENSE") || text.Contains("SUBSCRIPTION") || text.Contains("雲端"))
            return "SOFTWARE_LICENSE";

        if (text.Contains("設備") || text.Contains("交換器") || text.Contains("路由器") || text.Contains("主機")
            || text.Contains("伺服器") || text.Contains("UPS") || text.Contains("機櫃") || text.Contains("防火牆")
            || text.Contains("SWITCH") || text.Contains("ROUTER") || text.Contains("SERVER"))
            return "PRODUCT";

        if (text.Contains("材料") || text.Contains("線材") || text.Contains("電纜") || text.Contains("管材")
            || text.Contains("鋼") || text.Contains("水泥") || text.Contains("CAT6") || text.Contains("光纖"))
            return "MATERIAL_RATE";

        if (text.Contains("施工") || text.Contains("安裝") || text.Contains("汰換") || text.Contains("配線")
            || text.Contains("工程") || text.Contains("吊裝"))
            return "CONSTRUCTION_RATE";

        if (text.Contains("人力") || text.Contains("工程師") || text.Contains("技師") || text.Contains("工日") || text.Contains("人月"))
            return "LABOR_RATE";

        if (text.Contains("服務") || text.Contains("維護") || text.Contains("保固") || text.Contains("顧問")
            || text.Contains("設計") || text.Contains("教育") || text.Contains("訓練") || text.Contains("檢測"))
            return "SERVICE_RATE";

        return "FORMAL_QUOTE_REQUIRED";
    }

    private static string BuildAdaptiveResearchSourceContext(string? sourceText, IReadOnlyList<string?> itemNames)
    {
        if (string.IsNullOrWhiteSpace(sourceText)) return string.Empty;

        var text = Regex.Replace(sourceText, @"[ \t]+", " ");
        const int maxTotalChars = 40000;
        const int radius = 1800;
        var ranges = new List<(int Start, int End)>();

        foreach (var rawName in itemNames.Where(x => !string.IsNullOrWhiteSpace(x)).Take(60))
        {
            var name = rawName!.Trim();
            var keywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { name };

            foreach (var token in Regex.Split(name, @"[\s、，,／/（）()\-\[\]：:]+")
                         .Where(x => x.Length >= 2)
                         .OrderByDescending(x => x.Length)
                         .Take(5))
                keywords.Add(token);

            foreach (var keyword in keywords)
            {
                var startSearch = 0;
                var hitCount = 0;
                while (startSearch < text.Length && hitCount < 3)
                {
                    var hit = text.IndexOf(keyword, startSearch, StringComparison.OrdinalIgnoreCase);
                    if (hit < 0) break;
                    ranges.Add((Math.Max(0, hit - radius), Math.Min(text.Length, hit + keyword.Length + radius)));
                    startSearch = hit + keyword.Length;
                    hitCount++;
                }
            }
        }

        // General conditions often live at the beginning/end of tender documents.
        ranges.Add((0, Math.Min(text.Length, 8000)));
        if (text.Length > 8000)
            ranges.Add((Math.Max(0, text.Length - 8000), text.Length));

        var merged = ranges
            .OrderBy(x => x.Start)
            .Aggregate(new List<(int Start, int End)>(), (acc, current) =>
            {
                if (acc.Count == 0 || current.Start > acc[^1].End + 200)
                {
                    acc.Add(current);
                }
                else
                {
                    var last = acc[^1];
                    acc[^1] = (last.Start, Math.Max(last.End, current.End));
                }
                return acc;
            });

        var sb = new StringBuilder();
        foreach (var (start, end) in merged)
        {
            if (sb.Length >= maxTotalChars) break;
            var len = Math.Min(end - start, maxTotalChars - sb.Length);
            if (len <= 0) break;
            sb.AppendLine(text.Substring(start, len));
            sb.AppendLine();
        }

        return sb.ToString().Trim();
    }

    private static string ExtractResponsesSourceHints(JsonElement root)
    {
        var hints = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Visit(JsonElement element)
        {
            if (hints.Count >= 20) return;

            if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var child in element.EnumerateArray())
                {
                    Visit(child);
                    if (hints.Count >= 20) break;
                }
                return;
            }

            if (element.ValueKind != JsonValueKind.Object) return;

            string? title = null;
            string? url = null;

            foreach (var property in element.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.String) continue;
                var value = property.Value.GetString()?.Trim();
                if (string.IsNullOrWhiteSpace(value)) continue;

                if (property.Name.Equals("title", StringComparison.OrdinalIgnoreCase)
                    || property.Name.Equals("name", StringComparison.OrdinalIgnoreCase)
                    || property.Name.Equals("source_name", StringComparison.OrdinalIgnoreCase))
                    title ??= value;

                if ((property.Name.Equals("url", StringComparison.OrdinalIgnoreCase)
                     || property.Name.Equals("source_url", StringComparison.OrdinalIgnoreCase)
                     || property.Name.Equals("link", StringComparison.OrdinalIgnoreCase))
                    && Uri.TryCreate(value, UriKind.Absolute, out var uri)
                    && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                    url ??= uri.AbsoluteUri;
            }

            if (!string.IsNullOrWhiteSpace(url) && seen.Add(url))
                hints.Add(string.IsNullOrWhiteSpace(title) ? $"- {url}" : $"- {title} | {url}");

            foreach (var property in element.EnumerateObject())
            {
                if (property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                {
                    Visit(property.Value);
                    if (hints.Count >= 20) break;
                }
            }
        }

        Visit(root);
        return string.Join("\\n", hints);
    }

    private static string? ExtractResponsesOutputText(JsonElement root)
    {
        // Responses-compatible top-level convenience field.
        if (root.TryGetProperty("output_text", out var topOutputText))
        {
            if (topOutputText.ValueKind == JsonValueKind.String)
            {
                var value = topOutputText.GetString();
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }
            else if (topOutputText.ValueKind == JsonValueKind.Array)
            {
                var joined = string.Join("\n", topOutputText.EnumerateArray()
                    .Where(x => x.ValueKind == JsonValueKind.String)
                    .Select(x => x.GetString())
                    .Where(x => !string.IsNullOrWhiteSpace(x)));
                if (!string.IsNullOrWhiteSpace(joined)) return joined;
            }
        }

        if (!root.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Array)
            return null;

        foreach (var item in output.EnumerateArray())
        {
            if (!item.TryGetProperty("content", out var content)) continue;

            if (content.ValueKind == JsonValueKind.String)
            {
                var direct = content.GetString();
                if (!string.IsNullOrWhiteSpace(direct)) return direct;
                continue;
            }

            if (content.ValueKind != JsonValueKind.Array) continue;

            foreach (var part in content.EnumerateArray())
            {
                if (part.ValueKind == JsonValueKind.String)
                {
                    var direct = part.GetString();
                    if (!string.IsNullOrWhiteSpace(direct)) return direct;
                    continue;
                }

                if (part.ValueKind != JsonValueKind.Object) continue;

                if (part.TryGetProperty("text", out var text))
                {
                    if (text.ValueKind == JsonValueKind.String)
                    {
                        var value = text.GetString();
                        if (!string.IsNullOrWhiteSpace(value)) return value;
                    }
                    else if (text.ValueKind == JsonValueKind.Object
                        && text.TryGetProperty("value", out var nested)
                        && nested.ValueKind == JsonValueKind.String)
                    {
                        var value = nested.GetString();
                        if (!string.IsNullOrWhiteSpace(value)) return value;
                    }
                }

                if (part.TryGetProperty("output_text", out var partOutput)
                    && partOutput.ValueKind == JsonValueKind.String)
                {
                    var value = partOutput.GetString();
                    if (!string.IsNullOrWhiteSpace(value)) return value;
                }
            }
        }

        return null;
    }

    private async Task<BidAgentJsonRepairCall> RepairBidAgentJsonAsync(
        string apiKey,
        string model,
        string malformedJson,
        Guid workspaceId,
        decimal twdRate,
        CancellationToken cancellationToken)
    {
        var repairPrompt = $$"""
        修復下列被截斷或格式錯誤的 JSON。這不是重新分析原始文件，禁止新增、猜測或改寫沒有出現在輸入 JSON 中的事實。
        只回傳一個合法 JSON object，不要 Markdown、不要說明。
        必須保留既有 bid / costAnalysis schema 與可恢復的值；無法恢復的值回 null 或空陣列。
        為避免再次超過輸出限制：projectDescription 最多 500 個中文字；projectItemSummary 為工程項目摘要，最多 500 個中文字；costAnalysis.summary 最多 800 個中文字；costAnalysis.assumptions 最多 800 個中文字；missingInformation 最多 12 項；costAnalysis.items 最多 40 項；每個 specification 最多 300 個中文字、sourceReference 最多 150 字、notes 最多 200 字。若原內容超過限制，保留最重要且可辨識的資訊即可。

        待修復 JSON：
        {{malformedJson}}
        """;

        var repairSw = Stopwatch.StartNew();
        var repairBody = JsonSerializer.Serialize(new
        {
            model,
            messages = new object[]
            {
                new { role = "system", content = "你是嚴格的 JSON 修復器。只能修復語法與截斷，不得重新分析、不得推測新資料。" },
                new { role = "user", content = repairPrompt }
            },
            response_format = new { type = "json_object" },
            temperature = 0.0,
            max_tokens = 12000
        });

        using var repairRequest = new HttpRequestMessage(HttpMethod.Post, "chat/completions");
        repairRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        repairRequest.Content = new StringContent(repairBody, Encoding.UTF8, "application/json");
        using var repairResponse = await DeepSeekClient.SendAsync(repairRequest, cancellationToken);
        var repairResponseText = await repairResponse.Content.ReadAsStringAsync(cancellationToken);
        repairSw.Stop();

        if (!repairResponse.IsSuccessStatusCode)
        {
            _logger.LogWarning("Bid Agent JSON repair failed {Status}: {Body}", (int)repairResponse.StatusCode, repairResponseText);
            throw new InvalidOperationException($"DeepSeek JSON 修復失敗（HTTP {(int)repairResponse.StatusCode}）。");
        }

        using var repairRoot = JsonDocument.Parse(repairResponseText);
        var repairUsage = repairRoot.RootElement.TryGetProperty("usage", out var repairUsageElement) ? repairUsageElement : default;
        var repairInputTokens = GetLong(repairUsage, "prompt_tokens");
        var repairOutputTokens = GetLong(repairUsage, "completion_tokens");
        var repairCachedTokens = repairUsage.ValueKind == JsonValueKind.Object && repairUsage.TryGetProperty("prompt_cache_hit_tokens", out var repairCacheEl)
            ? repairCacheEl.GetInt64()
            : 0;
        var repairRequestId = repairResponse.Headers.TryGetValues("x-request-id", out var repairRequestIds) ? repairRequestIds.FirstOrDefault() : null;
        var repairUsd = EstimateDeepSeekCostUsd(model, repairInputTokens, repairCachedTokens, repairOutputTokens, DateTimeOffset.UtcNow);
        decimal? repairTwd = repairUsd.HasValue ? decimal.Round(repairUsd.Value * twdRate, 2, MidpointRounding.AwayFromZero) : null;

        await AiUsageLogWriter.WriteAsync(_db, User, "DeepSeek", model, "BID_AGENT_JSON_REPAIR", "備標 Agent JSON 自動修復",
            repairInputTokens, repairOutputTokens, repairCachedTokens, repairUsd, twdRate, repairTwd, repairSw.ElapsedMilliseconds, true,
            entityType: "BID_AGENT_WORKSPACE", entityId: workspaceId.ToString(), workspaceId: workspaceId,
            httpStatusCode: (int)repairResponse.StatusCode, requestId: repairRequestId,
            cancellationToken: cancellationToken);

        var repairChoice = repairRoot.RootElement.GetProperty("choices")[0];
        var repairFinishReason = GetFinishReason(repairChoice);
        if (string.Equals(repairFinishReason, "length", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("DeepSeek JSON 修復結果再次因輸出 Token 上限被截斷；系統已使用 Retrieval 縮小輸入範圍，請查看 Agent Error Diagnostics 的 Retrieval / Token 診斷。");

        var repairedOutput = repairChoice.GetProperty("message").GetProperty("content").GetString();
        if (string.IsNullOrWhiteSpace(repairedOutput))
            throw new InvalidOperationException("DeepSeek JSON 修復未回傳可用內容。");

        return new BidAgentJsonRepairCall(repairedOutput, repairInputTokens, repairOutputTokens, repairCachedTokens, repairSw.ElapsedMilliseconds, (int)repairResponse.StatusCode, repairRequestId);
    }

    private async Task<BidAgentRetryCall?> RetryMissingBidFieldsAsync(
        string apiKey,
        string model,
        object originalUserContent,
        string originalAssistantOutput,
        BidAgentDraftDto currentBid,
        IReadOnlyList<BidField> missingFields,
        int retryNo,
        Guid workspaceId,
        decimal twdRate,
        CancellationToken cancellationToken)
    {
        if (missingFields.Count == 0) return null;

        var retryPrompt = BuildMissingFieldRetryPrompt(currentBid, missingFields, retryNo);
        var retrySw = Stopwatch.StartNew();
        var retryBody = JsonSerializer.Serialize(new
        {
            model,
            messages = new object[]
            {
                new { role = "system", content = StrictExtractionSystemPrompt },
                // 保留第一輪完全相同的 prompt / 文件內容作前綴，讓 DeepSeek prompt cache 可命中；
                // 再針對缺欄補查，避免整包重新自由生成。
                new { role = "user", content = originalUserContent },
                new { role = "assistant", content = originalAssistantOutput },
                new { role = "user", content = retryPrompt }
            },
            response_format = new { type = "json_object" },
            temperature = 0.0,
            max_tokens = 5000
        });

        using var retryRequest = new HttpRequestMessage(HttpMethod.Post, "chat/completions");
        retryRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        retryRequest.Content = new StringContent(retryBody, Encoding.UTF8, "application/json");
        using var retryResponse = await DeepSeekClient.SendAsync(retryRequest, cancellationToken);
        var retryResponseText = await retryResponse.Content.ReadAsStringAsync(cancellationToken);
        retrySw.Stop();

        if (!retryResponse.IsSuccessStatusCode)
        {
            _logger.LogWarning("Bid Agent missing-field retry #{RetryNo} failed {Status}: {Body}", retryNo, (int)retryResponse.StatusCode, retryResponseText);
            return null;
        }

        using var retryRoot = JsonDocument.Parse(retryResponseText);
        var retryUsage = retryRoot.RootElement.TryGetProperty("usage", out var retryUsageElement) ? retryUsageElement : default;
        var retryInputTokens = GetLong(retryUsage, "prompt_tokens");
        var retryOutputTokens = GetLong(retryUsage, "completion_tokens");
        var retryCachedTokens = retryUsage.ValueKind == JsonValueKind.Object && retryUsage.TryGetProperty("prompt_cache_hit_tokens", out var retryCacheEl)
            ? retryCacheEl.GetInt64()
            : 0;
        var retryRequestId = retryResponse.Headers.TryGetValues("x-request-id", out var retryRequestIds) ? retryRequestIds.FirstOrDefault() : null;
        var retryUsd = EstimateDeepSeekCostUsd(model, retryInputTokens, retryCachedTokens, retryOutputTokens, DateTimeOffset.UtcNow);
        decimal? retryTwd = retryUsd.HasValue ? decimal.Round(retryUsd.Value * twdRate, 2, MidpointRounding.AwayFromZero) : null;

        // 308：每一輪補查只要 DeepSeek 成功回傳，就立即記錄該輪 Token / 費用；即使後續 JSON 解析失敗也保留成本。
        await AiUsageLogWriter.WriteAsync(_db, User, "DeepSeek", model, "BID_AGENT_MISSING_FIELD_RETRY", $"備標 Agent 缺欄補查 #{retryNo}",
            retryInputTokens, retryOutputTokens, retryCachedTokens, retryUsd, twdRate, retryTwd, retrySw.ElapsedMilliseconds, true,
            entityType: "BID_AGENT_WORKSPACE", entityId: workspaceId.ToString(), workspaceId: workspaceId,
            httpStatusCode: (int)retryResponse.StatusCode, requestId: retryRequestId,
            cancellationToken: cancellationToken);

        var retryChoice = retryRoot.RootElement.GetProperty("choices")[0];
        var retryFinishReason = GetFinishReason(retryChoice);
        var retryOutput = retryChoice.GetProperty("message").GetProperty("content").GetString();
        if (string.IsNullOrWhiteSpace(retryOutput)) return null;

        BidAgentJsonRepairCall? retryRepair = null;
        BidAgentAnalysisEnvelope? retryEnvelope = null;
        if (!string.Equals(retryFinishReason, "length", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                retryEnvelope = JsonSerializer.Deserialize<BidAgentAnalysisEnvelope>(StripCodeFence(retryOutput), new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "Bid Agent missing-field retry #{RetryNo} returned invalid JSON; attempting repair", retryNo);
            }
        }

        if (string.Equals(retryFinishReason, "length", StringComparison.OrdinalIgnoreCase) || retryEnvelope == null)
        {
            retryRepair = await RepairBidAgentJsonAsync(apiKey, model, retryOutput, workspaceId, twdRate, cancellationToken);
            retryEnvelope = JsonSerializer.Deserialize<BidAgentAnalysisEnvelope>(StripCodeFence(retryRepair.Output), new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
        }
        if (retryEnvelope == null) return null;

        return new BidAgentRetryCall(
            retryEnvelope.Bid,
            retryInputTokens + (retryRepair?.InputTokens ?? 0),
            retryOutputTokens + (retryRepair?.OutputTokens ?? 0),
            retryCachedTokens + (retryRepair?.CachedInputTokens ?? 0),
            retrySw.ElapsedMilliseconds + (retryRepair?.DurationMilliseconds ?? 0),
            (int)retryResponse.StatusCode,
            retryRequestId);
    }

    private static string BuildMissingFieldRetryPrompt(
        BidAgentDraftDto currentBid,
        IReadOnlyList<BidField> missingFields,
        int retryNo)
    {
        var missing = string.Join("\n", missingFields.Select(x => $"- {x.Key}：{x.Label}"));
        var confirmedJson = JsonSerializer.Serialize(currentBid, new JsonSerializerOptions { WriteIndented = false });
        return $$"""
        這是第 {{retryNo}} 次「缺欄補查」。第一輪已有部分結果，但以下必查欄位仍為 null／空白：
        {{missing}}

        請重新逐頁／逐段檢查原始文件，只補查上述缺欄。案件類型為 {{currentBid.CaseType ?? "OTHER"}}；請依案件類型找資料，不得因為不是政府標案就硬找案號、開標日或招標機關。
        - 政府採購：優先檢查 TKN、招標公告、投標須知、契約與需求規範。
        - 民間工程：優先檢查工程名稱、客戶/發包單位、施工/履約地點、工作範圍、報價/投標期限。
        - 設備採購：優先檢查設備名稱、品牌/同等品、型號、規格、數量、保固、交貨/安裝地點與交期。
        - 材料採購：優先檢查材料名稱、材質、規格/尺寸、數量、單位、交貨地點與交期。
        - 維修/顧問/一般詢價：優先檢查服務內容、範圍、數量/工時、客戶與期限。
        - 民國日期必須轉成西元，例如 115 年 = 2026 年。

        已確認的非空值如下，不得改寫或清空：
        {{confirmedJson}}

        你必須回傳完整固定 bid schema；每一個 key 都必須存在，找不到仍回 null。不得輸出 Markdown，不得猜測：
        {
          "bid": {
            "caseType": null,
            "bidNo": null,
            "bidName": null,
            "projectNameCN": null,
            "projectDescription": null,
            "tenderAgency": null,
            "ownerName": null,
            "customerName": null,
            "bidDate": null,
            "bidDueDate": null,
            "bidOpeningDate": null,
            "bidAmount": null,
            "country": null,
            "city": null,
            "district": null,
            "address": null,
            "latitude": null,
            "longitude": null,
            "projectItemSummary": null,
            "confidence": {}
          }
        }
        """;
    }

    private static BidCaseProfile ResolveCaseProfile(BidAgentDraftDto bid, string extractedText)
    {
        var code = NormalizeCaseType(bid.CaseType, extractedText);
        bid.CaseType = code;
        return BidCaseProfiles.TryGetValue(code, out var profile) ? profile : BidCaseProfiles[BidAgentCaseTypes.Other];
    }

    private static string NormalizeCaseType(string? value, string extractedText)
    {
        var normalized = (value ?? string.Empty).Trim().ToUpperInvariant();
        if (BidCaseProfiles.ContainsKey(normalized)) return normalized;

        var text = extractedText ?? string.Empty;
        var isGovernment = Regex.IsMatch(text, @"政府電子採購網|招標機關|採購案號|機關名稱|投標須知|政府採購法", RegexOptions.IgnoreCase);
        if (isGovernment)
        {
            if (Regex.IsMatch(text, @"工程採購|工程類|施工|營造|土木|機電工程", RegexOptions.IgnoreCase)) return BidAgentCaseTypes.GovernmentConstruction;
            if (Regex.IsMatch(text, @"財物採購|設備|器材|材料|貨品", RegexOptions.IgnoreCase)) return BidAgentCaseTypes.GovernmentGoods;
            return BidAgentCaseTypes.GovernmentServices;
        }
        if (Regex.IsMatch(text, @"材料|鋼板|鋼筋|水泥|管材|線材|板材|五金|耗材", RegexOptions.IgnoreCase)) return BidAgentCaseTypes.MaterialProcurement;
        if (Regex.IsMatch(text, @"設備|機台|主機|交換器|伺服器|儀器|機器", RegexOptions.IgnoreCase)) return BidAgentCaseTypes.EquipmentProcurement;
        if (Regex.IsMatch(text, @"維修|保養|維護|修繕", RegexOptions.IgnoreCase)) return BidAgentCaseTypes.MaintenanceService;
        if (Regex.IsMatch(text, @"顧問|設計服務|技術服務|規劃服務", RegexOptions.IgnoreCase)) return BidAgentCaseTypes.ConsultingService;
        if (Regex.IsMatch(text, @"工程|施工|承攬", RegexOptions.IgnoreCase)) return BidAgentCaseTypes.PrivateConstruction;
        if (Regex.IsMatch(text, @"詢價|報價|RFQ|邀標", RegexOptions.IgnoreCase)) return BidAgentCaseTypes.GeneralRfq;
        return BidAgentCaseTypes.Other;
    }

    private static List<BidField> GetMissingRequiredBidFields(BidAgentDraftDto bid, BidCaseProfile profile)
        => profile.CriticalFields.Where(x => !HasBidField(bid, x.Key)).ToList();

    private static int CountCompletedFields(BidAgentDraftDto bid, IEnumerable<BidField> fields)
        => fields.Count(x => HasBidField(bid, x.Key));

    private static bool HasBidField(BidAgentDraftDto bid, string key)
        => key switch
        {
            "bidNo" => !string.IsNullOrWhiteSpace(bid.BidNo),
            "bidName" => !string.IsNullOrWhiteSpace(bid.BidName) || !string.IsNullOrWhiteSpace(bid.ProjectNameCN),
            "tenderAgency" => !string.IsNullOrWhiteSpace(bid.TenderAgency),
            "bidDueDate" => bid.BidDueDate.HasValue,
            "bidOpeningDate" => bid.BidOpeningDate.HasValue,
            "bidAmount" => bid.BidAmount.HasValue && bid.BidAmount.Value > 0,
            "address" => !string.IsNullOrWhiteSpace(bid.Address),
            "projectItemSummary" => !string.IsNullOrWhiteSpace(bid.ProjectItemSummary),
            "customerName" => !string.IsNullOrWhiteSpace(bid.CustomerName),
            _ => true
        };

    private static void NormalizeBidNames(BidAgentDraftDto bid)
    {
        if (string.IsNullOrWhiteSpace(bid.BidName) && !string.IsNullOrWhiteSpace(bid.ProjectNameCN)) bid.BidName = bid.ProjectNameCN;
        if (string.IsNullOrWhiteSpace(bid.ProjectNameCN) && !string.IsNullOrWhiteSpace(bid.BidName)) bid.ProjectNameCN = bid.BidName;
        bid.Country ??= "台灣";
    }

    private static void MergeMissingBidFields(BidAgentDraftDto target, BidAgentDraftDto source)
    {
        target.CaseType ??= NullIfWhiteSpace(source.CaseType);
        target.BidNo ??= NullIfWhiteSpace(source.BidNo);
        target.BidName ??= NullIfWhiteSpace(source.BidName);
        target.ProjectNameCN ??= NullIfWhiteSpace(source.ProjectNameCN);
        target.ProjectDescription ??= NullIfWhiteSpace(source.ProjectDescription);
        target.TenderAgency ??= NullIfWhiteSpace(source.TenderAgency);
        target.OwnerName ??= NullIfWhiteSpace(source.OwnerName);
        target.CustomerName ??= NullIfWhiteSpace(source.CustomerName);
        target.BidDate ??= source.BidDate;
        target.BidDueDate ??= source.BidDueDate;
        target.BidOpeningDate ??= source.BidOpeningDate;
        target.BidAmount ??= source.BidAmount;
        target.Country ??= NullIfWhiteSpace(source.Country);
        target.City ??= NullIfWhiteSpace(source.City);
        target.District ??= NullIfWhiteSpace(source.District);
        target.Address ??= NullIfWhiteSpace(source.Address);
        target.Latitude ??= source.Latitude;
        target.Longitude ??= source.Longitude;
        target.ProjectItemSummary ??= NullIfWhiteSpace(source.ProjectItemSummary);
        foreach (var item in source.Confidence ?? new Dictionary<string, decimal?>())
        {
            if (!target.Confidence.ContainsKey(item.Key) || !target.Confidence[item.Key].HasValue)
                target.Confidence[item.Key] = item.Value;
        }
    }

    private static string? NullIfWhiteSpace(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static async Task<AgentFilePreparationResult> PrepareAgentFilesAsync(IReadOnlyList<IFormFile> uploads, string tempRoot, CancellationToken cancellationToken)
    {
        const int maxFiles = 20_000;
        const long maxExpandedBytes = 10L * 1024 * 1024 * 1024;
        const long maxSingleExpandedFileBytes = 2L * 1024 * 1024 * 1024;
        const int maxArchiveDepth = 5;
        var preparation = new AgentFilePreparationResult
        {
            OriginalUploadBytes = uploads.Sum(x => x.Length)
        };
        long expandedBytes = 0;
        var sequence = 0;
        var scannedFiles = 0;
        var archiveExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".zip", ".rar", ".7z" };

        static string NormalizeEntryPath(string path)
        {
            var normalized = (path ?? string.Empty).Replace('\\', '/').TrimStart('/');
            if (string.IsNullOrWhiteSpace(normalized) || normalized.Split('/').Any(part => part == ".."))
                throw new InvalidDataException($"壓縮檔包含不安全的路徑：{path}");
            return normalized;
        }

        async Task AddFileAsync(string sourceName, Stream source, long declaredLength, int archiveDepth)
        {
            cancellationToken.ThrowIfCancellationRequested();
            scannedFiles++;
            preparation.ManifestFileCount++;
            if (scannedFiles > maxFiles) throw new InvalidDataException($"壓縮檔展開後檔案數不可超過 {maxFiles:N0} 個。");
            if (declaredLength > maxSingleExpandedFileBytes) throw new InvalidDataException($"單一解壓檔案不可超過 2 GB：{sourceName}");
            if (declaredLength >= 0 && expandedBytes + declaredLength > maxExpandedBytes)
                throw new InvalidDataException("壓縮檔解壓後與一般檔案合計不可超過 10 GB。");

            var safeDisplayName = NormalizeEntryPath(sourceName);
            var ext = Path.GetExtension(safeDisplayName).ToLowerInvariant();
            var manifest = new BidAgentManifestItemViewModel
            {
                Path = safeDisplayName,
                Extension = ext,
                SizeBytes = Math.Max(0, declaredLength),
                Status = "DISCOVERED"
            };
            preparation.Manifest.Add(manifest);

            if (!AllowedExtensions.Contains(ext))
            {
                preparation.SkippedFileCount++;
                manifest.Status = "SKIPPED_UNSUPPORTED";
                manifest.Note = "不在 Agent 可分析格式清單內";
                return;
            }

            preparation.SupportedFileCount++;
            var tempPath = Path.Combine(tempRoot, $"{++sequence:D6}{ext}");
            await using (var output = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1024 * 1024, useAsync: true))
                await source.CopyToAsync(output, cancellationToken);

            var actualLength = new FileInfo(tempPath).Length;
            manifest.SizeBytes = actualLength;
            if (actualLength > maxSingleExpandedFileBytes)
            {
                try { System.IO.File.Delete(tempPath); } catch { }
                throw new InvalidDataException($"單一解壓檔案不可超過 2 GB：{safeDisplayName}");
            }

            if (!archiveExtensions.Contains(ext))
            {
                if (expandedBytes + actualLength > maxExpandedBytes)
                {
                    try { System.IO.File.Delete(tempPath); } catch { }
                    throw new InvalidDataException("壓縮檔解壓後與一般檔案合計不可超過 10 GB。");
                }
                expandedBytes += actualLength;
                preparation.ExpandedBytes = expandedBytes;
                manifest.Status = "READY";
                preparation.Files.Add(new AgentInputFile(safeDisplayName, tempPath, actualLength));
                return;
            }

            preparation.ArchiveFileCount++;
            if (archiveDepth > 0) preparation.NestedArchiveCount++;
            manifest.Status = "ARCHIVE";

            if (archiveDepth >= maxArchiveDepth)
            {
                try { System.IO.File.Delete(tempPath); } catch { }
                manifest.Status = "ARCHIVE_DEPTH_LIMIT";
                throw new InvalidDataException($"ZIP / RAR / 7Z 巢狀層級不可超過 {maxArchiveDepth} 層：{safeDisplayName}");
            }

            try
            {
                using var archive = ArchiveFactory.OpenArchive(tempPath);
                preparation.ArchiveOpenedCount++;
                manifest.Status = "ARCHIVE_OPENED";
                foreach (var entry in archive.Entries.Where(x => !x.IsDirectory))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var normalized = NormalizeEntryPath(entry.Key ?? string.Empty);
                    var entrySize = (long)entry.Size;
                    if (entrySize > maxSingleExpandedFileBytes || expandedBytes + entrySize > maxExpandedBytes)
                        throw new InvalidDataException("壓縮檔解壓後與一般檔案合計不可超過 10 GB，或單一檔案超過 2 GB。");
                    var displayName = $"{safeDisplayName} > {normalized}";
                    await using var entryStream = entry.OpenEntryStream();
                    await AddFileAsync(displayName, entryStream, entrySize, archiveDepth + 1);
                }
            }
            catch (InvalidDataException) { throw; }
            catch (Exception ex)
            {
                manifest.Status = "ARCHIVE_FAILED";
                manifest.Note = ex.Message;
                preparation.Warnings.Add($"壓縮檔解壓失敗：{safeDisplayName}（{ex.Message}）");
                throw new InvalidDataException($"壓縮檔無法解壓（支援 ZIP / RAR / 7Z，密碼保護或損毀檔案無法處理）：{safeDisplayName}（{ex.Message}）", ex);
            }
            finally
            {
                try { System.IO.File.Delete(tempPath); } catch { }
            }
        }

        foreach (var upload in uploads)
        {
            await using var input = upload.OpenReadStream();
            await AddFileAsync(Path.GetFileName(upload.FileName), input, upload.Length, 0);
        }
        preparation.ExpandedBytes = expandedBytes;
        return preparation;
    }

    private static HttpClient CreatePublicTenderClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("GTec.Procurix-BidAgent/301");
        client.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/xhtml+xml");
        return client;
    }

    public sealed class BidAgentLargeUploadPrepareRequest
    {
        public List<BidAgentLargeUploadFileRequest> Files { get; set; } = new();
    }

    public sealed class BidAgentLargeUploadFileRequest
    {
        public string? Name { get; set; }
        public string? ContentType { get; set; }
        public long Size { get; set; }
    }

    public sealed class BidAgentLargeUploadAnalyzeRequest
    {
        public string SessionId { get; set; } = string.Empty;
        public string Mode { get; set; } = string.Empty;
        public bool GenerateCostAnalysis { get; set; }
        public List<BidAgentLargeUploadObjectRequest> Files { get; set; } = new();
    }

    public sealed class BidAgentLargeUploadObjectRequest
    {
        public string? OriginalName { get; set; }
        public string? ObjectName { get; set; }
        public string? ContentType { get; set; }
        public long Size { get; set; }
    }



    private sealed record WorkspaceSourceFile(int FileMasterId, string ObjectName, string OriginalFileName, string? ContentType, long Length);

    private async Task<List<WorkspaceSourceFile>> UploadWorkspaceSourceFilesAsync(Guid workspaceId, IReadOnlyList<IFormFile> files, CancellationToken cancellationToken)
    {
        var result = new List<WorkspaceSourceFile>(files.Count);
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        try
        {
            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await using var input = file.OpenReadStream();
                var upload = await _fileStorageAppService.UploadAsync(new FileUploadRequestDto
                {
                Content = input,
                OriginalFileName = Path.GetFileName(file.FileName),
                DisplayName = Path.GetFileName(file.FileName),
                ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
                FileSizeBytes = file.Length,
                Prefix = $"bid-agent/workspaces/{workspaceId:N}/source",
                ModuleCode = "PROJECT",
                ReferenceType = "BID_AGENT_WORKSPACE",
                ReferenceId = workspaceId.ToString(),
                FileCategory = "BID_SOURCE",
                Description = "新增備標 Agent 原始來源文件",
                SourceType = "BID_AGENT",
                AccessScope = "INTERNAL",
                IsPublic = false,
                IsDownloadable = true,
                UserId = userId
                }, cancellationToken);
                result.Add(new WorkspaceSourceFile(upload.FileMasterId, upload.ObjectName, Path.GetFileName(file.FileName), file.ContentType, file.Length));
            }
            return result;
        }
        catch
        {
            await CleanupUploadedWorkspaceFilesAsync(result, cancellationToken);
            throw;
        }
    }

    private async Task SaveWorkspaceSourceFileLinksAsync(Guid workspaceId, IReadOnlyList<WorkspaceSourceFile> files, CancellationToken cancellationToken)
    {
        if (files.Count == 0) return;
        var connection = _db.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose) await connection.OpenAsync(cancellationToken);
        try
        {
            foreach (var file in files)
            {
                await using var command = connection.CreateCommand();
                command.CommandText = @"INSERT INTO [prj].[BidAgentWorkspaceFile] ([WorkspaceId],[FileMasterId],[OriginalFileName],[CreatedAt]) VALUES (@WorkspaceId,@FileMasterId,@OriginalFileName,SYSUTCDATETIME());";
                command.Parameters.Add(new SqlParameter("@WorkspaceId", workspaceId));
                command.Parameters.Add(new SqlParameter("@FileMasterId", file.FileMasterId));
                command.Parameters.Add(new SqlParameter("@OriginalFileName", file.OriginalFileName));
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
        }
        finally
        {
            if (shouldClose) await connection.CloseAsync();
        }
    }

    private async Task CleanupUploadedWorkspaceFilesAsync(IReadOnlyList<WorkspaceSourceFile> files, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        foreach (var file in files)
        {
            try { await _fileStorageAppService.DeleteAsync(file.ObjectName, userId, cancellationToken); }
            catch (Exception ex) { _logger.LogWarning(ex, "Failed to clean Bid Agent source file {ObjectName}", file.ObjectName); }
        }
    }

    private static void ApplyDeterministicBidFallbacks(BidAgentDraftDto bid, string text, IReadOnlyList<string> documentNames)
    {
        text ??= string.Empty;

        // 301：標案編號優先取電子領標憑據/文件明示值，再以 ZIP/資料夾檔名作候選；不讓模型虛構。
        bid.BidNo ??= MatchValue(text, @"(?:TENDER_CASE_NO\s*[=:>]\s*|案號|採購案號|招標案號|標案編號|Tender\s*No\.?)\s*[：:=<>/]*\s*([A-Za-z0-9][A-Za-z0-9._\-/]{3,40})");
        if (string.IsNullOrWhiteSpace(bid.BidNo))
        {
            foreach (var name in documentNames)
            {
                var m = Regex.Match(name ?? string.Empty, @"(?<!\d)(?<no>\d{8,14})(?!\d)");
                if (m.Success) { bid.BidNo = m.Groups["no"].Value; break; }
            }
        }

        bid.TenderAgency ??= MatchValue(text, @"(?:招標機關|採購機關)\s*[：:]\s*([^\r\n]{2,80})");
        // 業主/客戶沒有文件明示就保持 null；不可再無條件套用招標機關。
        bid.OwnerName ??= MatchValue(text, @"(?:業主|委託機關|洽辦機關|使用機關)\s*[：:]\s*([^\r\n]{2,80})");
        bid.CustomerName ??= MatchValue(text, @"(?:客戶|發包機關)\s*[：:]\s*([^\r\n]{2,80})");

        bid.BidDate ??= MatchDate(text, new[] { "投標日期" });
        bid.BidDueDate ??= MatchDate(text, new[] { "投標截止日", "投標截止日期", "投標截止時間", "截止投標時間", "截止投標", "收件截止日", "截止收件" });
        bid.BidOpeningDate ??= MatchDate(text, new[]
        {
            "公開開標案件之開標時間",
            "公開開標案件之開標日期",
            "開標日期",
            "開標時間",
            "開標日"
        });

        ApplyAddressFallbacks(bid, text);
        if (!bid.Latitude.HasValue || !bid.Longitude.HasValue)
        {
            var gps = Regex.Match(text, @"(?:緯度|Latitude)\s*[：:=]?\s*(?<lat>2[0-6](?:\.\d+)?)\D{0,40}(?:經度|Longitude)\s*[：:=]?\s*(?<lng>1(?:1[8-9]|2[0-3])(?:\.\d+)?)", RegexOptions.IgnoreCase);
            if (gps.Success && double.TryParse(gps.Groups["lat"].Value, out var lat) && double.TryParse(gps.Groups["lng"].Value, out var lng))
            { bid.Latitude ??= lat; bid.Longitude ??= lng; }
        }
    }

    private async Task EnrichGovernmentTenderFromPublicWebAsync(BidAgentDraftDto bid, string extractedText, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(bid.BidNo)) return;
        if (bid.BidDueDate.HasValue && bid.BidOpeningDate.HasValue && bid.BidAmount.HasValue) return;
        var orgId = MatchValue(extractedText, @"<ORG_ID>\s*([^<\r\n]+)")?.Trim();
        if (string.IsNullOrWhiteSpace(orgId)) return;
        try
        {
            // 301：政府電子領標憑據只有案號/機關代碼，截止與開標常只存在招標公告；
            // 以公開標案資訊頁補足缺欄位。網路失敗時不阻斷 Agent，仍保留人工確認。
            var url = $"https://ezbid.tw/detail/{Uri.EscapeDataString(orgId)}/{Uri.EscapeDataString(bid.BidNo)}";
            using var response = await PublicTenderClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode) return;
            var html = await response.Content.ReadAsStringAsync(cancellationToken);
            var plain = WebUtility.HtmlDecode(Regex.Replace(html, @"<[^>]+>", " "));
            plain = Regex.Replace(plain, @"\s+", " ");
            bid.BidDueDate ??= MatchDate(plain, new[] { "截止投標", "截標時間", "投標截止" });
            bid.BidOpeningDate ??= MatchDate(plain, new[] { "開標時間", "開標日期" });
            if (!bid.BidAmount.HasValue)
            {
                var amount = Regex.Match(plain, @"預算金額[^0-9]{0,30}(?<amount>[0-9][0-9,]{3,20})");
                if (amount.Success && decimal.TryParse(amount.Groups["amount"].Value.Replace(",", ""), out var value)) bid.BidAmount = value;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogInformation(ex, "Public tender enrichment skipped for {BidNo}", bid.BidNo);
        }
    }

    private static void ApplyAddressFallbacks(BidAgentDraftDto bid, string text)
    {
        if (!string.IsNullOrWhiteSpace(bid.Address)) return;
        var labeled = MatchValue(text, @"(?:工程地址|工程地點|施工地點|案場地址|履約地點|履約場所|交貨地點|安裝地點)\s*[：:]\s*([^\r\n]{4,120})");
        var candidate = labeled;
        if (string.IsNullOrWhiteSpace(candidate))
        {
            var m = Regex.Match(text, @"(?<address>(?:臺|台)(?:北|中|南|東)市[^，。；;\r\n]{0,30}?(?:路|街|大道|巷)[^，。；;\r\n]{0,20}?\d+\s*號)");
            if (m.Success) candidate = m.Groups["address"].Value;
        }
        if (string.IsNullOrWhiteSpace(candidate)) return;
        candidate = Regex.Replace(candidate, @"^[（(]?[一二三四五六七八九十0-9]+[）)]?\s*", string.Empty).Trim();
        bid.Address = candidate;
        bid.Country ??= "台灣";
        var city = Regex.Match(candidate, @"(?<city>(?:臺|台)(?:北|中|南|東)市|新北市|桃園市|基隆市|新竹(?:市|縣)|苗栗縣|彰化縣|南投縣|雲林縣|嘉義(?:市|縣)|屏東縣|宜蘭縣|花蓮縣|臺東縣|台東縣|澎湖縣|金門縣|連江縣)");
        if (city.Success) bid.City ??= city.Groups["city"].Value.Replace("台", "臺");
        var district = Regex.Match(candidate, @"(?<district>[\p{IsCJKUnifiedIdeographs}]{1,5}(?:區|鄉|鎮|市))");
        if (district.Success && !string.Equals(district.Groups["district"].Value, bid.City, StringComparison.OrdinalIgnoreCase)) bid.District ??= district.Groups["district"].Value;
    }

    private static string? MatchValue(string text, string pattern)
    {
        var match = Regex.Match(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success ? match.Groups[1].Value.Trim().Trim('。', '；', ';', '<', '>') : null;
    }

    private static DateTime? MatchDate(string text, IReadOnlyList<string> labels)
    {
        text ??= string.Empty;
        foreach (var label in labels)
        {
            var escaped = Regex.Escape(label);
            var patterns = new[]
            {
                // 431：投標須知常在 label 與日期中間插入「(依採購法不公開者免填)」等說明；
                // 允許較長文字與換行，再抓民國或西元日期。
                $@"{escaped}[\s\S]{{0,180}}?(?:民國\s*)?(?<y>\d{{2,4}})\s*年\s*(?<m>\d{{1,2}})\s*月\s*(?<d>\d{{1,2}})\s*日(?<tail>[^\r\n]{{0,48}})",
                $@"{escaped}[\s\S]{{0,180}}?(?<y>\d{{2,4}})[/\-.](?<m>\d{{1,2}})[/\-.](?<d>\d{{1,2}})(?<tail>[^\r\n]{{0,48}})"
            };

            foreach (var pattern in patterns)
            {
                var match = Regex.Match(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                if (!match.Success) continue;
                if (!int.TryParse(match.Groups["y"].Value, out var y)
                    || !int.TryParse(match.Groups["m"].Value, out var m)
                    || !int.TryParse(match.Groups["d"].Value, out var d))
                    continue;

                // 民國年份轉西元；西元日期保持原值。
                if (y < 1911) y += 1911;

                var hour = 0;
                var minute = 0;
                var tail = match.Groups["tail"].Value;
                var hm = Regex.Match(tail, @"(?:(?<ampm>上午|下午)\s*)?(?<h>\d{1,2})\s*(?:[:：時])\s*(?<min>\d{1,2})?");
                if (hm.Success)
                {
                    int.TryParse(hm.Groups["h"].Value, out hour);
                    int.TryParse(hm.Groups["min"].Value, out minute);
                    if (hm.Groups["ampm"].Value == "下午" && hour < 12) hour += 12;
                    if (hm.Groups["ampm"].Value == "上午" && hour == 12) hour = 0;
                }

                try { return new DateTime(y, m, d, hour, minute, 0); }
                catch { }
            }
        }

        return null;
    }

    private static bool IsRetryableDeepSeekStatus(int statusCode)
        => statusCode is 408 or 409 or 425 or 429 or 500 or 502 or 503 or 504;

    private static string BuildDiagnosticPreview(string? value, int maxLength = 1200)
    {
        if (string.IsNullOrWhiteSpace(value)) return "(empty)";
        var normalized = Regex.Replace(value, @"\s+", " ").Trim();
        return normalized.Length <= maxLength ? normalized : normalized[..maxLength] + "…";
    }

    private async Task<BidAgentContinuationCall> AnalyzeContinuationChunkAsync(
        string apiKey,
        string model,
        bool generateCostAnalysis,
        IReadOnlyList<string> documentNames,
        string chunkText,
        int roundNo,
        Guid workspaceId,
        decimal twdRate,
        CancellationToken cancellationToken)
    {
        const int maxAttempts = 2;
        var prompt = BuildPrompt(generateCostAnalysis, documentNames, chunkText)
            + $"\n\n這是完整文件的第 {roundNo} 輪接續內容。只依本輪實際看到的文件內容回傳 JSON；找不到的欄位維持 null，不可猜測。系統會把本輪結果與前輪結果合併。";

        long inputTokens = 0;
        long outputTokens = 0;
        long cachedTokens = 0;
        long durationMilliseconds = 0;
        decimal usdValue = 0m;
        var allCostsKnown = true;
        string? lastRequestId = null;
        string? lastFailure = null;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var callSw = Stopwatch.StartNew();
            var body = JsonSerializer.Serialize(new
            {
                model,
                messages = new object[]
                {
                    new { role = "system", content = StrictExtractionSystemPrompt },
                    new { role = "user", content = prompt }
                },
                response_format = new { type = "json_object" },
                temperature = 0.0,
                max_tokens = 12000
            });

            using var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");

            using var response = await DeepSeekClient.SendAsync(request, cancellationToken);
            var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
            callSw.Stop();
            durationMilliseconds += callSw.ElapsedMilliseconds;
            lastRequestId = response.Headers.TryGetValues("x-request-id", out var ids) ? ids.FirstOrDefault() : null;

            if (!response.IsSuccessStatusCode)
            {
                lastFailure = $"HTTP {(int)response.StatusCode}";
                if (attempt < maxAttempts && IsRetryableDeepSeekStatus((int)response.StatusCode))
                    continue;
                throw new InvalidOperationException($"DeepSeek 第 {roundNo} 輪分析失敗（{lastFailure}；RequestId={lastRequestId ?? "-"}）。");
            }

            JsonDocument root;
            try
            {
                root = JsonDocument.Parse(responseText);
            }
            catch (JsonException)
            {
                lastFailure = "HTTP 200 但回應不是合法 JSON";
                if (attempt < maxAttempts) continue;
                throw new InvalidOperationException($"DeepSeek 第 {roundNo} 輪回應格式異常；RequestId={lastRequestId ?? "-"}。");
            }

            using (root)
            {
                var usage = root.RootElement.TryGetProperty("usage", out var usageElement) ? usageElement : default;
                var attemptInput = GetLong(usage, "prompt_tokens");
                var attemptOutput = GetLong(usage, "completion_tokens");
                var attemptCached = usage.ValueKind == JsonValueKind.Object
                    && usage.TryGetProperty("prompt_cache_hit_tokens", out var cacheEl)
                        ? cacheEl.GetInt64()
                        : 0;
                inputTokens += attemptInput;
                outputTokens += attemptOutput;
                cachedTokens += attemptCached;

                var attemptUsd = EstimateDeepSeekCostUsd(model, attemptInput, attemptCached, attemptOutput, DateTimeOffset.UtcNow);
                if (attemptUsd.HasValue) usdValue += attemptUsd.Value; else allCostsKnown = false;
                decimal? attemptTwd = attemptUsd.HasValue
                    ? decimal.Round(attemptUsd.Value * twdRate, 2, MidpointRounding.AwayFromZero)
                    : null;

                await AiUsageLogWriter.WriteAsync(
                    _db, User, "DeepSeek", model,
                    "BID_AGENT_ANALYSIS_CONTINUATION",
                    $"新增備標 Agent 文件分析第 {roundNo} 輪",
                    attemptInput, attemptOutput, attemptCached,
                    attemptUsd, twdRate, attemptTwd, callSw.ElapsedMilliseconds, true,
                    entityType: "BID_AGENT_WORKSPACE",
                    entityId: workspaceId.ToString(),
                    workspaceId: workspaceId,
                    httpStatusCode: (int)response.StatusCode,
                    requestId: lastRequestId,
                    cancellationToken: cancellationToken);

                if (!root.RootElement.TryGetProperty("choices", out var choices)
                    || choices.ValueKind != JsonValueKind.Array
                    || choices.GetArrayLength() == 0)
                {
                    lastFailure = "choices 為空";
                    if (attempt < maxAttempts) continue;
                    break;
                }

                var choice = choices.EnumerateArray().First();
                var finishReason = GetFinishReason(choice);
                var raw = choice.TryGetProperty("message", out var msg)
                    && msg.ValueKind == JsonValueKind.Object
                    && msg.TryGetProperty("content", out var contentEl)
                    && contentEl.ValueKind == JsonValueKind.String
                        ? contentEl.GetString() ?? string.Empty
                        : string.Empty;
                if (string.IsNullOrWhiteSpace(raw))
                {
                    lastFailure = "content 空白";
                    if (attempt < maxAttempts) continue;
                    break;
                }

                BidAgentAnalysisEnvelope? envelope = null;
                if (!string.Equals(finishReason, "length", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        envelope = JsonSerializer.Deserialize<BidAgentAnalysisEnvelope>(StripCodeFence(raw), new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        });
                    }
                    catch (JsonException) { }
                }

                if (envelope == null)
                {
                    var repair = await RepairBidAgentJsonAsync(apiKey, model, raw, workspaceId, twdRate, cancellationToken);
                    inputTokens += repair.InputTokens;
                    outputTokens += repair.OutputTokens;
                    cachedTokens += repair.CachedInputTokens;
                    var repairUsd = EstimateDeepSeekCostUsd(model, repair.InputTokens, repair.CachedInputTokens, repair.OutputTokens, DateTimeOffset.UtcNow);
                    if (repairUsd.HasValue) usdValue += repairUsd.Value; else allCostsKnown = false;
                    envelope = JsonSerializer.Deserialize<BidAgentAnalysisEnvelope>(StripCodeFence(repair.Output), new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });
                }

                if (envelope != null)
                {
                    envelope.Bid ??= new BidAgentDraftDto();
                    envelope.CostAnalysis ??= new BidAgentCostAnalysisDraftDto();
                    envelope.CostAnalysis.Items ??= new List<BidAgentCostItemDraftDto>();
                    envelope.CostAnalysis.MissingInformation ??= new List<string>();
                    return new BidAgentContinuationCall(
                        envelope, inputTokens, outputTokens, cachedTokens, durationMilliseconds,
                        allCostsKnown ? usdValue : null);
                }
            }
        }

        throw new InvalidOperationException($"DeepSeek 第 {roundNo} 輪未回傳可用結果（{lastFailure ?? "未知原因"}；RequestId={lastRequestId ?? "-"}）。");
    }

    private static void MergeContinuationCostAnalysis(BidAgentCostAnalysisDraftDto target, BidAgentCostAnalysisDraftDto source)
    {
        source ??= new BidAgentCostAnalysisDraftDto();
        source.Items ??= new List<BidAgentCostItemDraftDto>();
        source.MissingInformation ??= new List<string>();
        target.Items ??= new List<BidAgentCostItemDraftDto>();
        target.MissingInformation ??= new List<string>();

        target.Summary ??= NullIfWhiteSpace(source.Summary);
        target.Assumptions ??= NullIfWhiteSpace(source.Assumptions);
        foreach (var missing in source.MissingInformation.Where(x => !string.IsNullOrWhiteSpace(x)))
        {
            if (!target.MissingInformation.Any(x => string.Equals(x, missing, StringComparison.OrdinalIgnoreCase)))
                target.MissingInformation.Add(missing);
        }

        static int ReadinessRank(string? value) => BidAgentCostAnalysisReadiness.Normalize(value) switch
        {
            BidAgentCostAnalysisReadiness.Complete => 3,
            BidAgentCostAnalysisReadiness.Draftable => 2,
            _ => 1
        };
        if (ReadinessRank(source.Readiness) > ReadinessRank(target.Readiness))
            target.Readiness = BidAgentCostAnalysisReadiness.Normalize(source.Readiness);
        target.CanGenerate = target.CanGenerate || source.CanGenerate;

        foreach (var incoming in source.Items)
        {
            if (incoming == null || string.IsNullOrWhiteSpace(incoming.ItemName)) continue;
            var existing = target.Items.FirstOrDefault(x =>
                string.Equals(x.ItemName?.Trim(), incoming.ItemName?.Trim(), StringComparison.OrdinalIgnoreCase)
                && string.Equals(x.Unit?.Trim(), incoming.Unit?.Trim(), StringComparison.OrdinalIgnoreCase)
                && (x.Quantity == incoming.Quantity || !x.Quantity.HasValue || !incoming.Quantity.HasValue));

            if (existing == null)
            {
                target.Items.Add(incoming);
                continue;
            }

            existing.Unit ??= NullIfWhiteSpace(incoming.Unit);
            existing.Quantity ??= incoming.Quantity;
            existing.Category ??= NullIfWhiteSpace(incoming.Category);
            existing.Specification ??= NullIfWhiteSpace(incoming.Specification);
            existing.SourceReference ??= NullIfWhiteSpace(incoming.SourceReference);
            existing.Notes ??= NullIfWhiteSpace(incoming.Notes);
        }
    }

    private static string BuildPrompt(bool generateCostAnalysis, IReadOnlyList<string> names, string text)
    {
        return $$"""
        請分析以下案件文件，整理「備標／詢價主檔」資料。文件可能是政府標案、民間邀標、工程文件、設備規格、材料清單、維修需求、顧問服務、報價需求、數量表、圖說或掃描圖片。
        第一步必須先判斷案件類型 caseType，只能使用以下代碼之一：
        GOVERNMENT_CONSTRUCTION、GOVERNMENT_GOODS、GOVERNMENT_SERVICES、PRIVATE_CONSTRUCTION、EQUIPMENT_PROCUREMENT、MATERIAL_PROCUREMENT、MAINTENANCE_SERVICE、CONSULTING_SERVICE、GENERAL_RFQ、OTHER。
        案件類型只用來決定應該找哪些欄位；不是每種案件都會有標案編號、招標機關、開標日期或政府採購欄位。
        你現在執行的是「固定欄位資料擷取」，不是摘要。固定 JSON Schema 中每一個 key 都必須回傳；即使找不到，也必須保留該 key 並明確回 null，不得省略。
        嚴禁猜測；找不到的欄位請回傳 null。日期使用 yyyy-MM-ddTHH:mm:ss（若文件只有日期，時間可為 00:00:00）。金額只回傳數字。
        政府採購案通常應優先查找：標案編號、標案名稱、招標機關、投標截止、開標時間、預算金額、履約/工程地點；但非政府案件不得因此被判定為缺資料。
        材料/設備/服務案件應優先完整擷取品名、材質、規格、尺寸、型號、數量、單位、交貨/服務地點、交期/期限等內容至 projectItemSummary。
        欄位辨識規則：
        - caseType：依文件內容判斷案件類型；不可因為資料少就一律判政府標案。
        - bidNo：文件中的「案號／採購案號／招標案號／標案編號／Tender No.」。
        - tenderAgency：招標機關／採購機關。
        - ownerName：只有文件明確指出實際專案業主、委託機關或最終使用機關才填；沒有明示就 null，不得直接以 tenderAgency 代替。
        - customerName：只有文件明確指出本公司交易／承攬對象或發包機關才填；沒有明示就 null，不得直接以 tenderAgency 代替。
        - bidDate：只有文件明確寫「投標日期」時才填，不得以公告日或截止日代替。
        - bidDueDate：投標截止日／截止投標時間／收件截止日，只取文件明示日期。
        - bidOpeningDate：開標日期／開標時間，只取文件明示日期。
        - 民國年需正確轉為西元年，例如 115 年 = 2026 年。
        - ownerName/customerName 只回傳名稱，不得自行建立主檔或虛構 ID。
        - address：工程地址／施工地點／履約地點／交貨地點／安裝地點，優先回傳可定位的完整地址；若有多個履約地址，以文件列出的主要/第一個地點為主，其餘可寫入 projectItemSummary。
        - city/district：依 address 拆分縣市與行政區。
        - latitude/longitude：只有文件明示座標才填；沒有座標就 null，系統後端會再用 Google Geocoding 定位，不可猜座標。
        - projectDescription：只保留能辨識案件性質的核心說明，最多 500 個中文字，不要複製長篇原文。
        - projectItemSummary：必須是「工程項目摘要」，最多 500 個中文字。只保留主要工作範圍、核心設備／材料類型與數量、履約階段、保固等關鍵資訊；規格只保留辨識工作範圍必要的重點。若品項很多，必須合併同類項並摘要，不得逐列抄錄 BOQ／數量表、不得貼入完整規格或招標文件原文；即使沒有正式標案名稱，也可用此欄形成有效草稿。

        文件：{{string.Join("、", names)}}

        必須逐 key 輸出以下完整 JSON 結構，不要輸出 Markdown；任何 key 都不得缺少：
        {
          "bid": {
            "caseType": null,
            "bidNo": null,
            "bidName": null,
            "projectNameCN": null,
            "projectDescription": null,
            "tenderAgency": null,
            "ownerName": null,
            "customerName": null,
            "bidDate": null,
            "bidDueDate": null,
            "bidOpeningDate": null,
            "bidAmount": null,
            "country": "台灣",
            "city": null,
            "district": null,
            "address": null,
            "latitude": null,
            "longitude": null,
            "projectItemSummary": null,
            "confidence": { "BidName": 0.0, "TenderAgency": 0.0, "BidAmount": 0.0 }
          },
          "costAnalysis": {
            "canGenerate": false,
            "readiness": "INSUFFICIENT",
            "estimatedCostAmount": null,
            "quotationAmount": null,
            "summary": null,
            "assumptions": null,
            "missingInformation": [],
            "items": [{ "itemName": null, "unit": null, "quantity": null, "unitPrice": null, "estimatedAmount": null, "category": null, "specification": null, "sourceReference": null, "notes": null }]
          }
        }

        成本分析要求：{{(generateCostAnalysis ? "使用者已勾選同步產生工程投標成本分析表。請將 readiness 嚴格判定為三級：COMPLETE=文件已有足夠的實際成本/價格資料，可形成較完整成本分析；DRAFTABLE=已有主要工作範圍、BOQ/工項、數量、規格或預算框架，雖缺供應商實際報價/採購單價，仍可建立 V01 成本分析骨架；INSUFFICIENT=連主要工作範圍、工項或數量等基礎都不足，無法形成有意義草稿。COMPLETE 或 DRAFTABLE 時 canGenerate=true；INSUFFICIENT 時 canGenerate=false。DRAFTABLE 不可臆測未知單價或成本；本階段只完整建立 items 成本骨架，unitPrice/estimatedAmount/estimatedCostAmount/quotationAmount 一律保留 null，並在 missingInformation 寫『待詢價/待確認』項目。每一個 items[] 都必須盡量從原始文件擷取該工項直接適用的 specification：不得只寫「詳附件」「依規範」或把 specification 留空，只要附件、規格書、BOQ、圖說說明或其他上傳文件中存在可對應條件，就要把它們整理到 specification；sourceReference 則填實際文件名稱＋章節／附件／項次作為可追溯依據。不同類型案件都適用：設備擷取介面、容量、效能、功能、尺寸、電源、保固等；材料擷取材質、等級、產地、尺寸、試驗／品質標準、交貨條件等；施工擷取工法、範圍、數量、位置、規範與驗收要求；服務擷取工作範圍、交付成果、人力資格、時程／SLA；軟體擷取版本、授權方式、數量／使用者、期限、維護支援。文件沒有明示的條件才可為 null，嚴禁自行補足。本次整份文件分析禁止進行產品選型、禁止市場查價、禁止 Web Search 查價，也不得用文件中的預算、底價、投標上限或標價上限推估成本。成本清單建立後，由使用者依個別工項需求再手動執行 Agent 重新選型或 Agent 重新查價。若招標文件只有預算上限，該金額不是本公司實際成本，不得當成 estimatedCostAmount。costAnalysis.summary 與 assumptions 各最多 800 個中文字；missingInformation 最多 12 項；本輪 AI items 最多 40 項僅供非結構化文件建立骨架。若文件內有 PCCES / ETender XML 結構化 BOQ，系統後端會另行完整匯入全部應計成本工項，不受此 40 項限制，因此不要為了湊 items 而臆測或重複。對結構化 BOQ 而言，items 不是「分包包件」；Category 只表示工程成本性質／工程分類，嚴禁在備標成本分析階段自行決定採購包、詢價包、分包商或工料拆包策略。原始 BOQ 的 ItemNo、Unit、Quantity 必須由結構化標單保留，不得因摘要分類而合併、刪除或改寫。初始分析階段每個 specification 最多 300 個中文字、sourceReference 最多 150 字、notes 最多 200 字；只保留足以區分工項與後續精準檢索的硬規格摘要。完整詳細規格會由後續 Specification Retrieval 依 itemName/sourceReference 再從完整文件索引補齊，因此本輪禁止為單一工項輸出超長規格。" : "使用者未要求成本分析，costAnalysis.readiness 固定 INSUFFICIENT、costAnalysis.canGenerate 固定 false，items 留空。")}}

        文件抽取文字：
        {{text}}
        """;
    }


    private sealed class CostItemSpecificationExtractionEnvelope
    {
        public List<CostItemSpecificationExtractionItem> Items { get; set; } = new();
    }

    private sealed class CostItemSpecificationExtractionItem
    {
        public int ItemIndex { get; set; }
        public string? ItemName { get; set; }
        public string? Specification { get; set; }
        public string? SourceReference { get; set; }
    }

    private sealed record CostItemSpecificationEnrichmentCall(
        List<CostItemSpecificationExtractionItem> Items,
        long InputTokens,
        long OutputTokens,
        long CachedInputTokens);

    private static bool NeedsCostItemSpecificationEnrichment(BidAgentCostItemDraftDto item)
    {
        var specification = item.Specification?.Trim();
        if (string.IsNullOrWhiteSpace(specification) || specification.Length < 20) return true;
        var normalized = specification.Replace(" ", string.Empty, StringComparison.Ordinal);
        return normalized.Contains("詳附件", StringComparison.OrdinalIgnoreCase)
               || normalized.Contains("依附件", StringComparison.OrdinalIgnoreCase)
               || normalized.Contains("依規範", StringComparison.OrdinalIgnoreCase)
               || normalized.Contains("詳規格", StringComparison.OrdinalIgnoreCase);
    }

    private async Task<CostItemSpecificationEnrichmentCall?> EnrichCostItemSpecificationsAsync(
        string apiKey,
        string model,
        string extractedText,
        IReadOnlyList<BidAgentCostItemDraftDto> items,
        Guid workspaceId,
        decimal twdRate,
        CancellationToken cancellationToken)
    {
        var targets = items
            .Select((item, index) => new { Item = item, Index = index })
            .Where(x => NeedsCostItemSpecificationEnrichment(x.Item))
            .Take(60)
            .ToList();
        if (targets.Count == 0) return null;

        var targetJson = JsonSerializer.Serialize(targets.Select(x => new
        {
            itemIndex = x.Index,
            itemName = x.Item.ItemName,
            unit = x.Item.Unit,
            quantity = x.Item.Quantity,
            category = x.Item.Category,
            sourceReference = x.Item.SourceReference,
            existingSpecification = x.Item.Specification,
            notes = x.Item.Notes
        }));

        // 規格通常位於附件／規格書後段；保留足夠原文，但避免單次補值耗盡 context。
        const int specificationSourceLimit = 240_000;
        var sourceText = extractedText.Length <= specificationSourceLimit
            ? extractedText
            : extractedText[..specificationSourceLimit] + "\n[文件內容過長，後段已截斷；請只針對可見原文擷取，不可猜測。]";

        var prompt = $$"""
        你是「工程投標成本項目規格對應擷取器」。目的不是選產品、不是查價格，而是把使用者上傳文件中已存在的詳細規格，正確對應回每一個成本項目。

        規則：
        1. 僅能使用下方原始文件文字中的證據，不得使用模型記憶、常識或網路資料補規格。
        2. 對每個 itemIndex，以 itemName、category、sourceReference、數量／單位及文件中的項次／附件標題尋找最直接對應的規格。
        3. 只要文件中存在詳細規格，不得只回「詳附件」「依規範」「待確認」；要把實際條件整理到 specification。
        4. specification 應保留足以後續選型／成本研究的條件，不要只做一句摘要：
           - 設備：Port／介面、數量與速率、容量／效能、L2/L3／協定、HA、電源、尺寸、管理功能、授權、保固等文件明示條件。
           - 材料：材質／種類、等級、產地／來源限制、尺寸／粒徑／級配、品質／試驗標準、交貨條件等。
           - 施工：施工範圍、工法、位置、數量、適用規範、測試／驗收要求等。
           - 服務：工作範圍、交付成果、人力資格、時程、SLA、教育訓練／維護要求等。
           - 軟體／授權：產品／版本、授權模式、數量／使用者、期限、功能模組、維護支援等。
        5. sourceReference 優先寫「檔名／附件／章節／項次」，例如「03-1_建議書徵求文件／附件1／2-3 伺服器核心網路交換器」。
        6. 文件沒有對應規格時 specification=null，不得猜。
        7. 不得把另一個相似工項的規格套過來。即使名稱相近，也必須依項次／附件內容分別對應。
        8. 只回傳合法 JSON，不要 Markdown。

        待補規格成本項目：
        {{targetJson}}

        回傳格式：
        {
          "items": [
            {
              "itemIndex": 0,
              "itemName": "原成本項目名稱",
              "specification": "文件中可證實的完整規格；無則 null",
              "sourceReference": "可追溯的文件／附件／章節／項次；無則沿用既有來源或 null"
            }
          ]
        }

        原始文件文字：
        {{sourceText}}
        """;

        var sw = Stopwatch.StartNew();
        var body = JsonSerializer.Serialize(new
        {
            model,
            messages = new object[]
            {
                new { role = "system", content = "你是嚴格的文件證據規格擷取器。只擷取文件已明示的規格，不得選型、查價或自行補足。" },
                new { role = "user", content = prompt }
            },
            response_format = new { type = "json_object" },
            temperature = 0.0,
            max_tokens = 9000
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await DeepSeekClient.SendAsync(request, cancellationToken);
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        sw.Stop();

        var requestId = response.Headers.TryGetValues("x-request-id", out var requestIds) ? requestIds.FirstOrDefault() : null;
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Bid Agent cost specification enrichment failed {Status}: {Body}", (int)response.StatusCode, BuildDiagnosticPreview(responseText));
            return null; // 規格補擷取失敗不阻斷整個備標草稿；UI 後續仍可提示人工補充。
        }

        using var root = JsonDocument.Parse(responseText);
        var usage = root.RootElement.TryGetProperty("usage", out var usageElement) ? usageElement : default;
        var inputTokens = GetLong(usage, "prompt_tokens");
        var outputTokens = GetLong(usage, "completion_tokens");
        var cachedTokens = usage.ValueKind == JsonValueKind.Object && usage.TryGetProperty("prompt_cache_hit_tokens", out var cacheEl)
            ? cacheEl.GetInt64()
            : 0;
        var usd = EstimateDeepSeekCostUsd(model, inputTokens, cachedTokens, outputTokens, DateTimeOffset.UtcNow);
        decimal? twd = usd.HasValue ? decimal.Round(usd.Value * twdRate, 2, MidpointRounding.AwayFromZero) : null;

        await AiUsageLogWriter.WriteAsync(
            _db, User, "DeepSeek", model,
            "BID_AGENT_SPECIFICATION_EXTRACTION", "新增備標 Agent 工項詳細規格對應擷取",
            inputTokens, outputTokens, cachedTokens, usd, twdRate, twd, sw.ElapsedMilliseconds, true,
            entityType: "BID_AGENT_WORKSPACE", entityId: workspaceId.ToString(), workspaceId: workspaceId,
            httpStatusCode: (int)response.StatusCode, requestId: requestId,
            cancellationToken: cancellationToken);

        if (!root.RootElement.TryGetProperty("choices", out var choices)
            || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0)
            return new CostItemSpecificationEnrichmentCall(new(), inputTokens, outputTokens, cachedTokens);

        var output = choices[0].TryGetProperty("message", out var message)
                     && message.TryGetProperty("content", out var content)
                     && content.ValueKind == JsonValueKind.String
            ? content.GetString()
            : null;
        if (string.IsNullOrWhiteSpace(output))
            return new CostItemSpecificationEnrichmentCall(new(), inputTokens, outputTokens, cachedTokens);

        try
        {
            var parsed = JsonSerializer.Deserialize<CostItemSpecificationExtractionEnvelope>(StripCodeFence(output), new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            return new CostItemSpecificationEnrichmentCall(parsed?.Items ?? new(), inputTokens, outputTokens, cachedTokens);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Bid Agent cost specification enrichment returned invalid JSON: {Output}", BuildDiagnosticPreview(output));
            return new CostItemSpecificationEnrichmentCall(new(), inputTokens, outputTokens, cachedTokens);
        }
    }

    private static void MergeCostItemSpecifications(
        IList<BidAgentCostItemDraftDto> targetItems,
        IReadOnlyList<CostItemSpecificationExtractionItem> extractedItems)
    {
        foreach (var extracted in extractedItems)
        {
            if (extracted.ItemIndex < 0 || extracted.ItemIndex >= targetItems.Count) continue;
            var target = targetItems[extracted.ItemIndex];

            // 防止模型 itemIndex 漂移：名稱有值時必須和原項目相符才合併。
            if (!string.IsNullOrWhiteSpace(extracted.ItemName)
                && !string.IsNullOrWhiteSpace(target.ItemName)
                && !string.Equals(extracted.ItemName.Trim(), target.ItemName.Trim(), StringComparison.OrdinalIgnoreCase))
                continue;

            if (!string.IsNullOrWhiteSpace(extracted.Specification))
                target.Specification = extracted.Specification.Trim();
            if (!string.IsNullOrWhiteSpace(extracted.SourceReference))
                target.SourceReference = extracted.SourceReference.Trim();
        }
    }

    private static async Task<string> ExtractTextAsync(string tempPath, string displayName, CancellationToken cancellationToken)
    {
        var ext = Path.GetExtension(displayName).ToLowerInvariant();
        await using var ms = new MemoryStream(await System.IO.File.ReadAllBytesAsync(tempPath, cancellationToken));

        if (ext is ".txt" or ".csv" or ".tkn")
        {
            using var reader = new StreamReader(ms, Encoding.UTF8, true, leaveOpen: true);
            return await reader.ReadToEndAsync(cancellationToken);
        }

        if (ext == ".docx") return ExtractOpenXmlText(ms, "word/document.xml", "w:t");
        if (ext == ".odt") return ExtractOdtText(ms);
        if (ext == ".ods") return ExtractOdsText(ms);
        if (ext == ".xlsx") return ExtractXlsxText(ms);
        if (ext == ".xml") return ExtractXmlText(ms);
        if (ext == ".pdf") return await ExtractPdfTextAsync(ms, cancellationToken);
        return string.Empty;
    }

    private sealed class StructuredTenderPayItem
    {
        public string? ItemNo { get; init; }
        public string? RefItemCode { get; init; }
        public string? SourceItemKey { get; init; }
        public string? ItemKind { get; init; }
        public string? Description { get; init; }
        public string? Unit { get; set; }
        public decimal? Quantity { get; init; }
        public string? Remark { get; init; }
        public string? CostCategory { get; init; }
        public string? HierarchyPath { get; init; }
        public string SourceFile { get; init; } = string.Empty;
    }

    private static List<StructuredTenderPayItem> TryExtractStructuredTenderPayItems(string path, string displayName)
    {
        var result = new List<StructuredTenderPayItem>();
        try
        {
            using var stream = System.IO.File.OpenRead(path);
            var doc = XDocument.Load(stream, LoadOptions.None);
            var payItems = doc.Descendants().Where(x => x.Name.LocalName == "PayItem");
            foreach (var payItem in payItems)
            {
                var kind = (payItem.Attribute("itemKind")?.Value ?? string.Empty).Trim();
                // mainItem / subtotal 是標單階層與小計，不是實際成本明細。
                if (kind.Equals("mainItem", StringComparison.OrdinalIgnoreCase)
                    || kind.Equals("subtotal", StringComparison.OrdinalIgnoreCase))
                    continue;

                // 正式可計價明細在此 XML 主要為 general / analysis。
                // 若日後機關產生其他 itemKind，只要是葉節點且有名稱，也保留，避免漏項。
                var hasChildPayItem = payItem.Elements().Any(x => x.Name.LocalName == "PayItem");
                if (hasChildPayItem) continue;

                var descriptions = payItem.Elements().Where(x => x.Name.LocalName == "Description").ToList();
                var description = descriptions.FirstOrDefault(x => string.Equals((string?)x.Attribute("language"), "zh-TW", StringComparison.OrdinalIgnoreCase))?.Value?.Trim()
                                  ?? descriptions.Select(x => x.Value?.Trim()).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
                if (string.IsNullOrWhiteSpace(description)) continue;

                var units = payItem.Elements().Where(x => x.Name.LocalName == "Unit").ToList();
                var unit = units.FirstOrDefault(x => string.Equals((string?)x.Attribute("language"), "zh-TW", StringComparison.OrdinalIgnoreCase))?.Value?.Trim()
                           ?? units.Select(x => x.Value?.Trim()).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));

                decimal? quantity = null;
                var quantityText = payItem.Elements().FirstOrDefault(x => x.Name.LocalName == "Quantity")?.Value?.Trim();
                if (!string.IsNullOrWhiteSpace(quantityText)
                    && decimal.TryParse(quantityText.Replace(",", string.Empty, StringComparison.Ordinal),
                        System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out var parsedQuantity))
                    quantity = parsedQuantity;

                var hierarchyNodes = payItem.Ancestors()
                    .Where(x => x.Name.LocalName == "PayItem"
                                && string.Equals((string?)x.Attribute("itemKind"), "mainItem", StringComparison.OrdinalIgnoreCase))
                    .Reverse()
                    .Select(x =>
                    {
                        var ancestorDescriptions = x.Elements().Where(y => y.Name.LocalName == "Description").ToList();
                        var ancestorDescription = ancestorDescriptions
                            .FirstOrDefault(y => string.Equals((string?)y.Attribute("language"), "zh-TW", StringComparison.OrdinalIgnoreCase))?.Value?.Trim()
                            ?? ancestorDescriptions.Select(y => y.Value?.Trim()).FirstOrDefault(y => !string.IsNullOrWhiteSpace(y));
                        return new
                        {
                            ItemNo = NullIfWhiteSpace(x.Attribute("itemNo")?.Value),
                            Name = NullIfWhiteSpace(ancestorDescription)
                        };
                    })
                    .Where(x => !string.IsNullOrWhiteSpace(x.Name))
                    .ToList();

                // 最靠近明細工項的 PCCES mainItem 作為第一版「工程成本分類」。
                // 這是來源文件既有分類，不是 AI 猜測，也不是分包決策。
                var costCategory = hierarchyNodes.LastOrDefault()?.Name;
                var hierarchyPath = hierarchyNodes.Count == 0
                    ? null
                    : string.Join(" > ", hierarchyNodes.Select(x =>
                        string.IsNullOrWhiteSpace(x.ItemNo) ? x.Name! : $"{x.ItemNo} {x.Name}"));

                result.Add(new StructuredTenderPayItem
                {
                    ItemNo = NullIfWhiteSpace(payItem.Attribute("itemNo")?.Value),
                    RefItemCode = NullIfWhiteSpace(payItem.Attribute("refItemCode")?.Value),
                    SourceItemKey = NullIfWhiteSpace(payItem.Attribute("itemKey")?.Value),
                    ItemKind = NullIfWhiteSpace(kind),
                    Description = description,
                    Unit = NullIfWhiteSpace(unit),
                    Quantity = quantity,
                    Remark = NullIfWhiteSpace(payItem.Elements().FirstOrDefault(x => x.Name.LocalName == "Remark")?.Value),
                    CostCategory = costCategory,
                    HierarchyPath = hierarchyPath,
                    SourceFile = displayName
                });
            }
        }
        catch
        {
            // 不是 PCCES / ETenderSheet 類 XML 時，維持一般 XML 文字抽取，不中斷整體分析。
        }
        return result;
    }

    // 435: define Cost Analysis -> BOQ relationships during the initial analysis.
    // The mapping is conservative: same unit is preferred, exact/containment/ref-code matches score highest,
    // and only sufficiently related BOQ lines are attached. Quantities are then summed from the mapped BOQ rows.
    private static void AssignStructuredBoqMappings(
        BidAgentCostAnalysisDraftDto costAnalysis,
        IReadOnlyList<StructuredTenderPayItem> structuredItems)
    {
        if (costAnalysis.Items == null || costAnalysis.Items.Count == 0 || structuredItems.Count == 0) return;

        static string Norm(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            var sb = new StringBuilder(value.Length);
            foreach (var ch in value.Trim().ToUpperInvariant())
            {
                if (char.IsLetterOrDigit(ch) || (ch >= '\u4e00' && ch <= '\u9fff')) sb.Append(ch);
            }
            return sb.ToString();
        }

        static HashSet<string> Tokens(string? value)
        {
            var n = Norm(value);
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (n.Length <= 2) { if (n.Length > 0) result.Add(n); return result; }
            for (var i = 0; i < n.Length - 1; i++) result.Add(n.Substring(i, 2));
            return result;
        }

        foreach (var item in costAnalysis.Items)
        {
            item.BoqItemNos ??= new List<string>();
            item.BoqRefItemCodes ??= new List<string>();
            item.BoqItemNos.Clear();
            item.BoqRefItemCodes.Clear();

            var itemName = Norm(item.ItemName);
            var itemTokens = Tokens(item.ItemName);
            var sourceReference = Norm(item.SourceReference);
            var itemUnit = Norm(item.Unit);
            var scored = new List<(StructuredTenderPayItem Row, int Score)>();

            foreach (var row in structuredItems)
            {
                if (string.IsNullOrWhiteSpace(row.Description)) continue;
                var rowUnit = Norm(row.Unit);
                if (!string.IsNullOrWhiteSpace(itemUnit) && !string.IsNullOrWhiteSpace(rowUnit) && itemUnit != rowUnit) continue;

                var rowName = Norm(row.Description);
                var score = 0;
                if (!string.IsNullOrWhiteSpace(row.RefItemCode) && sourceReference.Contains(Norm(row.RefItemCode), StringComparison.Ordinal)) score += 120;
                if (!string.IsNullOrWhiteSpace(row.ItemNo) && sourceReference.Contains(Norm(row.ItemNo), StringComparison.Ordinal)) score += 100;
                if (itemName.Length > 0 && rowName == itemName) score += 110;
                else if (itemName.Length >= 4 && rowName.Contains(itemName, StringComparison.Ordinal)) score += 85;
                else if (rowName.Length >= 4 && itemName.Contains(rowName, StringComparison.Ordinal)) score += 75;

                var rowTokens = Tokens(row.Description);
                if (itemTokens.Count > 0 && rowTokens.Count > 0)
                {
                    var overlap = itemTokens.Count(x => rowTokens.Contains(x));
                    var ratio = overlap / (double)Math.Max(1, Math.Min(itemTokens.Count, rowTokens.Count));
                    score += (int)Math.Round(ratio * 60d);
                }
                if (!string.IsNullOrWhiteSpace(itemUnit) && itemUnit == rowUnit) score += 10;
                if (score >= 55) scored.Add((row, score));
            }

            if (scored.Count == 0) continue;
            var maxScore = scored.Max(x => x.Score);
            var threshold = Math.Max(65, maxScore - 20);
            var selected = scored.Where(x => x.Score >= threshold).OrderByDescending(x => x.Score).ToList();

            foreach (var match in selected)
            {
                if (!string.IsNullOrWhiteSpace(match.Row.ItemNo) && !item.BoqItemNos.Contains(match.Row.ItemNo!, StringComparer.OrdinalIgnoreCase))
                    item.BoqItemNos.Add(match.Row.ItemNo!);
                if (!string.IsNullOrWhiteSpace(match.Row.RefItemCode) && !item.BoqRefItemCodes.Contains(match.Row.RefItemCode!, StringComparer.OrdinalIgnoreCase))
                    item.BoqRefItemCodes.Add(match.Row.RefItemCode!);
            }

            var quantities = selected.Select(x => x.Row.Quantity).Where(x => x.HasValue).Select(x => x!.Value).ToList();
            var units = selected.Select(x => Norm(x.Row.Unit)).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (quantities.Count > 0 && units.Count <= 1)
            {
                item.Quantity = quantities.Sum();
                if (string.IsNullOrWhiteSpace(item.Unit)) item.Unit = selected.Select(x => x.Row.Unit).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
                if (item.UnitPrice.HasValue && item.UnitPrice.Value > 0) item.EstimatedAmount = item.Quantity * item.UnitPrice.Value;
            }
        }
    }

    private static List<BidAgentBoqItemDraftDto> ResolveMappedBoqRows(BidAgentCostItemDraftDto item, IReadOnlyList<BidAgentBoqItemDraftDto> boq)
    {
        var nos = new HashSet<string>(item.BoqItemNos ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
        var sourceKeys = new HashSet<string>(item.BoqSourceItemKeys ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
        var codes = new HashSet<string>(item.BoqRefItemCodes ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
        // ItemNo 優先；若來源沒有 ItemNo，使用 PCCES itemKey；最後才以可能重複的 RefItemCode 命中。
        IEnumerable<BidAgentBoqItemDraftDto> query = nos.Count > 0
            ? boq.Where(x => !string.IsNullOrWhiteSpace(x.ItemNo) && nos.Contains(x.ItemNo))
            : sourceKeys.Count > 0
                ? boq.Where(x => !string.IsNullOrWhiteSpace(x.SourceItemKey) && sourceKeys.Contains(x.SourceItemKey))
                : boq.Where(x => !string.IsNullOrWhiteSpace(x.RefItemCode) && codes.Contains(x.RefItemCode));
        return query.GroupBy(x => new
        {
            ItemNo = (x.ItemNo ?? string.Empty).Trim().ToUpperInvariant(),
            RefItemCode = (x.RefItemCode ?? string.Empty).Trim().ToUpperInvariant(),
            SourceItemKey = (x.SourceItemKey ?? string.Empty).Trim().ToUpperInvariant(),
            ItemName = (x.ItemName ?? string.Empty).Trim(),
            Unit = (x.Unit ?? string.Empty).Trim().ToUpperInvariant(),
            x.Quantity,
            SourceFile = (x.SourceFile ?? string.Empty).Trim()
        }).Select(g => g.First()).ToList();
    }

    private static void ApplyMappedBoqDerivedQuantities(BidAgentCostAnalysisDraftDto costAnalysis)
    {
        var boq = costAnalysis.BoqItems ?? new List<BidAgentBoqItemDraftDto>();
        foreach (var item in costAnalysis.Items ?? new List<BidAgentCostItemDraftDto>())
        {
            var matches = ResolveMappedBoqRows(item, boq);
            if (matches.Count == 0) continue;
            var units = matches.Select(x => NormalizeValidationText(x.Unit)).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (units.Count > 1) continue;
            var quantities = matches.Where(x => x.Quantity.HasValue).Select(x => x.Quantity!.Value).ToList();
            if (quantities.Count == 0) continue;
            item.Quantity = quantities.Sum();
            if (string.IsNullOrWhiteSpace(item.Unit)) item.Unit = matches.Select(x => x.Unit).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
            if (item.UnitPrice.HasValue) item.EstimatedAmount = item.Quantity * item.UnitPrice.Value;
        }
    }

    private static void AssignHighConfidenceUnmappedBoqMappings(BidAgentCostAnalysisDraftDto costAnalysis, IReadOnlyList<StructuredTenderPayItem> structuredItems)
    {
        if (costAnalysis.Items == null || costAnalysis.Items.Count == 0 || structuredItems.Count == 0) return;
        static string Norm(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            var sb = new StringBuilder(value.Length);
            foreach (var ch in value.Trim().ToUpperInvariant())
                if (char.IsLetterOrDigit(ch) || (ch >= '\u4e00' && ch <= '\u9fff')) sb.Append(ch);
            return sb.ToString();
        }
        static HashSet<string> Tokens(string? value)
        {
            var n = Norm(value);
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (n.Length <= 2) { if (n.Length > 0) set.Add(n); return set; }
            for (var i = 0; i < n.Length - 1; i++) set.Add(n.Substring(i, 2));
            return set;
        }
        var ownedNos = new HashSet<string>(costAnalysis.Items.SelectMany(x => x.BoqItemNos ?? new()), StringComparer.OrdinalIgnoreCase);
        foreach (var row in structuredItems)
        {
            if (string.IsNullOrWhiteSpace(row.ItemNo) || ownedNos.Contains(row.ItemNo) || string.IsNullOrWhiteSpace(row.Description)) continue;
            var kind = (row.ItemKind ?? string.Empty).Trim().ToLowerInvariant();
            if (kind is "mainitem" or "subtotal" or "formula") continue;
            var rowUnit = Norm(row.Unit);
            var rowTokens = Tokens(row.Description);
            BidAgentCostItemDraftDto? best = null;
            var bestScore = 0;
            foreach (var item in costAnalysis.Items)
            {
                if (!string.IsNullOrWhiteSpace(rowUnit) && !string.IsNullOrWhiteSpace(item.Unit) && rowUnit != Norm(item.Unit)) continue;
                var itemName = Norm(item.ItemName);
                var rowName = Norm(row.Description);
                var score = 0;
                if (rowName == itemName && rowName.Length > 0) score += 120;
                else if (itemName.Length >= 4 && rowName.Contains(itemName, StringComparison.Ordinal)) score += 90;
                else if (rowName.Length >= 4 && itemName.Contains(rowName, StringComparison.Ordinal)) score += 80;
                var itemTokens = Tokens(item.ItemName);
                if (itemTokens.Count > 0 && rowTokens.Count > 0)
                {
                    var overlap = itemTokens.Count(x => rowTokens.Contains(x));
                    var ratio = overlap / (double)Math.Max(1, Math.Min(itemTokens.Count, rowTokens.Count));
                    score += (int)Math.Round(ratio * 70d);
                }
                if (score > bestScore) { bestScore = score; best = item; }
            }
            // 只補高信心命中，寧可保留未分類警告，也不把不相關工項硬塞進成本項目。
            if (best == null || bestScore < 90) continue;
            best.BoqItemNos ??= new List<string>();
            best.BoqRefItemCodes ??= new List<string>();
            if (!best.BoqItemNos.Contains(row.ItemNo!, StringComparer.OrdinalIgnoreCase)) best.BoqItemNos.Add(row.ItemNo!);
            if (!string.IsNullOrWhiteSpace(row.RefItemCode) && !best.BoqRefItemCodes.Contains(row.RefItemCode!, StringComparer.OrdinalIgnoreCase)) best.BoqRefItemCodes.Add(row.RefItemCode!);
            ownedNos.Add(row.ItemNo!);
        }
    }

    private static void MergeStructuredTenderItems(
        BidAgentCostAnalysisDraftDto costAnalysis,
        IReadOnlyList<StructuredTenderPayItem> structuredItems)
    {
        costAnalysis.Items ??= new List<BidAgentCostItemDraftDto>();

        // 463: XML/BOQ detail is the pricing layer; cost analysis is the engineering-cost summary layer.
        // Every eligible BOQ row is still mapped, but rows are aggregated by PCCES engineering-cost category.
        // This prevents the cost analysis from becoming a duplicate 1,590-row BOQ table.
        var aiItems = costAnalysis.Items.ToList();
        var eligible = structuredItems
            .Where(row => !string.IsNullOrWhiteSpace(row.Description)
                          && !string.Equals((row.ItemKind ?? string.Empty).Trim(), "formula", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (eligible.Count == 0) return;

        static string CategoryOf(StructuredTenderPayItem row)
            => string.IsNullOrWhiteSpace(row.CostCategory) ? "待分類" : row.CostCategory!.Trim();

        var merged = new List<BidAgentCostItemDraftDto>();
        foreach (var group in eligible.GroupBy(CategoryOf, StringComparer.OrdinalIgnoreCase))
        {
            var rows = group.ToList();
            var category = group.Key;
            var units = rows.Select(x => x.Unit?.Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var singleUnit = units.Count == 1 ? units[0] : null;
            decimal? quantity = singleUnit != null && rows.All(x => x.Quantity.HasValue)
                ? rows.Sum(x => x.Quantity ?? 0m)
                : null;

            var ai = aiItems.FirstOrDefault(x => string.Equals(x.Category?.Trim(), category, StringComparison.OrdinalIgnoreCase));
            var sourceFiles = rows.Select(x => x.SourceFile).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).Take(3).ToList();
            var reference = $"PCCES 工程成本分類：{category}｜BOQ {rows.Count:N0} 筆";
            if (sourceFiles.Count > 0) reference += $"｜來源：{string.Join("、", sourceFiles)}";
            if (reference.Length > 500) reference = reference[..500];

            merged.Add(new BidAgentCostItemDraftDto
            {
                ItemName = category,
                Unit = singleUnit,
                Quantity = quantity,
                UnitPrice = null,
                EstimatedAmount = null,
                Category = category,

                SelectionType = ai?.SelectionType,
                SuggestedBrand = ai?.SuggestedBrand,
                SuggestedModel = ai?.SuggestedModel,
                Specification = ai?.Specification,
                ComplianceStatus = ai?.ComplianceStatus,
                PriceSourceName = null,
                PriceSourceUrl = null,
                PriceCheckedAt = null,
                AlternativeProductsJson = null,
                SourcesJson = null,
                SourceReference = reference,
                Notes = $"[priceInputMode=BOQ_SUM]；工程成本分類彙總；包含 {rows.Count:N0} 筆原始 BOQ。價格可由標單明細逐筆輸入後加總，或在此成本分類直接輸入總價並註明來源。",

                BoqItemNos = rows.Select(x => x.ItemNo).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                BoqRefItemCodes = rows.Select(x => x.RefItemCode).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                BoqSourceItemKeys = rows.Select(x => x.SourceItemKey).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            });
        }

        costAnalysis.Items = merged;
        costAnalysis.CanGenerate = true;
        if (BidAgentCostAnalysisReadiness.Normalize(costAnalysis.Readiness) == BidAgentCostAnalysisReadiness.Insufficient)
            costAnalysis.Readiness = BidAgentCostAnalysisReadiness.Draftable;

        costAnalysis.Summary =
            $"已由結構化電子標單解析 {eligible.Count:N0} 筆應計 BOQ，依 PCCES 原始階層彙總為 {merged.Count:N0} 個工程成本分類；" +
            "原始數量保留在標單明細，成本分析只做分類加總。分包／採購策略留待得標後專案預算階段處理。";
    }

    private static string ExtractXmlText(Stream stream)
    {
        var doc = XDocument.Load(stream, LoadOptions.None);
        var sb = new StringBuilder();
        foreach (var payItem in doc.Descendants().Where(x => x.Name.LocalName == "PayItem"))
        {
            var itemNo = payItem.Attribute("itemNo")?.Value?.Trim();
            var refItemCode = payItem.Attribute("refItemCode")?.Value?.Trim();
            var itemKind = payItem.Attribute("itemKind")?.Value?.Trim();
            var description = payItem.Elements().FirstOrDefault(x => x.Name.LocalName == "Description" && string.Equals((string?)x.Attribute("language"), "zh-TW", StringComparison.OrdinalIgnoreCase))?.Value?.Trim()
                              ?? payItem.Elements().FirstOrDefault(x => x.Name.LocalName == "Description")?.Value?.Trim();
            var unit = payItem.Elements().FirstOrDefault(x => x.Name.LocalName == "Unit" && string.Equals((string?)x.Attribute("language"), "zh-TW", StringComparison.OrdinalIgnoreCase))?.Value?.Trim()
                       ?? payItem.Elements().FirstOrDefault(x => x.Name.LocalName == "Unit")?.Value?.Trim();
            var quantity = payItem.Elements().FirstOrDefault(x => x.Name.LocalName == "Quantity")?.Value?.Trim();
            var remark = payItem.Elements().FirstOrDefault(x => x.Name.LocalName == "Remark")?.Value?.Trim();
            if (string.IsNullOrWhiteSpace(description)) continue;
            sb.Append("PayItem");
            if (!string.IsNullOrWhiteSpace(itemNo)) sb.Append(" | 項次=").Append(itemNo);
            if (!string.IsNullOrWhiteSpace(refItemCode)) sb.Append(" | 代碼=").Append(refItemCode);
            if (!string.IsNullOrWhiteSpace(itemKind)) sb.Append(" | 類型=").Append(itemKind);
            sb.Append(" | 工項=").Append(description);
            if (!string.IsNullOrWhiteSpace(unit)) sb.Append(" | 單位=").Append(unit);
            if (!string.IsNullOrWhiteSpace(quantity)) sb.Append(" | 數量=").Append(quantity);
            if (!string.IsNullOrWhiteSpace(remark)) sb.Append(" | 備註=").Append(remark);
            sb.AppendLine();
        }
        if (sb.Length > 0) return sb.ToString();
        return string.Join(" ", doc.Descendants().Where(x => !x.HasElements).Select(x => x.Value?.Trim()).Where(x => !string.IsNullOrWhiteSpace(x)));
    }

    private static string ExtractOdsText(Stream stream)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var entry = archive.GetEntry("content.xml");
        if (entry == null) return string.Empty;
        using var s = entry.Open();
        var doc = XDocument.Load(s);
        var sb = new StringBuilder();
        foreach (var row in doc.Descendants().Where(x => x.Name.LocalName == "table-row"))
        {
            var cells = row.Elements().Where(x => x.Name.LocalName == "table-cell")
                .Select(cell => string.Join(" ", cell.Descendants().Where(x => x.Name.LocalName == "p").Select(x => x.Value.Trim())).Trim())
                .ToArray();
            if (cells.Any(x => !string.IsNullOrWhiteSpace(x))) sb.AppendLine(string.Join("\t", cells));
        }
        return sb.ToString();
    }

    private static string ExtractOpenXmlText(Stream stream, string entryName, string elementName)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var entry = archive.GetEntry(entryName);
        if (entry == null) return string.Empty;
        using var entryStream = entry.Open();
        var doc = XDocument.Load(entryStream);
        var local = elementName.Split(':').Last();
        return string.Join(" ", doc.Descendants().Where(x => x.Name.LocalName == local).Select(x => x.Value));
    }

    private static string ExtractOdtText(Stream stream)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var entry = archive.GetEntry("content.xml");
        if (entry == null) return string.Empty;
        using var s = entry.Open();
        var doc = XDocument.Load(s);
        return string.Join(" ", doc.Descendants().Where(x => x.Name.LocalName is "p" or "h").Select(x => x.Value));
    }

    private static string ExtractXlsxText(Stream stream)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var shared = new List<string>();
        var sharedEntry = archive.GetEntry("xl/sharedStrings.xml");
        if (sharedEntry != null)
        {
            using var s = sharedEntry.Open();
            var doc = XDocument.Load(s);
            shared = doc.Descendants().Where(x => x.Name.LocalName == "si")
                .Select(si => string.Join("", si.Descendants().Where(x => x.Name.LocalName == "t").Select(x => x.Value))).ToList();
        }

        var sb = new StringBuilder();
        foreach (var entry in archive.Entries.Where(x => x.FullName.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase) && x.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)))
        {
            using var s = entry.Open();
            var doc = XDocument.Load(s);
            foreach (var cell in doc.Descendants().Where(x => x.Name.LocalName == "c"))
            {
                var type = cell.Attribute("t")?.Value;
                var value = cell.Descendants().FirstOrDefault(x => x.Name.LocalName == "v")?.Value;
                if (string.IsNullOrWhiteSpace(value)) continue;
                if (type == "s" && int.TryParse(value, out var index) && index >= 0 && index < shared.Count) value = shared[index];
                sb.Append(value).Append('\t');
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static async Task<IReadOnlyList<byte[]>> RenderPdfPagesAsync(string sourcePdf, int maxPages, CancellationToken cancellationToken)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "gtec-bid-agent");
        Directory.CreateDirectory(tempDir);
        var token = Guid.NewGuid().ToString("N");
        var pdf = sourcePdf;
        var prefix = Path.Combine(tempDir, token + "-page");
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "pdftoppm",
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("-jpeg");
            psi.ArgumentList.Add("-r"); psi.ArgumentList.Add("120");
            psi.ArgumentList.Add("-f"); psi.ArgumentList.Add("1");
            psi.ArgumentList.Add("-l"); psi.ArgumentList.Add(Math.Max(1, maxPages).ToString());
            psi.ArgumentList.Add(pdf); psi.ArgumentList.Add(prefix);
            using var process = Process.Start(psi);
            if (process == null) return Array.Empty<byte[]>();
            await process.WaitForExitAsync(cancellationToken);
            if (process.ExitCode != 0) return Array.Empty<byte[]>();
            var pages = Directory.GetFiles(tempDir, token + "-page-*.jpg").OrderBy(x => x).Take(maxPages).ToList();
            var result = new List<byte[]>(pages.Count);
            foreach (var page in pages) result.Add(await System.IO.File.ReadAllBytesAsync(page, cancellationToken));
            return result;
        }
        finally
        {
            foreach (var page in Directory.GetFiles(tempDir, token + "-page-*.jpg")) { try { System.IO.File.Delete(page); } catch { } }
        }
    }

    private static async Task<string> ExtractPdfTextAsync(Stream stream, CancellationToken cancellationToken)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "gtec-bid-agent");
        Directory.CreateDirectory(tempDir);
        var token = Guid.NewGuid().ToString("N");
        var pdf = Path.Combine(tempDir, token + ".pdf");
        var txt = Path.Combine(tempDir, token + ".txt");
        await using (var fs = System.IO.File.Create(pdf)) { stream.Position = 0; await stream.CopyToAsync(fs, cancellationToken); }
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "pdftotext",
                ArgumentList = { "-layout", pdf, txt },
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var process = Process.Start(psi) ?? throw new InvalidOperationException("無法啟動 PDF 文字擷取工具。");
            await process.WaitForExitAsync(cancellationToken);
            if (process.ExitCode != 0) return "[PDF 文字層無法擷取，系統將嘗試轉為圖片交由 Vision 分析。]";
            return System.IO.File.Exists(txt) ? await System.IO.File.ReadAllTextAsync(txt, cancellationToken) : string.Empty;
        }
        finally
        {
            try { System.IO.File.Delete(pdf); } catch { }
            try { System.IO.File.Delete(txt); } catch { }
        }
    }

    private async Task SaveWorkspaceAsync(BidAgentWorkspaceRecord workspace, int fileCount, IReadOnlyList<string> fileNames, CancellationToken cancellationToken)
    {
        var connection = _db.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose) await connection.OpenAsync(cancellationToken);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = @"
INSERT INTO [prj].[BidAgentWorkspace]
([Id],[CreatedBy],[CreatedAt],[UpdatedAt],[Status],[GenerateCostAnalysis],[FileCount],[FileNamesJson],[DraftJson],[CostAnalysisJson],[Provider],[Model],[InputTokens],[OutputTokens],[DurationMilliseconds],[EstimatedTwdCost],[ExpiresAt])
VALUES
(@Id,@CreatedBy,SYSUTCDATETIME(),SYSUTCDATETIME(),@Status,@GenerateCostAnalysis,@FileCount,@FileNamesJson,@DraftJson,@CostAnalysisJson,N'DeepSeek',@Model,@InputTokens,@OutputTokens,@DurationMilliseconds,@EstimatedTwdCost,DATEADD(day,7,SYSUTCDATETIME()));";
            command.Parameters.Add(new SqlParameter("@Id", workspace.Id));
            command.Parameters.Add(new SqlParameter("@CreatedBy", (object?)User.FindFirstValue(ClaimTypes.NameIdentifier) ?? DBNull.Value));
            command.Parameters.Add(new SqlParameter("@Status", workspace.Status));
            command.Parameters.Add(new SqlParameter("@GenerateCostAnalysis", workspace.GenerateCostAnalysis));
            command.Parameters.Add(new SqlParameter("@FileCount", fileCount));
            command.Parameters.Add(new SqlParameter("@FileNamesJson", JsonSerializer.Serialize(fileNames)));
            command.Parameters.Add(new SqlParameter("@DraftJson", workspace.DraftJson));
            command.Parameters.Add(new SqlParameter("@CostAnalysisJson", workspace.CostAnalysisJson));
            command.Parameters.Add(new SqlParameter("@Model", (object?)workspace.Model ?? DBNull.Value));
            command.Parameters.Add(new SqlParameter("@InputTokens", workspace.InputTokens));
            command.Parameters.Add(new SqlParameter("@OutputTokens", workspace.OutputTokens));
            command.Parameters.Add(new SqlParameter("@DurationMilliseconds", workspace.DurationMilliseconds));
            command.Parameters.Add(new SqlParameter("@EstimatedTwdCost", (object?)workspace.EstimatedTwdCost ?? DBNull.Value));
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            if (shouldClose) await connection.CloseAsync();
        }
    }

    private static long GetLong(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.TryGetInt64(out var n) ? n : 0;

    private static string? GetFinishReason(JsonElement choice)
        => choice.ValueKind == JsonValueKind.Object && choice.TryGetProperty("finish_reason", out var value) ? value.GetString() : null;

    private static string StripCodeFence(string value)
    {
        var text = value.Trim();
        if (!text.StartsWith("```", StringComparison.Ordinal)) return text;
        var firstNl = text.IndexOf('\n');
        var last = text.LastIndexOf("```", StringComparison.Ordinal);
        return firstNl >= 0 && last > firstNl ? text[(firstNl + 1)..last].Trim() : text;
    }

    private static decimal? EstimateDeepSeekCostUsd(string model, long inputTokens, long cachedInputTokens, long outputTokens, DateTimeOffset utc)
    {
        var normalized = model.ToLowerInvariant();
        var isFlash = normalized.Contains("deepseek-v4-flash") || normalized is "deepseek-chat" or "deepseek-reasoner";
        var isPro = normalized.Contains("deepseek-v4-pro");
        if (!isFlash && !isPro) return null;
        var peak = (utc.Hour >= 1 && utc.Hour < 4) || (utc.Hour >= 6 && utc.Hour < 10);
        decimal cachedRate, uncachedRate, outputRate;
        if (isPro) { cachedRate = peak ? .044m : .022m; uncachedRate = peak ? 1.32m : .66m; outputRate = peak ? 3.96m : 1.98m; }
        else { cachedRate = peak ? .014m : .007m; uncachedRate = peak ? .44m : .22m; outputRate = peak ? 1.32m : .66m; }
        var cached = Math.Clamp(cachedInputTokens, 0, inputTokens);
        var uncached = Math.Max(0, inputTokens - cached);
        return decimal.Round(((cached * cachedRate) + (uncached * uncachedRate) + (outputTokens * outputRate)) / 1_000_000m, 6);
    }
}
