namespace GTec.Procurix.Web.Areas.OperationManuals.Models;

public sealed class OperationManualViewModel
{
    public required string SystemKey { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string IconClass { get; init; }
    public required string HtmlContent { get; init; }
    public required IReadOnlyList<OperationManualTocItem> TocItems { get; init; }
    public DateTime? LastUpdatedAt { get; init; }
}

public sealed class OperationManualTocItem
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required int Level { get; init; }
}
