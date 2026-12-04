using System.ComponentModel.DataAnnotations;

namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetInventoryResolveDto
    {
        [Required]
        public int Id { get; set; }

        public int AssetInventoryId { get; set; }
        public int AssetId { get; set; }
        public string? AssetNo { get; set; }
        public string AssetName { get; set; } = string.Empty;
        public string ResultName { get; set; } = string.Empty;
        public string? DifferenceDescription { get; set; }

        [Display(Name = "處理說明")]
        [Required(ErrorMessage = "請輸入差異處理說明。")]
        [StringLength(1000, ErrorMessage = "處理說明不可超過 1000 字。")]
        public string? ResolutionNote { get; set; }
    }
}
