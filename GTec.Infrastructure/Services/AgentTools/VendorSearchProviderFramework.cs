using GTec.Application.AI;
using System.Text.Json;
using System.Text.RegularExpressions;
using GTec.Application.AgentTools;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GTec.Infrastructure.Services.AgentTools;

public sealed class SystemSettingVendorSearchSourceCatalog : IVendorSearchSourceCatalog
{
    private readonly ApplicationDbContext _db;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };

    public SystemSettingVendorSearchSourceCatalog(ApplicationDbContext db) => _db = db;

    public async Task<IReadOnlyList<VendorSearchSourceDefinition>> GetEnabledAsync(CancellationToken cancellationToken = default)
    {
        var rows = await _db.SystemSettings.AsNoTracking()
            .Where(x => x.SettingGroup == VendorSearchSourceDefaults.SettingGroup)
            .OrderBy(x => x.SortOrder)
            .ThenBy(x => x.SettingName)
            .Select(x => x.SettingValue)
            .ToListAsync(cancellationToken);

        // The 598 management page persists defaults. This fallback keeps the framework deterministic
        // before the management page has been opened for the first time.
        var sources = rows.Count == 0
            ? VendorSearchSourceDefaults.Create().ToList()
            : rows.Select(Deserialize).Where(x => x != null).Cast<VendorSearchSourceDefinition>().ToList();

        return sources
            .Where(x => x.Enabled)
            .OrderBy(x => x.Priority)
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static VendorSearchSourceDefinition? Deserialize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        try { return JsonSerializer.Deserialize<VendorSearchSourceDefinition>(value, JsonOptions); }
        catch (JsonException) { return null; }
    }
}

public sealed class SupplierSearchProviderRouter : ISupplierSearchProviderRouter
{
    private readonly IReadOnlyList<ISupplierSearchProvider> _providers;

    public SupplierSearchProviderRouter(IEnumerable<ISupplierSearchProvider> providers)
        => _providers = providers.ToList();

    public ISupplierSearchProvider? Resolve(VendorSearchSourceDefinition source)
    {
        if (string.IsNullOrWhiteSpace(source.Adapter)) return null;

        return _providers.FirstOrDefault(x =>
                   string.Equals(x.AdapterCode, source.Adapter, StringComparison.OrdinalIgnoreCase))
               ?? _providers.FirstOrDefault(x => x.CanHandle(source));
    }

    public bool IsAvailable(VendorSearchSourceDefinition source) => Resolve(source) != null;
}

public sealed class SupplierSearchPlanner : ISupplierSearchPlanner
{
    private readonly IVendorSearchSourceCatalog _catalog;
    private readonly ISupplierSearchProviderRouter _router;

    public SupplierSearchPlanner(IVendorSearchSourceCatalog catalog, ISupplierSearchProviderRouter router)
    {
        _catalog = catalog;
        _router = router;
    }

    public async Task<SupplierSearchPlan> CreatePlanAsync(SupplierSearchRequest request, CancellationToken cancellationToken = default)
    {
        var enabled = await _catalog.GetEnabledAsync(cancellationToken);
        var explicitCodes = request.SourceCodes
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(Normalize)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var countries = request.CountryCodes
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(Normalize)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var items = enabled
            .Where(source => explicitCodes.Count == 0 || explicitCodes.Contains(Normalize(source.Code)))
            .Where(source => CountryMatches(source, countries, request.AllowOverseas))
            .Where(source => CapabilitiesMatchDiscovery(source, request.RequiredCapabilities))
            .OrderBy(source => source.Priority)
            .ThenBy(source => source.Name, StringComparer.OrdinalIgnoreCase)
            .Select(source => new SupplierSearchPlanItem
            {
                Source = source,
                AdapterAvailable = _router.IsAvailable(source),
                SelectionReason = BuildSelectionReason(source, explicitCodes.Count > 0, countries.Count > 0)
            })
            .ToList();

        return new SupplierSearchPlan { PlannedAtUtc = DateTime.UtcNow, Items = items };
    }

    private static bool CountryMatches(VendorSearchSourceDefinition source, HashSet<string> countries, bool allowOverseas)
    {
        var sourceCountry = Normalize(source.CountryCode);
        if (sourceCountry is "" or "GLOBAL" or "ALL") return true;
        if (countries.Count > 0) return countries.Contains(sourceCountry);
        if (allowOverseas) return true;
        return sourceCountry == "TW";
    }

    private static bool Supports(VendorSearchSourceDefinition source, SupplierSearchCapability capability) => capability switch
    {
        SupplierSearchCapability.KeywordSearch => source.SupportsKeywordSearch,
        SupplierSearchCapability.CompanyLookup => source.SupportsCompanyLookup,
        SupplierSearchCapability.ProductSearch => source.SupportsProductSearch,
        SupplierSearchCapability.CategorySearch => source.SupportsCategorySearch,
        _ => false
    };

    private static bool CapabilitiesMatchDiscovery(VendorSearchSourceDefinition source, IReadOnlyCollection<SupplierSearchCapability> required)
    {
        // WEB is the broad discovery source. Product/category/company intent should not exclude it
        // as long as keyword search is enabled; technical specifications are validated later.
        if (string.Equals(source.Code, "WEB", StringComparison.OrdinalIgnoreCase)
            || string.Equals(source.SourceType, "WebSearch", StringComparison.OrdinalIgnoreCase))
            return source.SupportsKeywordSearch;

        return required.All(capability => Supports(source, capability));
    }

    private static string BuildSelectionReason(VendorSearchSourceDefinition source, bool explicitSelection, bool countryFiltered)
    {
        var parts = new List<string>();
        if (explicitSelection) parts.Add("使用者/流程指定來源");
        else parts.Add("已啟用且符合搜尋能力");
        if (countryFiltered) parts.Add($"國家={source.CountryCode}");
        parts.Add($"Priority={source.Priority}");
        return string.Join("；", parts);
    }

    private static string Normalize(string? value) => (value ?? string.Empty).Trim().ToUpperInvariant();
}

public sealed class SupplierSearchPipeline : ISupplierSearchPipeline
{
    private readonly ISupplierSearchPlanner _planner;
    private readonly ISupplierSearchProviderRouter _router;
    private readonly ILogger<SupplierSearchPipeline> _logger;

    public SupplierSearchPipeline(ISupplierSearchPlanner planner, ISupplierSearchProviderRouter router, ILogger<SupplierSearchPipeline> logger)
    {
        _planner = planner;
        _router = router;
        _logger = logger;
    }

    public Task<SupplierSearchPlan> PlanAsync(SupplierSearchRequest request, CancellationToken cancellationToken = default)
        => _planner.CreatePlanAsync(request, cancellationToken);

    public async Task<SupplierSearchPipelineResult> ExecuteAsync(SupplierSearchRequest request, CancellationToken cancellationToken = default)
    {
        var plan = await _planner.CreatePlanAsync(request, cancellationToken);
        var results = new List<SupplierSearchProviderResult>(plan.Items.Count);

        foreach (var item in plan.Items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var provider = _router.Resolve(item.Source);
            if (provider == null)
            {
                var now = DateTime.UtcNow;
                results.Add(new SupplierSearchProviderResult
                {
                    SourceCode = item.Source.Code,
                    SourceName = item.Source.Name,
                    Adapter = item.Source.Adapter ?? string.Empty,
                    Status = "Skipped",
                    Message = "Search Source 已啟用，但 Adapter 尚未於執行環境註冊。",
                    StartedAtUtc = now,
                    CompletedAtUtc = now
                });
                continue;
            }

            try
            {
                results.Add(await provider.SearchAsync(item.Source, request, cancellationToken));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Vendor search provider failed. Source={SourceCode}, Adapter={Adapter}", item.Source.Code, item.Source.Adapter);
                var now = DateTime.UtcNow;
                results.Add(new SupplierSearchProviderResult
                {
                    SourceCode = item.Source.Code,
                    SourceName = item.Source.Name,
                    Adapter = provider.AdapterCode,
                    Status = "Failed",
                    Message = ex.Message,
                    StartedAtUtc = now,
                    CompletedAtUtc = now
                });
            }
        }

        return new SupplierSearchPipelineResult { Plan = plan, ProviderResults = results };
    }
}

