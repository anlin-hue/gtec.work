using System;
using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    public class ProjectPhotoEditDto
    {
        [Required]
        public int Id { get; set; }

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

        [Required(ErrorMessage = "請輸入照片標題")]
        [StringLength(255)]
        [Display(Name = "照片標題")]
        public string Title { get; set; } = string.Empty;

        [StringLength(1000)]
        [Display(Name = "照片說明")]
        public string? Description { get; set; }

        [Display(Name = "拍攝時間")]
        public DateTime? TakenAt { get; set; }

        [StringLength(255)]
        [Display(Name = "拍攝地點")]
        public string? LocationName { get; set; }

        [Display(Name = "緯度")]
        public decimal? Latitude { get; set; }

        [Display(Name = "經度")]
        public decimal? Longitude { get; set; }

        [Display(Name = "圖片寬度")]
        public int? ImageWidth { get; set; }

        [Display(Name = "圖片高度")]
        public int? ImageHeight { get; set; }

        [StringLength(100)]
        [Display(Name = "相機品牌")]
        public string? CameraMake { get; set; }

        [StringLength(100)]
        [Display(Name = "相機型號")]
        public string? CameraModel { get; set; }

        [Display(Name = "方向")]
        public int? Orientation { get; set; }

        [Display(Name = "EXIF 拍攝時間")]
        public DateTime? ExifTakenAt { get; set; }

        [Display(Name = "EXIF 緯度")]
        public decimal? ExifLatitude { get; set; }

        [Display(Name = "EXIF 經度")]
        public decimal? ExifLongitude { get; set; }

        [Display(Name = "設為照片輯封面")]
        public bool IsCover { get; set; }

        [Display(Name = "公開顯示")]
        public bool IsPublic { get; set; }

        [Display(Name = "排序")]
        public int SortOrder { get; set; }
    }
}
