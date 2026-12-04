namespace GTec.Procurix.Web.Areas.Project.Models;

public sealed class AgentApiLabPageViewModel
{
    public bool IsDeepSeekConfigured { get; set; }
    public bool IsOpenAiConfigured { get; set; }
    public bool IsGeminiConfigured { get; set; }
    public string DeepSeekDefaultModel { get; set; } = "deepseek-chat";
    public string OpenAiDefaultModel { get; set; } = "gpt-5.6";
    public string GeminiDefaultModel { get; set; } = "gemini-3.5-flash";
}

public sealed class AgentApiLabExecuteRequest
{
    public string Provider { get; set; } = "deepseek";
    public string ApiMode { get; set; } = "RESPONSES";
    public string Model { get; set; } = string.Empty;
    public string? SystemPrompt { get; set; }
    public string? UserPrompt { get; set; }
    public string? Context { get; set; }
    public bool WebSearch { get; set; }
    public string OutputMode { get; set; } = "TEXT";
    public int MaxTokens { get; set; } = 2400;
    public decimal Temperature { get; set; }
    public string ThinkingMode { get; set; } = "DEFAULT";
    public bool MinimalRequest { get; set; } = true;
}

public sealed class AgentApiLabParseRequest
{
    public string Provider { get; set; } = "deepseek";
    public string ApiMode { get; set; } = "RESPONSES";
    public string? RawResponse { get; set; }
}

public sealed class AgentApiLabResultViewModel
{
    public bool Ok { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string ApiMode { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string Endpoint { get; set; } = string.Empty;
    public int? HttpStatus { get; set; }
    public string? RequestId { get; set; }
    public string? FinishReason { get; set; }
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public long CachedTokens { get; set; }
    public long DurationMs { get; set; }
    public string? OutputText { get; set; }
    public string? ReasoningContent { get; set; }
    public string? ErrorMessage { get; set; }
    public string? ParserError { get; set; }
    public string RequestBody { get; set; } = string.Empty;
    public string RawResponse { get; set; } = string.Empty;
}
