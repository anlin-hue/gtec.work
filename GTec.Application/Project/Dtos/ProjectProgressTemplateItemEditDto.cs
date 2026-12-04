using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    public class ProjectProgressTemplateItemEditDto
    {
        public int? Id { get; set; }

        [Display(Name = "範本")]
        [Required(ErrorMessage = "缺少範本資料。")]
        [Range(1, int.MaxValue, ErrorMessage = "缺少範本資料。")]
        public int TemplateId { get; set; }

        [Display(Name = "進度類型")]
        [Required(ErrorMessage = "請選擇進度類型。")]
        [StringLength(50, ErrorMessage = "進度類型代碼不可超過 50 字。")]
        public string? ProgressTypeCode { get; set; }

        [Display(Name = "進度項目")]
        [Required(ErrorMessage = "請輸入進度項目。")]
        [StringLength(200, ErrorMessage = "進度項目不可超過 200 字。")]
        public string Title { get; set; } = string.Empty;

        [Display(Name = "項目說明")]
        [StringLength(1000, ErrorMessage = "項目說明不可超過 1000 字。")]
        public string? Description { get; set; }

        [Display(Name = "權重 %")]
        [Range(0, 100, ErrorMessage = "權重必須介於 0 到 100。")]
        public decimal WeightPercent { get; set; }

        [Display(Name = "排序")]
        [Range(0, int.MaxValue, ErrorMessage = "排序不可小於 0。")]
        public int SortOrder { get; set; }

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;
    }
}
