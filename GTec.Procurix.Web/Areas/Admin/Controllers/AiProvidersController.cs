using GTec.Procurix.Web.Infrastructure;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GTec.Procurix.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize]
[Route("Admin/[controller]/[action]")]
public sealed class AiProvidersController : Controller
{
    private const string GroupName = "AIProvider";
    private readonly ApplicationDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly IAiProviderRuntimeResolver _runtime;
    private readonly ILogger<AiProvidersController> _logger;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = false };

    public AiProvidersController(ApplicationDbContext db, IConfiguration configuration, ILogger<AiProvidersController> logger, IAiProviderRuntimeResolver runtime)
    {
        _db = db;
        _configuration = configuration;
        _runtime = runtime;
        _logger = logger;
    }

    [HttpGet]
    [Authorize(Policy = "Admin.SystemSettings.View")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        await EnsureDefaultsAsync(cancellationToken);
        var providers = await LoadAllAsync(cancellationToken);
        return View(new AiProviderListViewModel
        {
            Providers = providers.OrderBy(x => x.Priority).ThenBy(x => x.Name).Select(ToViewModel).ToList()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "Admin.SystemSettings.Edit")]
    public async Task<IActionResult> Update(AiProviderUpdateViewModel model, CancellationToken cancellationToken)
    {
        await EnsureDefaultsAsync(cancellationToken);
        var code = NormalizeCode(model.Code);
        var setting = await _db.SystemSettings.FirstOrDefaultAsync(x => x.SettingKey == SettingKey(code), cancellationToken);
        if (setting == null) return NotFound();

        if (!Uri.TryCreate(model.BaseUrl, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            ModelState.AddModelError(nameof(model.BaseUrl), "Base URL 必須是有效的 HTTP / HTTPS 網址。");
        if (string.IsNullOrWhiteSpace(model.Model))
            ModelState.AddModelError(nameof(model.Model), "Model 不可空白。");

        if (!ModelState.IsValid)
        {
            TempData["AiProviderError"] = string.Join(" ", ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage));
            return RedirectToAction(nameof(Index), new { key = "system_config_09" });
        }

        var current = Deserialize(setting.SettingValue) ?? BuildDefaultProvider(code);
        current.Model = model.Model.Trim();
        current.BaseUrl = model.BaseUrl.Trim().TrimEnd('/');
        current.Enabled = model.Enabled;
        current.IsDefault = model.IsDefault;
        current.Priority = model.Priority;
        current.SupportsWebSearch = model.SupportsWebSearch;
        current.SupportsStructuredOutput = model.SupportsStructuredOutput;
        current.SupportsVision = model.SupportsVision;
        current.TimeoutSeconds = model.TimeoutSeconds;
        current.InputCostPerMillionUsd = PositiveOrNull(model.InputCostPerMillionUsd);
        current.CachedInputCostPerMillionUsd = PositiveOrNull(model.CachedInputCostPerMillionUsd);
        current.OutputCostPerMillionUsd = PositiveOrNull(model.OutputCostPerMillionUsd);
        current.Remark = string.IsNullOrWhiteSpace(model.Remark) ? null : model.Remark.Trim();

        if (current.IsDefault)
        {
            var otherSettings = await _db.SystemSettings.Where(x => x.SettingGroup == GroupName && x.SettingKey != setting.SettingKey).ToListAsync(cancellationToken);
            foreach (var other in otherSettings)
            {
                var item = Deserialize(other.SettingValue);
                if (item?.IsDefault != true) continue;
                item.IsDefault = false;
                other.SettingValue = JsonSerializer.Serialize(item, JsonOptions);
                other.UpdatedAt = DateTime.UtcNow;
                other.UpdatedById = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            }
        }

        setting.SettingValue = JsonSerializer.Serialize(current, JsonOptions);
        setting.UpdatedAt = DateTime.UtcNow;
        setting.UpdatedById = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        await _db.SaveChangesAsync(cancellationToken);
        TempData["AiProviderSuccess"] = $"{current.Name} 設定已更新。";
        return RedirectToAction(nameof(Index), new { key = "system_config_09" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "Admin.SystemSettings.Edit")]
    public async Task<IActionResult> Test([FromForm] string code, CancellationToken cancellationToken)
    {
        await EnsureDefaultsAsync(cancellationToken);
        var normalized = NormalizeCode(code);
        var setting = await _db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(x => x.SettingKey == SettingKey(normalized), cancellationToken);
        if (setting == null) return NotFound(new { ok = false, message = "找不到 AI Provider 設定。" });
        var provider = await _runtime.GetByCodeAsync(normalized,cancellationToken);
        var availability=_runtime.GetAvailabilityStatus(provider);
        if(!availability.Available)
        {
            var text=HttpContext.RequestServices.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<GTec.Procurix.Web.SharedResource>>();
            return BadRequest(new { ok=false,provider=normalized,reason=availability.Reason,message=text[availability.Reason].Value });
        }
        var apiKey = ResolveApiKey(provider!);
        AiProviderTestResult? usageResult=null;
        string? usageError=null;
        var watch = Stopwatch.StartNew();
        try
        {
            var result = normalized switch
            {
                "OPENAI" => await TestOpenAiAsync(provider, apiKey, cancellationToken),
                "DEEPSEEK" => await TestDeepSeekAsync(provider, apiKey, cancellationToken),
                "GEMINI" => await TestGeminiAsync(provider, apiKey, cancellationToken),
                _ => throw new InvalidOperationException("不支援的 AI Provider。")
            };
            watch.Stop();
            result.DurationMs = watch.ElapsedMilliseconds;
            result.EstimatedCostUsd = EstimateCost(provider, result.InputTokens, result.CachedInputTokens, result.OutputTokens);
            result.ExchangeRateUsdTwd = _configuration.GetValue<decimal?>("AiPricing:UsdTwdRate") ?? 31.5m;
            result.EstimatedCostTwd = result.EstimatedCostUsd.HasValue ? decimal.Round(result.EstimatedCostUsd.Value * result.ExchangeRateUsdTwd.Value, 4, MidpointRounding.AwayFromZero) : null;
            result.PricingNote = result.EstimatedCostUsd.HasValue ? "依 AI Provider 管理頁設定的每百萬 Token 單價估算；實際帳單以 Provider 為準。" : "尚未設定完整 Token 單價，無法估算本次費用。";
            result.TestedAt = DateTimeOffset.Now.ToString("yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture);
            usageResult=result;
            return Ok(result);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            usageError="Ai.Runtime.Timeout";
            watch.Stop();
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { ok = false, provider = provider.Name, model = provider.Model, durationMs = watch.ElapsedMilliseconds, message = "API 測試逾時。" });
        }
        catch (Exception ex)
        {
            usageError="Ai.Runtime.HttpError";
            watch.Stop();
            _logger.LogWarning(ex, "AI Provider {Provider} test failed.", provider.Code);
            return StatusCode(StatusCodes.Status502BadGateway, new { ok = false, provider = provider.Name, model = provider.Model, durationMs = watch.ElapsedMilliseconds, message = ex.Message });
        }
        finally
        {
            watch.Stop();
            try { await AiUsageLogWriter.WriteAsync(_db,User,provider!.Code,provider.Model,"AI_PROVIDER_TEST","ProviderTest",usageResult?.InputTokens??0,usageResult?.OutputTokens??0,usageResult?.CachedInputTokens??0,usageResult?.EstimatedCostUsd,usageResult?.ExchangeRateUsdTwd,usageResult?.EstimatedCostTwd,watch.ElapsedMilliseconds,usageResult?.Ok==true,httpStatusCode:usageResult?.HttpStatus,errorMessage:usageError,cancellationToken:CancellationToken.None); }
            catch(Exception logError) { _logger.LogError(logError,"AI provider test usage write failed"); }
        }

    }


    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "Admin.SystemSettings.Edit")]
    public async Task<IActionResult> Models([FromForm] string code, [FromForm] string? baseUrl, CancellationToken cancellationToken)
    {
        await EnsureDefaultsAsync(cancellationToken);
        var normalized = NormalizeCode(code);
        var setting = await _db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(x => x.SettingKey == SettingKey(normalized), cancellationToken);
        if (setting == null) return NotFound(new { ok = false, message = "找不到 AI Provider 設定。" });

        var provider = Deserialize(setting.SettingValue) ?? BuildDefaultProvider(normalized);
        if (!string.IsNullOrWhiteSpace(baseUrl))
        {
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
                return BadRequest(new { ok = false, provider = provider.Name, message = "Base URL 必須是有效的 HTTP / HTTPS 網址。" });
            provider.BaseUrl = baseUrl.Trim().TrimEnd('/');
        }

        var apiKey = ResolveApiKey(provider);
        if (string.IsNullOrWhiteSpace(apiKey))
            return BadRequest(new { ok = false, provider = provider.Name, message = $"尚未設定 API Key（{provider.ApiKeySettingPath}）。" });

        var watch = Stopwatch.StartNew();
        try
        {
            var models = normalized switch
            {
                "OPENAI" => await GetOpenAiCompatibleModelsAsync(provider, apiKey, cancellationToken),
                "DEEPSEEK" => await GetOpenAiCompatibleModelsAsync(provider, apiKey, cancellationToken),
                "GEMINI" => await GetGeminiModelsAsync(provider, apiKey, cancellationToken),
                _ => throw new InvalidOperationException("不支援的 AI Provider。")
            };
            watch.Stop();
            return Ok(new
            {
                ok = true,
                provider = provider.Name,
                models,
                count = models.Count,
                durationMs = watch.ElapsedMilliseconds
            });
        }
        catch (Exception ex)
        {
            watch.Stop();
            _logger.LogWarning(ex, "AI Provider {Provider} model list failed.", provider.Code);
            return StatusCode(StatusCodes.Status502BadGateway, new { ok = false, provider = provider.Name, durationMs = watch.ElapsedMilliseconds, message = ex.Message });
        }
    }

    private async Task<List<string>> GetOpenAiCompatibleModelsAsync(AiProviderConfig p, string apiKey, CancellationToken ct)
    {
        using var client = CreateClient(p);
        using var request = new HttpRequestMessage(HttpMethod.Get, Combine(p.BaseUrl, "models"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        using var response = await client.SendAsync(request, ct);
        var raw = await response.Content.ReadAsStringAsync(ct);
        EnsureSuccess(response, raw, p.Name);
        using var doc = JsonDocument.Parse(raw);
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in data.EnumerateArray())
            {
                if (item.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
                {
                    var value = id.GetString();
                    if (!string.IsNullOrWhiteSpace(value)) result.Add(value.Trim());
                }
            }
        }
        return FilterProviderModels(p.Code, result);
    }

    private async Task<List<string>> GetGeminiModelsAsync(AiProviderConfig p, string apiKey, CancellationToken ct)
    {
        using var client = CreateClient(p);
        using var request = new HttpRequestMessage(HttpMethod.Get, Combine(p.BaseUrl, "models"));
        request.Headers.TryAddWithoutValidation("x-goog-api-key", apiKey);
        using var response = await client.SendAsync(request, ct);
        var raw = await response.Content.ReadAsStringAsync(ct);
        EnsureSuccess(response, raw, p.Name);
        using var doc = JsonDocument.Parse(raw);
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (doc.RootElement.TryGetProperty("models", out var models) && models.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in models.EnumerateArray())
            {
                var supportsGenerateContent = true;
                if (item.TryGetProperty("supportedGenerationMethods", out var methods) && methods.ValueKind == JsonValueKind.Array)
                    supportsGenerateContent = methods.EnumerateArray().Any(x => string.Equals(x.GetString(), "generateContent", StringComparison.OrdinalIgnoreCase));
                if (!supportsGenerateContent || !item.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String) continue;
                var value = name.GetString();
                if (string.IsNullOrWhiteSpace(value)) continue;
                value = value.StartsWith("models/", StringComparison.OrdinalIgnoreCase) ? value[7..] : value;
                result.Add(value.Trim());
            }
        }
        return FilterProviderModels(p.Code, result);
    }

    private static List<string> FilterProviderModels(string providerCode, IEnumerable<string> source)
    {
        var models = source
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (string.Equals(providerCode, "DEEPSEEK", StringComparison.OrdinalIgnoreCase))
        {
            // DeepSeek model names are not limited to the legacy chat/reasoner aliases.
            // Keep the provider's current general-purpose text / reasoning models (for
            // example V4 flash/pro) while excluding obviously non-agent model families.
            var candidates = models
                .Where(x => x.StartsWith("deepseek-", StringComparison.OrdinalIgnoreCase))
                .Where(x => !ContainsAny(x, "embedding", "rerank", "image", "vision", "audio", "tts", "ocr"))
                .ToList();

            var preferred = new[]
            {
                "deepseek-v4-pro",
                "deepseek-v4-flash",
                "deepseek-reasoner",
                "deepseek-chat"
            };

            var result = preferred
                .Where(x => candidates.Contains(x, StringComparer.OrdinalIgnoreCase))
                .ToList();

            result.AddRange(candidates
                .Where(x => !result.Contains(x, StringComparer.OrdinalIgnoreCase))
                .OrderByDescending(ModelFreshnessScore)
                .ThenBy(x => x, StringComparer.OrdinalIgnoreCase));

            return result
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(5)
                .ToList();
        }

        if (string.Equals(providerCode, "OPENAI", StringComparison.OrdinalIgnoreCase))
        {
            var candidates = models
                .Where(IsOpenAiTextModel)
                .Where(x => !HasExplicitDateVersion(x))
                .ToList();

            var gpt = KeepLatestNumericFamily(candidates.Where(x => x.StartsWith("gpt-", StringComparison.OrdinalIgnoreCase)), 6);
            var oSeries = KeepLatestNumericFamily(candidates.Where(x => Regex.IsMatch(x, @"^o\d", RegexOptions.IgnoreCase)), 2);
            return gpt.Concat(oSeries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(ModelFreshnessScore)
                .ThenBy(x => x, StringComparer.OrdinalIgnoreCase)
                .Take(8)
                .ToList();
        }

        if (string.Equals(providerCode, "GEMINI", StringComparison.OrdinalIgnoreCase))
        {
            var candidates = models
                .Where(x => x.StartsWith("gemini-", StringComparison.OrdinalIgnoreCase))
                .Where(x => !ContainsAny(x, "embedding", "image", "imagen", "tts", "live", "aqa"))
                .Where(x => !HasExplicitDateVersion(x))
                .ToList();

            return KeepLatestNumericFamily(candidates, 6)
                .OrderByDescending(ModelFreshnessScore)
                .ThenBy(x => x, StringComparer.OrdinalIgnoreCase)
                .Take(6)
                .ToList();
        }

        return models.OrderByDescending(ModelFreshnessScore).Take(8).ToList();
    }

    private static List<string> KeepLatestNumericFamily(IEnumerable<string> source, int limit)
    {
        var models = source.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (models.Count == 0) return new List<string>();

        var latestAliases = models.Where(x => x.Contains("latest", StringComparison.OrdinalIgnoreCase)).ToList();
        var versioned = models
            .Select(x => new { Model = x, Version = ExtractModelVersion(x) })
            .Where(x => x.Version.HasValue)
            .ToList();

        IEnumerable<string> selected;
        if (versioned.Count > 0)
        {
            var maxVersion = versioned.Max(x => x.Version!.Value);
            selected = versioned.Where(x => x.Version == maxVersion).Select(x => x.Model).Concat(latestAliases);
        }
        else
        {
            selected = models;
        }

        return selected
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(ModelFreshnessScore)
            .ThenBy(x => x, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .ToList();
    }

    private static bool IsOpenAiTextModel(string model)
    {
        var isTextFamily = model.StartsWith("gpt-", StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(model, @"^o\d", RegexOptions.IgnoreCase);
        if (!isTextFamily) return false;
        return !ContainsAny(model, "embedding", "audio", "realtime", "transcribe", "tts", "image", "moderation", "whisper", "dall-e", "codex", "search");
    }

    private static bool HasExplicitDateVersion(string model) => Regex.IsMatch(model, @"(?:^|[-_])(20\d{2})[-_]?(0[1-9]|1[0-2])[-_]?(0[1-9]|[12]\d|3[01])(?:$|[-_])");

    private static decimal? ExtractModelVersion(string model)
    {
        var match = Regex.Match(model, @"(?:^|[-_])(?<version>\d+(?:\.\d+)?)(?:$|[-_])");
        return match.Success && decimal.TryParse(match.Groups["version"].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) ? value : null;
    }

    private static int ModelFreshnessScore(string model)
    {
        var score = 0;
        var version = ExtractModelVersion(model);
        if (version.HasValue) score += (int)(version.Value * 1000);
        if (model.Contains("latest", StringComparison.OrdinalIgnoreCase)) score += 100000;
        if (model.Contains("pro", StringComparison.OrdinalIgnoreCase)) score += 40;
        if (model.Contains("reasoner", StringComparison.OrdinalIgnoreCase)) score += 35;
        if (model.Contains("chat", StringComparison.OrdinalIgnoreCase)) score += 30;
        if (model.Contains("flash", StringComparison.OrdinalIgnoreCase)) score += 20;
        if (model.Contains("mini", StringComparison.OrdinalIgnoreCase)) score -= 10;
        if (model.Contains("nano", StringComparison.OrdinalIgnoreCase)) score -= 20;
        return score;
    }

    private static bool ContainsAny(string value, params string[] tokens) => tokens.Any(x => value.Contains(x, StringComparison.OrdinalIgnoreCase));

    private async Task<AiProviderTestResult> TestOpenAiAsync(AiProviderConfig p, string apiKey, CancellationToken ct)
    {
        using var client = CreateClient(p);
        using var request = new HttpRequestMessage(HttpMethod.Post, Combine(p.BaseUrl, "responses"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = JsonContent(new { model = p.Model, input = "Reply exactly: OK", max_output_tokens = 32, store = false });
        using var response = await client.SendAsync(request, ct);
        var raw = await response.Content.ReadAsStringAsync(ct);
        EnsureSuccess(response, raw, p.Name);
        using var doc = JsonDocument.Parse(raw);
        var root = doc.RootElement;
        var usage = root.TryGetProperty("usage", out var u) ? u : default;
        var input = GetLong(usage, "input_tokens");
        var output = GetLong(usage, "output_tokens");
        var cached = usage.ValueKind == JsonValueKind.Object && usage.TryGetProperty("input_tokens_details", out var details) ? GetLong(details, "cached_tokens") : 0;
        var text = root.TryGetProperty("output_text", out var ot) ? ot.GetString() : null;
        if (string.IsNullOrWhiteSpace(text) && root.TryGetProperty("output", out var outputArray) && outputArray.ValueKind == JsonValueKind.Array)
            text = ExtractOpenAiText(outputArray);
        return Success(p, (int)response.StatusCode, text ?? "OK", input, cached, output);
    }

    private async Task<AiProviderTestResult> TestDeepSeekAsync(AiProviderConfig p, string apiKey, CancellationToken ct)
    {
        using var client = CreateClient(p);
        using var request = new HttpRequestMessage(HttpMethod.Post, Combine(p.BaseUrl, "chat/completions"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = JsonContent(new { model = p.Model, messages = new[] { new { role = "user", content = "Reply exactly: OK" } }, max_tokens = 32, temperature = 0 });
        using var response = await client.SendAsync(request, ct);
        var raw = await response.Content.ReadAsStringAsync(ct);
        EnsureSuccess(response, raw, p.Name);
        using var doc = JsonDocument.Parse(raw);
        var root = doc.RootElement;
        var usage = root.TryGetProperty("usage", out var u) ? u : default;
        var input = GetLong(usage, "prompt_tokens");
        var output = GetLong(usage, "completion_tokens");
        var cached = GetLong(usage, "prompt_cache_hit_tokens");
        string? text = null;
        if (root.TryGetProperty("choices", out var choices) && choices.ValueKind == JsonValueKind.Array && choices.GetArrayLength() > 0
            && choices[0].TryGetProperty("message", out var message) && message.TryGetProperty("content", out var content)) text = content.GetString();
        return Success(p, (int)response.StatusCode, text ?? "OK", input, cached, output);
    }

    private async Task<AiProviderTestResult> TestGeminiAsync(AiProviderConfig p, string apiKey, CancellationToken ct)
    {
        using var client = CreateClient(p);
        var model = p.Model.StartsWith("models/", StringComparison.OrdinalIgnoreCase) ? p.Model : $"models/{p.Model}";
        using var request = new HttpRequestMessage(HttpMethod.Post, Combine(p.BaseUrl, $"{model}:generateContent"));
        request.Headers.TryAddWithoutValidation("x-goog-api-key", apiKey);
        request.Content = JsonContent(new { contents = new[] { new { parts = new[] { new { text = "Reply exactly: OK" } } } }, generationConfig = new { maxOutputTokens = 32, temperature = 0 } });
        using var response = await client.SendAsync(request, ct);
        var raw = await response.Content.ReadAsStringAsync(ct);
        EnsureSuccess(response, raw, p.Name);
        using var doc = JsonDocument.Parse(raw);
        var root = doc.RootElement;
        var usage = root.TryGetProperty("usageMetadata", out var u) ? u : default;
        var input = GetLong(usage, "promptTokenCount");
        var output = GetLong(usage, "candidatesTokenCount");
        var cached = GetLong(usage, "cachedContentTokenCount");
        string? text = null;
        if (root.TryGetProperty("candidates", out var candidates) && candidates.ValueKind == JsonValueKind.Array && candidates.GetArrayLength() > 0
            && candidates[0].TryGetProperty("content", out var content) && content.TryGetProperty("parts", out var parts) && parts.ValueKind == JsonValueKind.Array)
        {
            foreach (var part in parts.EnumerateArray())
            {
                if (part.TryGetProperty("text", out var textElement))
                {
                    text = textElement.GetString();
                    break;
                }
            }
        }
        return Success(p, (int)response.StatusCode, text ?? "OK", input, cached, output);
    }

    private static AiProviderTestResult Success(AiProviderConfig p, int status, string response, long input, long cached, long output) => new()
    {
        Ok = true, Provider = p.Name, Model = p.Model, HttpStatus = status, Response = response.Trim(), InputTokens = input,
        CachedInputTokens = Math.Clamp(cached, 0, input), OutputTokens = output, TotalTokens = input + output
    };

    private static decimal? EstimateCost(AiProviderConfig p, long input, long cached, long output)
    {
        if (!p.InputCostPerMillionUsd.HasValue || !p.OutputCostPerMillionUsd.HasValue) return null;
        var safeCached = Math.Clamp(cached, 0, input);
        var uncached = Math.Max(0, input - safeCached);
        var cachedRate = p.CachedInputCostPerMillionUsd ?? p.InputCostPerMillionUsd.Value;
        var cost = ((uncached * p.InputCostPerMillionUsd.Value) + (safeCached * cachedRate) + (output * p.OutputCostPerMillionUsd.Value)) / 1_000_000m;
        return decimal.Round(cost, 8, MidpointRounding.AwayFromZero);
    }

    private HttpClient CreateClient(AiProviderConfig p) => new() { Timeout = TimeSpan.FromSeconds(Math.Clamp(p.TimeoutSeconds, 5, 300)) };
    private static StringContent JsonContent(object value) => new(JsonSerializer.Serialize(value, JsonOptions), Encoding.UTF8, "application/json");
    private static string Combine(string baseUrl, string path) => $"{baseUrl.TrimEnd('/')}/{path.TrimStart('/')}";
    private static long GetLong(JsonElement element, string name) => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var v) && v.TryGetInt64(out var n) ? n : 0;
    private static void EnsureSuccess(HttpResponseMessage response, string raw, string provider)
    {
        if (response.IsSuccessStatusCode) return;
        var safe = raw.Length > 400 ? raw[..400] : raw;
        throw new InvalidOperationException($"{provider} API 回傳 HTTP {(int)response.StatusCode}：{safe}");
    }
    private static string? ExtractOpenAiText(JsonElement output)
    {
        foreach (var item in output.EnumerateArray())
            if (item.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array)
                foreach (var part in content.EnumerateArray()) if (part.TryGetProperty("text", out var text)) return text.GetString();
        return null;
    }

    private string? ResolveApiKey(AiProviderConfig p) => _runtime.ResolveApiKey(p);

    private AiProviderItemViewModel ToViewModel(AiProviderConfig p) => new()
    {
        Code = p.Code, Name = p.Name, Model = p.Model, BaseUrl = p.BaseUrl, Enabled = p.Enabled, IsDefault = p.IsDefault,
        SupportsVision = p.SupportsVision, Priority = p.Priority, SupportsWebSearch = p.SupportsWebSearch, SupportsStructuredOutput = p.SupportsStructuredOutput,
        TimeoutSeconds = p.TimeoutSeconds, InputCostPerMillionUsd = p.InputCostPerMillionUsd, CachedInputCostPerMillionUsd = p.CachedInputCostPerMillionUsd,
        OutputCostPerMillionUsd = p.OutputCostPerMillionUsd, ApiKeySettingPath = p.ApiKeySettingPath, IsApiKeyConfigured = _runtime.IsApiKeyConfigured(p), ApiKeySource = _runtime.GetAvailabilityStatus(p).ApiKeySource, RuntimeAvailable = _runtime.GetAvailabilityStatus(p).Available, UnavailableReason = _runtime.GetAvailabilityStatus(p).Reason, Remark = p.Remark
    };

    private async Task<List<AiProviderConfig>> LoadAllAsync(CancellationToken ct) => (await _runtime.GetAllAsync(ct)).ToList();
    private Task EnsureDefaultsAsync(CancellationToken ct) => _runtime.EnsureDefaultsAsync(ct);

    private AiProviderConfig BuildDefaultProvider(string code) => GTec.Infrastructure.Services.AI.AiProviderDefaults.Create(code,_configuration);
    private static AiProviderConfig? Deserialize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        try { return JsonSerializer.Deserialize<AiProviderConfig>(value, JsonOptions); } catch { return null; }
    }
    private static string SettingKey(string code) => $"AIProvider.{NormalizeCode(code)}";
    private static string NormalizeCode(string code) => (code ?? string.Empty).Trim().ToUpperInvariant() switch { "CHATGPT" => "OPENAI", var x => x };
    private static decimal? PositiveOrNull(decimal? value) => value.HasValue && value.Value > 0 ? value.Value : null;

    private sealed class AiProviderTestResult
    {
        public bool Ok { get; set; } public string Provider { get; set; } = string.Empty; public string Model { get; set; } = string.Empty; public int HttpStatus { get; set; }
        public string Response { get; set; } = string.Empty; public long InputTokens { get; set; } public long CachedInputTokens { get; set; } public long OutputTokens { get; set; } public long TotalTokens { get; set; }
        public decimal? EstimatedCostUsd { get; set; } public decimal? EstimatedCostTwd { get; set; } public decimal? ExchangeRateUsdTwd { get; set; } public string PricingNote { get; set; } = string.Empty; public long DurationMs { get; set; } public string TestedAt { get; set; } = string.Empty;
    }
}