public sealed class WebSearchProvider : ISupplierSearchProvider
{
    private readonly ApplicationDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly ILogger<WebSearchProvider> _logger;
    private readonly IAiProviderRuntimeResolver _runtime;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };

    public WebSearchProvider(ApplicationDbContext db, IConfiguration configuration, ILogger<WebSearchProvider> logger, IAiProviderRuntimeResolver runtime)
    {
        _db = db;
        _configuration = configuration;
        _logger = logger;
        _runtime = runtime;
    }

    public string AdapterCode => "WebSearchProvider";

    public bool CanHandle(VendorSearchSourceDefinition source) =>
        string.Equals(source.Code, "WEB", StringComparison.OrdinalIgnoreCase)
        || string.Equals(source.SourceType, "WebSearch", StringComparison.OrdinalIgnoreCase);

    public async Task<SupplierSearchProviderResult> SearchAsync(VendorSearchSourceDefinition source, SupplierSearchRequest request, CancellationToken cancellationToken = default)
    {
        var startedAt = DateTime.UtcNow;
        if (string.IsNullOrWhiteSpace(request.ProviderQuery))
            return Failed(source, startedAt, "Web Search 缺少 Provider Query。", null, null, null, null);

        var ai = await ResolveAnalysisAiProviderAsync(cancellationToken);
        if (ai == null)
            return Failed(source, startedAt, "沒有已啟用的 AI Provider，請先至 AI Provider 管理設定預設 Provider。", null, null, null, null);

        var apiKey = ResolveApiKey(ai);
        if (string.IsNullOrWhiteSpace(apiKey))
            return Failed(source, startedAt, $"{ai.Name} API Key 尚未設定。", ai.Code, ai.Model, null, null);

        // 605 Provider execution strategy:
        // - DeepSeek: function calling -> GTec search_web tool -> native search backend -> DeepSeek analysis.
        // - OpenAI: native Responses API web_search.
        // - Gemini: native Google Search grounding.
        // Vendor Discovery only selects the configured default AI Provider; provider-specific search
        // behavior is isolated here and all branches return the same SupplierSearchProviderResult.
        try
        {
            return NormalizeProviderCode(ai.Code) switch
            {
                "OPENAI" => await ExecuteOpenAiNativeSearchAsync(source, request, ai, apiKey, startedAt, cancellationToken),
                "GEMINI" => await ExecuteGeminiNativeSearchAsync(source, request, ai, apiKey, startedAt, cancellationToken),
                _ => await ExecuteDeepSeekAgentSearchAsync(source, request, ai, apiKey, startedAt, cancellationToken)
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Agent web search failed. AIProvider={AIProvider}", ai.Code);
            return Failed(source, startedAt, ex.Message, ai.Code, ai.Model, null, null);
        }
    }

    private async Task<SupplierSearchProviderResult> ExecuteDeepSeekAgentSearchAsync(
        VendorSearchSourceDefinition source,
        SupplierSearchRequest request,
        AiProviderConfig ai,
        string apiKey,
        DateTime startedAt,
        CancellationToken ct)
    {
        var tools = CreateSearchWebTools();
        var maxOutputTokens = Math.Clamp(_configuration.GetValue<int?>("VendorDiscovery:MaxOutputTokens") ?? 24000, 12000, 32000);
        var history = new List<object>
        {
            new { role = "user", content = BuildAgentPrompt(request.ProviderQuery!, source, request) }
        };
        string raw = string.Empty;
        int? status = null;
        string? contentType = null;
        var toolCallCount = 0;
        var searchHitCount = 0;
        var searchBackends = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var round = 1; round <= 8; round++)
        {
            ct.ThrowIfCancellationRequested();
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(Math.Clamp(ai.TimeoutSeconds, 30, 480)) };
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, Combine(ai.BaseUrl, "responses"));
            httpRequest.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);

            var payload = new Dictionary<string, object?>
            {
                ["model"] = ai.Model,
                ["input"] = history,
                ["tools"] = tools,
                ["tool_choice"] = "auto",
                ["temperature"] = 0.1,
                ["max_output_tokens"] = maxOutputTokens
            };
            httpRequest.Content = new StringContent(JsonSerializer.Serialize(payload), System.Text.Encoding.UTF8, "application/json");
            using var response = await client.SendAsync(httpRequest, ct);
            raw = await response.Content.ReadAsStringAsync(ct);
            status = (int)response.StatusCode;
            contentType = response.Content.Headers.ContentType?.ToString();

            if (!response.IsSuccessStatusCode)
                return Failed(source, startedAt, $"{ai.Name} Agent 呼叫失敗（HTTP {status}）。", ai.Code, ai.Model, status, raw, contentType);

            var parsed = ParseAgentResponse(raw);
            foreach (var item in parsed.OutputItems)
                history.Add(item);

            if (parsed.SearchCalls.Count == 0)
            {
                return new SupplierSearchProviderResult
                {
                    SourceCode = source.Code,
                    SourceName = source.Name,
                    Adapter = AdapterCode,
                    Status = "Completed",
                    Message = toolCallCount == 0
                        ? $"{ai.Name} 完成供應商分析（未呼叫 search_web）。"
                        : $"Agent Web Search 完成：search_web {toolCallCount} 次，取得 {searchHitCount} 筆搜尋證據；Backend={string.Join(", ", searchBackends)}。",
                    AiProvider = ai.Code,
                    AiModel = ai.Model,
                    HttpStatusCode = status,
                    ResponseContentType = contentType,
                    RawResponse = raw,
                    StartedAtUtc = startedAt,
                    CompletedAtUtc = DateTime.UtcNow
                };
            }

            var outputs = new List<object>();
            foreach (var call in parsed.SearchCalls)
            {
                toolCallCount++;
                var result = await ExecuteSearchWebToolAsync(source, request, call.ArgumentsJson, ct);
                searchHitCount += result.Hits.Count;
                if (!string.IsNullOrWhiteSpace(result.Backend)) searchBackends.Add(result.Backend);

                outputs.Add(new
                {
                    type = "function_call_output",
                    call_id = call.CallId,
                    output = JsonSerializer.Serialize(new
                    {
                        ok = result.Success,
                        backend = result.Backend,
                        query = result.Query,
                        error = result.Error,
                        results = result.Hits.Select((x, i) => new
                        {
                            rank = i + 1,
                            title = x.Title,
                            url = x.Url,
                            snippet = x.Snippet
                        })
                    })
                });
            }

            history.AddRange(outputs);
        }

        return Failed(source, startedAt, "Agent Web Search 超過允許的工具呼叫回合數。", ai.Code, ai.Model, status, raw, contentType);
    }

    private async Task<SupplierSearchProviderResult> ExecuteOpenAiNativeSearchAsync(
        VendorSearchSourceDefinition source,
        SupplierSearchRequest request,
        AiProviderConfig ai,
        string apiKey,
        DateTime startedAt,
        CancellationToken ct)
    {
        if (!ai.SupportsWebSearch)
            return Failed(source, startedAt, $"{ai.Name} 已停用 Web Search 能力。", ai.Code, ai.Model, null, null);

        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(Math.Clamp(ai.TimeoutSeconds, 30, 480)) };
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, Combine(ai.BaseUrl, "responses"));
        httpRequest.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);
        var payload = new
        {
            model = ai.Model,
            input = BuildNativeSearchPrompt(request.ProviderQuery!, source, request, "OpenAI native web_search"),
            tools = new object[] { new { type = "web_search" } },
            tool_choice = "auto",
            temperature = 0.1,
            max_output_tokens = Math.Clamp(_configuration.GetValue<int?>("VendorDiscovery:MaxOutputTokens") ?? 24000, 12000, 32000)
        };
        httpRequest.Content = new StringContent(JsonSerializer.Serialize(payload), System.Text.Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(httpRequest, ct);
        var raw = await response.Content.ReadAsStringAsync(ct);
        var status = (int)response.StatusCode;
        var contentType = response.Content.Headers.ContentType?.ToString();
        if (!response.IsSuccessStatusCode)
            return Failed(source, startedAt, $"{ai.Name} Native Web Search 呼叫失敗（HTTP {status}）。", ai.Code, ai.Model, status, raw, contentType);

        return new SupplierSearchProviderResult
        {
            SourceCode = source.Code,
            SourceName = source.Name,
            Adapter = AdapterCode,
            Status = "Completed",
            Message = $"{ai.Name} Native Web Search 完成。",
            AiProvider = ai.Code,
            AiModel = ai.Model,
            HttpStatusCode = status,
            ResponseContentType = contentType,
            RawResponse = raw,
            StartedAtUtc = startedAt,
            CompletedAtUtc = DateTime.UtcNow
        };
    }

    private async Task<SupplierSearchProviderResult> ExecuteGeminiNativeSearchAsync(
        VendorSearchSourceDefinition source,
        SupplierSearchRequest request,
        AiProviderConfig ai,
        string apiKey,
        DateTime startedAt,
        CancellationToken ct)
    {
        if (!ai.SupportsWebSearch)
            return Failed(source, startedAt, $"{ai.Name} 已停用 Web Search 能力。", ai.Code, ai.Model, null, null);

        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(Math.Clamp(ai.TimeoutSeconds, 30, 480)) };
        var model = ai.Model.StartsWith("models/", StringComparison.OrdinalIgnoreCase) ? ai.Model : $"models/{ai.Model}";
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, Combine(ai.BaseUrl, $"{model}:generateContent"));
        httpRequest.Headers.TryAddWithoutValidation("x-goog-api-key", apiKey);
        var payload = new
        {
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = BuildNativeSearchPrompt(request.ProviderQuery!, source, request, "Gemini Google Search grounding") } }
                }
            },
            tools = new object[] { new { google_search = new { } } },
            generationConfig = new
            {
                temperature = 0.1,
                maxOutputTokens = Math.Clamp(_configuration.GetValue<int?>("VendorDiscovery:MaxOutputTokens") ?? 24000, 12000, 32000)
            }
        };
        httpRequest.Content = new StringContent(JsonSerializer.Serialize(payload), System.Text.Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(httpRequest, ct);
        var geminiRaw = await response.Content.ReadAsStringAsync(ct);
        var status = (int)response.StatusCode;
        var contentType = response.Content.Headers.ContentType?.ToString();
        if (!response.IsSuccessStatusCode)
            return Failed(source, startedAt, $"{ai.Name} Google Search Grounding 呼叫失敗（HTTP {status}）。", ai.Code, ai.Model, status, geminiRaw, contentType);

        var normalized = NormalizeGeminiResponse(geminiRaw, ai.Model);
        return new SupplierSearchProviderResult
        {
            SourceCode = source.Code,
            SourceName = source.Name,
            Adapter = AdapterCode,
            Status = "Completed",
            Message = $"{ai.Name} Google Search Grounding 完成。",
            AiProvider = ai.Code,
            AiModel = ai.Model,
            HttpStatusCode = status,
            ResponseContentType = "application/json",
            RawResponse = normalized,
            StartedAtUtc = startedAt,
            CompletedAtUtc = DateTime.UtcNow
        };
    }

    private static string BuildNativeSearchPrompt(string originalPrompt, VendorSearchSourceDefinition source, SupplierSearchRequest request, string searchMode) => $"""
{originalPrompt}

【Native Web Search 規則】
本次搜尋模式：{searchMode}。
請先理解採購標的與目標供應商角色，再自行決定並執行必要的 Web Search。
第一輪找供應商時，不要把 CNS、材料牌號、厚度、表面電阻等技術規格全部塞入搜尋詞；技術規格應在找到真實供應商後再作符合性判斷。
若本案是門牌／招牌／標示牌成品，優先搜尋「地區 + 招牌製作／門牌製作／標示牌／廣告工程／客製標牌加工」等角色詞。
候選公司與 evidence URL 必須來自實際搜尋結果，不得自行編造公司或網址。
純材料商、原料商、品牌商、新聞、百科、影片或與目標供應商角色不符的結果請排除。
來源：{source.Name} ({source.Code})
服務地區：{request.ServiceArea}
只輸出原始需求指定的 JSON 結構，不要 Markdown，不要額外說明。
""";

    private static string NormalizeGeminiResponse(string geminiRaw, string model)
    {
        using var doc = JsonDocument.Parse(geminiRaw);
        var root = doc.RootElement;
        var text = ExtractGeminiText(root);
        long inputTokens = 0;
        long outputTokens = 0;
        long cachedTokens = 0;
        if (root.TryGetProperty("usageMetadata", out var usage) && usage.ValueKind == JsonValueKind.Object)
        {
            inputTokens = ReadLongProperty(usage, "promptTokenCount");
            outputTokens = ReadLongProperty(usage, "candidatesTokenCount");
            cachedTokens = ReadLongProperty(usage, "cachedContentTokenCount");
        }

        var normalized = new
        {
            id = $"gemini-{Guid.NewGuid():N}",
            @object = "response",
            status = "completed",
            model,
            output = new object[]
            {
                new
                {
                    type = "message",
                    role = "assistant",
                    status = "completed",
                    content = new[] { new { type = "output_text", text } }
                }
            },
            usage = new
            {
                input_tokens = inputTokens,
                input_tokens_details = new { cached_tokens = cachedTokens },
                output_tokens = outputTokens,
                total_tokens = inputTokens + outputTokens
            },
            provider_raw = JsonSerializer.Deserialize<JsonElement>(geminiRaw)
        };
        return JsonSerializer.Serialize(normalized);
    }

    private static string ExtractGeminiText(JsonElement root)
    {
        if (!root.TryGetProperty("candidates", out var candidates) || candidates.ValueKind != JsonValueKind.Array)
            return string.Empty;
        foreach (var candidate in candidates.EnumerateArray())
        {
            if (!candidate.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Object) continue;
            if (!content.TryGetProperty("parts", out var parts) || parts.ValueKind != JsonValueKind.Array) continue;
            foreach (var part in parts.EnumerateArray())
                if (part.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                    return text.GetString() ?? string.Empty;
        }
        return string.Empty;
    }

    private static long ReadLongProperty(JsonElement element, string propertyName)
        => element.ValueKind == JsonValueKind.Object
           && element.TryGetProperty(propertyName, out var value)
           && value.TryGetInt64(out var number) ? number : 0;

    private static object[] CreateSearchWebTools() =>
    [
        new
        {
            type = "function",
            name = "search_web",
            description = "搜尋公開網頁以尋找真實供應商、公司官網、產品/服務頁或公開公司資訊。找供應商時應優先以地區 + 成品/服務 + 供應商角色搜尋，不要把材料規格當成第一輪搜尋主詞。",
            parameters = new
            {
                type = "object",
                properties = new
                {
                    query = new { type = "string", description = "要執行的公開 Web Search 關鍵字。" },
                    location = new { type = "string", description = "選填，例如 台東、桃園、台灣。" },
                    domains = new { type = "array", items = new { type = "string" }, description = "選填，限制來源網域。" }
                },
                required = new[] { "query" },
                additionalProperties = false
            }
        }
    ];

    private static string BuildAgentPrompt(string originalPrompt, VendorSearchSourceDefinition source, SupplierSearchRequest request) => $"""
{originalPrompt}

【Agent Web Search 規則】
你可以使用 search_web 工具搜尋真實公開網頁。除非輸入已提供足夠、可驗證的公開來源，建立任何候選供應商前至少要呼叫一次 search_web。
你應先理解「採購標的」與「目標供應商角色」，再自行產生搜尋詞；第一輪搜尋不要把 CNS、材料牌號、厚度、表面電阻等技術規格全部塞入 query。
若本案是門牌／招牌／標示牌成品，優先搜尋「地區 + 招牌製作／門牌製作／標示牌／廣告工程／客製標牌加工」等角色詞。
search_web 回傳的結果是唯一可用來建立公司名稱、網址與 evidence 的 Web 搜尋依據；不得編造未出現在工具結果中的公司或 URL。
若結果是純材料商、原料商、品牌商、新聞、百科、影片或與目標供應商角色不符，請排除。
來源：{source.Name} ({source.Code})
服務地區：{request.ServiceArea}
""";

    private static AgentResponseParseResult ParseAgentResponse(string raw)
    {
        using var doc = JsonDocument.Parse(raw);
        var root = doc.RootElement;
        var result = new AgentResponseParseResult
        {
            ResponseId = root.TryGetProperty("id", out var id) ? id.GetString() : null
        };

        if (!root.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Array)
            return result;

        foreach (var item in output.EnumerateArray())
        {
            if (item.TryGetProperty("type", out var inputType))
            {
                var supported = inputType.GetString();
                if (string.Equals(supported, "message", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(supported, "reasoning", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(supported, "function_call", StringComparison.OrdinalIgnoreCase))
                    result.OutputItems.Add(item.Clone());
            }
            if (!item.TryGetProperty("type", out var type) || !string.Equals(type.GetString(), "function_call", StringComparison.OrdinalIgnoreCase))
                continue;
            var name = item.TryGetProperty("name", out var nameEl) ? nameEl.GetString() : null;
            if (!string.Equals(name, "search_web", StringComparison.OrdinalIgnoreCase))
                continue;

            var callId = item.TryGetProperty("call_id", out var callIdEl) ? callIdEl.GetString() : null;
            if (string.IsNullOrWhiteSpace(callId) && item.TryGetProperty("id", out var itemId)) callId = itemId.GetString();
            if (string.IsNullOrWhiteSpace(callId)) continue;

            string args = "{}";
            if (item.TryGetProperty("arguments", out var argsEl))
                args = argsEl.ValueKind == JsonValueKind.String ? argsEl.GetString() ?? "{}" : argsEl.GetRawText();

            result.SearchCalls.Add(new AgentSearchCall { CallId = callId!, ArgumentsJson = args });
        }
        return result;
    }

    private async Task<SearchWebToolResult> ExecuteSearchWebToolAsync(
        VendorSearchSourceDefinition source,
        SupplierSearchRequest request,
        string argumentsJson,
        CancellationToken ct)
    {
        SearchWebArguments args;
        try
        {
            args = JsonSerializer.Deserialize<SearchWebArguments>(argumentsJson, JsonOptions) ?? new SearchWebArguments();
        }
        catch (JsonException)
        {
            args = new SearchWebArguments();
        }

        var query = CleanSearchTerm(args.Query);
        if (string.IsNullOrWhiteSpace(query))
            return new SearchWebToolResult { Query = query, Error = "search_web 缺少 query。" };

        var area = CleanSearchTerm(args.Location);
        if (string.IsNullOrWhiteSpace(area)) area = CleanSearchTerm(request.ServiceArea);
        if (!string.IsNullOrWhiteSpace(area) && !query.Contains(area, StringComparison.OrdinalIgnoreCase))
            query = $"{area} {query}";

        var sourceDomain = ExtractSourceDomain(source);
        var domains = (args.Domains ?? Array.Empty<string>())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .ToList();
        if (!string.IsNullOrWhiteSpace(sourceDomain) && !domains.Contains(sourceDomain, StringComparer.OrdinalIgnoreCase))
            domains.Add(sourceDomain);

        // DeepSeek function-tool mode delegates the actual Web Search to a provider that has
        // native search capability. Prefer Gemini Google Search grounding, then OpenAI web_search.
        // Google Custom Search remains an optional third backend when credentials are configured.
        var gemini = await SearchWithGeminiNativeAsync(query, domains, ct);
        if (gemini.Success) return FilterSearchToolResult(source, request, gemini);

        var openAi = await SearchWithOpenAiNativeAsync(query, domains, ct);
        if (openAi.Success) return FilterSearchToolResult(source, request, openAi);

        var google = await SearchGoogleCustomAsync(query, domains, ct);
        if (google.Success) return FilterSearchToolResult(source, request, google);

        return new SearchWebToolResult
        {
            Query = query,
            Backend = "Unavailable",
            Error = $"Gemini Google Search 失敗：{gemini.Error ?? "-"}；OpenAI Web Search 失敗：{openAi.Error ?? "-"}；Google Custom Search 失敗：{google.Error ?? "-"}"
        };
    }

    private SearchWebToolResult FilterSearchToolResult(VendorSearchSourceDefinition source, SupplierSearchRequest request, SearchWebToolResult result)
    {
        result.Hits = result.Hits
            .Where(x => IsUsefulDiscoveryHit(source, request, x))
            .Where(x => Uri.TryCreate(x.Url, UriKind.Absolute, out var uri) && MatchesSourceDomain(source, uri))
            .GroupBy(x => CanonicalizeUrl(x.Url), StringComparer.OrdinalIgnoreCase)
            .Select(x => x.First())
            .Take(10)
            .ToList();
        return result;
    }

    private async Task<SearchWebToolResult> SearchGoogleCustomAsync(string query, IReadOnlyCollection<string> domains, CancellationToken ct)
    {
        var key = _configuration["GoogleSearch:ApiKey"] ?? Environment.GetEnvironmentVariable("GOOGLE_SEARCH_API_KEY");
        var cx = _configuration["GoogleSearch:SearchEngineId"] ?? Environment.GetEnvironmentVariable("GOOGLE_SEARCH_CX");
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(cx))
            return new SearchWebToolResult { Query = query, Backend = "Google Custom Search", Error = "缺少 GOOGLE_SEARCH_API_KEY 或 GOOGLE_SEARCH_CX。" };

        var q = query;
        if (domains.Count > 0)
            q += " " + string.Join(" OR ", domains.Select(x => $"site:{x}"));

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            var url = $"https://www.googleapis.com/customsearch/v1?key={Uri.EscapeDataString(key)}&cx={Uri.EscapeDataString(cx)}&num=10&q={Uri.EscapeDataString(q)}";
            using var response = await client.GetAsync(url, ct);
            var raw = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
                return new SearchWebToolResult { Query = query, Backend = "Google Custom Search", Error = $"HTTP {(int)response.StatusCode}: {TrimError(raw)}" };

            using var doc = JsonDocument.Parse(raw);
            var hits = new List<PublicSearchHit>();
            if (doc.RootElement.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in items.EnumerateArray())
                {
                    var title = item.TryGetProperty("title", out var titleEl) ? titleEl.GetString() ?? string.Empty : string.Empty;
                    var link = item.TryGetProperty("link", out var linkEl) ? linkEl.GetString() ?? string.Empty : string.Empty;
                    var snippet = item.TryGetProperty("snippet", out var snippetEl) ? snippetEl.GetString() ?? string.Empty : string.Empty;
                    if (!string.IsNullOrWhiteSpace(link)) hits.Add(new PublicSearchHit { Query = query, Title = title, Url = link, Snippet = snippet });
                }
            }
            return new SearchWebToolResult { Success = true, Query = query, Backend = "Google Custom Search", Hits = hits };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new SearchWebToolResult { Query = query, Backend = "Google Custom Search", Error = ex.Message };
        }
    }

    private async Task<SearchWebToolResult> SearchWithGeminiNativeAsync(string query, IReadOnlyCollection<string> domains, CancellationToken ct)
    {
        var ai = await ResolveAiProviderAsync("GEMINI", ct);
        if (ai == null || !ai.Enabled || !ai.SupportsWebSearch)
            return new SearchWebToolResult { Query = query, Backend = "Gemini Google Search", Error = "Gemini Provider 未啟用或未開啟 Web Search。" };
        var key = ResolveApiKey(ai);
        if (string.IsNullOrWhiteSpace(key))
            return new SearchWebToolResult { Query = query, Backend = "Gemini Google Search", Error = "Gemini API Key 尚未設定。" };

        var domainText = domains.Count == 0 ? string.Empty : $"優先/限制公開來源網域：{string.Join(", ", domains)}。";
        var prompt = $"請使用 Google Search 搜尋：{query}\n{domainText}\n請只根據實際搜尋結果回答，目標是取得真實公司或供應商公開網頁。";

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(Math.Clamp(ai.TimeoutSeconds, 30, 180)) };
            var model = ai.Model.StartsWith("models/", StringComparison.OrdinalIgnoreCase) ? ai.Model : $"models/{ai.Model}";
            using var req = new HttpRequestMessage(HttpMethod.Post, Combine(ai.BaseUrl, $"{model}:generateContent"));
            req.Headers.TryAddWithoutValidation("x-goog-api-key", key);
            req.Content = new StringContent(JsonSerializer.Serialize(new
            {
                contents = new[] { new { role = "user", parts = new[] { new { text = prompt } } } },
                tools = new object[] { new { google_search = new { } } },
                generationConfig = new { temperature = 0.1, maxOutputTokens = 2048 }
            }), System.Text.Encoding.UTF8, "application/json");

            using var response = await client.SendAsync(req, ct);
            var raw = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
                return new SearchWebToolResult { Query = query, Backend = "Gemini Google Search", Error = $"HTTP {(int)response.StatusCode}: {TrimError(raw)}" };

            using var doc = JsonDocument.Parse(raw);
            var hits = new List<PublicSearchHit>();
            if (doc.RootElement.TryGetProperty("candidates", out var candidates) && candidates.ValueKind == JsonValueKind.Array)
            {
                foreach (var candidate in candidates.EnumerateArray())
                {
                    if (!candidate.TryGetProperty("groundingMetadata", out var grounding) || grounding.ValueKind != JsonValueKind.Object) continue;
                    if (!grounding.TryGetProperty("groundingChunks", out var chunks) || chunks.ValueKind != JsonValueKind.Array) continue;
                    foreach (var chunk in chunks.EnumerateArray())
                    {
                        if (!chunk.TryGetProperty("web", out var web) || web.ValueKind != JsonValueKind.Object) continue;
                        var url = web.TryGetProperty("uri", out var uriEl) ? uriEl.GetString() ?? string.Empty : string.Empty;
                        var title = web.TryGetProperty("title", out var titleEl) ? titleEl.GetString() ?? string.Empty : string.Empty;
                        if (string.IsNullOrWhiteSpace(url)) continue;
                        hits.Add(new PublicSearchHit { Query = query, Title = title, Url = url, Snippet = string.Empty });
                    }
                }
            }

            if (hits.Count == 0)
                return new SearchWebToolResult { Query = query, Backend = "Gemini Google Search", Error = "Google Search grounding 未回傳可用的 grounding URL。" };

            return new SearchWebToolResult
            {
                Success = true,
                Query = query,
                Backend = "Gemini Google Search",
                Hits = hits.GroupBy(x => CanonicalizeUrl(x.Url), StringComparer.OrdinalIgnoreCase).Select(x => x.First()).Take(10).ToList()
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new SearchWebToolResult { Query = query, Backend = "Gemini Google Search", Error = ex.Message };
        }
    }

    private async Task<SearchWebToolResult> SearchWithOpenAiNativeAsync(string query, IReadOnlyCollection<string> domains, CancellationToken ct)
    {
        var ai = await ResolveAiProviderAsync("OPENAI", ct);
        if (ai == null || !ai.Enabled || !ai.SupportsWebSearch)
            return new SearchWebToolResult { Query = query, Backend = "OpenAI Web Search", Error = "OpenAI Provider 未啟用或未開啟 Web Search。" };
        var key = ResolveApiKey(ai);
        if (string.IsNullOrWhiteSpace(key))
            return new SearchWebToolResult { Query = query, Backend = "OpenAI Web Search", Error = "OpenAI API Key 尚未設定。" };

        var domainText = domains.Count == 0 ? string.Empty : $"僅優先使用以下網域：{string.Join(", ", domains)}。";
        var prompt = string.Join("\n", new[]
        {
            $"請搜尋公開網頁：{query}",
            domainText,
            "只回傳真實搜尋結果，不要自行補造公司或網址。",
            "請用單一 JSON 物件回覆：",
            "{\"results\":[{\"title\":\"...\",\"url\":\"https://...\",\"snippet\":\"...\"}]}",
            "最多 10 筆。"
        });

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(Math.Clamp(ai.TimeoutSeconds, 30, 180)) };
            using var req = new HttpRequestMessage(HttpMethod.Post, Combine(ai.BaseUrl, "responses"));
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", key);
            req.Content = new StringContent(JsonSerializer.Serialize(new
            {
                model = ai.Model,
                input = prompt,
                tools = new object[] { new { type = "web_search" } },
                temperature = 0.1,
                max_output_tokens = 4000
            }), System.Text.Encoding.UTF8, "application/json");

            using var response = await client.SendAsync(req, ct);
            var raw = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
                return new SearchWebToolResult { Query = query, Backend = "OpenAI Web Search", Error = $"HTTP {(int)response.StatusCode}: {TrimError(raw)}" };

            var text = ExtractResponseOutputText(raw);
            var json = ExtractJsonObject(text);
            using var doc = JsonDocument.Parse(json);
            var hits = new List<PublicSearchHit>();
            if (doc.RootElement.TryGetProperty("results", out var results) && results.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in results.EnumerateArray())
                {
                    var title = item.TryGetProperty("title", out var titleEl) ? titleEl.GetString() ?? string.Empty : string.Empty;
                    var url = item.TryGetProperty("url", out var urlEl) ? urlEl.GetString() ?? string.Empty : string.Empty;
                    var snippet = item.TryGetProperty("snippet", out var snippetEl) ? snippetEl.GetString() ?? string.Empty : string.Empty;
                    if (!string.IsNullOrWhiteSpace(url)) hits.Add(new PublicSearchHit { Query = query, Title = title, Url = url, Snippet = snippet });
                }
            }
            return new SearchWebToolResult { Success = true, Query = query, Backend = "OpenAI Web Search", Hits = hits };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new SearchWebToolResult { Query = query, Backend = "OpenAI Web Search", Error = ex.Message };
        }
    }

    private async Task<AiProviderConfig?> ResolveAiProviderAsync(string code,CancellationToken ct)
    {
        var p=await _runtime.GetByCodeAsync(code,ct);
        return _runtime.GetAvailabilityStatus(p,AiCapability.WebSearch).Available?p:null;
    }

    private static string ExtractResponseOutputText(string raw)
    {
        using var doc = JsonDocument.Parse(raw);
        if (!doc.RootElement.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Array) return string.Empty;
        foreach (var item in output.EnumerateArray())
        {
            if (!item.TryGetProperty("type", out var type) || !string.Equals(type.GetString(), "message", StringComparison.OrdinalIgnoreCase)) continue;
            if (!item.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array) continue;
            foreach (var part in content.EnumerateArray())
            {
                if (part.TryGetProperty("type", out var partType) && string.Equals(partType.GetString(), "output_text", StringComparison.OrdinalIgnoreCase)
                    && part.TryGetProperty("text", out var textEl))
                    return textEl.GetString() ?? string.Empty;
            }
        }
        return string.Empty;
    }

    private static string ExtractJsonObject(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "{\"results\":[]}";
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        return start >= 0 && end > start ? text[start..(end + 1)] : "{\"results\":[]}";
    }

    private static string TrimError(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        value = Regex.Replace(value, @"\s+", " ").Trim();
        return value.Length <= 300 ? value : value[..300];
    }

    private async Task<PublicSearchBatch> SearchPublicWebAsync(VendorSearchSourceDefinition source, SupplierSearchRequest request, CancellationToken ct)
    {
        var batch = new PublicSearchBatch();
        var queries = BuildSearchQueries(source, request);
        if (queries.Count == 0) return batch;

        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/124 Safari/537.36");
        client.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("zh-TW,zh;q=0.9,en;q=0.7");

        foreach (var query in queries)
        {
            ct.ThrowIfCancellationRequested();

            // 605: discovery search must first find the supplier role (local maker/contractor),
            // not technical specification pages. Bing HTML is primary; DuckDuckGo HTML is fallback.
            await SearchBingHtmlAsync(client, source, request, query, batch, ct);
            if (batch.Hits.Count < 12)
                await SearchDuckDuckGoHtmlAsync(client, source, request, query, batch, ct);

            if (batch.Hits.Count >= 24) break;
        }

        batch.Hits = batch.Hits
            .Where(x => IsUsefulDiscoveryHit(source, request, x))
            .GroupBy(x => CanonicalizeUrl(x.Url), StringComparer.OrdinalIgnoreCase)
            .Select(x => x.First())
            .Take(24)
            .ToList();
        return batch;
    }

    private async Task SearchBingHtmlAsync(HttpClient client, VendorSearchSourceDefinition source, SupplierSearchRequest request,
        string query, PublicSearchBatch batch, CancellationToken ct)
    {
        try
        {
            var url = $"https://www.bing.com/search?q={Uri.EscapeDataString(query)}&count=20&setlang=zh-Hant-TW&cc=tw";
            using var response = await client.GetAsync(url, ct);
            batch.LastStatusCode = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
            {
                batch.Errors.Add($"Bing HTML HTTP {(int)response.StatusCode}");
                return;
            }

            batch.LastContentType = response.Content.Headers.ContentType?.ToString();
            var payload = await response.Content.ReadAsStringAsync(ct);

            // Bing can return either the normal HTML SERP or an RSS/XML representation
            // (observed as HTTP 202 + application/rss+xml). Support both so discovery does
            // not incorrectly become an empty result just because Bing changes representation.
            if (IsXmlSearchResponse(batch.LastContentType, payload))
            {
                ParseBingRss(source, request, query, batch, payload);
                return;
            }

            foreach (Match item in Regex.Matches(payload,
                         """<li[^>]*class="[^"]*b_algo[^"]*"[^>]*>(?<body>.*?)</li>""",
                         RegexOptions.IgnoreCase | RegexOptions.Singleline))
            {
                var body = item.Groups["body"].Value;
                var anchor = Regex.Match(body, """<h2[^>]*>\s*<a[^>]*href="(?<url>[^"]+)"[^>]*>(?<title>.*?)</a>""",
                    RegexOptions.IgnoreCase | RegexOptions.Singleline);
                if (!anchor.Success) continue;
                var snippet = Regex.Match(body, @"<p[^>]*>(?<text>.*?)</p>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                AddPublicHit(source, request, batch, query,
                    HtmlText(anchor.Groups["title"].Value),
                    System.Net.WebUtility.HtmlDecode(anchor.Groups["url"].Value),
                    HtmlText(snippet.Success ? snippet.Groups["text"].Value : string.Empty));
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Bing HTML search failed. Query={Query}", query);
            batch.Errors.Add($"Bing HTML: {ex.Message}");
        }
    }

    private static bool IsXmlSearchResponse(string? contentType, string payload)
    {
        if (!string.IsNullOrWhiteSpace(contentType) &&
            (contentType.Contains("xml", StringComparison.OrdinalIgnoreCase) ||
             contentType.Contains("rss", StringComparison.OrdinalIgnoreCase)))
            return true;

        var trimmed = payload.AsSpan().TrimStart();
        return trimmed.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase)
               || trimmed.StartsWith("<rss", StringComparison.OrdinalIgnoreCase);
    }

    private static void ParseBingRss(VendorSearchSourceDefinition source, SupplierSearchRequest request,
        string query, PublicSearchBatch batch, string xml)
    {
        foreach (Match item in Regex.Matches(xml, @"<item\b[^>]*>(?<body>.*?)</item>",
                     RegexOptions.IgnoreCase | RegexOptions.Singleline))
        {
            var body = item.Groups["body"].Value;
            var title = ExtractXmlElement(body, "title");
            var link = ExtractXmlElement(body, "link");
            var description = ExtractXmlElement(body, "description");
            AddPublicHit(source, request, batch, query, title, link, HtmlText(description));
        }
    }

    private static string ExtractXmlElement(string xml, string elementName)
    {
        var match = Regex.Match(xml, $@"<{Regex.Escape(elementName)}\b[^>]*>(?<value>.*?)</{Regex.Escape(elementName)}>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);
        if (!match.Success) return string.Empty;

        var value = match.Groups["value"].Value.Trim();
        if (value.StartsWith("<![CDATA[", StringComparison.OrdinalIgnoreCase) && value.EndsWith("]]>", StringComparison.Ordinal))
            value = value[9..^3];
        return System.Net.WebUtility.HtmlDecode(value.Trim());
    }

    private async Task SearchDuckDuckGoHtmlAsync(HttpClient client, VendorSearchSourceDefinition source, SupplierSearchRequest request,
        string query, PublicSearchBatch batch, CancellationToken ct)
    {
        try
        {
            var url = $"https://html.duckduckgo.com/html/?q={Uri.EscapeDataString(query)}";
            using var response = await client.GetAsync(url, ct);
            batch.LastStatusCode = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
            {
                batch.Errors.Add($"DuckDuckGo HTML HTTP {(int)response.StatusCode}");
                return;
            }

            batch.LastContentType = response.Content.Headers.ContentType?.ToString();
            var html = await response.Content.ReadAsStringAsync(ct);
            foreach (Match anchor in Regex.Matches(html,
                         """<a[^>]*class="[^"]*result__a[^"]*"[^>]*href="(?<url>[^"]+)"[^>]*>(?<title>.*?)</a>""",
                         RegexOptions.IgnoreCase | RegexOptions.Singleline))
            {
                var rawUrl = System.Net.WebUtility.HtmlDecode(anchor.Groups["url"].Value);
                var resolvedUrl = ResolveDuckDuckGoUrl(rawUrl);
                var tail = html.Substring(anchor.Index, Math.Min(2500, html.Length - anchor.Index));
                var snippet = Regex.Match(tail, """class="[^"]*result__snippet[^"]*"[^>]*>(?<text>.*?)</""", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                AddPublicHit(source, request, batch, query,
                    HtmlText(anchor.Groups["title"].Value), resolvedUrl,
                    HtmlText(snippet.Success ? snippet.Groups["text"].Value : string.Empty));
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "DuckDuckGo HTML search failed. Query={Query}", query);
            batch.Errors.Add($"DuckDuckGo HTML: {ex.Message}");
        }
    }

    private static void AddPublicHit(VendorSearchSourceDefinition source, SupplierSearchRequest request, PublicSearchBatch batch,
        string query, string title, string? link, string snippet)
    {
        if (string.IsNullOrWhiteSpace(link) || !Uri.TryCreate(link, UriKind.Absolute, out var uri)) return;
        if (uri.Scheme is not ("http" or "https")) return;
        if (!MatchesSourceDomain(source, uri)) return;

        var hit = new PublicSearchHit { Query = query, Title = title, Url = link, Snippet = snippet };
        if (!IsUsefulDiscoveryHit(source, request, hit)) return;
        batch.Hits.Add(hit);
    }

    private static bool IsUsefulDiscoveryHit(VendorSearchSourceDefinition source, SupplierSearchRequest request, PublicSearchHit hit)
    {
        if (!Uri.TryCreate(hit.Url, UriKind.Absolute, out var uri)) return false;
        var host = uri.Host.ToLowerInvariant();
        var blockedHosts = new[]
        {
            "wikipedia.org", "youtube.com", "youtu.be", "facebook.com", "instagram.com", "x.com", "twitter.com",
            "dictionary", "pedia", "news.google", "udn.com", "ettoday.net", "setn.com", "ltn.com.tw", "tvbs.com.tw",
            "bank", "linkedin.com"
        };
        if (blockedHosts.Any(host.Contains)) return false;

        if (!string.Equals(source.Code, "WEB", StringComparison.OrdinalIgnoreCase)) return true;

        var text = $"{hit.Title} {hit.Snippet}".ToUpperInvariant();
        var requirement = $"{request.RequirementName} {request.ProductCategory}".ToUpperInvariant();
        var isSignage = new[] { "招牌", "門牌", "標示牌", "看板", "SIGNAGE", "標識", "標誌" }.Any(requirement.Contains);
        if (isSignage)
        {
            var roleTerms = new[] { "招牌", "門牌", "標示", "看板", "廣告", "壓克力", "雷射", "雷雕", "金屬字", "標牌", "SIGN" };
            if (!roleTerms.Any(text.Contains)) return false;
        }

        return true;
    }

    private static List<string> BuildSearchQueries(VendorSearchSourceDefinition source, SupplierSearchRequest request)
    {
        var area = CleanSearchTerm(request.ServiceArea);
        var name = NormalizeDiscoverySubject(request.RequirementName);
        var category = CleanSearchTerm(request.ProductCategory ?? request.Industry);
        var site = ExtractSourceDomain(source);
        var siteFilter = string.IsNullOrWhiteSpace(site) ? string.Empty : $" site:{site}";
        var queries = new List<string>();
        var requirement = $"{request.RequirementName} {request.ProductCategory}".ToUpperInvariant();
        var isSignage = new[] { "招牌", "門牌", "標示牌", "看板", "SIGNAGE", "標識", "標誌" }.Any(requirement.Contains);

        if (isSignage)
        {
            // Supplier discovery stage: deliberately exclude CNS/material/specification tokens.
            // Those are evaluated later by the specification matching stage.
            queries.Add($"{area} 招牌製作 廣告社{siteFilter}".Trim());
            queries.Add($"{area} 門牌製作 標示牌{siteFilter}".Trim());
            queries.Add($"{area} 標示系統 壓克力標牌{siteFilter}".Trim());
            queries.Add($"{area} 金屬標牌 雷雕 加工{siteFilter}".Trim());
            queries.Add($"{area} 廣告工程 招牌施工{siteFilter}".Trim());
        }
        else if (!string.IsNullOrWhiteSpace(name))
        {
            queries.Add($"{area} {name} 製造商 供應商{siteFilter}".Trim());
            queries.Add($"{area} {name} 製作 加工 公司{siteFilter}".Trim());
            if (!string.IsNullOrWhiteSpace(category)) queries.Add($"台灣 {category} {name} 廠商{siteFilter}".Trim());
        }

        return queries.Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(5)
            .ToList();
    }

    private static string NormalizeDiscoverySubject(string? value)
    {
        var text = CleanSearchTerm(value);
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        foreach (var suffix in new[] { "詢價", "採購", "供應商搜尋", "供應商探索", "需求" })
            text = text.Replace(suffix, string.Empty, StringComparison.OrdinalIgnoreCase);
        return text.Trim(' ', '-', '｜', '|', '–', '—');
    }

    private static string HtmlText(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var noTags = Regex.Replace(value, "<.*?>", " ", RegexOptions.Singleline);
        return Regex.Replace(System.Net.WebUtility.HtmlDecode(noTags), @"\s+", " ").Trim();
    }

    private static string ResolveDuckDuckGoUrl(string rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl)) return rawUrl;
        if (rawUrl.StartsWith("//", StringComparison.Ordinal)) rawUrl = "https:" + rawUrl;
        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri)) return rawUrl;
        if (!uri.Host.Contains("duckduckgo.com", StringComparison.OrdinalIgnoreCase)) return rawUrl;
        var query = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in query)
        {
            var kv = part.Split('=', 2);
            if (kv.Length == 2 && kv[0].Equals("uddg", StringComparison.OrdinalIgnoreCase))
                return Uri.UnescapeDataString(kv[1]);
        }
        return rawUrl;
    }

    private static string CanonicalizeUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return url;
        return $"{uri.Scheme}://{uri.Host}{uri.AbsolutePath}".TrimEnd('/');
    }

    private static string BuildGroundedPrompt(string originalPrompt, IReadOnlyList<PublicSearchHit> hits, VendorSearchSourceDefinition source)
    {
        var evidence = JsonSerializer.Serialize(hits.Select((x, i) => new
        {
            index = i + 1,
            query = x.Query,
            title = x.Title,
            url = x.Url,
            snippet = x.Snippet
        }));

        return $"""
{originalPrompt}

【重要：Web Search 執行方式】
本次模型本身沒有網路搜尋工具。下方「公開搜尋結果」已由系統的 Search Source 實際取得。
你只能根據這些搜尋結果及其 URL 建立候選與 evidence，不得聲稱自行瀏覽網路，不得補造未出現在搜尋結果中的公司、網址、統編或聯絡資料。
若搜尋結果不足以證明某公司可直接供應本次採購標的，請不要列入候選。
若採購標的是成品／客製成品／工程服務，純材料商、原料商、品牌商或上游零件商即使材料相關，也不得因此視為目標供應商。
來源：{source.Name} ({source.Code})

【公開搜尋結果】
{evidence}
""";
    }

    private static bool MatchesSourceDomain(VendorSearchSourceDefinition source, Uri uri)
    {
        if (string.Equals(source.Code, "WEB", StringComparison.OrdinalIgnoreCase)
            || string.Equals(source.SourceType, "WebSearch", StringComparison.OrdinalIgnoreCase)) return true;
        var domain = ExtractSourceDomain(source);
        if (string.IsNullOrWhiteSpace(domain)) return true;
        return uri.Host.Equals(domain, StringComparison.OrdinalIgnoreCase)
               || uri.Host.EndsWith('.' + domain, StringComparison.OrdinalIgnoreCase);
    }

    private static string? ExtractSourceDomain(VendorSearchSourceDefinition source)
    {
        if (string.Equals(source.Code, "WEB", StringComparison.OrdinalIgnoreCase)) return null;
        if (!string.IsNullOrWhiteSpace(source.SearchUrl)
            && Uri.TryCreate(source.SearchUrl, UriKind.Absolute, out var uri))
            return uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
        return null;
    }

    private static string CleanSearchTerm(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var text = value.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return text.Length <= 80 ? text : text[..80];
    }

    private async Task<AiProviderConfig?> ResolveAnalysisAiProviderAsync(CancellationToken ct)
        => (await _runtime.GetStructuredProvidersAsync(ct)).FirstOrDefault();

    private static string NormalizeProviderCode(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant() switch
    {
        "CHATGPT" => "OPENAI",
        "OPENAI / CHATGPT" => "OPENAI",
        "GOOGLE" => "GEMINI",
        _ => (code ?? string.Empty).Trim().ToUpperInvariant()
    };

    private string? ResolveApiKey(AiProviderConfig p)=>_runtime.ResolveApiKey(p);

    private static AiProviderConfig? DeserializeAi(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<AiProviderConfig>(json, JsonOptions); }
        catch (JsonException) { return null; }
    }

    private static string Combine(string baseUrl, string relative) => $"{(baseUrl ?? string.Empty).TrimEnd('/')}/{relative.TrimStart('/')}";

    private static SupplierSearchProviderResult Failed(VendorSearchSourceDefinition source, DateTime startedAt, string message,
        string? aiProvider, string? aiModel, int? httpStatus, string? rawResponse, string? contentType = null) => new()
    {
        SourceCode = source.Code,
        SourceName = source.Name,
        Adapter = "WebSearchProvider",
        Status = "Failed",
        Message = message,
        AiProvider = aiProvider,
        AiModel = aiModel,
        HttpStatusCode = httpStatus,
        ResponseContentType = contentType,
        RawResponse = rawResponse,
        StartedAtUtc = startedAt,
        CompletedAtUtc = DateTime.UtcNow
    };

    private sealed class AgentResponseParseResult
    {
        public string? ResponseId { get; init; }
        public List<JsonElement> OutputItems { get; } = new();
        public List<AgentSearchCall> SearchCalls { get; } = new();
    }

    private sealed class AgentSearchCall
    {
        public string CallId { get; init; } = string.Empty;
        public string ArgumentsJson { get; init; } = "{}";
    }

    private sealed class SearchWebArguments
    {
        public string Query { get; set; } = string.Empty;
        public string? Location { get; set; }
        public string[]? Domains { get; set; }
    }

    private sealed class SearchWebToolResult
    {
        public bool Success { get; set; }
        public string Query { get; set; } = string.Empty;
        public string Backend { get; set; } = string.Empty;
        public string? Error { get; set; }
        public List<PublicSearchHit> Hits { get; set; } = new();
    }

    private sealed class PublicSearchBatch
    {
        public List<PublicSearchHit> Hits { get; set; } = new();
        public List<string> Errors { get; } = new();
        public int? LastStatusCode { get; set; }
        public string? LastContentType { get; set; }
    }

    private sealed class PublicSearchHit
    {
        public string Query { get; init; } = string.Empty;
        public string Title { get; init; } = string.Empty;
        public string Url { get; init; } = string.Empty;
        public string Snippet { get; init; } = string.Empty;
    }


}

