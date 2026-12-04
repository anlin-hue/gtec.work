using System.ComponentModel.DataAnnotations;

namespace GTec.Procurix.Web.Areas.Admin.Models;

public sealed class SearchSourceListViewModel
{
    public List<SearchSourceItemViewModel> Sources { get; set; } = new();
}

public sealed class SearchSourceItemViewModel
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CountryCode { get; set; } = "TW";
    public string SourceType { get; set; } = string.Empty;
    public string Industries { get; set; } = string.Empty;
    public string? SearchUrl { get; set; }
    public string? Adapter { get; set; }
    public bool Enabled { get; set; }
    public int Priority { get; set; }
    public bool PublicAccess { get; set; }
    public bool SupportsKeywordSearch { get; set; }
    public bool SupportsCompanyLookup { get; set; }
    public bool SupportsProductSearch { get; set; }
    public bool SupportsCategorySearch { get; set; }
    public string? Remark { get; set; }
}

public sealed class SearchSourceUpdateViewModel
{
    [Required, StringLength(80)] public string Code { get; set; } = string.Empty;
    [Required, StringLength(100)] public string Name { get; set; } = string.Empty;
    [Required, StringLength(10)] public string CountryCode { get; set; } = "TW";
    [Required, StringLength(50)] public string SourceType { get; set; } = string.Empty;
    [StringLength(500)] public string? Industries { get; set; }
    [StringLength(1000)] public string? SearchUrl { get; set; }
    [StringLength(150)] public string? Adapter { get; set; }
    public bool Enabled { get; set; }
    [Range(0, 9999)] public int Priority { get; set; }
    public bool PublicAccess { get; set; }
    public bool SupportsKeywordSearch { get; set; }
    public bool SupportsCompanyLookup { get; set; }
    public bool SupportsProductSearch { get; set; }
    public bool SupportsCategorySearch { get; set; }
    [StringLength(500)] public string? Remark { get; set; }
}
