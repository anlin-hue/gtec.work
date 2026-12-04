namespace GTec.Application.Inventory.Capture;
public sealed class HandwrittenPageResult
{
 public string? WarehouseCode { get; set; }
 public string? ZoneCode { get; set; }
 public string? RackCode { get; set; }
 public string? LevelCode { get; set; }
 public string? BinCode { get; set; }
 public decimal? LocationConfidence { get; set; }
 public List<HandwrittenRowResult>? Rows { get; set; }
}
public sealed class HandwrittenRowResult
{
 public int? RowNo { get; set; }
 public string? ItemName { get; set; }
 public decimal? Quantity { get; set; }
 public decimal? Confidence { get; set; }
 public string? Notes { get; set; }
}
public sealed class CaptureAiBatchOptions
{
 public int MaxConcurrency { get; set; } = 3;
 public int MaxDrafts { get; set; } = 100;
}
public sealed record CaptureAiBatchRequest(Guid OperationId, string Provider, IReadOnlyList<CaptureOfficeSelection> Rows);
public sealed record CaptureAiBatchRow(int DraftId, string Status, int? ExecutionId, string? ErrorCode);
public sealed record CaptureAiBatchSummary(Guid OperationId, int Total, int Success, int Failed, int Skipped, int AlreadyRunning, int NoPhoto, long? TotalTokens, decimal? TotalCost, long TotalDuration, IReadOnlyList<CaptureAiBatchRow> Rows);
public sealed record CaptureImportParse(string Version, string Provider, Guid RequestId);
public sealed record CaptureImportLocation(string Version, int LocationId, int? BinId, bool SplitSession);
public sealed record CaptureImportRowEdit(string Version, string? ItemName, decimal? Quantity, int? ItemId, int? UnitId, int? LocationId, int? BinId, bool Confirm);
public sealed record CaptureGroupDecision(string Version, string Decision);
public sealed class CaptureGroupingResult { public List<CaptureGroupingSuggestion>? Members { get; set; } }
public sealed class CaptureGroupingSuggestion
{
 public int DraftId { get; set; }
 public string? GroupKey { get; set; }
 public string? GroupType { get; set; }
 public string? SuggestedItem { get; set; }
 public decimal? Confidence { get; set; }
 public string? Reason { get; set; }
}