public sealed class GcisProvider : ISupplierSearchProvider
{
    private readonly ICompanyRegistryLookupService _registry;
    private readonly ILogger<GcisProvider> _logger;

    public GcisProvider(ICompanyRegistryLookupService registry, ILogger<GcisProvider> logger)
    {
        _registry = registry;
        _logger = logger;
    }

    public string AdapterCode => "GcisProvider";

    public bool CanHandle(VendorSearchSourceDefinition source)
        => string.Equals(source.Adapter, AdapterCode, StringComparison.OrdinalIgnoreCase)
           || string.Equals(source.Code, "GCIS", StringComparison.OrdinalIgnoreCase);

    public async Task<SupplierSearchProviderResult> SearchAsync(VendorSearchSourceDefinition source, SupplierSearchRequest request, CancellationToken cancellationToken = default)
    {
        var startedAt = DateTime.UtcNow;
        var candidates = new List<SupplierSearchCandidateSeed>();
        var raw = new List<object>();
        var seeds = request.SeedCompanies
            .Where(x => !string.IsNullOrWhiteSpace(x.TaxId) || !string.IsNullOrWhiteSpace(x.CompanyName))
            .GroupBy(x => !string.IsNullOrWhiteSpace(x.TaxId) ? $"T:{x.TaxId}" : $"N:{x.CompanyName}", StringComparer.OrdinalIgnoreCase)
            .Select(x => x.First())
            .ToList();

        if (seeds.Count == 0)
        {
            return new SupplierSearchProviderResult
            {
                SourceCode = source.Code,
                SourceName = source.Name,
                Adapter = AdapterCode,
                Status = "Skipped",
                Message = "沒有可供 GCIS 驗證的候選公司。",
                StartedAtUtc = startedAt,
                CompletedAtUtc = DateTime.UtcNow
            };
        }

        foreach (var seed in seeds)
        {
            try
            {
                var result = await _registry.LookupAsync(seed.TaxId, seed.CompanyName, cancellationToken);
                raw.Add(new
                {
                    seed.ReferenceId,
                    seed.CompanyName,
                    seed.TaxId,
                    result.ProviderStatus,
                    result.SourceName,
                    result.SourceUrl,
                    result.BusinessNo,
                    result.RegisteredName,
                    result.CompanyStatus,
                    result.ErrorMessage
                });

                if (!string.Equals(result.ProviderStatus, "Found", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(result.ProviderStatus, "Success", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(result.ProviderStatus, "Completed", StringComparison.OrdinalIgnoreCase))
                    continue;

                candidates.Add(new SupplierSearchCandidateSeed
                {
                    CompanyName = result.RegisteredName ?? seed.CompanyName,
                    TaxId = result.BusinessNo ?? seed.TaxId,
                    CountryCode = "TW",
                    SourceUrl = result.SourceUrl,
                    EvidenceText = $"{result.SourceName}：{result.RegisteredName ?? seed.CompanyName}；狀態 {result.CompanyStatus ?? "未提供"}",
                    Confidence = 100m,
                    ReferenceId = seed.ReferenceId,
                    RegistrationStatus = result.CompanyStatus,
                    RawResponse = result.RawResponse
                });
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "GCIS lookup failed for {CompanyName}", seed.CompanyName);
                raw.Add(new { seed.ReferenceId, seed.CompanyName, seed.TaxId, Status = "Error", Error = ex.Message });
            }
        }

        return new SupplierSearchProviderResult
        {
            SourceCode = source.Code,
            SourceName = source.Name,
            Adapter = AdapterCode,
            Status = "Completed",
            Message = $"GCIS 驗證完成：{candidates.Count}/{seeds.Count} 筆命中。",
            ResponseContentType = "application/json",
            RawResponse = JsonSerializer.Serialize(raw),
            StartedAtUtc = startedAt,
            CompletedAtUtc = DateTime.UtcNow,
            Candidates = candidates
        };
    }
}

public abstract class AssociationDirectoryProviderBase : ISupplierSearchProvider
{
    private readonly WebSearchProvider _webSearch;
    private readonly ILogger _logger;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };

