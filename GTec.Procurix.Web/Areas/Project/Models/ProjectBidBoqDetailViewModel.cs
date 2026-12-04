using GTec.Application.Project.Dtos;
using GTec.Domain.Entities;

namespace GTec.Procurix.Web.Areas.Project.Models;

public sealed class ProjectBidBoqSummaryItem
{
    public string GroupKey { get; set; } = string.Empty;
    public string? RefItemCode { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string? Unit { get; set; }
    public string? ItemKind { get; set; }
    public string? PricingType { get; set; }
    public string? Specification { get; set; }
    public string? SourceReference { get; set; }
    public decimal? TotalQuantity { get; set; }
    public int ItemCount { get; set; }
    public decimal? AdoptedUnitPrice { get; set; }
    public decimal? AdoptedAmount { get; set; }
    public string? PriceSourceName { get; set; }
    public long PrimaryBoqItemId { get; set; }
    public IReadOnlyList<long> BoqItemIds { get; set; } = Array.Empty<long>();
}

public sealed class ProjectBidBoqDetailViewModel
{
    public ProjectDto Project { get; set; } = null!;
    public IReadOnlyList<ProjectBidBoqItem> Items { get; set; } = Array.Empty<ProjectBidBoqItem>();
    public IReadOnlyList<ProjectBidBoqSummaryItem> SummaryItems { get; set; } = Array.Empty<ProjectBidBoqSummaryItem>();
    public string ViewMode { get; set; } = "summary";
    public string? GroupRefItemCode { get; set; }
    public string? GroupItemName { get; set; }
    public string? GroupUnit { get; set; }
    public string? GroupSpecification { get; set; }
    public string? Keyword { get; set; }
    public string? ItemKind { get; set; }
    public string? Unit { get; set; }
    public string? SourceFile { get; set; }
    public bool? HasQuantity { get; set; }
    public int? FormId { get; set; }
    public int? CostItemIndex { get; set; }
    public string? CostCategory { get; set; }
    public IReadOnlyList<string> ItemKindOptions { get; set; } = Array.Empty<string>();
    public IReadOnlyList<string> UnitOptions { get; set; } = Array.Empty<string>();
    public IReadOnlyList<string> SourceFileOptions { get; set; } = Array.Empty<string>();
    public IReadOnlyDictionary<string, string> UnitDisplayNames { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<long, IReadOnlyList<long>> SameItemGroupIds { get; set; } = new Dictionary<long, IReadOnlyList<long>>();
    public IReadOnlyDictionary<long, decimal> SameItemGroupTotalQuantities { get; set; } = new Dictionary<long, decimal>();
    public int PageIndex { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public bool HasDocumentExtractedSource { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)Math.Max(1, PageSize)));
}
