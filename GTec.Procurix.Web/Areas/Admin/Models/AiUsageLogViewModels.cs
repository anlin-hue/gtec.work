namespace GTec.Procurix.Web.Areas.Admin.Models;

public sealed class AiUsageLogListFilterViewModel
{
    public string? Keyword { get; set; }
    public string? Provider { get; set; }
    public bool? Success { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int PageIndex { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public sealed class AiUsageLogListItemViewModel
{
    public long Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string FeatureCode { get; set; } = string.Empty;
    public string ActionName { get; set; } = string.Empty;
    public string? UserName { get; set; }
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public long TotalTokens { get; set; }
    public decimal? TotalCostUsd { get; set; }
    public decimal? TotalCostTwd { get; set; }
    public long DurationMs { get; set; }
    public bool Success { get; set; }
}

public sealed class AiUsageLogSummaryViewModel
{
    public int TotalCount { get; set; }
    public decimal TotalCostUsd { get; set; }
    public decimal TotalCostTwd { get; set; }
    public long TotalTokens { get; set; }
}
