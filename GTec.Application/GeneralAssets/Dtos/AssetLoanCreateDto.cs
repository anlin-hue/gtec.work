using System.ComponentModel.DataAnnotations;

namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetLoanCreateDto
    {
        [Required]
        [Range(1, int.MaxValue)]
        public int AssetId { get; set; }

        [Display(Name = "借用人")]
        [Required(ErrorMessage = "請選擇借用人。")]
        [Range(1, int.MaxValue, ErrorMessage = "請選擇借用人。")]
        public int? BorrowerEmployeeId { get; set; }

        [Display(Name = "借出日期")]
        [Required(ErrorMessage = "請選擇借出日期。")]
        [DataType(DataType.Date)]
        public DateTime? LoanDate { get; set; }

        [Display(Name = "預計歸還日")]
        [Required(ErrorMessage = "請選擇預計歸還日。")]
        [DataType(DataType.Date)]
        public DateTime? ExpectedReturnDate { get; set; }

        [Display(Name = "借用用途")]
        [Required(ErrorMessage = "請輸入借用用途。")]
        [StringLength(1000, ErrorMessage = "借用用途不可超過 1000 字。")]
        public string? Purpose { get; set; }

        [Display(Name = "借出備註")]
        [StringLength(1000, ErrorMessage = "借出備註不可超過 1000 字。")]
        public string? LoanRemarks { get; set; }
    }
}
