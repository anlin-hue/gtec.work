using System.ComponentModel.DataAnnotations;

namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetDisposalCreateDto
    {
        [Required]
        [Range(1, int.MaxValue)]
        public int AssetId { get; set; }

        [Display(Name = "申請日期")]
        [Required(ErrorMessage = "請選擇申請日期。")]
        [DataType(DataType.Date)]
        public DateTime? RequestedDate { get; set; }

        [Display(Name = "報廢原因")]
        [Required(ErrorMessage = "請輸入報廢原因。")]
        [StringLength(1000, ErrorMessage = "報廢原因不可超過 1000 字。")]
        public string? DisposalReason { get; set; }

        [Display(Name = "處理方式")]
        [Required(ErrorMessage = "請輸入處理方式。")]
        [StringLength(200, ErrorMessage = "處理方式不可超過 200 字。")]
        public string? DisposalMethod { get; set; }

        [Display(Name = "帳面殘值")]
        [Range(typeof(decimal), "0", "9999999999999999.99", ErrorMessage = "帳面殘值不可小於 0。")]
        public decimal? ResidualValue { get; set; }

        [Display(Name = "出售／回收金額")]
        [Range(typeof(decimal), "0", "9999999999999999.99", ErrorMessage = "出售／回收金額不可小於 0。")]
        public decimal? SaleAmount { get; set; }

        [Display(Name = "回收／處理廠商")]
        public int? VendorId { get; set; }

        [Display(Name = "備註")]
        [StringLength(1000, ErrorMessage = "備註不可超過 1000 字。")]
        public string? Remarks { get; set; }
    }
}