    protected AssociationDirectoryProviderBase(WebSearchProvider webSearch, ILogger logger)
    {
        _webSearch = webSearch;
        _logger = logger;
    }

    public abstract string AdapterCode { get; }
    protected abstract string SourceCode { get; }
    protected abstract string SourceDomain { get; }
    protected abstract string DisplayName { get; }

    public bool CanHandle(VendorSearchSourceDefinition source)
        => string.Equals(source.Adapter, AdapterCode, StringComparison.OrdinalIgnoreCase)
           || string.Equals(source.Code, SourceCode, StringComparison.OrdinalIgnoreCase);

    public async Task<SupplierSearchProviderResult> SearchAsync(VendorSearchSourceDefinition source, SupplierSearchRequest request, CancellationToken cancellationToken = default)
    {
        var startedAt = DateTime.UtcNow;
        if (!IsRelevant(source, request))
        {
            return new SupplierSearchProviderResult
            {
                SourceCode = source.Code,
                SourceName = source.Name,
                Adapter = AdapterCode,
                Status = "Skipped",
                Message = $"需求與 {DisplayName} 的產業範圍未形成明確關聯，本次略過。",
                StartedAtUtc = startedAt,
                CompletedAtUtc = DateTime.UtcNow
            };
        }

        var query = BuildQuery(source, request);
        var webResult = await _webSearch.SearchAsync(source, CloneWithProviderQuery(request, query), cancellationToken);
        if (!string.Equals(webResult.Status, "Completed", StringComparison.OrdinalIgnoreCase))
        {
            return CopyResult(webResult, Array.Empty<SupplierSearchCandidateSeed>(), webResult.Message ?? $"{DisplayName} 搜尋失敗。");
        }

        try
        {
            var candidates = ParseCandidates(webResult.RawResponse)
                .Where(IsTrustedSource)
                .GroupBy(x => NormalizeCompanyName(x.CompanyName), StringComparer.OrdinalIgnoreCase)
                .Where(x => !string.IsNullOrWhiteSpace(x.Key))
                .Select(x => x.OrderByDescending(y => y.Confidence ?? 0m).First())
                .Take(12)
                .ToList();

            return CopyResult(webResult, candidates, $"{DisplayName} 搜尋完成：取得 {candidates.Count} 筆來源候選/驗證結果。");
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            _logger.LogWarning(ex, "Association provider response parse failed. Source={SourceCode}", source.Code);
            return new SupplierSearchProviderResult
            {
                SourceCode = source.Code,
                SourceName = source.Name,
                Adapter = AdapterCode,
                Status = "Failed",
                Message = $"{DisplayName} 搜尋回應無法解析：{ex.Message}",
                AiProvider = webResult.AiProvider,
                AiModel = webResult.AiModel,
                HttpStatusCode = webResult.HttpStatusCode,
                ResponseContentType = webResult.ResponseContentType,
                RawResponse = webResult.RawResponse,
                StartedAtUtc = webResult.StartedAtUtc,
                CompletedAtUtc = webResult.CompletedAtUtc
            };
        }
    }

