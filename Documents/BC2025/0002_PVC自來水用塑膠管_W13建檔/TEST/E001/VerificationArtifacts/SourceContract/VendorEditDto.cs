using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Masters.Dtos
{
    public class VendorEditDto
    {
        public int? Id { get; set; }

        [Display(Name = "廠商代碼")]
        [StringLength(50, ErrorMessage = "廠商代碼不可超過 50 字。")]
        public string? VendorCode { get; set; }

        [Display(Name = "廠商名稱")]
        [Required(ErrorMessage = "請輸入廠商名稱。")]
        [StringLength(200, ErrorMessage = "廠商名稱不可超過 200 字。")]
        public string? VendorName { get; set; }
        [Display(Name = "簡稱")]
        [Required(ErrorMessage = "請輸入廠商簡稱。")]
        [StringLength(100, ErrorMessage = "簡稱不可超過 100 字。")]
        public string? ShortName { get; set; }


        [Display(Name = "英文名稱")]
        [StringLength(200, ErrorMessage = "英文名稱不可超過 200 字。")]
        public string? VendorNameEn { get; set; }

        [Display(Name = "統一編號")]
        [StringLength(20, ErrorMessage = "統一編號不可超過 20 字。")]
        public string? TaxIdNumber { get; set; }

        [Display(Name = "分公司")]
        [StringLength(100, ErrorMessage = "分公司不可超過 100 字。")]
        public string? BranchName { get; set; }

        [Display(Name = "電話")]
        [StringLength(50, ErrorMessage = "電話不可超過 50 字。")]
        public string? Phone { get; set; }

        [Display(Name = "傳真")]
        [StringLength(50, ErrorMessage = "傳真不可超過 50 字。")]
        public string? Fax { get; set; }

        [Display(Name = "電子郵件")]
        [EmailAddress(ErrorMessage = "電子郵件格式不正確。")]
        [StringLength(100, ErrorMessage = "電子郵件不可超過 100 字。")]
        public string? Email { get; set; }

        [Display(Name = "網站")]
        [StringLength(200, ErrorMessage = "網站不可超過 200 字。")]
        public string? Website { get; set; }

        [Display(Name = "郵遞區號")]
        [StringLength(20, ErrorMessage = "郵遞區號不可超過 20 字。")]
        public string? PostalCode { get; set; }

        [Display(Name = "通訊地址")]
        [StringLength(300, ErrorMessage = "通訊地址不可超過 300 字。")]
        public string? Address { get; set; }

        [Display(Name = "備註")]
        [StringLength(500, ErrorMessage = "備註不可超過 500 字。")]
        public string? Description { get; set; }

        [Display(Name = "排序")]
        [Range(0, int.MaxValue, ErrorMessage = "排序不可小於 0。")]
        public int SortOrder { get; set; } = 0;

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;

        [Display(Name = "廠商類別")]
        public List<int> SelectedCategoryIds { get; set; } = new();

        public IReadOnlyList<CodeOptionDto> CategoryOptions { get; set; } = Array.Empty<CodeOptionDto>();
    }
}
