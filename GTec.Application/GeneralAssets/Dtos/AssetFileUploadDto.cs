using System.ComponentModel.DataAnnotations;

namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetFileUploadDto
    {
        [Required]
        public int AssetId { get; set; }

        public string? AssetNo { get; set; }

        public string AssetName { get; set; } = string.Empty;

        [Required(ErrorMessage = "請選擇附件類型。")]
        [StringLength(50)]
        [Display(Name = "附件類型")]
        public string FileCategory { get; set; } = string.Empty;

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