    private static SupplierSearchRequest CloneWithProviderQuery(SupplierSearchRequest source, string query) => new()
    {
        SearchId = source.SearchId,
        ExecutionId = source.ExecutionId,
        RequirementName = source.RequirementName,
        RequirementDescription = source.RequirementDescription,
        Industry = source.Industry,
        ProductCategory = source.ProductCategory,
        ServiceArea = source.ServiceArea,
        AllowOverseas = source.AllowOverseas,
        CountryCodes = source.CountryCodes,
        SourceCodes = source.SourceCodes,
        RequiredCapabilities = source.RequiredCapabilities,
        SeedCompanies = source.SeedCompanies,
        ProviderQuery = query
    };

    private string BuildQuery(VendorSearchSourceDefinition source, SupplierSearchRequest request)
    {
        var seedText = request.SeedCompanies.Count == 0
            ? "（無既有候選）"
            : string.Join("\n", request.SeedCompanies.Take(30).Select(x => $"- ref={x.ReferenceId ?? ""}; company={x.CompanyName ?? ""}; taxId={x.TaxId ?? ""}; website={x.Website ?? ""}"));
        var sourceUrl = string.IsNullOrWhiteSpace(source.SearchUrl) ? $"https://{SourceDomain}/" : source.SearchUrl;

        return $@"你是 Vendor Discovery 的產業公協會來源搜尋器。
本次只能使用 {DisplayName} 的公開網站資料，來源網域必須是 {SourceDomain}。不要使用其他網站作為證據。
來源入口：{sourceUrl}

採購/供應商需求：
- 名稱：{request.RequirementName}
- 說明：{request.RequirementDescription}
- 產業：{request.Industry}
- 產品/分類：{request.ProductCategory}
- 服務區域：{request.ServiceArea}

既有候選（若公協會資料可驗證，請保留相同 referenceId）：
{seedText}

工作：
1. 先判斷本次採購標的是成品、客製成品、工程服務、設備、零組件或原物料，再搜尋與該採購角色直接相關的台灣供應商。
2. 候選必須能直接供應／製作／加工／整合／施工本次採購標的；只有材料、原料、品牌或上游零件關聯，不代表是本次供應商。
3. 若需求是招牌、門牌、標示牌、看板、signage 等成品，只接受有公開證據可直接製作／加工／施工該成品的會員；純塑膠/PVC/樹脂/膠帶/薄膜/基材供應商不要列入。
4. 既有候選若能在公協會來源中確認且角色符合，回傳其 referenceId。
5. 也可以補充既有候選之外的新會員廠商，最多 12 筆。
6. sourceUrl 必須指向 {SourceDomain} 的會員、公司或搜尋結果頁；無可靠來源就不要列入。
7. evidenceText 需同時說明「會員/產品證據」及「為何該公司可直接供應本次採購標的」，不要自行推測未出現在來源的能力。

只輸出 JSON，不要 Markdown，不要額外說明：
{{
  ""candidates"": [
    {{
      ""referenceId"": ""既有候選 ref，若為新發現可為 null"",
      ""companyName"": ""公司名稱"",
      ""website"": ""公司官網，可為 null"",
      ""sourceUrl"": ""{SourceDomain} 上的公開來源網址"",
      ""evidenceText"": ""會員/產品佐證摘要"",
      ""summary"": ""主要產品或服務摘要"",
      ""confidence"": 0
    }}
  ]
}}";
    }

