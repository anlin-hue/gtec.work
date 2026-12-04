using System.Diagnostics;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GTec.Application.AgentTools;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.AgentTools.Services;

public sealed class VendorDiscoveryWorker(IServiceScopeFactory scopeFactory, IConfiguration configuration, IHostEnvironment hostEnvironment, ILogger<VendorDiscoveryWorker> logger) : BackgroundService
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromMinutes(8) };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await ProcessNextAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Vendor Discovery background polling failed."); }
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }

    private async Task ProcessNextAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var searchPipeline = scope.ServiceProvider.GetRequiredService<ISupplierSearchPipeline>();
        var leaseCutoff=DateTime.UtcNow.AddMinutes(-15);
        var execution = await db.VendorDiscoveryExecutions.Include(x => x.Search).Include(x => x.Specifications)
            .Include(x => x.Candidates).ThenInclude(x => x.Score)
            .Include(x => x.Candidates).ThenInclude(x => x.Evidence)
            .Include(x => x.Candidates).ThenInclude(x => x.SpecificationMatches).ThenInclude(x => x.Specification)
            .Where(x => x.Status == "Analyzing" && (!x.LastHeartbeatAt.HasValue || x.LastHeartbeatAt < leaseCutoff))
            .OrderBy(x => x.CreatedAt).FirstOrDefaultAsync(ct);
        if (execution == null) return;
        var search = execution.Search;
        var claimedAt=DateTime.UtcNow;
        var claimed=await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [agv].[VendorSearchExecution] SET [LastHeartbeatAt]={claimedAt} WHERE [Id]={execution.Id} AND [Status]=N'Analyzing' AND ([LastHeartbeatAt] IS NULL OR [LastHeartbeatAt] < {leaseCutoff});",ct);
        if(claimed==0)return;
        execution.LastHeartbeatAt=claimedAt; search.LastHeartbeatAt=claimedAt;
        try
        {
            await StageAsync(db, execution, "Prepare", 5, ct);
            if (await CancelIfRequestedAsync(db, execution, ct)) return;
            await StageAsync(db, execution, "Parse Specifications", 15, ct);
            if (await CancelIfRequestedAsync(db, execution, ct)) return;
            // 539：先由 Agent 依本次需求搜尋／查證，再與 Vendor Master 比對。
            // Vendor Master 缺乏完整服務能力資料，不再於 AI 搜尋前以主檔關鍵字預先塞入候選。
            await DiscoverExternalVendorsAsync(db, searchPipeline, execution, ct);
            if (await CancelIfRequestedAsync(db, execution, ct)) return;
            await MatchExistingVendorsAsync(db, execution, ct);
            if (await CancelIfRequestedAsync(db, execution, ct)) return;
            await StageAsync(db, execution, "Verify Company Identity", 68, ct);
            await StageAsync(db, execution, "Verify Sources", 74, ct);
            await StageAsync(db, execution, "Evaluate Specifications", 82, ct);
            CalculateScores(execution);
            await StageAsync(db, execution, "Save Results", 92, ct);
            Rank(execution);
            execution.Status = execution.Candidates.Count > 0 ? "Completed" : "Failed";
            execution.FailureMessage = execution.Candidates.Count > 0 ? null : "沒有取得可用的候選供應商。";
            execution.CurrentStage = "Complete"; execution.ProgressPercent = 100; execution.CompletedAt = DateTime.UtcNow;
            await SyncSearchAfterExecutionAsync(db, search, execution, ct);
            await CreateNotificationAsync(db, search, execution, ct);
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Vendor Discovery {SearchNo} failed at {Stage}.", search.SearchNo, search.CurrentStage);
            execution.Status = execution.Candidates.Count > 0 ? "Completed" : "Failed";
            execution.HasPartialErrors = execution.Candidates.Count > 0;
            execution.FailureMessage = ex.Message[..Math.Min(ex.Message.Length, 2000)]; execution.CompletedAt=DateTime.UtcNow;
            await SyncSearchAfterExecutionAsync(db, search, execution, CancellationToken.None);
            await CreateNotificationAsync(db, search, execution, CancellationToken.None); await db.SaveChangesAsync(CancellationToken.None);
        }
    }

    private static async Task StageAsync(ApplicationDbContext db, VendorDiscoveryExecution execution, string stage, int progress, CancellationToken ct)
    {
        execution.CurrentStage=stage; execution.ProgressPercent=progress; execution.LastHeartbeatAt=DateTime.UtcNow;
        if (execution.Search.CurrentExecutionId == execution.Id) { execution.Search.CurrentStage=stage; execution.Search.ProgressPercent=progress; execution.Search.LastHeartbeatAt=execution.LastHeartbeatAt; execution.Search.UpdatedAt=DateTime.UtcNow; }
        await db.SaveChangesAsync(ct);
    }

    private static async Task<bool> CancelIfRequestedAsync(ApplicationDbContext db, VendorDiscoveryExecution execution, CancellationToken ct)
    {
        await db.Entry(execution).ReloadAsync(ct);
        if (!execution.CancelRequested) return false;
        execution.Status="Cancelled"; execution.CurrentStage="Cancelled"; execution.CompletedAt=DateTime.UtcNow;
        SyncCurrentExecution(execution.Search, execution);
        await db.SaveChangesAsync(ct); return true;
    }

    private static void SyncCurrentExecution(VendorDiscoverySearch search, VendorDiscoveryExecution execution)
    {
        if (search.CurrentExecutionId != execution.Id) return;
        search.Status=execution.Status; search.CurrentStage=execution.CurrentStage; search.ProgressPercent=execution.ProgressPercent;
        search.CancelRequested=execution.CancelRequested; search.HasPartialErrors=execution.HasPartialErrors; search.FailureMessage=execution.FailureMessage;
        search.InputTokens=execution.InputTokens; search.OutputTokens=execution.OutputTokens; search.TotalApiCost=execution.TotalApiCost;
        search.StartedAt=execution.StartedAt; search.CompletedAt=execution.CompletedAt; search.LastHeartbeatAt=execution.LastHeartbeatAt; search.UpdatedAt=DateTime.UtcNow;
    }

    private static async Task SyncSearchAfterExecutionAsync(ApplicationDbContext db, VendorDiscoverySearch search, VendorDiscoveryExecution execution, CancellationToken ct)
    {
        if (search.CurrentExecutionId != execution.Id) return;

        if (execution.Status == "Failed")
        {
            var lastSuccessful = await db.VendorDiscoveryExecutions.AsNoTracking()
                .Where(x => x.SearchId == search.Id && x.Id != execution.Id && x.Status == "Completed")
                .OrderByDescending(x => x.SequenceNo)
                .FirstOrDefaultAsync(ct);

            if (lastSuccessful != null)
            {
                // A failed re-search must not destroy the last usable result set.
                // Keep the failed execution in history, but restore the search pointer/status
                // to the latest successful execution so the case remains visible and usable.
                search.CurrentExecutionId = lastSuccessful.Id;
                search.Status = "Completed";
                search.CurrentStage = lastSuccessful.CurrentStage;
                search.ProgressPercent = lastSuccessful.ProgressPercent;
                search.CancelRequested = false;
                search.HasPartialErrors = lastSuccessful.HasPartialErrors;
                search.FailureMessage = null;
                search.InputTokens = lastSuccessful.InputTokens;
                search.OutputTokens = lastSuccessful.OutputTokens;
                search.TotalApiCost = lastSuccessful.TotalApiCost;
                search.StartedAt = lastSuccessful.StartedAt;
                search.CompletedAt = lastSuccessful.CompletedAt;
                search.LastHeartbeatAt = lastSuccessful.LastHeartbeatAt;
                search.UpdatedAt = DateTime.UtcNow;
                return;
            }
        }

        SyncCurrentExecution(search, execution);
    }

    private static async Task MatchExistingVendorsAsync(ApplicationDbContext db, VendorDiscoveryExecution execution, CancellationToken ct)
    {
        await StageAsync(db, execution, "Match Existing Vendors", 60, ct);

        // Agent 已完成市場搜尋後，才用統編／官網網域／公司名稱與既有 Vendor Master 比對。
        // 不再從 Vendor Master 直接建立候選，避免因主檔服務內容不足而漏掉或誤判供應能力。
        var candidates = execution.Candidates.ToList();
        if (candidates.Count == 0) return;

        var vendors = await db.Vendors.AsNoTracking()
            .Where(x => x.IsActive)
            .ToListAsync(ct);

        var matchedIds = new HashSet<int>();
        foreach (var candidate in candidates)
        {
            var candidateDomain = Domain(candidate.Website);
            var candidateNames = new[] { candidate.FullName, candidate.AgentOriginalName, candidate.ShortName }
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(NormalizeCompanyName)
                .Where(x => x.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            var vendor = vendors.FirstOrDefault(v =>
                (!string.IsNullOrWhiteSpace(candidate.TaxId) && !string.IsNullOrWhiteSpace(v.TaxIdNumber) &&
                 string.Equals(candidate.TaxId.Trim(), v.TaxIdNumber.Trim(), StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrWhiteSpace(candidateDomain) && !string.IsNullOrWhiteSpace(Domain(v.Website)) &&
                    string.Equals(candidateDomain, Domain(v.Website), StringComparison.OrdinalIgnoreCase))
                || candidateNames.Any(n =>
                    string.Equals(n, NormalizeCompanyName(v.VendorName), StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(n, NormalizeCompanyName(v.ShortName), StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrWhiteSpace(v.VendorNameEn) && string.Equals(n, NormalizeCompanyName(v.VendorNameEn), StringComparison.OrdinalIgnoreCase))));

            if (vendor == null)
            {
                candidate.SourceType = "External";
                candidate.VendorId = null;
                candidate.Score ??= new VendorDiscoveryCandidateScore();
                candidate.Score.ExistingVendorScore = 0;
                continue;
            }

            candidate.VendorId = vendor.Id;
            candidate.SourceType = "Existing";
            matchedIds.Add(vendor.Id);
            candidate.Score ??= new VendorDiscoveryCandidateScore();
            candidate.Score.ExistingVendorScore = 100;

            // Vendor Master 只補基本識別／聯絡欄位；本次服務能力、Evidence 與 AgentReason 仍以 Agent 查證結果為準。
            candidate.TaxId ??= vendor.TaxIdNumber;
            candidate.Website ??= vendor.Website;
            candidate.WebsiteDomain = Domain(candidate.Website);
            candidate.Address ??= vendor.Address;
            candidate.Phone ??= vendor.Phone;
            candidate.Email ??= vendor.Email;
            candidate.ShortName ??= vendor.ShortName;
            candidate.FullName ??= vendor.VendorName;
            if (!candidate.IsIdentityVerified && !string.IsNullOrWhiteSpace(vendor.TaxIdNumber))
            {
                candidate.IsIdentityVerified = true;
                candidate.IdentityVerifiedAt = DateTime.UtcNow;
                candidate.RegistrationStatus ??= "既有 Vendor Master 已建檔";
            }
        }

        if (matchedIds.Count > 0)
        {
            var recentVendorIds = (await db.PurchaseOrders.AsNoTracking()
                .Where(x => matchedIds.Contains(x.VendorId) && x.CreatedAt >= DateTime.UtcNow.AddYears(-2))
                .Select(x => x.VendorId).Distinct().ToListAsync(ct)).ToHashSet();
            var inquiryVendorIds = (await db.ProcurementInquiryVendors.AsNoTracking()
                .Where(x => matchedIds.Contains(x.VendorId))
                .Select(x => x.VendorId).Distinct().ToListAsync(ct)).ToHashSet();

            foreach (var candidate in candidates.Where(x => x.VendorId.HasValue))
            {
                candidate.HasRecentTransaction = recentVendorIds.Contains(candidate.VendorId!.Value);
                candidate.HasInquiryOrAward = inquiryVendorIds.Contains(candidate.VendorId!.Value);
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private static string NormalizeCompanyName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var normalized = value.Trim().ToUpperInvariant();
        foreach (var token in new[] { "股份有限公司", "有限公司", "公司", "CO.,LTD.", "CO., LTD.", "CO LTD", "CORPORATION", "CORP.", "INC.", "INC", "LTD.", "LTD" })
            normalized = normalized.Replace(token, string.Empty, StringComparison.OrdinalIgnoreCase);
        return new string(normalized.Where(char.IsLetterOrDigit).ToArray());
    }

    private async Task DiscoverExternalVendorsAsync(ApplicationDbContext db, ISupplierSearchPipeline searchPipeline, VendorDiscoveryExecution execution, CancellationToken ct)
    {
        await StageAsync(db, execution, "Discover External Vendors", 42, ct);
        if (!string.IsNullOrWhiteSpace(execution.RawResponse) && execution.ParserStatus == "Pending")
        {
            await StageAsync(db, execution, "Parse AI Response", 52, ct);
            await ParseAndPersistResponseAsync(db, execution, recordUsage: false, Stopwatch.StartNew(), ct);
            await RunAssociationSourcesAsync(db, searchPipeline, execution, ct);
            await RunGcisEnrichmentAsync(db, searchPipeline, execution, ct);
            return;
        }
        if (await db.VendorDiscoveryCandidates.AnyAsync(x => x.ExecutionId == execution.Id && x.Evidence.Any(), ct)) return;

        var search = execution.Search;
        var snapshot = ReadSnapshot(execution);
        var prompt = BuildPrompt(snapshot, execution.Specifications);
        var stopwatch = Stopwatch.StartNew();

        // 600: Web Search is now executed through the 599 Multi-Provider Framework.
        // Only WEB is selected in this migration version, so existing Vendor Discovery behavior
        // stays stable while later versions can add GCIS / association providers incrementally.
        var pipelineResult = await searchPipeline.ExecuteAsync(new SupplierSearchRequest
        {
            SearchId = search.Id,
            ExecutionId = execution.Id,
            RequirementName = snapshot.RequirementName,
            RequirementDescription = snapshot.RequirementDescription,
            Industry = snapshot.CostCategory,
            ProductCategory = snapshot.CostCategory,
            ServiceArea = snapshot.ServiceArea,
            AllowOverseas = snapshot.AllowOverseas,
            CountryCodes = snapshot.AllowOverseas ? Array.Empty<string>() : new[] { "TW" },
            SourceCodes = new[] { "WEB" },
            RequiredCapabilities = new[] { SupplierSearchCapability.KeywordSearch },
            ProviderQuery = prompt
        }, ct);
        stopwatch.Stop();

        var webResult = pipelineResult.ProviderResults.FirstOrDefault(x => string.Equals(x.SourceCode, "WEB", StringComparison.OrdinalIgnoreCase));
        if (webResult == null)
            throw new InvalidOperationException("Web Search Source 未產生執行結果，請確認搜尋來源 WEB 已啟用。 ");

        execution.Provider = string.IsNullOrWhiteSpace(webResult.AiProvider) ? "AI Provider" : NormalizeProviderDisplayName(webResult.AiProvider);
        if (!string.IsNullOrWhiteSpace(webResult.AiModel))
        {
            execution.DeepSeekModel = webResult.AiModel;
            search.DeepSeekModel = webResult.AiModel;
        }
        execution.HttpStatusCode = webResult.HttpStatusCode;
        execution.ResponseContentType = webResult.ResponseContentType;
        execution.RawResponse = webResult.RawResponse;
        execution.ResponseReceivedAt = webResult.CompletedAtUtc;
        execution.ParserStatus = string.Equals(webResult.Status, "Completed", StringComparison.OrdinalIgnoreCase) ? "Pending" : "NotAvailable";
        execution.ParserError = null;
        execution.LastHeartbeatAt = DateTime.UtcNow;
        search.LastHeartbeatAt = execution.LastHeartbeatAt;
        LogRawResponse(execution.Provider, execution.DeepSeekModel, execution.HttpStatusCode ?? 0, execution.ResponseContentType, execution.RawResponse ?? string.Empty);
        await PersistProviderExecutionTraceAsync(db, execution, webResult, ct);
        await db.SaveChangesAsync(ct);

        if (!string.Equals(webResult.Status, "Completed", StringComparison.OrdinalIgnoreCase))
        {
            var failedIdentity = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, search.CreatedById),
                new Claim(ClaimTypes.Name, search.CreatedByName)
            }, "VendorDiscoveryWorker");
            await AiUsageLogWriter.WriteAsync(
                db, new ClaimsPrincipal(failedIdentity), execution.Provider, execution.DeepSeekModel,
                VendorDiscoveryConstants.FeatureCode, $"供應商探索 {search.SearchNo} 第 {execution.SequenceNo} 次",
                0, 0, 0, null, null, null, (long)Math.Max(0, webResult.Duration.TotalMilliseconds), false,
                "VendorDiscoveryExecution", execution.Id.ToString(), null, execution.HttpStatusCode,
                errorMessage: BuildRawResponseRecord(execution.ResponseContentType, execution.RawResponse ?? string.Empty, webResult.Message ?? "Web Search Provider 執行失敗。"),
                cancellationToken: ct);
            throw new InvalidOperationException(webResult.Message ?? "Web Search Provider 執行失敗。");
        }

        if (string.IsNullOrWhiteSpace(execution.RawResponse))
            throw new InvalidOperationException("Web Search Provider 未回傳可解析的 Raw Response。");

        await StageAsync(db, execution, "Parse AI Response", 52, ct);
        await ParseAndPersistResponseAsync(db, execution, recordUsage: true, stopwatch, ct);
        await RunAssociationSourcesAsync(db, searchPipeline, execution, ct);
        await RunGcisEnrichmentAsync(db, searchPipeline, execution, ct);
    }

    private static string NormalizeProviderDisplayName(string providerCode) => providerCode.Trim().ToUpperInvariant() switch
    {
        "OPENAI" => "OpenAI",
        "DEEPSEEK" => "DeepSeek",
        "GEMINI" => "Gemini",
        _ => providerCode.Trim()
    };

    private async Task ParseAndPersistResponseAsync(ApplicationDbContext db, VendorDiscoveryExecution execution, bool recordUsage, Stopwatch stopwatch, CancellationToken ct)
    {
        var search=execution.Search; var snapshot=ReadSnapshot(execution); var body=execution.RawResponse??string.Empty;
        var httpStatus=execution.HttpStatusCode??0; var contentType=execution.ResponseContentType; var model=execution.DeepSeekModel;
        long inputTokens=0, outputTokens=0; AgentPayload payload;
        var roleGuard = new SupplierRoleGuardResult(0, Array.Empty<string>());
        decimal? usd=null, twd=null;
        try
        {
            var responseText=NormalizeResponseText(body);
            if (string.IsNullOrWhiteSpace(responseText)) throw new InvalidOperationException($"{execution.Provider} 回傳空白內容。");
            if (LooksLikeHtml(contentType,responseText)) throw new InvalidOperationException($"{execution.Provider} 回傳 HTML，而非 JSON 回應。");

            string modelText;
            if (TryParseJsonDocument(responseText,out var responseDocument))
            {
                using (responseDocument)
                {
                    var root=responseDocument.RootElement;
                    if (TryGetProviderError(root,out var providerError))
                        throw new InvalidOperationException($"{execution.Provider} Provider Error：{providerError}");
                    inputTokens=ReadLong(root,"usage","input_tokens"); outputTokens=ReadLong(root,"usage","output_tokens");
                    modelText=root.ValueKind==JsonValueKind.String
                        ? root.GetString()??string.Empty
                        : root.ValueKind==JsonValueKind.Object&&root.TryGetProperty("candidates",out _)
                            ? root.GetRawText()
                            : ExtractOutputText(root);
                }
            }
            else modelText=responseText;

            var parsedPayload=await ParseAgentPayloadWithRepairAsync(search.SearchNo,execution.Id,model,modelText,ct);
            payload=parsedPayload.Payload;
            inputTokens+=parsedPayload.InputTokens;
            outputTokens+=parsedPayload.OutputTokens;

            // 605：先做採購意圖 / 供應商角色守門，再進規格複核。
            // 成品／服務需求不得因材料、品牌或上游產品關聯就把原料商列為候選。
            roleGuard = ApplySupplierRoleGuard(snapshot, payload);
            if (roleGuard.RejectedCount > 0)
            {
                logger.LogInformation("Vendor Discovery {SearchNo} execution {ExecutionId} supplier-role guard excluded {RejectedCount} candidates: {RejectedCandidates}",
                    search.SearchNo, execution.Id, roleGuard.RejectedCount, string.Join("; ", roleGuard.RejectedCandidates.Take(8)));
            }

            // 542：初次探索只負責找候選與蒐集公開證據；若有確認規格，再做一次獨立的
            // 「語意規格複核」。複核可跨語言、產品系列/型號/能力描述，並允許組合
            // 「原廠產品頁 + 原廠夥伴名錄」形成證據鏈，但不得因既有 Vendor 身分直接判定符合。
            if(execution.Specifications.Count>0 && payload.Candidates.Count>0)
            {
                await StageAsync(db, execution, "Semantic Specification Review", 57, ct);
                try
                {
                    var semanticReview=await ReviewSpecificationMatchesAsync(model,snapshot,execution.Specifications,payload,ct);
                    inputTokens+=semanticReview.InputTokens;
                    outputTokens+=semanticReview.OutputTokens;
                    ApplySemanticReview(payload,semanticReview.Payload);
                }
                catch(Exception reviewException) when(reviewException is not OperationCanceledException)
                {
                    // 複核屬增強步驟，失敗時保留第一階段真實搜尋結果，不讓整次探索失敗。
                    logger.LogWarning(reviewException,"Vendor Discovery {SearchNo} execution {ExecutionId} semantic specification review failed; keeping first-pass matches.",search.SearchNo,execution.Id);
                    execution.HasPartialErrors=true;
                }
            }

            if(recordUsage)
            {
                execution.InputTokens+=inputTokens; execution.OutputTokens+=outputTokens;
                usd=await EstimateCostAsync(db,execution.Provider,inputTokens,outputTokens,ct); twd=usd.HasValue?usd.Value*(configuration.GetValue<decimal?>("AiPricing:UsdTwdRate")??31.5m):null;
                if(twd.HasValue)execution.TotalApiCost+=twd.Value;
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            if(recordUsage)
            {
                execution.InputTokens+=inputTokens; execution.OutputTokens+=outputTokens;
                usd=await EstimateCostAsync(db,execution.Provider,inputTokens,outputTokens,ct); twd=usd.HasValue?usd.Value*(configuration.GetValue<decimal?>("AiPricing:UsdTwdRate")??31.5m):null;
                if(twd.HasValue)execution.TotalApiCost+=twd.Value;
            }
            execution.ParserStatus="Failed"; execution.ParserError=Preview(ex.Message,2000); execution.FailureMessage="AI 回應解析失敗。";
            await db.SaveChangesAsync(ct);
            if(recordUsage)
            {
                var failedIdentity=new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,search.CreatedById),new Claim(ClaimTypes.Name,search.CreatedByName)},"VendorDiscoveryWorker");
                await AiUsageLogWriter.WriteAsync(db,new ClaimsPrincipal(failedIdentity),execution.Provider,model,VendorDiscoveryConstants.FeatureCode,$"供應商探索 {search.SearchNo} 第 {execution.SequenceNo} 次",inputTokens,outputTokens,0,usd,null,twd,stopwatch.ElapsedMilliseconds,false,"VendorDiscoveryExecution",execution.Id.ToString(),null,httpStatus,errorMessage:BuildRawResponseRecord(contentType,body,ex.Message),cancellationToken:ct);
            }
            throw new InvalidOperationException("AI 回應格式無法解析；已記錄 Provider、Model、HTTP Status、Content-Type 與 Raw Response 供查核。",ex);
        }
        var generated=execution.Candidates.Where(x=>x.SourceType=="External"||x.Evidence.Count>0).ToList();
        if(generated.Count>0){db.VendorDiscoveryCandidates.RemoveRange(generated);foreach(var item in generated)execution.Candidates.Remove(item);}
        foreach (var item in payload.Candidates.Take(snapshot.CandidateCount))
        {
            var domain=Domain(item.Website);
            var official=item.Evidence.Any(e=>e.SourceType is "GovernmentOfficialRegistry" or "OfficialRegistry")
                && !string.IsNullOrWhiteSpace(item.RegistrationStatus) && !IsAbnormal(item.RegistrationStatus);
            var c=new VendorDiscoveryCandidate
            {
                SearchId=search.Id, ExecutionId=execution.Id, VendorId=null, SourceType="External", IsOverseas=item.IsOverseas,
                AgentOriginalName=item.Name??item.FullName??item.ShortName??"待確認", ShortName=item.ShortName, FullName=item.FullName,
                TaxId=item.TaxId, Website=item.Website, WebsiteDomain=domain, Address=item.Address, Phone=item.Phone, Email=item.Email,
                MainProductsServices=item.MainProductsServices, RegistrationStatus=item.RegistrationStatus, RegistrationSourceType=item.RegistrationSourceType,
                RegistrationSourceUrl=item.RegistrationSourceUrl, IsIdentityVerified=official, IdentityVerifiedAt=official?DateTime.UtcNow:null,
                QualificationStatus=item.QualificationStatus, AgentReason=BuildCandidateReason(item), CreatedAt=DateTime.UtcNow,
                Score=new VendorDiscoveryCandidateScore { ExistingVendorScore=0, SourceReliabilityScore=Clamp(item.SourceReliabilityScore), QualificationScore=Clamp(item.QualificationScore), ServiceAreaScore=Clamp(item.ServiceAreaScore), BrandAuthorizationScore=Clamp(item.BrandAuthorizationScore) }
            };
            foreach(var e in item.Evidence.Where(x=>IsHttpUrl(x.Url))) c.Evidence.Add(new(){Url=e.Url!,PageTitle=e.PageTitle,SourceType=e.SourceType??"Other",EvidenceSummary=e.Summary,VerifiedAt=DateTime.UtcNow,PublishedAt=e.PublishedAt,IsPrimary=e.IsPrimary});
            foreach(var e in item.Evidence.Where(x=>IsHttpUrl(x.Url)).GroupBy(x=>x.Url,StringComparer.OrdinalIgnoreCase).Select(x=>x.First())) c.Sources.Add(new(){ExecutionId=execution.Id,SourceCode="WEB",SourceName="Web Search",SourceUrl=e.Url,EvidenceText=e.Summary,IsPrimary=e.IsPrimary,RetrievedAt=DateTime.UtcNow,CreatedAt=DateTime.UtcNow});
            if(c.Sources.Count==0) c.Sources.Add(new(){ExecutionId=execution.Id,SourceCode="WEB",SourceName="Web Search",SourceUrl=c.Website,EvidenceText=c.AgentReason,IsPrimary=true,RetrievedAt=DateTime.UtcNow,CreatedAt=DateTime.UtcNow});
            var orderedSpecifications = execution.Specifications.OrderBy(x => x.SortOrder).ToList();
            foreach(var spec in orderedSpecifications)
            {
                var specificationIndex = orderedSpecifications.FindIndex(x => x.Id == spec.Id) + 1;
                var match=item.Matches.FirstOrDefault(x => x.SpecificationIndex == specificationIndex)
                    ?? item.Matches.FirstOrDefault(x=>string.Equals(x.Specification,spec.Specification,StringComparison.OrdinalIgnoreCase));
                var matchEvidence = match?.Evidence;
                if(!string.IsNullOrWhiteSpace(match?.EvidenceUrl))
                    matchEvidence = string.IsNullOrWhiteSpace(matchEvidence) ? match.EvidenceUrl : $"{matchEvidence}｜{match.EvidenceUrl}";
                c.SpecificationMatches.Add(new(){SpecificationId=spec.Id,Status=NormalizeMatch(match?.Status),Score=Clamp(match?.Score??0),Reason=match?.Reason,EvidenceSummary=matchEvidence});
            }
            execution.Candidates.Add(c);
        }
        execution.ParserStatus="Completed"; execution.ParserError=null;
        SyncCurrentExecution(search,execution);
        await UpdateSupplierRoleGuardTraceAsync(db, execution, roleGuard, ct);
        await db.SaveChangesAsync(ct);
        if(recordUsage)
        {
            var identity=new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,search.CreatedById),new Claim(ClaimTypes.Name,search.CreatedByName)},"VendorDiscoveryWorker");
            await AiUsageLogWriter.WriteAsync(db,new ClaimsPrincipal(identity),execution.Provider,model,VendorDiscoveryConstants.FeatureCode,$"供應商探索 {search.SearchNo} 第 {execution.SequenceNo} 次",inputTokens,outputTokens,0,usd,31.5m,twd,stopwatch.ElapsedMilliseconds,true,"VendorDiscoveryExecution",execution.Id.ToString(),null,httpStatus,cancellationToken:ct);
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task PersistProviderExecutionTraceAsync(ApplicationDbContext db, VendorDiscoveryExecution execution, SupplierSearchProviderResult result, CancellationToken ct)
    {
        var exists = await db.VendorDiscoveryProviderExecutions.AnyAsync(x => x.ExecutionId == execution.Id && x.SourceCode == result.SourceCode && x.StartedAt == result.StartedAtUtc, ct);
        if (exists) return;
        db.VendorDiscoveryProviderExecutions.Add(new VendorDiscoveryProviderExecution
        {
            ExecutionId = execution.Id,
            SourceCode = result.SourceCode,
            SourceName = result.SourceName,
            Adapter = result.Adapter,
            Status = result.Status,
            Message = result.Message,
            AiProvider = result.AiProvider,
            AiModel = result.AiModel,
            HttpStatusCode = result.HttpStatusCode,
            CandidateCount = result.Candidates.Count,
            DurationMs = (long)Math.Max(0, result.Duration.TotalMilliseconds),
            StartedAt = result.StartedAtUtc,
            CompletedAt = result.CompletedAtUtc,
            CreatedAt = DateTime.UtcNow
        });
    }

    private async Task RunAssociationSourcesAsync(ApplicationDbContext db, ISupplierSearchPipeline searchPipeline, VendorDiscoveryExecution execution, CancellationToken ct)
    {
        var candidates = await db.VendorDiscoveryCandidates
            .Include(x => x.Sources)
            .Include(x => x.Score)
            .Include(x => x.SpecificationMatches)
            .Where(x => x.ExecutionId == execution.Id)
            .ToListAsync(ct);

        await StageAsync(db, execution, "Industry Association Source Search", 59, ct);
        var request = new SupplierSearchRequest
        {
            SearchId = execution.SearchId,
            ExecutionId = execution.Id,
            RequirementName = execution.Search.RequirementName,
            RequirementDescription = execution.Search.RequirementDescription,
            Industry = execution.Search.CostCategory,
            ProductCategory = execution.Search.CostCategory,
            ServiceArea = execution.Search.ServiceArea,
            AllowOverseas = false,
            CountryCodes = new[] { "TW" },
            SourceCodes = new[] { "TEEMA", "TMBA", "TPCA", "METAL", "TEEIA", "TAMI", "LIGHTING" },
            RequiredCapabilities = new[] { SupplierSearchCapability.KeywordSearch },
            SeedCompanies = candidates.Where(x => !x.IsOverseas).Select(x => new SupplierSearchCandidateSeed
            {
                ReferenceId = x.Id.ToString(),
                CompanyName = x.FullName ?? x.AgentOriginalName,
                TaxId = x.TaxId,
                Website = x.Website,
                CountryCode = "TW",
                Summary = x.MainProductsServices
            }).ToList()
        };

        var pipeline = await searchPipeline.ExecuteAsync(request, ct);
        var snapshot = ReadSnapshot(execution);
        var maxCandidates = Math.Max(1, snapshot.CandidateCount);
        foreach (var providerResult in pipeline.ProviderResults)
        {
            await PersistProviderExecutionTraceAsync(db, execution, providerResult, ct);
            if (!string.Equals(providerResult.Status, "Completed", StringComparison.OrdinalIgnoreCase)) continue;

            foreach (var hit in providerResult.Candidates)
            {
                if (!IsAssociationHitRoleFit(execution.Search, hit))
                {
                    logger.LogInformation("Vendor Discovery {SearchNo} association source {SourceCode} excluded role-mismatch candidate {CompanyName}.",
                        execution.Search.SearchNo, providerResult.SourceCode, hit.CompanyName);
                    continue;
                }

                VendorDiscoveryCandidate? candidate = null;
                if (int.TryParse(hit.ReferenceId, out var candidateId))
                    candidate = candidates.FirstOrDefault(x => x.Id == candidateId);

                candidate ??= FindExistingCandidate(candidates, hit);

                if (candidate == null && candidates.Count < maxCandidates)
                {
                    candidate = new VendorDiscoveryCandidate
                    {
                        SearchId = execution.SearchId,
                        ExecutionId = execution.Id,
                        VendorId = null,
                        SourceType = "External",
                        IsOverseas = false,
                        AgentOriginalName = hit.CompanyName ?? "待確認",
                        FullName = hit.CompanyName,
                        Website = hit.Website,
                        WebsiteDomain = Domain(hit.Website),
                        MainProductsServices = hit.Summary,
                        QualificationStatus = "Pending",
                        AgentReason = hit.EvidenceText,
                        CreatedAt = DateTime.UtcNow,
                        Score = new VendorDiscoveryCandidateScore
                        {
                            ExistingVendorScore = 0,
                            SourceReliabilityScore = Clamp(hit.Confidence ?? 75m),
                            QualificationScore = 0,
                            ServiceAreaScore = 0,
                            BrandAuthorizationScore = 0
                        }
                    };
                    foreach (var spec in execution.Specifications.OrderBy(x => x.SortOrder))
                    {
                        candidate.SpecificationMatches.Add(new VendorDiscoverySpecificationMatch
                        {
                            SpecificationId = spec.Id,
                            Status = "Pending",
                            Score = 0,
                            Reason = "公協會來源新增候選，待後續規格複核。",
                            EvidenceSummary = hit.EvidenceText
                        });
                    }
                    execution.Candidates.Add(candidate);
                    candidates.Add(candidate);
                }

                if (candidate == null) continue;
                if (string.IsNullOrWhiteSpace(candidate.Website) && !string.IsNullOrWhiteSpace(hit.Website))
                {
                    candidate.Website = hit.Website;
                    candidate.WebsiteDomain = Domain(hit.Website);
                }
                if (string.IsNullOrWhiteSpace(candidate.MainProductsServices) && !string.IsNullOrWhiteSpace(hit.Summary))
                    candidate.MainProductsServices = hit.Summary;

                if (!candidate.Sources.Any(x => x.SourceCode == providerResult.SourceCode && x.SourceUrl == hit.SourceUrl))
                {
                    candidate.Sources.Add(new VendorDiscoveryCandidateSource
                    {
                        ExecutionId = execution.Id,
                        SourceCode = providerResult.SourceCode,
                        SourceName = providerResult.SourceName,
                        SourceUrl = hit.SourceUrl,
                        EvidenceText = hit.EvidenceText ?? hit.Summary,
                        ExternalReference = hit.ReferenceId,
                        IsPrimary = true,
                        RetrievedAt = DateTime.UtcNow,
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private static bool IsAssociationHitRoleFit(VendorDiscoverySearch search, SupplierSearchCandidateSeed hit)
    {
        var requirementText = string.Join(' ', new[] { search.RequirementName, search.RequirementDescription, search.CostCategory, search.NaturalLanguageInput }
            .Where(x => !string.IsNullOrWhiteSpace(x)));
        if (!IsSignageProcurement(requirementText)) return true;

        var candidateText = $"{hit.CompanyName} {hit.Summary} {hit.EvidenceText}";
        var directCapabilities = new[]
        {
            "招牌", "標示", "標識", "標牌", "銘牌", "門牌", "看板", "SIGNAGE", "SIGN MAKER", "SIGNBOARD",
            "廣告工程", "廣告招牌", "大圖輸出", "雷雕", "雷射雕刻", "CNC雕刻", "CNC 加工", "壓克力製品", "壓克力加工",
            "客製加工", "安裝施工", "標示系統", "識別系統"
        };
        if (directCapabilities.Any(x => candidateText.Contains(x, StringComparison.OrdinalIgnoreCase))) return true;

        var upstreamSignals = new[] { "塑膠原料", "PVC", "RESIN", "樹脂", "石化", "膠帶", "TAPE", "ADHESIVE", "黏著", "薄膜", "FILM", "原料", "基材" };
        return !upstreamSignals.Any(x => candidateText.Contains(x, StringComparison.OrdinalIgnoreCase));
    }

    private static VendorDiscoveryCandidate? FindExistingCandidate(IEnumerable<VendorDiscoveryCandidate> candidates, SupplierSearchCandidateSeed hit)
    {
        var normalizedName = NormalizeCompanyName(hit.CompanyName);
        var domain = Domain(hit.Website);
        return candidates.FirstOrDefault(candidate =>
            (!string.IsNullOrWhiteSpace(normalizedName)
             && NormalizeCompanyName(candidate.FullName ?? candidate.AgentOriginalName) == normalizedName)
            || (!string.IsNullOrWhiteSpace(domain)
                && string.Equals(candidate.WebsiteDomain, domain, StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrWhiteSpace(hit.TaxId)
                && string.Equals(candidate.TaxId, hit.TaxId, StringComparison.OrdinalIgnoreCase)));
    }

    private async Task RunGcisEnrichmentAsync(ApplicationDbContext db, ISupplierSearchPipeline searchPipeline, VendorDiscoveryExecution execution, CancellationToken ct)
    {
        var candidates = await db.VendorDiscoveryCandidates
            .Include(x => x.Sources)
            .Include(x => x.RegistrySnapshots)
            .Where(x => x.ExecutionId == execution.Id)
            .ToListAsync(ct);
        var webTrace = await db.VendorDiscoveryProviderExecutions
            .Where(x => x.ExecutionId == execution.Id && x.SourceCode == "WEB")
            .OrderByDescending(x => x.Id)
            .FirstOrDefaultAsync(ct);
        if (webTrace != null) webTrace.CandidateCount = candidates.Count;
        if (candidates.Count == 0) { await db.SaveChangesAsync(ct); return; }

        await StageAsync(db, execution, "GCIS Company Registry Verification", 60, ct);
        var result = await searchPipeline.ExecuteAsync(new SupplierSearchRequest
        {
            SearchId = execution.SearchId,
            ExecutionId = execution.Id,
            RequirementName = execution.Search.RequirementName,
            RequirementDescription = execution.Search.RequirementDescription,
            Industry = execution.Search.CostCategory,
            ProductCategory = execution.Search.CostCategory,
            ServiceArea = execution.Search.ServiceArea,
            AllowOverseas = execution.Search.AllowOverseas,
            CountryCodes = new[] { "TW" },
            SourceCodes = new[] { "GCIS" },
            RequiredCapabilities = new[] { SupplierSearchCapability.CompanyLookup },
            SeedCompanies = candidates.Where(x => !x.IsOverseas).Select(x => new SupplierSearchCandidateSeed
            {
                ReferenceId = x.Id.ToString(),
                CompanyName = x.FullName ?? x.AgentOriginalName,
                TaxId = x.TaxId,
                Website = x.Website,
                CountryCode = "TW"
            }).ToList()
        }, ct);

        var gcis = result.ProviderResults.FirstOrDefault(x => string.Equals(x.SourceCode, "GCIS", StringComparison.OrdinalIgnoreCase));
        if (gcis == null) return;
        await PersistProviderExecutionTraceAsync(db, execution, gcis, ct);

        foreach (var hit in gcis.Candidates)
        {
            if (!int.TryParse(hit.ReferenceId, out var candidateId)) continue;
            var candidate = candidates.FirstOrDefault(x => x.Id == candidateId);
            if (candidate == null) continue;

            candidate.TaxId = string.IsNullOrWhiteSpace(hit.TaxId) ? candidate.TaxId : hit.TaxId;
            candidate.FullName = string.IsNullOrWhiteSpace(hit.CompanyName) ? candidate.FullName : hit.CompanyName;
            candidate.RegistrationStatus = hit.RegistrationStatus ?? candidate.RegistrationStatus;
            candidate.RegistrationSourceType = "GovernmentOfficialRegistry";
            candidate.RegistrationSourceUrl = hit.SourceUrl;
            candidate.IsIdentityVerified = true;
            candidate.IdentityVerifiedAt = DateTime.UtcNow;

            if (!candidate.Sources.Any(x => x.SourceCode == "GCIS" && x.SourceUrl == hit.SourceUrl))
            {
                candidate.Sources.Add(new VendorDiscoveryCandidateSource
                {
                    ExecutionId = execution.Id,
                    SourceCode = "GCIS",
                    SourceName = "經濟部 GCIS",
                    SourceUrl = hit.SourceUrl,
                    EvidenceText = hit.EvidenceText,
                    ExternalReference = hit.TaxId,
                    IsPrimary = true,
                    RetrievedAt = DateTime.UtcNow,
                    CreatedAt = DateTime.UtcNow
                });
            }

            if (!candidate.RegistrySnapshots.Any(x => x.ExecutionId == execution.Id && x.SourceType == "GCIS" && x.BusinessNo == hit.TaxId))
            {
                candidate.RegistrySnapshots.Add(new VendorDiscoveryCandidateRegistrySnapshot
                {
                    ExecutionId = execution.Id,
                    SourceType = "GCIS",
                    SourceName = "經濟部商業發展署商工行政資料開放平臺",
                    SourceUrl = hit.SourceUrl,
                    BusinessNo = hit.TaxId,
                    RegisteredName = hit.CompanyName,
                    CompanyStatus = hit.RegistrationStatus,
                    VerificationStatus = "Verified",
                    MatchScore = hit.Confidence,
                    MatchReason = hit.EvidenceText,
                    RetrievedAt = DateTime.UtcNow,
                    RawResponse = hit.RawResponse ?? string.Empty,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        if (!string.Equals(gcis.Status, "Completed", StringComparison.OrdinalIgnoreCase))
            execution.HasPartialErrors = true;
        await db.SaveChangesAsync(ct);
    }

    private static string? BuildCandidateReason(AgentCandidate item)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(item.Reason)) parts.Add(item.Reason.Trim());
        if (!string.IsNullOrWhiteSpace(item.SupplierRole)) parts.Add($"供應商角色：{item.SupplierRole.Trim()}");
        if (!string.IsNullOrWhiteSpace(item.RoleFitReason)) parts.Add($"角色判定：{item.RoleFitReason.Trim()}");
        return parts.Count == 0 ? null : string.Join("｜", parts);
    }

    private static SupplierRoleGuardResult ApplySupplierRoleGuard(VendorDiscoveryExecutionSnapshot snapshot, AgentPayload payload)
    {
        var rejected = new List<string>();
        var accepted = new List<AgentCandidate>();
        var requirementText = string.Join(' ', new[]
        {
            snapshot.RequirementName,
            snapshot.RequirementDescription,
            snapshot.CostCategory,
            snapshot.NaturalLanguageInput
        }.Where(x => !string.IsNullOrWhiteSpace(x)));
        var signageIntent = IsSignageProcurement(requirementText);

        foreach (var candidate in payload.Candidates)
        {
            var name = candidate.Name ?? candidate.FullName ?? candidate.ShortName ?? "待確認";
            var roleStatus = (candidate.RoleFitStatus ?? string.Empty).Trim();
            var roleMismatch = roleStatus.Equals("Mismatch", StringComparison.OrdinalIgnoreCase)
                || roleStatus.Equals("NotMatched", StringComparison.OrdinalIgnoreCase)
                || roleStatus.Equals("不符合", StringComparison.OrdinalIgnoreCase);

            if (roleMismatch)
            {
                rejected.Add($"{name}：{candidate.RoleFitReason ?? "供應商角色與採購標的不符"}");
                continue;
            }

            if (signageIntent && IsUpstreamOnlyForSignage(candidate))
            {
                rejected.Add($"{name}：僅具材料／上游關聯，沒有招牌／標示成品製作或施工的直接證據");
                continue;
            }

            accepted.Add(candidate);
        }

        payload.Candidates = accepted;
        return new SupplierRoleGuardResult(rejected.Count, rejected);
    }

    private static bool IsSignageProcurement(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        return new[] { "招牌", "門牌", "標示牌", "標識牌", "標誌牌", "看板", "銘牌", "指示牌", "SIGNAGE", "SIGNBOARD", "SIGN BOARD" }
            .Any(x => value.Contains(x, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsUpstreamOnlyForSignage(AgentCandidate candidate)
    {
        var text = string.Join(' ', new[]
        {
            candidate.SupplierRole,
            candidate.MainProductsServices,
            candidate.Reason,
            candidate.RoleFitReason
        }.Concat(candidate.Evidence.Select(x => $"{x.PageTitle} {x.Summary}"))
         .Where(x => !string.IsNullOrWhiteSpace(x)));

        var directCapabilities = new[]
        {
            "招牌", "標示", "標識", "標牌", "銘牌", "門牌", "看板", "SIGNAGE", "SIGN MAKER", "SIGNBOARD",
            "廣告工程", "廣告招牌", "大圖輸出", "雷雕", "雷射雕刻", "CNC雕刻", "CNC 加工", "壓克力製品", "壓克力加工",
            "客製加工", "安裝施工", "標示系統", "識別系統"
        };
        if (directCapabilities.Any(x => text.Contains(x, StringComparison.OrdinalIgnoreCase))) return false;

        var upstreamSignals = new[]
        {
            "塑膠原料", "塑膠材料", "PVC", "RESIN", "樹脂", "石化", "膠帶", "TAPE", "ADHESIVE", "黏著", "接著劑",
            "薄膜", "FILM", "原料", "基材", "材料製造", "材料供應"
        };
        return upstreamSignals.Any(x => text.Contains(x, StringComparison.OrdinalIgnoreCase));
    }

    private static async Task UpdateSupplierRoleGuardTraceAsync(ApplicationDbContext db, VendorDiscoveryExecution execution, SupplierRoleGuardResult roleGuard, CancellationToken ct)
    {
        if (roleGuard.RejectedCount <= 0) return;
        var trace = await db.VendorDiscoveryProviderExecutions
            .Where(x => x.ExecutionId == execution.Id && x.SourceCode == "WEB")
            .OrderByDescending(x => x.Id)
            .FirstOrDefaultAsync(ct);
        if (trace == null) return;

        var detail = $"605 Supplier Role Guard 排除 {roleGuard.RejectedCount} 筆角色不符候選：{string.Join("；", roleGuard.RejectedCandidates.Take(5))}";
        trace.Message = string.IsNullOrWhiteSpace(trace.Message) ? detail : $"{trace.Message} | {detail}";
        trace.CandidateCount = execution.Candidates.Count;
    }

    private sealed record SupplierRoleGuardResult(int RejectedCount, IReadOnlyList<string> RejectedCandidates);

    private static void CalculateScores(VendorDiscoveryExecution execution)
    {
        var settings=JsonSerializer.Deserialize<VendorDiscoverySettings>(execution.SettingsSnapshotJson) ?? new(true,40,20,15,10,10,5,80,70,60);
        foreach(var c in execution.Candidates)
        {
            c.Score ??= new(); var matches=c.SpecificationMatches.ToList();
            var denominator=matches.Sum(m=>m.Specification.Type=="Required"?3:m.Specification.Type=="Normal"?2:1);
            var hasSpecifications=denominator>0;
            c.Score.SpecificationScore=hasSpecifications?Math.Round(matches.Sum(m=>m.Score*(m.Specification.Type=="Required"?3:m.Specification.Type=="Normal"?2:1))/denominator,2):0;
            if(hasSpecifications)
            {
                c.Score.TotalScore=Math.Round((c.Score.SpecificationScore*settings.SpecificationWeight+c.Score.ExistingVendorScore*settings.ExistingVendorWeight+c.Score.SourceReliabilityScore*settings.SourceReliabilityWeight+c.Score.QualificationScore*settings.QualificationWeight+c.Score.ServiceAreaScore*settings.ServiceAreaWeight+c.Score.BrandAuthorizationScore*settings.BrandAuthorizationWeight)/100m,2);
            }
            else
            {
                var activeWeight=settings.ExistingVendorWeight+settings.SourceReliabilityWeight+settings.QualificationWeight+settings.ServiceAreaWeight+settings.BrandAuthorizationWeight;
                c.Score.TotalScore=activeWeight<=0?0:Math.Round((c.Score.ExistingVendorScore*settings.ExistingVendorWeight+c.Score.SourceReliabilityScore*settings.SourceReliabilityWeight+c.Score.QualificationScore*settings.QualificationWeight+c.Score.ServiceAreaScore*settings.ServiceAreaWeight+c.Score.BrandAuthorizationScore*settings.BrandAuthorizationWeight)/activeWeight,2);
            }
            var requiredNotMatched=matches.Any(m=>m.Specification.Type=="Required"&&m.Status=="NotMatched");
            var requiredPending=matches.Any(m=>m.Specification.Type=="Required"&&m.Status is "Pending" or "Partial");
            // 既有供應商不是因「已在主檔」就直接推薦；必須先由 Agent 搜尋到並留下公開 Evidence，
            // 且必要規格沒有不符合／待確認，才提升為 AI 推薦。
            var verifiedExistingVendor = c.VendorId.HasValue
                && c.SourceType == "Existing"
                && c.Evidence.Count > 0
                && !requiredNotMatched
                && !requiredPending
                && (!hasSpecifications || c.Score.SpecificationScore >= settings.SpecificationScoreThreshold);
            if(verifiedExistingVendor)c.ResultSection="Recommended";
            else if(c.IsIdentityVerified&&!requiredNotMatched&&!requiredPending&&c.Evidence.Count>0&&c.Score.TotalScore>=settings.RecommendedScoreThreshold&&(!hasSpecifications||c.Score.SpecificationScore>=settings.SpecificationScoreThreshold))c.ResultSection="Recommended";
            else if(!requiredNotMatched&&c.Score.TotalScore>=settings.PartialScoreThreshold)c.ResultSection="Partial";
            else c.ResultSection="PendingVerification";
        }
    }

    private static void Rank(VendorDiscoveryExecution execution)
    {
        foreach(var section in execution.Candidates.GroupBy(x=>x.ResultSection)) { var rank=1; foreach(var c in section.OrderByDescending(x=>x.Score!.TotalScore))c.Rank=rank++; }
    }

    private static async Task CreateNotificationAsync(ApplicationDbContext db, VendorDiscoverySearch search, VendorDiscoveryExecution execution, CancellationToken ct)
    {
        if(execution.Status=="Cancelled")return;
        var restoredPreviousResult = execution.Status == "Failed" && search.Status == "Completed" && search.CurrentExecutionId != execution.Id;
        var title = restoredPreviousResult
            ? "重新探索失敗（已保留上次成功結果）"
            : execution.Status=="Completed"
                ? (execution.HasPartialErrors?"供應商探索已完成（部分資料失敗）":"供應商探索已完成")
                : "供應商探索失敗";
        var n=new PwaNotification{Title=title,Body=$"{search.SearchNo}｜{search.RequirementName}",NotificationType="VendorDiscovery",TargetUrl=$"/AgentTools/VendorDiscovery/Details/{search.Id}",AudienceType="Users",AudienceValue=search.CreatedById,SendInApp=true,SendPush=false,Status="Sent",SentAt=DateTime.UtcNow,CreatedAt=DateTime.UtcNow,CreatedById=search.CreatedById};
        n.Recipients.Add(new(){UserId=search.CreatedById,PushStatus="Skipped"}); db.PwaNotifications.Add(n); await db.SaveChangesAsync(ct);
    }

    private static VendorDiscoveryExecutionSnapshot ReadSnapshot(VendorDiscoveryExecution execution) =>
        JsonSerializer.Deserialize<VendorDiscoveryExecutionSnapshot>(execution.SearchSnapshotJson, new JsonSerializerOptions { PropertyNameCaseInsensitive=true })
        ?? throw new InvalidOperationException("供應商探索執行 Snapshot 無法讀取。");

    private static string BuildPrompt(VendorDiscoveryExecutionSnapshot s, IEnumerable<VendorDiscoverySpecification> specifications)
    {
        var specificationList = specifications.OrderBy(x => x.SortOrder).ToList();
        var specificationJson = JsonSerializer.Serialize(specificationList.Select((x, index) => new { specificationIndex = index + 1, x.Specification, x.Type }));
        var specificationRule = specificationList.Count == 0
            ? "本次沒有額外確認規格；請直接依需求名稱、分類、需求說明、地區、品牌、排除條件與自然語言補充判斷候選相關性，且每個 candidate 的 matches 必須回傳空陣列 []。"
            : "規格比對必須採多語語意正規化：中文、英文、法文等不同語言的同義產品名稱、系列名稱、功能描述要先視為同一語意再判斷，不可因語言不同判為不符合；品牌、型號、料號（例如 ISR4451-X/K9）必須原樣保留，不得翻譯或改寫。每個 match 必須帶回 specificationIndex，且 specification 仍回傳輸入原文，不可翻譯。";
        return $$"""
你是供應商探索 Agent。只根據公開來源與輸入需求尋找真實公司，不可編造公司、統編、登記號、聯絡資料或來源 URL。
台灣公司身分優先引用經濟部公開資料；海外公司引用所在地官方公司登記。代理／授權資格只能用原廠官方來源確認。
搜尋地區：{{(s.AllowOverseas?"台灣優先，可包含海外":"僅限台灣")}}；最多 {{s.CandidateCount}} 家，不得為湊數降低標準。
需求：{{s.RequirementName}}；分類：{{s.CostCategory}}；說明：{{s.RequirementDescription}}；地區：{{s.ServiceArea}}；品牌：{{s.PreferredBrands}}；排除：{{s.ExclusionConditions}}
自然語言補充：{{s.NaturalLanguageInput}}
確認規格：{{specificationJson}}
{{specificationRule}}

【採購意圖與供應商角色守門－必須先做】
1. 先判斷採購標的是「成品／客製成品／工程服務／設備／零組件／原物料」哪一類，再決定目標供應商角色。
2. 候選公司必須能直接供應本次採購標的，或具備完成該標的所需的製作、加工、整合、施工、經銷／授權能力；僅因其材料、品牌、原料、上游零件可能被使用，不代表它是本次供應商。
3. 若需求是成品或服務，純原料商、材料製造商、品牌母公司、泛用化工／塑膠／膠材廠、只有上游材料關聯的公司，除非公開來源明確證明其也直接承作／供應該成品或服務，否則 roleFitStatus 必須為 Mismatch 且不得列入 candidates。
4. 若需求本身就是原物料／零組件，材料商或零組件製造商才可視為 Direct；不可一律排除上游廠商。
5. 每個候選都要回傳 supplierRole、roleFitStatus、roleFitReason；只有 Direct 或有直接公開證據支持的 Conditional 才可留在 candidates。
6. 特別案例：若需求是招牌、門牌、標示牌、看板、signage 等成品，目標應是招牌／標示系統製作商、廣告工程商、客製加工／雷雕／CNC／壓克力成品製作商、可交付成品的施工整合商；純塑膠原料、PVC／樹脂、膠帶／黏著材料、薄膜或基材供應商不是候選，除非來源明確證明其直接製作或承作該招牌／標示成品。

搜尋時把需求視為實際採購意圖，主動展開同義詞、常用商品名、英文名稱、品類名稱與正確供應商角色，不要只做完整字串搜尋。餐飲／食品類需求應同時搜尋進口商、冷凍食品商、餐飲食材供應商、Foodservice 經銷商與產品型錄。
同一候選可用多個公開來源交叉證明不同規格，不要求單一頁面同時列出全部品項。規格判定以「語意是否相同」為準，不做單純逐字比對；可把英文原廠規格、中文需求說明、常用縮寫與同義詞正規化後比較，但證據摘要仍應保留原始來源語意。若找不到全部規格都明確符合的公司，仍應回傳真實且高度相關的部分符合／待查證候選，並在 matches 明確標示 Partial 或 Pending；不要因無法證明全部規格就回傳空 candidates。
禁止使用或推測任何採購價格、PO、合約、請款、付款、專案成本、預算、毛利或內部評語。
控制輸出長度：每家公司 evidence 最多 3 筆；summary、reason 各以 120 字內為原則；不要重複敘述相同證據。
只輸出單一 JSON 物件，不要 Markdown、不要 code fence、不要前後說明：{"candidates":[{"name":"","shortName":"","fullName":"","taxId":null,"website":null,"address":null,"phone":null,"email":null,"mainProductsServices":"","supplierRole":"直接供應本次採購標的的角色","roleFitStatus":"Direct|Conditional|Mismatch","roleFitReason":"120字內說明為何此公司角色符合或不符合採購標的","isOverseas":false,"registrationStatus":null,"registrationSourceType":null,"registrationSourceUrl":null,"qualificationStatus":null,"reason":"","sourceReliabilityScore":0,"qualificationScore":0,"serviceAreaScore":0,"brandAuthorizationScore":0,"evidence":[{"url":"","pageTitle":"","sourceType":"GovernmentOfficialRegistry|CompanyOfficialWebsite|OfficialProductPage|ManufacturerPartnerList|Association|IndustryPlatform|BusinessDirectory|Other","summary":"","publishedAt":null,"isPrimary":true}],"matches":[{"specificationIndex":1,"specification":"輸入規格原文","status":"Matched|Partial|Pending|NotMatched","score":0,"reason":"","evidence":""}]}]}
""";
    }
    private static AgentPayload ParseAgentPayload(string modelText)
    {
        var payloadJson=ExtractJsonPayload(modelText);
        using var document=JsonDocument.Parse(payloadJson);
        var options=new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive=true,
            NumberHandling=JsonNumberHandling.AllowReadingFromString
        };
        AgentPayload? payload;
        if(document.RootElement.ValueKind==JsonValueKind.Array)
        {
            var candidates=JsonSerializer.Deserialize<List<AgentCandidate>>(document.RootElement.GetRawText(),options)??new();
            payload=new AgentPayload{Candidates=candidates};
        }
        else
        {
            payload=JsonSerializer.Deserialize<AgentPayload>(document.RootElement.GetRawText(),options);
        }
        if(payload==null)throw new InvalidOperationException("AI 回應 JSON 內容為 null。");
        payload.Candidates??=new();
        return payload;
    }

    private async Task<RepairResult> ParseAgentPayloadWithRepairAsync(string searchNo,int executionId,string model,string modelText,CancellationToken ct)
    {
        try
        {
            return new RepairResult(ParseAgentPayload(modelText),0,0);
        }
        catch (Exception parseException) when (parseException is JsonException or InvalidOperationException)
        {
            logger.LogWarning(parseException, "Vendor Discovery {SearchNo} execution {ExecutionId} required automatic JSON repair.", searchNo, executionId);
            try
            {
                return await RepairAgentPayloadAsync(model,modelText,ct);
            }
            catch (Exception repairException) when (repairException is not OperationCanceledException)
            {
                throw new InvalidOperationException($"AI 回應原始解析失敗，且自動 JSON 修復亦失敗：{repairException.Message}",repairException);
            }
        }
    }

    private async Task<string?> ResolveSubstepKeyAsync(CancellationToken ct)
    {
        using var scope=scopeFactory.CreateScope();
        var runtime=scope.ServiceProvider.GetRequiredService<IAiProviderRuntimeResolver>();
        var p=await runtime.GetByCodeAsync("DEEPSEEK",ct);
        var state=runtime.GetAvailabilityStatus(p,AiCapability.Structured);
        if(!state.Available)throw new InvalidOperationException(state.Reason);
        return runtime.ResolveApiKey(p!);
    }

    private async Task<RepairResult> RepairAgentPayloadAsync(string model,string modelText,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(modelText))throw new InvalidOperationException("AI 模型輸出為空白，無法自動修復 JSON。");
        var apiKey=await ResolveSubstepKeyAsync(ct);
        if(string.IsNullOrWhiteSpace(apiKey))throw new InvalidOperationException("DeepSeek API Key 尚未設定，無法自動修復 JSON。");
        var baseUrl=(configuration["DeepSeek:BaseUrl"]??"https://api.deepseek.com").TrimEnd('/');
        var repairPrompt=$$"""
以下內容是供應商探索 Agent 的模型輸出，但 JSON 可能有截斷、Markdown、額外文字、欄位型別或括號錯誤。
請只做格式修復，不新增、猜測或改寫任何公司、網址、證據、規格符合狀態或事實。
若原內容是 candidates 陣列，包成 {"candidates":[...]}。無法確認的欄位保留 null 或原值。
只輸出一個可被 JSON parser 直接讀取的物件，不要 Markdown，不要 code fence，不要說明。

原始模型輸出：
{{Preview(modelText,24000)}}
""";
        using var request=new HttpRequestMessage(HttpMethod.Post,$"{baseUrl}/chat/completions");
        request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",apiKey);
        request.Content=new StringContent(JsonSerializer.Serialize(new
        {
            model,
            messages=new object[]
            {
                new { role="system",content="你是嚴格的 JSON 格式修復器，只能保留輸入已存在的事實。" },
                new { role="user",content=repairPrompt }
            },
            response_format=new { type="json_object" },
            temperature=0,
            max_tokens=10000
        }),Encoding.UTF8,"application/json");
        using var response=await Client.SendAsync(request,ct);
        var body=await response.Content.ReadAsStringAsync(ct);
        if(!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"AI JSON 自動修復失敗（HTTP {(int)response.StatusCode}）。");
        var normalized=NormalizeResponseText(body);
        string repairedText; long inputTokens=0,outputTokens=0;
        if(TryParseJsonDocument(normalized,out var document))
        {
            using(document)
            {
                var root=document.RootElement;
                if(TryGetProviderError(root,out var providerError))throw new InvalidOperationException($"AI JSON 自動修復 Provider Error：{providerError}");
                inputTokens=ReadUsageLong(root,"input_tokens","prompt_tokens");
                outputTokens=ReadUsageLong(root,"output_tokens","completion_tokens");
                repairedText=root.ValueKind==JsonValueKind.Object&&root.TryGetProperty("candidates",out _) ? root.GetRawText() : ExtractOutputText(root);
            }
        }
        else repairedText=normalized;
        return new RepairResult(ParseAgentPayload(repairedText),inputTokens,outputTokens);
    }

    private async Task<SemanticReviewResult> ReviewSpecificationMatchesAsync(string model,VendorDiscoveryExecutionSnapshot snapshot,IEnumerable<VendorDiscoverySpecification> specifications,AgentPayload payload,CancellationToken ct)
    {
        var apiKey=await ResolveSubstepKeyAsync(ct);
        if(string.IsNullOrWhiteSpace(apiKey))throw new InvalidOperationException("DeepSeek API Key 尚未設定，無法執行語意規格複核。");
        var baseUrl=(configuration["DeepSeek:BaseUrl"]??"https://api.deepseek.com").TrimEnd('/');
        var specs=specifications.OrderBy(x=>x.SortOrder).Select((x,i)=>new{specificationIndex=i+1,x.Specification,x.Type}).ToList();
        var candidates=payload.Candidates.Select((c,i)=>new
        {
            candidateIndex=i+1,
            name=c.Name??c.FullName??c.ShortName,
            c.Website,
            c.MainProductsServices,
            c.QualificationStatus,
            currentMatches=c.Matches.Select(m=>new{m.SpecificationIndex,m.Status,m.Score,m.Reason,m.Evidence}),
            evidence=c.Evidence.Take(3).Select(e=>new{e.Url,e.PageTitle,e.SourceType,e.Summary})
        }).ToList();
        var prompt=$$"""
你是供應商規格語意複核 Agent。你不負責重新發明候選，而是針對既有候選與已蒐集公開證據，重新判定輸入規格是否符合。
需求：{{snapshot.RequirementName}}
品牌偏好：{{snapshot.PreferredBrands}}
確認規格：{{JsonSerializer.Serialize(specs)}}
既有候選：{{JsonSerializer.Serialize(candidates)}}

必須遵守：
1. 多語語意正規化：中文、英文、法文等同義詞視為同一概念；品牌、型號、料號原樣保留。
2. 產品階層推理：系列、型號、產品家族、功能描述可建立父子關係。例如 ISR4451-X 屬於 Cisco 4000 Series ISR；「routing/security/switching/application visibility」可作為該系列能力描述，不要要求逐字相同。
3. 證據鏈可以跨來源組合，但每一環都必須來自公開來源：
   - 原廠產品頁可證明「產品/系列/型號具備哪些能力」。
   - 原廠夥伴名錄可證明「候選公司與品牌的夥伴/授權關係」。
   - 候選公司自己的官方產品/服務頁可直接證明供應或服務能力。
4. 不可把「既有供應商」本身當成規格符合證據；Vendor Master 只代表公司內已有建檔。
5. Matched：有候選自身官方資料明確證明，或有完整且合理的「原廠產品能力 + 原廠夥伴/授權」證據鏈支持此規格。
6. Partial：品牌/系列/服務能力高度相關，但缺少特定型號、特定能力或供應範圍的直接證據。
7. Pending：只有泛品牌關聯、第三方來源、證據不足或無法建立完整證據鏈。
8. NotMatched：有明確相反證據或明顯不同產品/能力。
9. 若既有 Evidence 已包含原廠官方產品頁或原廠官方夥伴資料並能形成完整證據鏈，可以提高為 Partial/Matched；本階段不得假設模型可以自行上網搜尋，不得使用猜測。
10. 不要修改候選公司身分、統編、聯絡方式；只回傳規格複核結果。

只輸出 JSON：
{"candidates":[{"candidateIndex":1,"matches":[{"specificationIndex":1,"status":"Matched|Partial|Pending|NotMatched","score":0,"reason":"120字內","evidence":"120字內","evidenceUrl":null,"sourceType":"OfficialProductPage|ManufacturerPartnerList|CompanyOfficialWebsite|GovernmentOfficialRegistry|Other"}]}]}
""";
        using var request=new HttpRequestMessage(HttpMethod.Post,$"{baseUrl}/responses");
        request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",apiKey);
        request.Content=new StringContent(JsonSerializer.Serialize(new
        {
            model,
            input=prompt,
            temperature=0.05,
            max_output_tokens=12000
        }),Encoding.UTF8,"application/json");
        using var response=await Client.SendAsync(request,ct);
        var body=await response.Content.ReadAsStringAsync(ct);
        if(!response.IsSuccessStatusCode)throw new InvalidOperationException($"語意規格複核失敗（HTTP {(int)response.StatusCode}）。");
        var normalized=NormalizeResponseText(body);
        string modelText;long inputTokens=0,outputTokens=0;
        if(TryParseJsonDocument(normalized,out var document))
        {
            using(document)
            {
                var root=document.RootElement;
                if(TryGetProviderError(root,out var providerError))throw new InvalidOperationException($"語意規格複核 Provider Error：{providerError}");
                inputTokens=ReadLong(root,"usage","input_tokens");outputTokens=ReadLong(root,"usage","output_tokens");
                modelText=root.ValueKind==JsonValueKind.Object&&root.TryGetProperty("candidates",out _)?root.GetRawText():ExtractOutputText(root);
            }
        }
        else modelText=normalized;
        var json=ExtractJsonPayload(modelText);
        var options=new JsonSerializerOptions{PropertyNameCaseInsensitive=true,NumberHandling=JsonNumberHandling.AllowReadingFromString};
        var review=JsonSerializer.Deserialize<SemanticReviewPayload>(json,options)??new SemanticReviewPayload();
        review.Candidates??=new();
        return new SemanticReviewResult(review,inputTokens,outputTokens);
    }

    private static void ApplySemanticReview(AgentPayload payload,SemanticReviewPayload review)
    {
        foreach(var reviewedCandidate in review.Candidates)
        {
            if(reviewedCandidate.CandidateIndex<1||reviewedCandidate.CandidateIndex>payload.Candidates.Count)continue;
            var candidate=payload.Candidates[reviewedCandidate.CandidateIndex-1];
            foreach(var reviewedMatch in reviewedCandidate.Matches??new())
            {
                if(!reviewedMatch.SpecificationIndex.HasValue)continue;
                var current=candidate.Matches.FirstOrDefault(x=>x.SpecificationIndex==reviewedMatch.SpecificationIndex.Value);
                if(current==null)
                {
                    current=new AgentMatch{SpecificationIndex=reviewedMatch.SpecificationIndex};
                    candidate.Matches.Add(current);
                }
                var normalized=NormalizeMatch(reviewedMatch.Status);
                // 語意複核可補強或修正第一階段，但沒有明確證據時仍保持 Pending。
                current.Status=normalized;
                current.Score=Clamp(reviewedMatch.Score);
                current.Reason=reviewedMatch.Reason;
                current.Evidence=reviewedMatch.Evidence;
                current.EvidenceUrl=reviewedMatch.EvidenceUrl;
                current.EvidenceSourceType=reviewedMatch.SourceType;
                if(IsHttpUrl(reviewedMatch.EvidenceUrl) && !candidate.Evidence.Any(e=>string.Equals(e.Url,reviewedMatch.EvidenceUrl,StringComparison.OrdinalIgnoreCase)))
                {
                    candidate.Evidence.Add(new AgentEvidence
                    {
                        Url=reviewedMatch.EvidenceUrl,
                        PageTitle="規格語意複核來源",
                        SourceType=reviewedMatch.SourceType??"Other",
                        Summary=reviewedMatch.Evidence,
                        IsPrimary=reviewedMatch.SourceType is "OfficialProductPage" or "ManufacturerPartnerList" or "CompanyOfficialWebsite" or "GovernmentOfficialRegistry"
                    });
                }
            }
        }
    }

    private sealed record SemanticReviewResult(SemanticReviewPayload Payload,long InputTokens,long OutputTokens);
    private sealed class SemanticReviewPayload { public List<SemanticReviewCandidate> Candidates { get; set; } = new(); }
    private sealed class SemanticReviewCandidate { public int CandidateIndex { get; set; } public List<SemanticReviewMatch> Matches { get; set; } = new(); }
    private sealed class SemanticReviewMatch { public int? SpecificationIndex { get; set; } public string? Status { get; set; } public decimal Score { get; set; } public string? Reason { get; set; } public string? Evidence { get; set; } public string? EvidenceUrl { get; set; } public string? SourceType { get; set; } }

    private static long ReadUsageLong(JsonElement root,string primaryName,string fallbackName)
    {
        if(!root.TryGetProperty("usage",out var usage)||usage.ValueKind!=JsonValueKind.Object)return 0;
        if(usage.TryGetProperty(primaryName,out var primary)&&primary.TryGetInt64(out var primaryValue))return primaryValue;
        return usage.TryGetProperty(fallbackName,out var fallback)&&fallback.TryGetInt64(out var fallbackValue)?fallbackValue:0;
    }

    private sealed record RepairResult(AgentPayload Payload,long InputTokens,long OutputTokens);

    private static string ExtractOutputText(JsonElement root)
    {
        if(root.TryGetProperty("output_text",out var direct)&&direct.ValueKind==JsonValueKind.String)return direct.GetString()??string.Empty;
        if(root.TryGetProperty("output",out var output)&&output.ValueKind==JsonValueKind.Array)
            foreach(var item in output.EnumerateArray())
                if(item.TryGetProperty("content",out var content)&&content.ValueKind==JsonValueKind.Array)
                    foreach(var c in content.EnumerateArray())
                        if((!c.TryGetProperty("type",out var type)||type.ValueKind!=JsonValueKind.String||type.GetString()=="output_text")
                            &&c.TryGetProperty("text",out var text)&&text.ValueKind==JsonValueKind.String)return text.GetString()??string.Empty;
        if(root.TryGetProperty("choices",out var choices)&&choices.ValueKind==JsonValueKind.Array)
            foreach(var choice in choices.EnumerateArray())
                if(choice.TryGetProperty("message",out var message)&&message.ValueKind==JsonValueKind.Object
                    &&message.TryGetProperty("content",out var content)&&content.ValueKind==JsonValueKind.String)return content.GetString()??string.Empty;
        if(root.TryGetProperty("status",out var status)&&status.ValueKind==JsonValueKind.String&&status.GetString()=="incomplete")
        {
            var reason=root.TryGetProperty("incomplete_details",out var details)&&details.ValueKind==JsonValueKind.Object
                &&details.TryGetProperty("reason",out var reasonElement)&&reasonElement.ValueKind==JsonValueKind.String
                ? reasonElement.GetString():null;
            throw new InvalidOperationException($"DeepSeek Responses API 回應未完成{(string.IsNullOrWhiteSpace(reason)?string.Empty:$"（{reason}）")}，且沒有可解析的最終輸出。若原因為 max_output_tokens，代表模型在輸出最終 JSON 前已耗盡本次輸出 Token 額度。");
        }
        throw new InvalidOperationException("DeepSeek JSON 回應中找不到模型輸出文字。");
    }
    private static bool TryGetProviderError(JsonElement root,out string message)
    {
        message=string.Empty;
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("error",out var error)
            ||error.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)return false;
        if(error.ValueKind==JsonValueKind.String)
        {
            message=error.GetString()?.Trim()??string.Empty;
            return !string.IsNullOrWhiteSpace(message);
        }
        if(error.ValueKind!=JsonValueKind.Object)return false;
        var parts=new List<string>();
        foreach(var name in new[]{"message","code","type"})
        {
            if(!error.TryGetProperty(name,out var value)||value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)continue;
            var text=value.ValueKind==JsonValueKind.String?value.GetString()?.Trim():value.GetRawText().Trim();
            if(string.IsNullOrWhiteSpace(text)||text=="{}"||text=="[]")continue;
            parts.Add(name=="message"?text:$"{name}: {text}");
        }
        if(parts.Count==0)return false;
        message=Preview(string.Join(" | ",parts),500);
        return true;
    }
    private static long ReadLong(JsonElement root,string parent,string name)=>root.TryGetProperty(parent,out var p)&&p.TryGetProperty(name,out var v)&&v.TryGetInt64(out var n)?n:0;
    private void LogRawResponse(string provider,string model,int httpStatus,string? contentType,string rawResponse)
    {
        if(!hostEnvironment.IsDevelopment()&&!hostEnvironment.IsEnvironment("Test"))return;
        logger.LogInformation("VendorDiscovery AI response. Provider={Provider} Model={Model} HttpStatus={HttpStatus} ContentType={ContentType} RawResponse={RawResponse}",provider,model,httpStatus,contentType??"(none)",Preview(rawResponse,4000));
    }
    private static string NormalizeResponseText(string? value)=>(value??string.Empty).Trim().TrimStart('\uFEFF');
    private static bool LooksLikeHtml(string? contentType,string value)=>
        (contentType?.Contains("text/html",StringComparison.OrdinalIgnoreCase)??false)
        ||value.StartsWith("<!DOCTYPE html",StringComparison.OrdinalIgnoreCase)
        ||value.StartsWith("<html",StringComparison.OrdinalIgnoreCase);
    private static bool TryParseJsonDocument(string value,out JsonDocument document)
    {
        try{document=JsonDocument.Parse(value);return true;}
        catch(JsonException){document=null!;return false;}
    }
    private static string ExtractJsonPayload(string value)
    {
        var text=NormalizeResponseText(value);
        if(string.IsNullOrWhiteSpace(text))throw new InvalidOperationException("AI 模型輸出為空白內容。");
        for(var start=0;start<text.Length;start++)
        {
            var opening=text[start];
            if(opening is not ('{' or '['))continue;
            var closing=opening=='{'?'}':']'; var depth=0; var inString=false; var escaped=false;
            for(var index=start;index<text.Length;index++)
            {
                var current=text[index];
                if(inString)
                {
                    if(escaped){escaped=false;continue;}
                    if(current=='\\'){escaped=true;continue;}
                    if(current=='"')inString=false;
                    continue;
                }
                if(current=='"'){inString=true;continue;}
                if(current==opening)depth++;
                else if(current==closing&&--depth==0)
                {
                    var candidate=text[start..(index+1)];
                    if(TryParseJsonDocument(candidate,out var document)){document.Dispose();return candidate;}
                    break;
                }
            }
        }
        throw new InvalidOperationException("AI 模型輸出不包含有效 JSON 物件或陣列。");
    }
    private static string BuildRawResponseRecord(string? contentType,string rawResponse,string parseError)=>
        $"Content-Type: {contentType??"(none)"}\nParse Error: {parseError}\nRaw Response: {Preview(rawResponse,1500)}";
    private static string Preview(string? value,int maxLength)
    {
        var normalized=(value??string.Empty).Replace("\0",string.Empty);
        return normalized.Length<=maxLength?normalized:normalized[..maxLength]+"…";
    }
    private static decimal Clamp(decimal value)=>Math.Clamp(value,0,100);
    private static string NormalizeMatch(string? value)=>value is "Matched" or "Partial" or "Pending" or "NotMatched"?value:"Pending";
    private static bool IsAbnormal(string value)=>new[]{"解散","撤銷","廢止","停業","dissolved","revoked","suspended"}.Any(x=>value.Contains(x,StringComparison.OrdinalIgnoreCase));
    private static bool IsHttpUrl(string? value)=>Uri.TryCreate(value,UriKind.Absolute,out var uri)&&(uri.Scheme==Uri.UriSchemeHttp||uri.Scheme==Uri.UriSchemeHttps);
    private static string? Domain(string? url){if(string.IsNullOrWhiteSpace(url))return null;if(!Uri.TryCreate(url.StartsWith("http",StringComparison.OrdinalIgnoreCase)?url:"https://"+url,UriKind.Absolute,out var uri))return null;return uri.Host.StartsWith("www.")?uri.Host[4..].ToLowerInvariant():uri.Host.ToLowerInvariant();}
    private async Task<decimal?> EstimateCostAsync(ApplicationDbContext db,string? provider,long input,long output,CancellationToken ct)
    {
        var code=(provider??string.Empty).Trim().ToUpperInvariant() switch
        {
            "OPENAI"=>"OPENAI",
            "OPENAI / CHATGPT"=>"OPENAI",
            "GEMINI"=>"GEMINI",
            _=>"DEEPSEEK"
        };
        var values=await db.SystemSettings.AsNoTracking()
            .Where(x=>x.SettingGroup=="AIProvider")
            .OrderBy(x=>x.SortOrder)
            .Select(x=>x.SettingValue)
            .ToListAsync(ct);
        foreach(var value in values)
        {
            if(string.IsNullOrWhiteSpace(value))continue;
            try
            {
                using var doc=JsonDocument.Parse(value);
                var root=doc.RootElement;
                var storedCode=root.TryGetProperty("code",out var c)?c.GetString():root.TryGetProperty("Code",out c)?c.GetString():null;
                if(!string.Equals(storedCode,code,StringComparison.OrdinalIgnoreCase))continue;
                decimal? inputRate=ReadDecimalProperty(root,"inputCostPerMillionUsd","InputCostPerMillionUsd");
                decimal? outputRate=ReadDecimalProperty(root,"outputCostPerMillionUsd","OutputCostPerMillionUsd");
                if(inputRate.HasValue&&outputRate.HasValue)return(input*inputRate.Value+output*outputRate.Value)/1_000_000m;
            }
            catch(JsonException){ }
        }
        var i=code switch
        {
            "OPENAI"=>configuration.GetValue<decimal?>("AiPricing:OpenAIInputPer1MUsd"),
            "GEMINI"=>configuration.GetValue<decimal?>("AiPricing:GeminiInputPer1MUsd")??configuration.GetValue<decimal?>("AiPricing:Gemini35FlashInputPer1MUsd"),
            _=>configuration.GetValue<decimal?>("AiPricing:DeepSeekInputPer1MUsd")
        };
        var o=code switch
        {
            "OPENAI"=>configuration.GetValue<decimal?>("AiPricing:OpenAIOutputPer1MUsd"),
            "GEMINI"=>configuration.GetValue<decimal?>("AiPricing:GeminiOutputPer1MUsd")??configuration.GetValue<decimal?>("AiPricing:Gemini35FlashOutputPer1MUsd"),
            _=>configuration.GetValue<decimal?>("AiPricing:DeepSeekOutputPer1MUsd")
        };
        return i.HasValue&&o.HasValue?(input*i.Value+output*o.Value)/1_000_000m:null;
    }

    private static decimal? ReadDecimalProperty(JsonElement root,string camel,string pascal)
    {
        if(root.TryGetProperty(camel,out var value)||root.TryGetProperty(pascal,out value))
        {
            if(value.ValueKind==JsonValueKind.Number&&value.TryGetDecimal(out var number))return number;
            if(value.ValueKind==JsonValueKind.String&&decimal.TryParse(value.GetString(),out number))return number;
        }
        return null;
    }
    private sealed class AgentPayload { public List<AgentCandidate> Candidates { get; set; } = new(); }
    private sealed class AgentCandidate { public string? Name{get;set;} public string? ShortName{get;set;} public string? FullName{get;set;} public string? TaxId{get;set;} public string? Website{get;set;} public string? Address{get;set;} public string? Phone{get;set;} public string? Email{get;set;} public string? MainProductsServices{get;set;} public string? SupplierRole{get;set;} public string? RoleFitStatus{get;set;} public string? RoleFitReason{get;set;} public bool IsOverseas{get;set;} public string? RegistrationStatus{get;set;} public string? RegistrationSourceType{get;set;} public string? RegistrationSourceUrl{get;set;} public string? QualificationStatus{get;set;} public string? Reason{get;set;} public decimal SourceReliabilityScore{get;set;} public decimal QualificationScore{get;set;} public decimal ServiceAreaScore{get;set;} public decimal BrandAuthorizationScore{get;set;} public List<AgentEvidence> Evidence{get;set;}=new(); public List<AgentMatch> Matches{get;set;}=new(); }
    private sealed class AgentEvidence { public string? Url{get;set;} public string? PageTitle{get;set;} public string? SourceType{get;set;} public string? Summary{get;set;} public DateTime? PublishedAt{get;set;} public bool IsPrimary{get;set;} }
    private sealed class AgentMatch { public int? SpecificationIndex{get;set;} public string? Specification{get;set;} public string? Status{get;set;} public decimal Score{get;set;} public string? Reason{get;set;} public string? Evidence{get;set;} public string? EvidenceUrl{get;set;} public string? EvidenceSourceType{get;set;} }
}
