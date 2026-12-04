using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace GTec.Procurix.Web.Areas.Admin.Models
{
    public class UserListFilterViewModel
    {
        public string? Keyword { get; set; }
        public bool? IsActive { get; set; }
        public string? RoleName { get; set; }
        public string? LoginProvider { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public string? SortField { get; set; }
        public string? SortDirection { get; set; }
    }

    public class UserListItemViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public bool EmailConfirmed { get; set; }
        public bool HasPassword { get; set; }
        public bool IsActive { get; set; }
        public bool HasUserProfile { get; set; }
        public bool IsLockedOut { get; set; }
        public DateTimeOffset? LockoutEnd { get; set; }
        public string? DisplayNameOverride { get; set; }
        public int? EmployeeId { get; set; }
        public string? EmployeeName { get; set; }
        public string? EmployeeEmail { get; set; }
        public string? DepartmentId { get; set; }
        public string? JobTitle { get; set; }
        public IReadOnlyList<string> RoleNames { get; set; } = Array.Empty<string>();
        public IReadOnlyList<string> LoginProviders { get; set; } = Array.Empty<string>();
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public string DisplayName => !string.IsNullOrWhiteSpace(DisplayNameOverride)
            ? DisplayNameOverride!
            : !string.IsNullOrWhiteSpace(EmployeeName)
                ? EmployeeName!
                : Email;

        public string LoginTypeText
        {
            get
            {
                var hasGoogle = LoginProviders.Any(x => string.Equals(x, "Google", StringComparison.OrdinalIgnoreCase));
                if (hasGoogle && HasPassword)
                {
                    return "本機 + GWS";
                }

                if (hasGoogle)
                {
                    return "GWS";
                }

                if (HasPassword)
                {
                    return "本機";
                }

                return "未設定";
            }
        }
    }

    public class UserDetailsViewModel : UserListItemViewModel
    {
        public string? PhoneNumber { get; set; }
        public bool PhoneNumberConfirmed { get; set; }
        public bool TwoFactorEnabled { get; set; }
        public int AccessFailedCount { get; set; }
        public string? PreferredLanguage { get; set; }
        public string? AvatarUrl { get; set; }
        public IReadOnlyList<UserLoginInfoViewModel> ExternalLogins { get; set; } = Array.Empty<UserLoginInfoViewModel>();
    }

    public class UserLoginInfoViewModel
    {
        public string LoginProvider { get; set; } = string.Empty;
        public string ProviderDisplayName { get; set; } = string.Empty;
        public string ProviderKey { get; set; } = string.Empty;
    }


    public class UserRoleOptionViewModel
    {
        public string Name { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string NormalizedName { get; set; } = string.Empty;
        public bool Selected { get; set; }
    }

    public class UserCreateViewModel
    {
        [Required(ErrorMessage = "Email 為必填。")]
        [EmailAddress(ErrorMessage = "Email 格式不正確。")]
        [StringLength(256, ErrorMessage = "Email 不可超過 256 個字元。")]
        [Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "密碼為必填。")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "密碼長度需介於 6 至 100 個字元。")]
        [DataType(DataType.Password)]
        [Display(Name = "密碼")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "確認密碼為必填。")]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "密碼與確認密碼不一致。")]
        [Display(Name = "確認密碼")]
        public string ConfirmPassword { get; set; } = string.Empty;

        [StringLength(100, ErrorMessage = "顯示名稱不可超過 100 個字元。")]
        [Display(Name = "顯示名稱")]
        public string? DisplayNameOverride { get; set; }

        [Display(Name = "對應員工")]
        public int? EmployeeId { get; set; }

        [StringLength(20, ErrorMessage = "偏好語系不可超過 20 個字元。")]
        [Display(Name = "偏好語系")]
        public string? PreferredLanguage { get; set; } = "zh-TW";

        [Display(Name = "Email 已確認")]
        public bool EmailConfirmed { get; set; } = true;

        [Display(Name = "啟用帳號")]
        public bool IsActive { get; set; } = true;

        [Display(Name = "頭像")]
        public IFormFile? AvatarFile { get; set; }

        [Display(Name = "角色")]
        public List<string> RoleNames { get; set; } = new();
    }

    public class UserEditViewModel
    {
        [Required]
        public string Id { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email 為必填。")]
        [EmailAddress(ErrorMessage = "Email 格式不正確。")]
        [StringLength(256, ErrorMessage = "Email 不可超過 256 個字元。")]
        [Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;

        [StringLength(100, ErrorMessage = "顯示名稱不可超過 100 個字元。")]
        [Display(Name = "顯示名稱")]
        public string? DisplayNameOverride { get; set; }

        [Display(Name = "對應員工")]
        public int? EmployeeId { get; set; }

        public string? AvatarUrl { get; set; }

        [Display(Name = "頭像")]
        public IFormFile? AvatarFile { get; set; }

        [StringLength(20, ErrorMessage = "偏好語系不可超過 20 個字元。")]
        [Display(Name = "偏好語系")]
        public string? PreferredLanguage { get; set; }

        [Display(Name = "Email 已確認")]
        public bool EmailConfirmed { get; set; }

        [Display(Name = "啟用帳號")]
        public bool IsActive { get; set; }

        [Display(Name = "角色")]
        public List<string> RoleNames { get; set; } = new();

        public string? UserName { get; set; }
        public bool HasPassword { get; set; }
        public IReadOnlyList<string> LoginProviders { get; set; } = Array.Empty<string>();
    }

    public class UserResetPasswordViewModel
    {
        [Required]
        public string Id { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "新密碼為必填。")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "新密碼長度需介於 6 至 100 個字元。")]
        [DataType(DataType.Password)]
        [Display(Name = "新密碼")]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "確認新密碼為必填。")]
        [DataType(DataType.Password)]
        [Compare(nameof(NewPassword), ErrorMessage = "新密碼與確認新密碼不一致。")]
        [Display(Name = "確認新密碼")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
