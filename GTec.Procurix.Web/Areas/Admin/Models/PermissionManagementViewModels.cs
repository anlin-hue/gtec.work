using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace GTec.Procurix.Web.Areas.Admin.Models
{
    public class PermissionListFilterViewModel
    {
        public string? Keyword { get; set; }
        public string? ModuleCode { get; set; }
        public bool? IsActive { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public string? SortField { get; set; }
        public string? SortDirection { get; set; }
    }

    public class PermissionListItemViewModel
    {
        public int Id { get; set; }
        public string ModuleCode { get; set; } = string.Empty;
        public string PermissionCode { get; set; } = string.Empty;
        public string PermissionName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsSystemPermission { get; set; }
        public bool IsActive { get; set; }
        public int RoleCount { get; set; }
    }

    public class PermissionEditViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "模組代碼為必填。")]
        [StringLength(50, ErrorMessage = "模組代碼長度不可超過 50 個字元。")]
        [RegularExpression(@"^[A-Za-z][A-Za-z0-9_.-]*$", ErrorMessage = "模組代碼僅可使用英文字母、數字、底線、連字號與句點，且必須以英文字母開頭。")]
        [Display(Name = "模組代碼")]
        public string ModuleCode { get; set; } = string.Empty;

        [Required(ErrorMessage = "權限代碼為必填。")]
        [StringLength(100, ErrorMessage = "權限代碼長度不可超過 100 個字元。")]
        [RegularExpression(@"^[A-Za-z][A-Za-z0-9_.-]*$", ErrorMessage = "權限代碼僅可使用英文字母、數字、底線、連字號與句點，且必須以英文字母開頭。")]
        [Display(Name = "權限代碼")]
        public string PermissionCode { get; set; } = string.Empty;

        [Required(ErrorMessage = "權限名稱為必填。")]
        [StringLength(100, ErrorMessage = "權限名稱長度不可超過 100 個字元。")]
        [Display(Name = "權限名稱")]
        public string PermissionName { get; set; } = string.Empty;

        [StringLength(500, ErrorMessage = "說明長度不可超過 500 個字元。")]
        [Display(Name = "說明")]
        public string? Description { get; set; }

        [Range(0, 9999, ErrorMessage = "排序必須介於 0 到 9999。")]
        [Display(Name = "排序")]
        public int SortOrder { get; set; }

        [Display(Name = "系統權限")]
        public bool IsSystemPermission { get; set; }

        [Display(Name = "啟用")]
        public bool IsActive { get; set; } = true;

        public int RoleCount { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class PermissionDetailsViewModel : PermissionEditViewModel
    {
        public List<PermissionRoleItemViewModel> Roles { get; set; } = new();
    }

    public class PermissionRoleItemViewModel
    {
        public string RoleId { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
        public string RoleDisplayName { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class PermissionDeleteViewModel
    {
        public int Id { get; set; }
        public string ModuleCode { get; set; } = string.Empty;
        public string PermissionCode { get; set; } = string.Empty;
        public string PermissionName { get; set; } = string.Empty;
        public bool IsSystemPermission { get; set; }
        public int RoleCount { get; set; }
        public bool CanDelete => !IsSystemPermission && RoleCount == 0;
    }

    public class RolePermissionEditViewModel
    {
        public string RoleId { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
        public string RoleDisplayName { get; set; } = string.Empty;
        public string? RoleDescription { get; set; }
        public List<int> SelectedPermissionIds { get; set; } = new();
        public List<RolePermissionModuleViewModel> Modules { get; set; } = new();
    }

    public class RolePermissionModuleViewModel
    {
        public string ModuleCode { get; set; } = string.Empty;
        public List<RolePermissionItemViewModel> Permissions { get; set; } = new();
    }

    public class RolePermissionItemViewModel
    {
        public int Id { get; set; }
        public string PermissionCode { get; set; } = string.Empty;
        public string PermissionName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsActive { get; set; }
        public bool IsSelected { get; set; }
    }
}
