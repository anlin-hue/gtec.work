using System.ComponentModel.DataAnnotations;
namespace GTec.Application.Project.Dtos;
public class ProjectDocumentVersionEditDto
{
 public int Id {get;set;} [Required] public int ProjectDocumentId {get;set;} public int ProjectId {get;set;}
 [Required,StringLength(50)] public string VersionNo {get;set;}="1";
 [StringLength(2000)] public string? ChangeSummary {get;set;}
}
