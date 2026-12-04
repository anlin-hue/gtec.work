using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace GTec.Procurix.Web.Areas.Pwa.Models;

public sealed class PwaProfileViewModel
{
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? EmployeeDisplayName { get; set; }
    public string? AvatarUrl { get; set; }
    public IReadOnlyList<string> RoleNames { get; set; } = Array.Empty<string>();
    public IReadOnlyList<PwaPermissionDisplayItem> EffectivePermissions { get; set; } = Array.Empty<PwaPermissionDisplayItem>();
    public bool HasSystemAdministratorOverride { get; set; }

    public int EffectivePermissionCount => EffectivePermissions.Count;

    public IReadOnlyList<PwaPermissionGroupDisplayItem> PermissionGroups => EffectivePermissions
        .GroupBy(x => string.IsNullOrWhiteSpace(x.ModuleCode) ? "Other" : x.ModuleCode, StringComparer.OrdinalIgnoreCase)
        .OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
        .Select(x =>
        {
            var presentation = GetPermissionModulePresentation(x.Key);
            return new PwaPermissionGroupDisplayItem
            {
                ModuleCode = x.Key,
                DisplayNameZh = presentation.DisplayNameZh,
                DisplayNameEn = presentation.DisplayNameEn,
                IconClass = presentation.IconClass,
                Permissions = x.OrderBy(y => y.PermissionCode, StringComparer.OrdinalIgnoreCase).ToArray()
            };
        })
        .ToArray();

    [Required(ErrorMessage = "請輸入顯示名稱。")]
    [StringLength(100, ErrorMessage = "顯示名稱不可超過 100 個字元。")]
    [Display(Name = "顯示名稱")]
    public string DisplayName { get; set; } = string.Empty;

    [Phone(ErrorMessage = "電話號碼格式不正確。")]
    [Display(Name = "電話號碼")]
    public string? PhoneNumber { get; set; }

    [StringLength(20)]
    [Display(Name = "偏好語言")]
    public string PreferredLanguage { get; set; } = "zh-TW";

    public IFormFile? CameraAvatarFile { get; set; }
    public IFormFile? GalleryAvatarFile { get; set; }
    private static (string DisplayNameZh, string DisplayNameEn, string IconClass) GetPermissionModulePresentation(string moduleCode)
    {
        return moduleCode?.Trim() switch
        {
            "Admin" => ("系統管理", "Admin", "ki-setting-3"),
            "Documents" => ("公司文件中心", "Documents", "ki-files"),
            "GeneralAssets" => ("資產管理", "General Assets", "ki-devices"),
            "Iso" => ("ISO 文件管理", "ISO Documents", "ki-document"),
            "Masters" => ("主檔管理", "Masters", "ki-category"),
            "OperationManuals" => ("操作文件", "Operation Manuals", "ki-book-open"),
            "Portal" => ("入口網站", "Portal", "ki-home-2"),
            "Project" => ("專案管理", "Project", "ki-briefcase"),
            "Product" => ("品項管理", "Product", "ki-package"),
            "Procurement" => ("請採購管理", "Procurement", "ki-note-2"),
            "Home" => ("首頁管理", "Home", "ki-home-2"),
            "Other" => ("其他權限", "Other", "ki-category"),
            _ => (moduleCode ?? "其他權限", moduleCode ?? "Other", "ki-category")
        };
    }
}

public sealed class PwaPermissionGroupDisplayItem
{
    public string ModuleCode { get; set; } = string.Empty;
    public string DisplayNameZh { get; set; } = string.Empty;
    public string DisplayNameEn { get; set; } = string.Empty;
    public string IconClass { get; set; } = "ki-category";
    public IReadOnlyList<PwaPermissionDisplayItem> Permissions { get; set; } = Array.Empty<PwaPermissionDisplayItem>();
}

public sealed class PwaPermissionDisplayItem
{
    public string ModuleCode { get; set; } = string.Empty;
    public string PermissionCode { get; set; } = string.Empty;
    public string PermissionName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

}
