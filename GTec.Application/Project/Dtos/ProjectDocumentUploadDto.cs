using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    public class ProjectDocumentUploadDto
    {
        [Required]
        public int ProjectId { get; set; }

        public string ProjectNo { get; set; } = string.Empty;

        public string ProjectNameCN { get; set; } = string.Empty;

        [Required(ErrorMessage = "請選擇文件類別")]
        [StringLength(50)]
        [Display(Name = "文件類別")]
        public string DocumentCategory { get; set; } = string.Empty;

        [StringLength(255)]
        [Display(Name = "顯示名稱")]
        public string? DisplayName { get; set; }

        [StringLength(50)]
        [Display(Name = "版本")]
        public string? VersionNo { get; set; }

        [StringLength(1000)]
        [Display(Name = "說明")]
        public string? Description { get; set; }

        [Display(Name = "排序")]
        public int SortOrder { get; set; }
    }
}
