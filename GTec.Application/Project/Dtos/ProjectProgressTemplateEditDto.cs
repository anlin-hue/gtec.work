using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    public class ProjectProgressTemplateEditDto
    {
        public int? Id { get; set; }

        [Display(Name = "範本代碼")]
        [Required(ErrorMessage = "請輸入範本代碼。")]
        [StringLength(50, ErrorMessage = "範本代碼不可超過 50 字。")]
        [RegularExpression(@"^[A-Za-z0-9_\-]+$", ErrorMessage = "範本代碼只可輸入英數字、底線或連字號。")]
        public string TemplateCode { get; set; } = string.Empty;

        [Display(Name = "範本名稱")]
        [Required(ErrorMessage = "請輸入範本名稱。")]
        [StringLength(200, ErrorMessage = "範本名稱不可超過 200 字。")]
        public string TemplateName { get; set; } = string.Empty;

        [Display(Name = "範本說明")]
        [StringLength(1000, ErrorMessage = "範本說明不可超過 1000 字。")]
        public string? Description { get; set; }

        [Display(Name = "預設範本")]
        public bool IsDefault { get; set; }

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;

        [Display(Name = "排序")]
        [Range(0, int.MaxValue, ErrorMessage = "排序不可小於 0。")]
        public int SortOrder { get; set; }
    }
}
