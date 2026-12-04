namespace GTec.Domain.Entities;
public sealed class CaptureSavedFilter
{
    public int Id { get; set; }
    public string UserId { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string FilterJson { get; set; } = null!;
    public bool IsDefault { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public byte[] RowVersion { get; set; } = null!;
}
public sealed class CaptureDraftRelation
{
    public int Id { get; set; }
    public int SourceDraftId { get; set; }
    public int TargetDraftId { get; set; }
    public string RelationType { get; set; } = null!;
    public Guid OperationId { get; set; }
    public string CreatedBy { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
}
public sealed class CaptureOfficeSnapshot
{
    public int DraftId { get; set; }
    public string FieldJson { get; set; } = null!;
    public string CreatedBy { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
}
