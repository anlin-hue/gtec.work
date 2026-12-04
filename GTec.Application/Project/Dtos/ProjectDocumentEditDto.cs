using System.ComponentModel.DataAnnotations;
namespace GTec.Application.Project.Dtos;
public class ProjectDocumentEditDto
{
 public int Id {get;set;} [Required] public int ProjectId {get;set;}
 public string ProjectNo {get;set;}=""; public string ProjectNameCN {get;set;}="";
 [Required, StringLength(255)] public string DocumentName {get;set;}="";
 [Required, StringLength(50)] public string DocumentCategory {get;set;}="";
 [StringLength(2000)] public string? Description {get;set;} public int SortOrder {get;set;}
 [Display(Name = "版本")] [StringLength(50)] public string? NewVersionNo {get;set;} = "1.0";
 [Display(Name = "版本說明")] [StringLength(2000)] public string? NewVersionChangeSummary {get;set;}
}
