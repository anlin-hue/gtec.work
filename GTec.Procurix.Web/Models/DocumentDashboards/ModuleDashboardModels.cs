using Microsoft.AspNetCore.WebUtilities;

namespace GTec.Procurix.Web.Models.DocumentDashboards;

// Only URL state and display primitives are shared. Business filters remain module specific.
public class DashboardPageState
{
    public string? Keyword { get; set; }
    public string? Status { get; set; }
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public string SortField { get; set; } = "UpdatedAt";
    public string SortDirection { get; set; } = "desc";
    public int PageIndex { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public bool ShowAll { get; set; }
    public virtual bool HasFilters => !string.IsNullOrWhiteSpace(Keyword) || !string.IsNullOrWhiteSpace(Status) || DateFrom.HasValue || DateTo.HasValue;
    public bool FullResults => ShowAll || HasFilters;
    public void Normalize()
    {
        Keyword = Keyword?.Trim(); Status = Status?.Trim();
        PageIndex = Math.Max(1, PageIndex);
        PageSize = new[] { 10, 20, 50, 100 }.Contains(PageSize) ? PageSize : 20;
        SortDirection = string.Equals(SortDirection, "asc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc";
        DateFrom = DateFrom?.Date; DateTo = DateTo?.Date;
        if (!FullResults) { PageIndex = 1; SortField = "UpdatedAt"; SortDirection = "desc"; }
    }
    public virtual Dictionary<string, string?> Parameters() => new()
    {
        ["Keyword"] = Keyword, ["Status"] = Status, ["DateFrom"] = DateFrom?.ToString("yyyy-MM-dd"),
        ["DateTo"] = DateTo?.ToString("yyyy-MM-dd"), ["SortField"] = SortField, ["SortDirection"] = SortDirection,
        ["PageIndex"] = PageIndex.ToString(), ["PageSize"] = PageSize.ToString(), ["ShowAll"] = ShowAll.ToString()
    };
}
public sealed class CompanyDashboardFilter : DashboardPageState
{
    public int? CategoryId { get; set; }
    public string? DocumentType { get; set; }
    public override bool HasFilters => base.HasFilters || CategoryId.HasValue || !string.IsNullOrWhiteSpace(DocumentType);
    public override Dictionary<string, string?> Parameters()
    {
        var p = base.Parameters(); p["CategoryId"] = CategoryId?.ToString(); p["DocumentType"] = DocumentType; return p;
    }
}
public sealed class IsoDashboardFilter : DashboardPageState
{
    public string? Type { get; set; }
    public string? Version { get; set; }
    public override bool HasFilters => base.HasFilters || !string.IsNullOrWhiteSpace(Type) || !string.IsNullOrWhiteSpace(Version);
    public override Dictionary<string, string?> Parameters()
    {
        var p = base.Parameters(); p["Type"] = Type; p["Version"] = Version; return p;
    }
}
public sealed class FormDashboardFilter : DashboardPageState
{
    public string? RequestType { get; set; }
    public string? Applicant { get; set; }
    public override bool HasFilters => base.HasFilters || !string.IsNullOrWhiteSpace(RequestType) || !string.IsNullOrWhiteSpace(Applicant);
    public override Dictionary<string, string?> Parameters()
    {
        var p = base.Parameters(); p["RequestType"] = RequestType; p["Applicant"] = Applicant; return p;
    }
}
public sealed class DashboardRow
{
    public int Id { get; set; }
    public string Kind { get; set; } = "";
    public string? Code { get; set; }
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public string Category { get; set; } = "";
    public string? Version { get; set; }
    public string Status { get; set; } = "";
    public string? Applicant { get; set; }
    public DateTime Date { get; set; }
    public DateTime? PublishDate { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string? DetailUrl { get; set; }
}
public sealed record DashboardLink(string TextKey, string Url, int? Count = null, string? Text = null);
public sealed record DashboardMetric(string TextKey, int Count, string Url);
public sealed record DashboardOption(string Value, string TextKey, string? Text = null);
public sealed class ModuleDashboardViewModel
{
    public string Module { get; set; } = "";
    public string TitleKey { get; set; } = "";
    public string EmptyKey { get; set; } = "";
    public string LandingUrl { get; set; } = "";
    public string? UnavailableKey { get; set; }
    public DashboardPageState Filter { get; set; } = new();
    public List<DashboardMetric> Metrics { get; set; } = new();
    public List<DashboardLink> QuickLinks { get; set; } = new();
    public List<DashboardOption> Types { get; set; } = new();
    public List<DashboardOption> Categories { get; set; } = new();
    public List<DashboardOption> Statuses { get; set; } = new();
    public IReadOnlyList<DashboardRow> Rows { get; set; } = Array.Empty<DashboardRow>();
    public int TotalCount { get; set; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)Filter.PageSize));
    public string Url(int? page = null, string? field = null, string? direction = null, int? size = null, bool? all = null)
    {
        var p = Filter.Parameters();
        if (page.HasValue) p["PageIndex"] = page.ToString();
        if (field != null) p["SortField"] = field;
        if (direction != null) p["SortDirection"] = direction;
        if (size.HasValue) p["PageSize"] = size.ToString();
        if (all.HasValue) p["ShowAll"] = all.ToString();
        return QueryHelpers.AddQueryString(LandingUrl, p);
    }
    public string SortUrl(string field) => Url(1, field, Filter.SortField == field && Filter.SortDirection == "asc" ? "desc" : "asc", all: true);
}
