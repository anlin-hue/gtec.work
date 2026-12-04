using System.ComponentModel.DataAnnotations;

namespace GTec.Procurix.Web.Areas.Admin.Models;

public sealed class AiProviderListViewModel
{
    public List<AiProviderItemViewModel> Providers { get; set; } = new();
}

public sealed class AiProviderItemViewModel
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = string.Empty;
    public bool Enabled { get; set; }
    public bool IsDefault { get; set; }
    public int Priority { get; set; }
    public bool SupportsWebSearch { get; set; }
    public bool SupportsVision { get; set; }
    public bool SupportsStructuredOutput { get; set; }
    public int TimeoutSeconds { get; set; }
    public decimal? InputCostPerMillionUsd { get; set; }
    public decimal? CachedInputCostPerMillionUsd { get; set; }
    public decimal? OutputCostPerMillionUsd { get; set; }
    public string ApiKeySettingPath { get; set; } = string.Empty;
    public bool IsApiKeyConfigured { get; set; }
    public string ApiKeySource { get; set; } = "Missing";
    public bool RuntimeAvailable { get; set; }
    public string UnavailableReason { get; set; } = "";
    public string? Remark { get; set; }
}

public sealed class AiProviderUpdateViewModel
{
    [Required] public string Code { get; set; } = string.Empty;
    [Required, StringLength(120)] public string Model { get; set; } = string.Empty;
    [Required, StringLength(500)] public string BaseUrl { get; set; } = string.Empty;
    public bool Enabled { get; set; }
    public bool IsDefault { get; set; }
    [Range(0, 9999)] public int Priority { get; set; }
    public bool SupportsWebSearch { get; set; }
    public bool SupportsVision { get; set; }
    public bool SupportsStructuredOutput { get; set; }
    [Range(5, 300)] public int TimeoutSeconds { get; set; } = 60;
    [Range(0, 100000)] public decimal? InputCostPerMillionUsd { get; set; }
    [Range(0, 100000)] public decimal? CachedInputCostPerMillionUsd { get; set; }
    [Range(0, 100000)] public decimal? OutputCostPerMillionUsd { get; set; }
    [StringLength(500)] public string? Remark { get; set; }
}
