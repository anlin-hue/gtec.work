namespace GTec.Domain.Entities;
public sealed class CaptureImportBatch
{
 public int Id { get; set; }
 public string SourceType { get; set; } = "HandwrittenAiImport";
 public string Status { get; set; } = "Uploaded";
 public int FileCount { get; set; }
 public int PageCount { get; set; }
 public int DraftCount { get; set; }
 public string UploadedBy { get; set; } = null!;
 public DateTime UploadedAt { get; set; }
 public DateTime? AiStartedAt { get; set; }
 public DateTime? AiCompletedAt { get; set; }
 public string? ReviewedBy { get; set; }
 public DateTime? ReviewedAt { get; set; }
 public int? SessionId { get; set; }
 public string? ErrorCode { get; set; }
 public string? ErrorMessage { get; set; }
 public string? DataJson { get; set; }
 public DateTime? UpdatedAt { get; set; }
 public string? UpdatedBy { get; set; }
 public byte[] RowVersion { get; set; } = null!;
}
public sealed class CaptureImportFile
{
 public int Id { get; set; }
 public int BatchId { get; set; }
 public int FileMasterId { get; set; }
 public string OriginalFilename { get; set; } = null!;
 public string ContentType { get; set; } = null!;
 public long FileSize { get; set; }
 public string FileHash { get; set; } = null!;
 public int PageCount { get; set; }
 public byte[] RowVersion { get; set; } = null!;
}
public sealed class CaptureImportPage
{
 public int Id { get; set; }
 public int FileId { get; set; }
 public int PageNo { get; set; }
 public int PhotoId { get; set; }
 public string Status { get; set; } = "Uploaded";
 public int? ExecutionId { get; set; }
 public string? AiResultJson { get; set; }
 public int? LocationId { get; set; }
 // LocationId is the fixed Level; BinId references movable WarehouseBin.
 public int? BinId { get; set; }
 public bool LocationConfirmed { get; set; }
 public int? SessionId { get; set; }
 public byte[] RowVersion { get; set; } = null!;
}
public sealed class CaptureImportRow
{
 public int Id { get; set; }
 public int PageId { get; set; }
 public int RowNo { get; set; }
 public string AiResultJson { get; set; } = null!;
 public string? ItemName { get; set; }
 public decimal? Quantity { get; set; }
 public decimal? Confidence { get; set; }
 public int? ItemId { get; set; }
 public int? UnitId { get; set; }
 public int? LocationId { get; set; }
 // LocationId is the fixed Level; BinId references movable WarehouseBin.
 public int? BinId { get; set; }
 public bool IsConfirmed { get; set; }
 public string? ConfirmedBy { get; set; }
 public DateTime? ConfirmedAt { get; set; }
 public int? DraftId { get; set; }
 public byte[] RowVersion { get; set; } = null!;
}
public sealed class CaptureAiGroupingOperation
{
 public int Id { get; set; }
 public Guid OperationId { get; set; }
 public int ExecutionId { get; set; }
 public string CreatedBy { get; set; } = null!;
 public DateTime CreatedAt { get; set; }
 public byte[] RowVersion { get; set; } = null!;
}
public sealed class CaptureAiGroupingMember
{
 public int Id { get; set; }
 public int OperationId { get; set; }
 public int DraftId { get; set; }
 public string DraftVersion { get; set; } = null!;
 public string GroupKey { get; set; } = null!;
 public string GroupType { get; set; } = null!;
 public string? SuggestedItem { get; set; }
 public decimal? Confidence { get; set; }
 public string? Reason { get; set; }
 public string Decision { get; set; } = "Suggested";
 public byte[] RowVersion { get; set; } = null!;
}
