namespace GTec.Procurix.Web.Areas.Pwa.Models;

public sealed class MaterialQueryViewModel
{
    public string? Keyword { get; init; }
    public int? CategoryId { get; init; }
    public IReadOnlyList<MaterialQueryItemViewModel> Items { get; init; } = Array.Empty<MaterialQueryItemViewModel>();
    public IReadOnlyList<MaterialQueryCategoryViewModel> Categories { get; init; } = Array.Empty<MaterialQueryCategoryViewModel>();
}

public sealed class MaterialQueryItemViewModel
{
    public int Id { get; init; }
    public string ProductCode { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public string CategoryName { get; init; } = string.Empty;
    public string TypeName { get; init; } = string.Empty;
    public string? BrandName { get; init; }
    public string? ModelNumber { get; init; }
    public string UnitName { get; init; } = string.Empty;
    public string? SpecificationSummary { get; init; }
    public bool IsStockItem { get; init; }
}

public sealed class MaterialQueryCategoryViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
}
