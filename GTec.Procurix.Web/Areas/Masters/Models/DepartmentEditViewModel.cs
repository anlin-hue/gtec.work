using System.ComponentModel.DataAnnotations;

namespace GTec.Procurix.Web.Areas.Masters.Models
{
    public class DepartmentEditViewModel
    {
        public int? Id { get; set; }

        [Display(Name = "公司 ID")]
        [Required(ErrorMessage = "請輸入公司 ID。")]
        [Range(1, int.MaxValue, ErrorMessage = "公司 ID 必須大於 0。")]
        public int CompanyId { get; set; } = 1;

        public string? CompanyDisplayName { get; set; }

        [Display(Name = "部門代碼")]
        [Required(ErrorMessage = "請輸入部門代碼。")]
        [StringLength(20, ErrorMessage = "部門代碼不可超過 20 字。")]
        public string? DepartmentCode { get; set; }

        [Display(Name = "部門名稱")]
        [Required(ErrorMessage = "請輸入部門名稱。")]
        [StringLength(100, ErrorMessage = "部門名稱不可超過 100 字。")]
        public string? DepartmentName { get; set; }

        [Display(Name = "英文名稱")]
        [StringLength(150, ErrorMessage = "英文名稱不可超過 150 字。")]
        public string? DepartmentNameEn { get; set; }

        [Display(Name = "上層部門 ID")]
        public int? ParentDepartmentId { get; set; }

        public string? ParentDepartmentDisplayName { get; set; }

        [Display(Name = "主管員工 ID")]
        public long? ManagerEmployeeId { get; set; }

        public string? ManagerEmployeeDisplayName { get; set; }

        [Display(Name = "成本中心")]
        [StringLength(50, ErrorMessage = "成本中心不可超過 50 字。")]
        public string? CostCenterCode { get; set; }

        [Display(Name = "電話")]
        [StringLength(50, ErrorMessage = "電話不可超過 50 字。")]
        public string? Phone { get; set; }

        [Display(Name = "Email")]
        [EmailAddress(ErrorMessage = "Email 格式不正確。")]
        [StringLength(100, ErrorMessage = "Email 不可超過 100 字。")]
        public string? Email { get; set; }

        [Display(Name = "備註")]
        [StringLength(500, ErrorMessage = "備註不可超過 500 字。")]
        public string? Description { get; set; }

        [Display(Name = "排序")]
        [Range(0, int.MaxValue, ErrorMessage = "排序不可小於 0。")]
        public int SortOrder { get; set; }

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;
    }
}
