namespace GTec.Application.Inventory.Capture;
public sealed record CaptureAiStart(string Version, string Provider, Guid ClientRequestId, int? RetryOfId = null, Guid? OperationId = null);
public sealed record CaptureAiApply(string Version, string Field, int? ItemId = null, bool OfficeReview = false);
public sealed record CaptureAiItem(int Id, string Code, string Name, int? UnitId, string MatchReason);
public sealed class CaptureAiResult
{
    public int SchemaVersion { get; set; } = 1;
    public string? ItemName { get; set; }
    public string? ItemCode { get; set; }
    public string? Barcode { get; set; }
    public decimal? Quantity { get; set; }
    public string? Unit { get; set; }
    public int? UnitId { get; set; }
    public string? Specification { get; set; }
    public string? Note { get; set; }
    public string? Evidence { get; set; }
    public decimal? Confidence { get; set; }
    public List<string> Warnings { get; set; } = [];
    public List<CaptureAiItem> Items { get; set; } = [];
}
