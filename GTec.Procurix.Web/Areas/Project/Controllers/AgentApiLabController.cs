using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Project.Models;
using GTec.Procurix.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Project.Controllers;

[Area("Project")]
[Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
[Route("Project/[controller]/[action]")]
public sealed class AgentApiLabController : Controller
{
    private static readonly HttpClient DeepSeekClient = new()
    {
        BaseAddress = new Uri("https://api.deepseek.com/"),
        Timeout = TimeSpan.FromMinutes(10)
    };

    private static readonly HttpClient OpenAiClient = new()
    {
        BaseAddress = new Uri("https://api.openai.com/"),
        Timeout = TimeSpan.FromMinutes(10)
    };

    private static readonly HttpClient GeminiClient = new()
    {
        BaseAddress = new Uri("https://generativelanguage.googleapis.com/"),
        Timeout = TimeSpan.FromMinutes(5)
    };

    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;
    private readonly ApplicationDbContext _db;
    private readonly ILogger<AgentApiLabController> _logger;

    public AgentApiLabController(
        IConfiguration configuration,
        IWebHostEnvironment environment,
        ApplicationDbContext db,
        ILogger<AgentApiLabController> logger)
    {
        _configuration = configuration;
        _environment = environment;
        _db = db;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (!SystemCompleteTestEnvironment.IsAllowed(_environment, Request, User))
            return StatusCode(StatusCodes.Status404NotFound);

        ViewData["ActiveTab"] = "PROJECT_MODULE_LAB";
        return View(new AgentApiLabPageViewModel
        {
            IsDeepSeekConfigured = !string.IsNullOrWhiteSpace(await ResolveDeepSeekApiKey(diagnostic:true)),
            IsOpenAiConfigured = !string.IsNullOrWhiteSpace(await ResolveOpenAiApiKey(diagnostic:true)),
            IsGeminiConfigured = !string.IsNullOrWhiteSpace(await ResolveGeminiApiKey(diagnostic:true)),
            DeepSeekDefaultModel = _configuration["DeepSeek:BidAgentWebSearchModel"]
                                   ?? _configuration["DeepSeek:ChatModel"]
                                   ?? "deepseek-chat",
            OpenAiDefaultModel = _configuration["OpenAI:LabModel"]
                                 ?? _configuration["OpenAI:Model"]
                                 ?? "gpt-5.6",
            GeminiDefaultModel = _configuration["Gemini:Model"] ?? "gemini-3.5-flash"
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Execute([FromBody] AgentApiLabExecuteRequest request, CancellationToken cancellationToken)
    {
        if (!SystemCompleteTestEnvironment.IsAllowed(_environment, Request, User))
            return NotFound(new { ok = false, message = "Agent / API Lab 僅限 Local / Development / 測試環境。" });

        var provider = string.Equals(request.Provider, "openai", StringComparison.OrdinalIgnoreCase)
            ? "openai"
            : string.Equals(request.Provider, "gemini", StringComparison.OrdinalIgnoreCase) ? "gemini" : "deepseek";
        var apiMode = provider == "gemini"
            ? "GENERATE_CONTENT"
            : string.Equals(request.ApiMode, "CHAT", StringComparison.OrdinalIgnoreCase) ? "CHAT" : "RESPONSES";
        var apiKey = provider switch
        {
            "openai" => await ResolveOpenAiApiKey(),
            "gemini" => await ResolveGeminiApiKey(),
            _ => await ResolveDeepSeekApiKey()
        };
        if (string.IsNullOrWhiteSpace(apiKey))
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { ok = false, message = $"{(provider == "openai" ? "OpenAI" : provider == "gemini" ? "Gemini" : "DeepSeek")} API Key 尚未設定。" });

        var model = string.IsNullOrWhiteSpace(request.Model)
            ? provider switch
            {
                "openai" => _configuration["OpenAI:LabModel"] ?? "gpt-5.6",
                "gemini" => _configuration["Gemini:Model"] ?? "gemini-3.5-flash",
                _ => _configuration["DeepSeek:BidAgentWebSearchModel"] ?? _configuration["DeepSeek:ChatModel"] ?? "deepseek-chat"
            }
            : request.Model.Trim();

        request.MaxTokens = Math.Clamp(request.MaxTokens, 128, 16000);
        request.Temperature = Math.Clamp(request.Temperature, 0m, 2m);

        var userPrompt = request.UserPrompt?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(request.Context))
            userPrompt += $"\n\n【Context】\n{request.Context.Trim()}";
        if (string.IsNullOrWhiteSpace(userPrompt))
            return BadRequest(new { ok = false, message = "請輸入 User Prompt。" });

        var endpoint = provider switch
        {
            "openai" => apiMode == "CHAT" ? "v1/chat/completions" : "v1/responses",
            "gemini" => $"v1beta/models/{Uri.EscapeDataString(model)}:generateContent",
            _ => apiMode == "CHAT" ? "chat/completions" : "responses"
        };
        var requestEndpoint = provider == "gemini"
            ? $"{endpoint}?key={Uri.EscapeDataString(apiKey)}"
            : endpoint;
        object body = provider == "gemini"
            ? BuildGeminiBody(request, userPrompt)
            : apiMode == "CHAT" ? BuildChatBody(request, provider, model, userPrompt) : BuildResponsesBody(request, provider, model, userPrompt);

        var requestBody = JsonSerializer.Serialize(body, new JsonSerializerOptions { WriteIndented = true });
        var result = new AgentApiLabResultViewModel
        {
            Provider = provider == "openai" ? "OpenAI" : provider == "gemini" ? "Gemini" : "DeepSeek",
            ApiMode = apiMode,
            Model = model,
            Endpoint = endpoint,
            RequestBody = requestBody
        };

        var client = provider == "openai" ? OpenAiClient : provider == "gemini" ? GeminiClient : DeepSeekClient;
        var sw = Stopwatch.StartNew();
        HttpResponseMessage? response = null;
        string raw = string.Empty;

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, requestEndpoint);
            if (provider != "gemini") message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            message.Content = new StringContent(requestBody, Encoding.UTF8, "application/json");
            response = await client.SendAsync(message, cancellationToken);
            raw = await response.Content.ReadAsStringAsync(cancellationToken);
            sw.Stop();

            result.HttpStatus = (int)response.StatusCode;
            result.DurationMs = sw.ElapsedMilliseconds;
            result.RawResponse = raw;
            result.RequestId = GetRequestId(response);

            if (!response.IsSuccessStatusCode)
            {
                result.Ok = false;
                result.ErrorMessage = $"API HTTP {(int)response.StatusCode} {response.ReasonPhrase}";
                TryExtractApiError(raw, result);
                await LogUsageAsync(result, false, cancellationToken);
                return StatusCode((int)response.StatusCode, result);
            }

            if (provider == "gemini") ParseGemini(raw, result);
            else ParseProviderResponse(raw, apiMode, result);
            result.Ok = string.IsNullOrWhiteSpace(result.ParserError) && !string.IsNullOrWhiteSpace(result.OutputText);
            if (!result.Ok && string.IsNullOrWhiteSpace(result.ErrorMessage))
                result.ErrorMessage = "API 回應成功，但沒有取得可用 Output Text。";

            await LogUsageAsync(result, result.Ok, cancellationToken);
            return Ok(result);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            sw.Stop();
            result.DurationMs = sw.ElapsedMilliseconds;
            result.Ok = false;
            result.ErrorMessage = "使用者取消 API 測試。";
            return Ok(result);
        }
        catch (Exception ex)
        {
            sw.Stop();
            result.DurationMs = sw.ElapsedMilliseconds;
            result.Ok = false;
            result.RawResponse = raw;
            result.ErrorMessage = ex.Message;
            _logger.LogError(ex, "Agent API Lab execute failed.");
            return StatusCode(StatusCodes.Status500InternalServerError, result);
        }
        finally
        {
            response?.Dispose();
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult ParseResponse([FromBody] AgentApiLabParseRequest request)
    {
        if (!SystemCompleteTestEnvironment.IsAllowed(_environment, Request, User))
            return NotFound(new { ok = false, message = "Agent / API Lab 僅限 Local / Development / 測試環境。" });

        var raw = request.RawResponse ?? string.Empty;
        var result = new AgentApiLabResultViewModel
        {
            Provider = string.Equals(request.Provider, "openai", StringComparison.OrdinalIgnoreCase) ? "OpenAI" : "DeepSeek",
            ApiMode = string.Equals(request.ApiMode, "CHAT", StringComparison.OrdinalIgnoreCase) ? "CHAT" : "RESPONSES",
            RawResponse = raw
        };
        ParseProviderResponse(raw, result.ApiMode, result);
        result.Ok = string.IsNullOrWhiteSpace(result.ParserError) && !string.IsNullOrWhiteSpace(result.OutputText);
        return Ok(result);
    }

    private static object BuildChatBody(AgentApiLabExecuteRequest request, string provider, string model, string userPrompt)
    {
        var messages = new List<object>();
        if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
            messages.Add(new { role = "system", content = request.SystemPrompt.Trim() });
        messages.Add(new { role = "user", content = userPrompt });

        var values = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["messages"] = messages
        };

        if (!request.MinimalRequest)
        {
            values["temperature"] = request.Temperature;
            values["max_tokens"] = request.MaxTokens;
            if (string.Equals(request.OutputMode, "JSON_OBJECT", StringComparison.OrdinalIgnoreCase))
                values["response_format"] = new { type = "json_object" };
            if (provider == "deepseek"
                && string.Equals(request.ThinkingMode, "DISABLED", StringComparison.OrdinalIgnoreCase))
                values["thinking"] = new { type = "disabled" };
        }

        return values;
    }

    private static object BuildResponsesBody(AgentApiLabExecuteRequest request, string provider, string model, string userPrompt)
    {
        var values = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["input"] = userPrompt
        };

        if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
            values["instructions"] = request.SystemPrompt.Trim();

        if (request.WebSearch)
            values["tools"] = new object[] { new { type = "web_search" } };

        if (!request.MinimalRequest)
        {
            values["temperature"] = request.Temperature;
            values["max_output_tokens"] = request.MaxTokens;
            if (string.Equals(request.OutputMode, "JSON_OBJECT", StringComparison.OrdinalIgnoreCase))
                values["text"] = new { format = new { type = "json_object" } };
        }

        return values;
    }

    private static object BuildGeminiBody(AgentApiLabExecuteRequest request, string userPrompt)
    {
        var prompt = string.IsNullOrWhiteSpace(request.SystemPrompt)
            ? userPrompt
            : $"【System】\n{request.SystemPrompt.Trim()}\n\n【User】\n{userPrompt}";
        var generation = new Dictionary<string, object?>
        {
            ["temperature"] = request.Temperature,
            ["maxOutputTokens"] = request.MaxTokens
        };
        if (string.Equals(request.OutputMode, "JSON_OBJECT", StringComparison.OrdinalIgnoreCase))
            generation["responseMimeType"] = "application/json";
        return new
        {
            contents = new[] { new { role = "user", parts = new[] { new { text = prompt } } } },
            generationConfig = generation
        };
    }

    private static void ParseGemini(string raw, AgentApiLabResultViewModel result)
    {
        if (string.IsNullOrWhiteSpace(raw)) { result.ParserError = "Raw Response 為空。"; return; }
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (root.TryGetProperty("usageMetadata", out var usage))
            {
                result.InputTokens = GetLongAny(usage, "promptTokenCount");
                result.OutputTokens = GetLongAny(usage, "candidatesTokenCount");
                result.CachedTokens = GetLongAny(usage, "cachedContentTokenCount");
            }
            if (!root.TryGetProperty("candidates", out var candidates) || candidates.ValueKind != JsonValueKind.Array || candidates.GetArrayLength() == 0)
            {
                result.ParserError = "找不到 candidates[0]。";
                return;
            }
            var candidate = candidates[0];
            result.FinishReason = GetString(candidate, "finishReason");
            if (!candidate.TryGetProperty("content", out var content) || !content.TryGetProperty("parts", out var parts) || parts.ValueKind != JsonValueKind.Array)
            {
                result.ParserError = "找不到 candidates[0].content.parts。";
                return;
            }
            result.OutputText = string.Join("\n", parts.EnumerateArray()
                .Where(x => x.ValueKind == JsonValueKind.Object && x.TryGetProperty("text", out _))
                .Select(x => x.GetProperty("text").GetString())
                .Where(x => !string.IsNullOrWhiteSpace(x)));
        }
        catch (Exception ex) { result.ParserError = $"{ex.GetType().Name}: {ex.Message}"; }
    }

    private static void ParseProviderResponse(string raw, string apiMode, AgentApiLabResultViewModel result)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            result.ParserError = "Raw Response 為空。";
            return;
        }

        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;

            if (string.Equals(apiMode, "CHAT", StringComparison.OrdinalIgnoreCase))
                ParseChat(root, result);
            else
                ParseResponses(root, result);

            ParseUsage(root, result);
            if (string.IsNullOrWhiteSpace(result.RequestId))
                result.RequestId = GetString(root, "id");
        }
        catch (JsonException ex)
        {
            result.ParserError = $"JSON Parse Error: {ex.Message}";
        }
        catch (Exception ex)
        {
            result.ParserError = $"{ex.GetType().Name}: {ex.Message}";
        }
    }

    private static void ParseChat(JsonElement root, AgentApiLabResultViewModel result)
    {
        if (!root.TryGetProperty("choices", out var choices)
            || choices.ValueKind != JsonValueKind.Array
            || choices.GetArrayLength() == 0)
        {
            result.ParserError = "找不到 choices[0]。";
            return;
        }

        var choice = choices[0];
        result.FinishReason = GetString(choice, "finish_reason");
        if (!choice.TryGetProperty("message", out var message))
        {
            result.ParserError = "找不到 choices[0].message。";
            return;
        }

        result.OutputText = GetString(message, "content");
        result.ReasoningContent = GetString(message, "reasoning_content");
    }

    private static void ParseResponses(JsonElement root, AgentApiLabResultViewModel result)
    {
        if (root.TryGetProperty("output_text", out var outputText))
        {
            if (outputText.ValueKind == JsonValueKind.String)
                result.OutputText = outputText.GetString();
            else if (outputText.ValueKind == JsonValueKind.Array)
                result.OutputText = string.Join("\n", outputText.EnumerateArray()
                    .Select(ExtractTextValue)
                    .Where(x => !string.IsNullOrWhiteSpace(x)));
        }

        if (root.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.String)
            result.FinishReason = status.GetString();

        if (!string.IsNullOrWhiteSpace(result.OutputText)) return;

        if (!root.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Array)
        {
            result.ParserError = "找不到 output_text 或 output[]。";
            return;
        }

        var finalTexts = new List<string>();
        var reasoningTexts = new List<string>();

        foreach (var item in output.EnumerateArray())
            CollectResponsesTexts(item, finalTexts, reasoningTexts, false);

        result.OutputText = string.Join("\n", finalTexts
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.Ordinal));

        result.ReasoningContent = string.Join("\n", reasoningTexts
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.Ordinal));

        if (string.IsNullOrWhiteSpace(result.OutputText))
            result.ParserError = "output[] 存在，但沒有找到 output_text / message content / text.value 等可用最終文字。請查看 Raw Response。";
    }

    private static void CollectResponsesTexts(
        JsonElement element,
        List<string> finalTexts,
        List<string> reasoningTexts,
        bool reasoningContext)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in element.EnumerateArray())
                CollectResponsesTexts(child, finalTexts, reasoningTexts, reasoningContext);
            return;
        }

        if (element.ValueKind != JsonValueKind.Object) return;

        var type = GetString(element, "type")?.ToLowerInvariant();
        var isReasoning = reasoningContext
                          || type is "reasoning" or "reasoning_text"
                          || element.TryGetProperty("reasoning_content", out _);

        foreach (var property in element.EnumerateObject())
        {
            var name = property.Name.ToLowerInvariant();
            var value = property.Value;

            if (name is "output_text" or "text")
            {
                var text = ExtractTextValue(value);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    if (isReasoning) reasoningTexts.Add(text);
                    else finalTexts.Add(text);
                }
                continue;
            }

            if (name == "content" && value.ValueKind == JsonValueKind.String)
            {
                var text = value.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    if (isReasoning) reasoningTexts.Add(text);
                    else finalTexts.Add(text);
                }
                continue;
            }

            if (name == "reasoning_content")
            {
                var text = ExtractTextValue(value);
                if (!string.IsNullOrWhiteSpace(text)) reasoningTexts.Add(text);
                continue;
            }

            if (value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                CollectResponsesTexts(value, finalTexts, reasoningTexts, isReasoning);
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
    private Task<string?> ResolveGeminiApiKey(bool diagnostic=false) => ResolveRuntimeKeyAsync("GEMINI",diagnostic);

    private static string? ExtractTextValue(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.String) return value.GetString();
        if (value.ValueKind == JsonValueKind.Object)
        {
            foreach (var key in new[] { "value", "text", "content" })
                if (value.TryGetProperty(key, out var nested))
                {
                    var text = ExtractTextValue(nested);
                    if (!string.IsNullOrWhiteSpace(text)) return text;
                }
        }
        return null;
    }

    private static void ParseUsage(JsonElement root, AgentApiLabResultViewModel result)
    {
        if (!root.TryGetProperty("usage", out var usage) || usage.ValueKind != JsonValueKind.Object) return;
        result.InputTokens = GetLongAny(usage, "input_tokens", "prompt_tokens");
        result.OutputTokens = GetLongAny(usage, "output_tokens", "completion_tokens");

        if (usage.TryGetProperty("input_tokens_details", out var details) && details.ValueKind == JsonValueKind.Object)
            result.CachedTokens = GetLongAny(details, "cached_tokens");
        else
            result.CachedTokens = GetLongAny(usage, "prompt_cache_hit_tokens", "cached_tokens");
    }

    private static void TryExtractApiError(string raw, AgentApiLabResultViewModel result)
    {
        try
        {
            using var doc = JsonDocument.Parse(raw);
            if (!doc.RootElement.TryGetProperty("error", out var error)) return;
            var message = GetString(error, "message");
            var type = GetString(error, "type");
            var code = GetString(error, "code");
            result.ErrorMessage = string.Join(" | ", new[] { message, type, code }.Where(x => !string.IsNullOrWhiteSpace(x)));
        }
        catch
        {
            // Raw response remains available for diagnostics.
        }
    }

    private async Task LogUsageAsync(AgentApiLabResultViewModel result, bool success, CancellationToken cancellationToken)
    {
        try
        {
            await AiUsageLogWriter.WriteAsync(
                _db, User, result.Provider, result.Model,
                "AGENT_API_LAB", $"Agent / API Lab {result.ApiMode}",
                result.InputTokens, result.OutputTokens, result.CachedTokens,
                null, null, null,
                result.DurationMs, success,
                entityType: "AGENT_API_LAB",
                httpStatusCode: result.HttpStatus,
                requestId: result.RequestId,
                errorMessage: result.ErrorMessage ?? result.ParserError,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Agent API Lab usage log failed.");
        }
    }

    private static string? GetRequestId(HttpResponseMessage response)
    {
        foreach (var name in new[] { "x-request-id", "request-id", "openai-request-id" })
            if (response.Headers.TryGetValues(name, out var values))
                return values.FirstOrDefault();
        return null;
    }

    private static string? GetString(JsonElement element, string property)
        => element.ValueKind == JsonValueKind.Object
           && element.TryGetProperty(property, out var value)
           && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static long GetLongAny(JsonElement element, params string[] names)
    {
        foreach (var name in names)
            if (element.TryGetProperty(name, out var value) && value.TryGetInt64(out var number))
                return number;
        return 0;
    }






}
