using System.ComponentModel.DataAnnotations;

namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetInventoryCreateDto
    {
        [Display(Name = "盤點名稱")]
        [Required(ErrorMessage = "請輸入盤點名稱。")]
        [StringLength(200, ErrorMessage = "盤點名稱不可超過 200 字。")]
        public string? InventoryName { get; set; }

        [Display(Name = "盤點資產類型")]
        [Required(ErrorMessage = "請選擇盤點資產類型。")]
        public string? AssetDomainCode { get; set; }

        [Display(Name = "所屬公司")]
        [Required(ErrorMessage = "請選擇所屬公司。")]
        [Range(1, int.MaxValue, ErrorMessage = "請選擇所屬公司。")]
        public int? CompanyId { get; set; }

        [Display(Name = "盤點基準日")]
        [Required(ErrorMessage = "請選擇盤點基準日。")]
        [DataType(DataType.Date)]
        public DateTime? InventoryDate { get; set; }

        [Display(Name = "盤點範圍")]
        [Required(ErrorMessage = "請選擇盤點範圍。")]
        public string? ScopeType { get; set; }

        [Display(Name = "所在地點")]
        public int? AssetLocationId { get; set; }

        [Display(Name = "資產群組")]
        public int? AssetCategoryGroupId { get; set; }

        [Display(Name = "資產類別")]
        public int? AssetCategoryId { get; set; }

        [Display(Name = "備註")]
        [StringLength(1000, ErrorMessage = "備註不可超過 1000 字。")]
        public string? Remarks { get; set; }
    }
}
