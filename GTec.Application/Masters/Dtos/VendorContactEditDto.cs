using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Masters.Dtos
{
    public class VendorContactEditDto
    {
        public int? Id { get; set; }

        [Required(ErrorMessage = "缺少廠商主檔識別碼。")]
        public int VendorId { get; set; }

        public string? VendorName { get; set; }

        [Display(Name = "姓名")]
        [Required(ErrorMessage = "請輸入聯絡人姓名。")]
        [StringLength(100, ErrorMessage = "姓名不可超過 100 字。")]
        public string? ContactName { get; set; }

        [Display(Name = "英文姓名")]
        [StringLength(100, ErrorMessage = "英文姓名不可超過 100 字。")]
        public string? ContactNameEn { get; set; }

        [Display(Name = "部門")]
        [StringLength(100, ErrorMessage = "部門不可超過 100 字。")]
        public string? DepartmentName { get; set; }

        [Display(Name = "職稱")]
        [StringLength(100, ErrorMessage = "職稱不可超過 100 字。")]
        public string? JobTitle { get; set; }

        [Display(Name = "窗口")]
        [StringLength(100, ErrorMessage = "窗口不可超過 100 字。")]
        public string? RoleName { get; set; }

        [Display(Name = "電話")]
        [StringLength(50, ErrorMessage = "電話不可超過 50 字。")]
        public string? Phone { get; set; }

        [Display(Name = "分機")]
        [StringLength(20, ErrorMessage = "分機不可超過 20 字。")]
        public string? PhoneExtension { get; set; }

        [Display(Name = "手機")]
        [StringLength(50, ErrorMessage = "手機不可超過 50 字。")]
        public string? Mobile { get; set; }

        [Display(Name = "傳真")]
        [StringLength(50, ErrorMessage = "傳真不可超過 50 字。")]
        public string? Fax { get; set; }

        [Display(Name = "電子郵件")]
        [EmailAddress(ErrorMessage = "電子郵件格式不正確。")]
        [StringLength(100, ErrorMessage = "電子郵件不可超過 100 字。")]
        public string? Email { get; set; }

        [Display(Name = "主要聯絡人")]
        public bool IsPrimary { get; set; }

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;

        [Display(Name = "備註")]
        [StringLength(500, ErrorMessage = "備註不可超過 500 字。")]
        public string? Remark { get; set; }

        [Display(Name = "排序")]
        [Range(0, int.MaxValue, ErrorMessage = "排序不可小於 0。")]
        public int SortOrder { get; set; }
    }
}
