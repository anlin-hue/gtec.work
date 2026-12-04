namespace GTec.Domain.Entities;

public sealed class InventoryCaptureSession
{
    public int Id { get; set; }
    public string SessionCode { get; set; } = null!;
    public string Name { get; set; } = null!;
    public bool IsNameManuallyEdited { get; set; }
    public string StatusCode { get; set; } = null!;
    public string SourceType { get; set; } = null!;
    public string PrimaryLocationSourceType { get; set; } = null!;
    public int? PrimaryWarehouseLocationId { get; set; }
    public int? PrimaryLocationCardId { get; set; }
    public string? PrimaryLocationNote { get; set; }
    public string? ResponsibleUserId { get; set; }
    public int? LegacyOpeningBatchId { get; set; }
    // FK to movable WarehouseBin; never a WarehouseLocation Id.
    public int? CurrentBinId { get; set; }
    public int? ActiveLocationCardId { get; set; }
    public bool IsLocationLocked { get; set; }
    public int NextCaptureOrder { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? CompletedBy { get; set; }
    public string? ArchivedBy { get; set; }
    public string? ReopenedBy { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? ArchivedAt { get; set; }
    public DateTime? ReopenedAt { get; set; }
    public string? ReopenReason { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }
    public byte[] RowVersion { get; set; } = null!;
}
