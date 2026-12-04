using System.ComponentModel.DataAnnotations;

namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetLoanReturnDto
    {
        [Required]
        [Range(1, int.MaxValue)]
        public int Id { get; set; }

        [Display(Name = "實際歸還日")]
        [Required(ErrorMessage = "請選擇實際歸還日。")]
        [DataType(DataType.Date)]
        public DateTime? ReturnedDate { get; set; }

        [Display(Name = "歸還狀況")]
        [Required(ErrorMessage = "請輸入歸還狀況。")]
        [StringLength(1000, ErrorMessage = "歸還狀況不可超過 1000 字。")]
        public string? ReturnCondition { get; set; }

        [Display(Name = "歸還備註")]
        [StringLength(1000, ErrorMessage = "歸還備註不可超過 1000 字。")]
        public string? ReturnRemarks { get; set; }
    }
}