    private bool IsRelevant(VendorSearchSourceDefinition source, SupplierSearchRequest request)
    {
        var haystack = string.Join(' ', new[] { request.RequirementName, request.RequirementDescription, request.Industry, request.ProductCategory }
            .Where(x => !string.IsNullOrWhiteSpace(x))).ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(haystack)) return true;

        var industryTokens = (source.Industries ?? string.Empty)
            .Split(new[] { '、', ',', '，', '/', ';', '；', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(x => x.Length >= 2)
            .Select(x => x.ToUpperInvariant())
            .ToList();
        if (industryTokens.Any(haystack.Contains)) return true;

        // TEEMA is intentionally broad for electrical/electronic manufacturing.
        if (SourceCode == "TEEMA" && new[] { "電", "ICT", "電子", "電機", "半導體", "零組件" }.Any(haystack.Contains)) return true;
        if (SourceCode == "TMBA" && new[] { "CNC", "工具機", "機械", "加工", "自動化", "刀具", "機台" }.Any(haystack.Contains)) return true;
        if (SourceCode == "TPCA" && new[] { "PCB", "PCBA", "電路板", "構裝", "載板", "銅箔", "基板" }.Any(haystack.Contains)) return true;
        if (SourceCode == "METAL" && new[] { "金屬", "壓鑄", "鑄鐵", "鋁", "銅", "五金", "閥", "沖壓", "鈑金" }.Any(haystack.Contains)) return true;
        if (SourceCode == "TEEIA" && new[] { "半導體", "電子設備", "設備", "自動化", "封裝", "測試", "光電", "智慧製造" }.Any(haystack.Contains)) return true;
        if (SourceCode == "TAMI" && new[] { "機械", "設備", "零組件", "工具機", "自動化", "模具", "包裝機", "食品機械", "流體" }.Any(haystack.Contains)) return true;
        if (SourceCode == "LIGHTING" && new[] { "照明", "LED", "燈具", "燈飾", "光源", "光學" }.Any(haystack.Contains)) return true;
        return false;
    }

    private List<SupplierSearchCandidateSeed> ParseCandidates(string? rawResponse)
    {
        var text = ExtractModelText(rawResponse);
        var json = StripCodeFence(text);
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("candidates", out var candidatesElement) || candidatesElement.ValueKind != JsonValueKind.Array)
            return new List<SupplierSearchCandidateSeed>();

        var result = new List<SupplierSearchCandidateSeed>();
        foreach (var item in candidatesElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            var company = ReadString(item, "companyName");
            var sourceUrl = ReadString(item, "sourceUrl");
            if (string.IsNullOrWhiteSpace(company) || string.IsNullOrWhiteSpace(sourceUrl)) continue;
            result.Add(new SupplierSearchCandidateSeed
            {
                ReferenceId = ReadString(item, "referenceId"),
                CompanyName = company,
                Website = ReadString(item, "website"),
                CountryCode = "TW",
                SourceUrl = sourceUrl,
                EvidenceText = ReadString(item, "evidenceText"),
                Summary = ReadString(item, "summary"),
                Confidence = ReadDecimal(item, "confidence") ?? 75m,
                RawResponse = item.GetRawText()
            });
        }
        return result;
    }

