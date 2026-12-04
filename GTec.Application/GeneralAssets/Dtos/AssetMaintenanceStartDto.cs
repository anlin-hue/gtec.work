using System.ComponentModel.DataAnnotations;

namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetMaintenanceStartDto
    {
        [Required]
        [Range(1, int.MaxValue)]
        public int Id { get; set; }

        [Display(Name = "送修日期")]
        [Required(ErrorMessage = "請選擇送修日期。")]
        [DataType(DataType.Date)]
        public DateTime? StartedDate { get; set; }

        [Display(Name = "維修廠商")]
        public int? VendorId { get; set; }

        [Display(Name = "預估費用")]
        [Range(0, 999999999999.99, ErrorMessage = "預估費用不可小於 0。")]
        public decimal? EstimatedCost { get; set; }

        [Display(Name = "送修備註")]
        [StringLength(1000, ErrorMessage = "送修備註不可超過 1000 字。")]
        public string? StartRemarks { get; set; }
    }
}
