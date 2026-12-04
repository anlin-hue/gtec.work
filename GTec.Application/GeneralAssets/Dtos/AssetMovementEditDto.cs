using System.ComponentModel.DataAnnotations;

namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetMovementEditDto
    {
        [Required]
        [Range(1, int.MaxValue)]
        public int AssetId { get; set; }

        public int? InventoryItemId { get; set; }

        [Display(Name = "異動類型")]
        [Required(ErrorMessage = "請選擇異動類型。")]
        [Range(1, int.MaxValue, ErrorMessage = "請選擇異動類型。")]
        public int? MovementTypeId { get; set; }

        [Display(Name = "異動日期")]
        [Required(ErrorMessage = "請選擇異動日期。")]
        [DataType(DataType.Date)]
        public DateTime? MovementDate { get; set; }

        [Display(Name = "異動後公司")]
        [Required(ErrorMessage = "請選擇異動後公司。")]
        [Range(1, int.MaxValue, ErrorMessage = "請選擇異動後公司。")]
        public int? ToCompanyId { get; set; }

        [Display(Name = "異動後部門")]
        public int? ToDepartmentId { get; set; }

        [Display(Name = "異動後使用人")]
        public int? ToAssignedEmployeeId { get; set; }

        [Display(Name = "異動後地點")]
        public int? ToAssetLocationId { get; set; }

        [Display(Name = "異動後狀態")]
        [Required(ErrorMessage = "請選擇異動後狀態。")]
        [Range(1, int.MaxValue, ErrorMessage = "請選擇異動後狀態。")]
        public int? ToAssetStatusId { get; set; }

        [Display(Name = "異動原因")]
        [Required(ErrorMessage = "請輸入異動原因。")]
        [StringLength(500, ErrorMessage = "異動原因不可超過 500 字。")]
        public string? Reason { get; set; }

        [Display(Name = "備註")]
        [StringLength(1000, ErrorMessage = "備註不可超過 1000 字。")]
        public string? Remarks { get; set; }
    }
}
