using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Masters.Dtos
{
    public class CompanyEditDto
    {
        public int? Id { get; set; }

        [Display(Name = "公司代碼")]
        [Required(ErrorMessage = "請輸入公司代碼。")]
        [StringLength(20, ErrorMessage = "公司代碼不可超過 20 字。")]
        public string? CompanyCode { get; set; }

        [Display(Name = "公司中文名稱")]
        [Required(ErrorMessage = "請輸入公司中文名稱。")]
        [StringLength(100, ErrorMessage = "公司中文名稱不可超過 100 字。")]
        public string? CompanyName { get; set; }

        [Display(Name = "公司英文名稱")]
        [StringLength(150, ErrorMessage = "公司英文名稱不可超過 150 字。")]
        public string? CompanyNameEn { get; set; }

        [Display(Name = "統一編號")]
        [StringLength(20, ErrorMessage = "統一編號不可超過 20 字。")]
        public string? TaxId { get; set; }

        [Display(Name = "電話")]
        [StringLength(50, ErrorMessage = "電話不可超過 50 字。")]
        public string? Phone { get; set; }

        [Display(Name = "傳真")]
        [StringLength(50, ErrorMessage = "傳真不可超過 50 字。")]
        public string? Fax { get; set; }

        [Display(Name = "Email")]
        [EmailAddress(ErrorMessage = "Email 格式不正確。")]
        [StringLength(100, ErrorMessage = "Email 不可超過 100 字。")]
        public string? Email { get; set; }

        [Display(Name = "網站")]
        [StringLength(200, ErrorMessage = "網站不可超過 200 字。")]
        public string? Website { get; set; }

        [Display(Name = "地址")]
        [StringLength(300, ErrorMessage = "地址不可超過 300 字。")]
        public string? Address { get; set; }

        [Display(Name = "排序")]
        [Range(0, int.MaxValue, ErrorMessage = "排序不可小於 0。")]
        public int SortOrder { get; set; } = 0;

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;
    }
}
