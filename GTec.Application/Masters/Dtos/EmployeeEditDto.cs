using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Masters.Dtos
{
    public class EmployeeEditDto
    {
        public int? Id { get; set; }

        [Display(Name = "員工編號")]
        [StringLength(50, ErrorMessage = "員工編號不可超過 50 字。")]
        public string? EmployeeNo { get; set; }

        [Display(Name = "員工姓名")]
        [Required(ErrorMessage = "請輸入員工姓名。")]
        [StringLength(100, ErrorMessage = "員工姓名不可超過 100 字。")]
        public string? DisplayName { get; set; }

        [Display(Name = "Email")]
        [Required(ErrorMessage = "請輸入 Email。")]
        [EmailAddress(ErrorMessage = "Email 格式不正確。")]
        [StringLength(256, ErrorMessage = "Email 不可超過 256 字。")]
        public string? Email { get; set; }

        [Display(Name = "部門")]
        [StringLength(50, ErrorMessage = "部門代號不可超過 50 字。")]
        public string? DepartmentId { get; set; }

        [Display(Name = "職稱")]
        [StringLength(100, ErrorMessage = "職稱不可超過 100 字。")]
        public string? JobTitle { get; set; }

        [Display(Name = "手機 / 分機")]
        [StringLength(50, ErrorMessage = "手機 / 分機不可超過 50 字。")]
        public string? Mobile { get; set; }

        [Display(Name = "Google Workspace User ID")]
        [StringLength(100, ErrorMessage = "Google Workspace User ID 不可超過 100 字。")]
        public string? GwsUserId { get; set; }

        [Display(Name = "Google Workspace 組織路徑")]
        [StringLength(255, ErrorMessage = "Google Workspace 組織路徑不可超過 255 字。")]
        public string? GwsOrgUnitPath { get; set; }

        [Display(Name = "最近同步時間")]
        public DateTime? LastSyncedAt { get; set; }

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;

        public bool IsGoogleWorkspaceSynced => !string.IsNullOrWhiteSpace(GwsUserId) || LastSyncedAt.HasValue;
    }
}
