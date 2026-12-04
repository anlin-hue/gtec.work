using System.ComponentModel.DataAnnotations;

namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetMaintenanceCompleteDto
    {
        [Required]
        [Range(1, int.MaxValue)]
        public int Id { get; set; }

        [Display(Name = "完成日期")]
        [Required(ErrorMessage = "請選擇完成日期。")]
        [DataType(DataType.Date)]
        public DateTime? CompletedDate { get; set; }

        [Display(Name = "維修內容")]
        [Required(ErrorMessage = "請輸入維修內容。")]
        [StringLength(2000, ErrorMessage = "維修內容不可超過 2000 字。")]
        public string? RepairDescription { get; set; }

        [Display(Name = "處理結果")]
        [Required(ErrorMessage = "請輸入處理結果。")]
        [StringLength(1000, ErrorMessage = "處理結果不可超過 1000 字。")]
        public string? CompletionResult { get; set; }

        [Display(Name = "實際費用")]
        [Range(0, 999999999999.99, ErrorMessage = "實際費用不可小於 0。")]
        public decimal? ActualCost { get; set; }

        [Display(Name = "完成備註")]
        [StringLength(1000, ErrorMessage = "完成備註不可超過 1000 字。")]
        public string? CompleteRemarks { get; set; }
    }
}