    private bool IsTrustedSource(SupplierSearchCandidateSeed candidate)
    {
        if (!Uri.TryCreate(candidate.SourceUrl, UriKind.Absolute, out var uri)) return false;
        return uri.Scheme is "http" or "https"
               && (uri.Host.Equals(SourceDomain, StringComparison.OrdinalIgnoreCase)
                   || uri.Host.EndsWith('.' + SourceDomain, StringComparison.OrdinalIgnoreCase));
    }

    private SupplierSearchProviderResult CopyResult(SupplierSearchProviderResult webResult, IReadOnlyList<SupplierSearchCandidateSeed> candidates, string message) => new()
    {
        SourceCode = SourceCode,
        SourceName = DisplayName,
        Adapter = AdapterCode,
        Status = webResult.Status,
        Message = message,
        AiProvider = webResult.AiProvider,
        AiModel = webResult.AiModel,
        HttpStatusCode = webResult.HttpStatusCode,
        ResponseContentType = webResult.ResponseContentType,
        RawResponse = webResult.RawResponse,
        StartedAtUtc = webResult.StartedAtUtc,
        CompletedAtUtc = webResult.CompletedAtUtc,
        Candidates = candidates
    };

    private static string ExtractModelText(string? rawResponse)
    {
        if (string.IsNullOrWhiteSpace(rawResponse)) throw new InvalidOperationException("AI Web Search 未回傳內容。");
        using var document = JsonDocument.Parse(rawResponse);
        var root = document.RootElement;
        if (root.TryGetProperty("output_text", out var direct) && direct.ValueKind == JsonValueKind.String)
            return direct.GetString() ?? string.Empty;
        if (root.TryGetProperty("output", out var output) && output.ValueKind == JsonValueKind.Array)
            foreach (var item in output.EnumerateArray())
                if (item.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array)
                    foreach (var c in content.EnumerateArray())
                        if (c.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                            return text.GetString() ?? string.Empty;
        if (root.TryGetProperty("choices", out var choices) && choices.ValueKind == JsonValueKind.Array)
            foreach (var choice in choices.EnumerateArray())
                if (choice.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.Object
                    && message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String)
                    return content.GetString() ?? string.Empty;
        throw new InvalidOperationException("AI Web Search 回應中找不到可解析的輸出文字。");
    }

    private static string StripCodeFence(string value)
    {
        var text = (value ?? string.Empty).Trim().TrimStart('\uFEFF');
        if (!text.StartsWith("```", StringComparison.Ordinal)) return text;
        var firstLine = text.IndexOf('\n');
        if (firstLine >= 0) text = text[(firstLine + 1)..];
        var end = text.LastIndexOf("```", StringComparison.Ordinal);
        if (end >= 0) text = text[..end];
        return text.Trim();
    }

    private static string? ReadString(JsonElement item, string name)
        => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() : null;

    private static decimal? ReadDecimal(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var value)) return null;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number)) return Math.Clamp(number, 0m, 100m);
        if (value.ValueKind == JsonValueKind.String && decimal.TryParse(value.GetString(), out number)) return Math.Clamp(number, 0m, 100m);
        return null;
    }

    private static string NormalizeCompanyName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var normalized = value.Trim().ToUpperInvariant();
        foreach (var token in new[] { "股份有限公司", "有限公司", "公司", "CO.,LTD.", "CO., LTD.", "CO LTD", "CORPORATION", "CORP.", "INC.", "INC", "LTD.", "LTD" })
            normalized = normalized.Replace(token, string.Empty, StringComparison.OrdinalIgnoreCase);
        return new string(normalized.Where(char.IsLetterOrDigit).ToArray());
    }
}

