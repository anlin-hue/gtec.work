using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    public class ProjectPhotoAlbumEditDto
    {
        public int Id { get; set; }

        [Required]
        public int ProjectId { get; set; }

        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectNameCN { get; set; } = string.Empty;

        [Required(ErrorMessage = "請輸入照片輯名稱")]
        [StringLength(200)]
        [Display(Name = "照片輯名稱")]
        public string AlbumName { get; set; } = string.Empty;

        [StringLength(1000)]
        [Display(Name = "照片輯說明")]
        public string? Description { get; set; }

        [Display(Name = "封面照片")]
        public int? CoverProjectPhotoId { get; set; }

        [Display(Name = "排序")]
        public int SortOrder { get; set; }

        [Display(Name = "啟用狀態")]
        public bool IsActive { get; set; } = true;
    }
}
