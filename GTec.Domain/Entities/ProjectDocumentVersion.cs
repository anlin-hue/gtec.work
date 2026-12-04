namespace GTec.Domain.Entities;

public class ProjectDocumentVersion
{
    public int Id { get; set; }
    public int ProjectDocumentId { get; set; }
    public string VersionNo { get; set; } = string.Empty;
    public string? ChangeSummary { get; set; }
    public int? FileMasterId { get; set; }
    public bool IsCurrent { get; set; }
    public bool IsActive { get; set; } = true;
    public string? CreatedById { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? UpdatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? DeletedById { get; set; }
    public DateTime? DeletedAt { get; set; }
    public ProjectDocumentMaster ProjectDocument { get; set; } = null!;
    public FileMaster? FileMaster { get; set; }
}
