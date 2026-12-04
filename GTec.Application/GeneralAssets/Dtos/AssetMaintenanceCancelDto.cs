using System.ComponentModel.DataAnnotations;

namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetMaintenanceCancelDto
    {
        [Required]
        [Range(1, int.MaxValue)]
        public int Id { get; set; }

        [Display(Name = "取消日期")]
        [Required(ErrorMessage = "請選擇取消日期。")]
        [DataType(DataType.Date)]
        public DateTime? CancelledDate { get; set; }

        [Display(Name = "取消原因")]
        [Required(ErrorMessage = "請輸入取消原因。")]
        [StringLength(1000, ErrorMessage = "取消原因不可超過 1000 字。")]
        public string? CancelReason { get; set; }
    }
}
