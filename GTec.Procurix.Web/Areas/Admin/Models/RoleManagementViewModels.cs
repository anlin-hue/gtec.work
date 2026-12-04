using System.ComponentModel.DataAnnotations;

namespace GTec.Procurix.Web.Areas.Admin.Models
{
    public class RoleListFilterViewModel
    {
        public string? Keyword { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public string? SortField { get; set; }
        public string? SortDirection { get; set; }
    }

    public class RoleListItemViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string NormalizedName { get; set; } = string.Empty;
        public string? ConcurrencyStamp { get; set; }
        public int UserCount { get; set; }
    }

    public class RoleCreateViewModel
    {
        [Required(ErrorMessage = "角色代碼為必填。")]
        [StringLength(256, ErrorMessage = "角色代碼長度不可超過 256 個字元。")]
        [RegularExpression(@"^[A-Za-z][A-Za-z0-9_.-]*$", ErrorMessage = "角色代碼僅可使用英文字母、數字、底線、連字號與句點，且必須以英文字母開頭。")]
        [Display(Name = "角色代碼")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "顯示名稱為必填。")]
        [StringLength(100, ErrorMessage = "顯示名稱長度不可超過 100 個字元。")]
        [Display(Name = "顯示名稱")]
        public string DisplayName { get; set; } = string.Empty;

        [StringLength(500, ErrorMessage = "角色說明長度不可超過 500 個字元。")]
        [Display(Name = "角色說明")]
        public string? Description { get; set; }
    }

    public class RoleEditViewModel
    {
        public string Id { get; set; } = string.Empty;

        [Required(ErrorMessage = "角色代碼為必填。")]
        [StringLength(256, ErrorMessage = "角色代碼長度不可超過 256 個字元。")]
        [RegularExpression(@"^[A-Za-z][A-Za-z0-9_.-]*$", ErrorMessage = "角色代碼僅可使用英文字母、數字、底線、連字號與句點，且必須以英文字母開頭。")]
        [Display(Name = "角色代碼")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "顯示名稱為必填。")]
        [StringLength(100, ErrorMessage = "顯示名稱長度不可超過 100 個字元。")]
        [Display(Name = "顯示名稱")]
        public string DisplayName { get; set; } = string.Empty;

        [StringLength(500, ErrorMessage = "角色說明長度不可超過 500 個字元。")]
        [Display(Name = "角色說明")]
        public string? Description { get; set; }

        public string? CurrentName { get; set; }
        public string? NormalizedName { get; set; }
        public int UserCount { get; set; }
    }

    public class RoleDetailsViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string NormalizedName { get; set; } = string.Empty;
        public string? ConcurrencyStamp { get; set; }
        public int UserCount { get; set; }
        public List<RoleUserItemViewModel> Users { get; set; } = new();
    }

    public class RoleDeleteViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string NormalizedName { get; set; } = string.Empty;
        public int UserCount { get; set; }
        public bool CanDelete => UserCount == 0;
    }

    public class RoleUserItemViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string? EmployeeName { get; set; }
        public string? DepartmentId { get; set; }
        public bool IsActive { get; set; }
    }
}
