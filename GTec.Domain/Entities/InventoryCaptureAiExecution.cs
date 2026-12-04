namespace GTec.Domain.Entities;

// One immutable input snapshot per attempt; suggestions never mutate receipt data.
public sealed class InventoryCaptureAiExecution
{
    public int Id { get; set; }
    public int? DraftId { get; set; }
    public string Purpose { get; set; } = "Item";
    public Guid? OperationId { get; set; }
    public int? ImportPageId { get; set; }
    public Guid ClientRequestId { get; set; }
    public int? RetryOfId { get; set; }
    public string CreatedBy { get; set; } = null!;
    public string Provider { get; set; } = null!;
    public string Model { get; set; } = null!;
    public string Status { get; set; } = "Running";
    public string Stage { get; set; } = "Preparing";
    public DateTime StartedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string DraftVersion { get; set; } = null!;
    public string PhotoSnapshotJson { get; set; } = null!;
    public string? ResultJson { get; set; }
    public string? RawResponse { get; set; }
    public string? ErrorCode { get; set; }
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public long CachedInputTokens { get; set; }
    public bool UsageAvailable { get; set; }
    public decimal? CostUsd { get; set; }
    public long DurationMs { get; set; }
    public int? HttpStatusCode { get; set; }
    public string? ProviderRequestId { get; set; }
    public byte[] RowVersion { get; set; } = null!;
}
