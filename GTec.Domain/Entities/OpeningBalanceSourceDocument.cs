namespace GTec.Domain.Entities;

public sealed class OpeningBalanceSourceDocument
{
    public int Id { get; set; }
    public int? OpeningBalanceBatchId { get; set; }
    public int? RemovedBatchId { get; set; }
    public int FileMasterId { get; set; }
    public string ContentSha256 { get; set; } = null!;
    public string DocumentType { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = null!;
    public DateTime? DeletedAt { get; set; }
    public bool CleanupPending { get; set; }
    public string ParseStatus { get; set; } = "Uploaded";
    public string? ParseError { get; set; }
    public Guid? ParseAttempt { get; set; }
}

public sealed class OpeningBalanceSourceRow
{
    public int Id { get; set; }
    public int SourceDocumentId { get; set; }
    public int OpeningBalanceItemId { get; set; }
    public string? WorksheetName { get; set; }
    public int? PageNumber { get; set; }
    public int RowNumber { get; set; }
    public string OriginalValuesJson { get; set; } = null!;
}
