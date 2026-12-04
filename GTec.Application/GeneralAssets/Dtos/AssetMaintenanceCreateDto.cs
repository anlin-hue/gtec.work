using System.ComponentModel.DataAnnotations;

namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetMaintenanceCreateDto
    {
        [Required]
        [Range(1, int.MaxValue)]
        public int AssetId { get; set; }

        [Display(Name = "報修日期")]
        [Required(ErrorMessage = "請選擇報修日期。")]
        [DataType(DataType.Date)]
        public DateTime? ReportedDate { get; set; }

        [Display(Name = "故障描述")]
        [Required(ErrorMessage = "請輸入故障描述。")]
        [StringLength(1000, ErrorMessage = "故障描述不可超過 1000 字。")]
        public string? FaultDescription { get; set; }

        [Display(Name = "維修廠商")]
        public int? VendorId { get; set; }

        [Display(Name = "預估費用")]
        [Range(0, 999999999999.99, ErrorMessage = "預估費用不可小於 0。")]
        public decimal? EstimatedCost { get; set; }

        [Display(Name = "備註")]
        [StringLength(1000, ErrorMessage = "備註不可超過 1000 字。")]
        public string? Remarks { get; set; }
    }
}
