using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    public class ProjectProgressTemplateApplyDto
    {
        [Display(Name = "專案")]
        [Required(ErrorMessage = "缺少專案資料。")]
        [Range(1, int.MaxValue, ErrorMessage = "缺少專案資料。")]
        public int ProjectId { get; set; }

        [Display(Name = "進度範本")]
        [Required(ErrorMessage = "請選擇進度範本。")]
        [Range(1, int.MaxValue, ErrorMessage = "請選擇進度範本。")]
        public int TemplateId { get; set; }
    }
}
