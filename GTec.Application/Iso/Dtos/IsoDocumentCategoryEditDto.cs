using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Iso.Dtos
{
    public class IsoDocumentCategoryEditDto
    {
        public int? Id { get; set; }

        [Display(Name = "上層分類")]
        public int? ParentCategoryId { get; set; }

        [Display(Name = "分類代碼")]
        [Required(ErrorMessage = "請輸入分類代碼。")]
        [StringLength(30, ErrorMessage = "分類代碼不可超過 30 字。")]
        public string? CategoryCode { get; set; }

        [Display(Name = "分類名稱")]
        [Required(ErrorMessage = "請輸入分類名稱。")]
        [StringLength(100, ErrorMessage = "分類名稱不可超過 100 字。")]
        public string? CategoryName { get; set; }

        [Display(Name = "英文名稱")]
        [StringLength(150, ErrorMessage = "英文名稱不可超過 150 字。")]
        public string? CategoryNameEn { get; set; }

        [Display(Name = "分類階層")]
        [Range(1, 9, ErrorMessage = "分類階層必須介於 1 到 9。")]
        public int CategoryLevel { get; set; } = 1;

        [Display(Name = "說明")]
        [StringLength(500, ErrorMessage = "說明不可超過 500 字。")]
        public string? Description { get; set; }

        [Display(Name = "排序")]
        [Range(0, 999999, ErrorMessage = "排序必須介於 0 到 999999。")]
        public int SortOrder { get; set; }

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;
    }
}