public sealed class TeemaProvider : AssociationDirectoryProviderBase
{
    public TeemaProvider(WebSearchProvider webSearch, ILogger<TeemaProvider> logger) : base(webSearch, logger) { }
    public override string AdapterCode => "TeemaProvider";
    protected override string SourceCode => "TEEMA";
    protected override string SourceDomain => "teema.org.tw";
    protected override string DisplayName => "TEEMA 電電公會";
}

public sealed class TmbaProvider : AssociationDirectoryProviderBase
{
    public TmbaProvider(WebSearchProvider webSearch, ILogger<TmbaProvider> logger) : base(webSearch, logger) { }
    public override string AdapterCode => "TmbaProvider";
    protected override string SourceCode => "TMBA";
    protected override string SourceDomain => "tmba.org.tw";
    protected override string DisplayName => "TMBA 工具機公會";
}

public sealed class TpcaProvider : AssociationDirectoryProviderBase
{
    public TpcaProvider(WebSearchProvider webSearch, ILogger<TpcaProvider> logger) : base(webSearch, logger) { }
    public override string AdapterCode => "TpcaProvider";
    protected override string SourceCode => "TPCA";
    protected override string SourceDomain => "tpca.org.tw";
    protected override string DisplayName => "TPCA 台灣電路板協會";
}

public sealed class MetalAssociationProvider : AssociationDirectoryProviderBase
{
    public MetalAssociationProvider(WebSearchProvider webSearch, ILogger<MetalAssociationProvider> logger) : base(webSearch, logger) { }
    public override string AdapterCode => "MetalAssociationProvider";
    protected override string SourceCode => "METAL";
    protected override string SourceDomain => "trmsa.org.tw";
    protected override string DisplayName => "金屬品冶製公會";
}

public sealed class TeeiaProvider : AssociationDirectoryProviderBase
{
    public TeeiaProvider(WebSearchProvider webSearch, ILogger<TeeiaProvider> logger) : base(webSearch, logger) { }
    public override string AdapterCode => "TeeiaProvider";
    protected override string SourceCode => "TEEIA";
    protected override string SourceDomain => "teeia.org.tw";
    protected override string DisplayName => "TEEIA 電子製造設備公會";
}

public sealed class TamiProvider : AssociationDirectoryProviderBase
{
    public TamiProvider(WebSearchProvider webSearch, ILogger<TamiProvider> logger) : base(webSearch, logger) { }
    public override string AdapterCode => "TamiProvider";
    protected override string SourceCode => "TAMI";
    protected override string SourceDomain => "tami.org.tw";
    protected override string DisplayName => "TAMI 機械公會";
}

public sealed class LightingAssociationProvider : AssociationDirectoryProviderBase
{
    public LightingAssociationProvider(WebSearchProvider webSearch, ILogger<LightingAssociationProvider> logger) : base(webSearch, logger) { }
    public override string AdapterCode => "LightingAssociationProvider";
    protected override string SourceCode => "LIGHTING";
    protected override string SourceDomain => "lighting.org.tw";
    protected override string DisplayName => "照明公會";
}

