namespace GTec.Procurix.Web.Areas.OperationManuals.Models;

public sealed class OperationManualSearchViewModel
{
    public required string Query { get; init; }
    public string? SelectedSystemKey { get; init; }
    public required IReadOnlyList<OperationManualSearchResultItem> Results { get; init; }
    public required IReadOnlyList<OperationManualSearchSystemOption> SystemOptions { get; init; }
    public int TotalCount => Results.Count;
    public bool HasQuery => !string.IsNullOrWhiteSpace(Query);
}

public sealed class OperationManualSearchResultItem
{
    public required string SystemKey { get; init; }
    public required string SystemName { get; init; }
    public required string IconClass { get; init; }
    public required string SectionTitle { get; init; }
    public string? ParentSectionTitle { get; init; }
    public required string Excerpt { get; init; }
    public required string Url { get; init; }
    public required int Score { get; init; }
    public required int Sequence { get; init; }
}

public sealed class OperationManualSearchSystemOption
{
    public required string Key { get; init; }
    public required string Title { get; init; }
    public required string IconClass { get; init; }
    public required int ResultCount { get; init; }
}
