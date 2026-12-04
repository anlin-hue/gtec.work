namespace GTec.Domain.Entities;

public class ProjectDocumentMaster
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public string DocumentName { get; set; } = string.Empty;
    public string DocumentCategory { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int? CurrentVersionId { get; set; }
    public string? CurrentVersionNo { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public string? CreatedById { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? UpdatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? DeletedById { get; set; }
    public DateTime? DeletedAt { get; set; }
    public ProjectDocumentVersion? CurrentVersion { get; set; }
    public ICollection<ProjectDocumentVersion> Versions { get; set; } = new List<ProjectDocumentVersion>();
}
