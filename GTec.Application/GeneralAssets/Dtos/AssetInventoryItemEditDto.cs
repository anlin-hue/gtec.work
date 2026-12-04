using System.ComponentModel.DataAnnotations;

namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetInventoryItemEditDto
    {
        [Required]
        public int Id { get; set; }

        [Required]
        public int AssetInventoryId { get; set; }

        public int AssetId { get; set; }
        public string? AssetNo { get; set; }
        public string AssetName { get; set; } = string.Empty;
        public string? ComputerName { get; set; }
        public string? SnapshotAssignedEmployeeName { get; set; }
        public string? SnapshotAssetLocationName { get; set; }

        [Display(Name = "盤點結果")]
        [Required(ErrorMessage = "請選擇盤點結果。")]
        public string? ResultCode { get; set; }

        [Display(Name = "實際使用人")]
        public int? ActualAssignedEmployeeId { get; set; }

        [Display(Name = "實際所在地點")]
        public int? ActualAssetLocationId { get; set; }

        [Display(Name = "差異說明")]
        [StringLength(1000, ErrorMessage = "差異說明不可超過 1000 字。")]
        public string? DifferenceDescription { get; set; }

        [Display(Name = "盤點備註")]
        [StringLength(1000, ErrorMessage = "盤點備註不可超過 1000 字。")]
        public string? Remarks { get; set; }
    }
}
