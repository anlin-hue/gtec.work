using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Masters.Dtos
{
    public class CodeListEditDto
    {
        public int? Id { get; set; }

        [Display(Name = "代碼類型")]
        [Required(ErrorMessage = "請輸入代碼類型。")]
        [StringLength(50, ErrorMessage = "代碼類型不可超過 50 字。")]
        public string? CodeType { get; set; }

        [Display(Name = "代碼群組")]
        [StringLength(50, ErrorMessage = "代碼群組不可超過 50 字。")]
        public string? CodeGroup { get; set; }

        [Display(Name = "代碼")]
        [Required(ErrorMessage = "請輸入代碼。")]
        [StringLength(50, ErrorMessage = "代碼不可超過 50 字。")]
        public string? Code { get; set; }

        [Display(Name = "名稱")]
        [Required(ErrorMessage = "請輸入名稱。")]
        [StringLength(100, ErrorMessage = "名稱不可超過 100 字。")]
        public string? Name { get; set; }

        [Display(Name = "說明")]
        [StringLength(255, ErrorMessage = "說明不可超過 255 字。")]
        public string? Description { get; set; }

        [Display(Name = "排序")]
        [Range(0, int.MaxValue, ErrorMessage = "排序不可小於 0。")]
        public int SortOrder { get; set; } = 0;

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;
    }
}
