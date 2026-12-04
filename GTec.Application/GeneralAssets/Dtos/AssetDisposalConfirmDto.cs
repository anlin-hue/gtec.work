using System.ComponentModel.DataAnnotations;

namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetDisposalConfirmDto
    {
        [Required]
        [Range(1, int.MaxValue)]
        public int Id { get; set; }

        [Display(Name = "報廢日期")]
        [Required(ErrorMessage = "請選擇報廢日期。")]
        [DataType(DataType.Date)]
        public DateTime? DisposalDate { get; set; }

        [Display(Name = "確認備註")]
        [StringLength(1000, ErrorMessage = "確認備註不可超過 1000 字。")]
        public string? ConfirmationRemarks { get; set; }
    }
}
