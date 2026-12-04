namespace GTec.Application.Project.Dtos;
public class ProjectDocumentDetailsDto
{
 public int Id {get;set;} public int ProjectId {get;set;} public string ProjectNo {get;set;}=""; public string ProjectNameCN {get;set;}="";
 public string DocumentName {get;set;}=""; public string DocumentCategory {get;set;}=""; public string DocumentCategoryName {get;set;}="";
 public string? Description {get;set;} public string? CurrentVersionNo {get;set;} public int? CurrentVersionId {get;set;}
 public IReadOnlyList<ProjectDocumentVersionListItemDto> Versions {get;set;}=Array.Empty<ProjectDocumentVersionListItemDto>();
}
public class ProjectDocumentVersionListItemDto
{
 public int Id {get;set;} public int ProjectDocumentId {get;set;} public int ProjectId {get;set;} public string VersionNo {get;set;}="";
 public string? ChangeSummary {get;set;} public bool IsCurrent {get;set;} public int? FileMasterId {get;set;}
 public string? OriginalFileName {get;set;} public string? DisplayName {get;set;} public string? SizeText {get;set;} public DateTime CreatedAt {get;set;}
}
public class ProjectDocumentVersionDetailsDto : ProjectDocumentVersionListItemDto
{
 public string DocumentName {get;set;}=""; public string ProjectNo {get;set;}=""; public string ProjectNameCN {get;set;}="";
 public string? ContentType {get;set;} public long FileSizeBytes {get;set;}
}
