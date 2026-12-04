using System;
using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    public class ProjectPhotoUploadDto
    {
        [Required]
        public int ProjectId { get; set; }

        public string ProjectNo { get; set; } = string.Empty;

        public string ProjectNameCN { get; set; } = string.Empty;

        [Display(Name = "照片輯")]
        public int? ProjectPhotoAlbumId { get; set; }

        public string? AlbumName { get; set; }

        [Required(ErrorMessage = "請選擇照片類別")]
        [StringLength(50)]
        [Display(Name = "照片類別")]
        public string PhotoCategory { get; set; } = string.Empty;

        [StringLength(200)]
        [Display(Name = "照片輯名稱")]
        public string? GroupName { get; set; }

        [StringLength(1000)]
        [Display(Name = "照片說明")]
        public string? Description { get; set; }

        [Display(Name = "預設拍攝時間")]
        public DateTime? TakenAt { get; set; }

        [StringLength(255)]
        [Display(Name = "預設拍攝地點")]
        public string? LocationName { get; set; }

        [Display(Name = "設為照片輯封面")]
        public bool IsCover { get; set; }

        [Display(Name = "公開顯示")]
        public bool IsPublic { get; set; }
    }
}
