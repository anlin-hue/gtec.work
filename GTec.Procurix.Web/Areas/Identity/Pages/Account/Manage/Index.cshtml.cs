#nullable disable

using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Domain.Identity;
using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Identity.Pages.Account.Manage
{
    public class IndexModel : PageModel
    {
        private readonly UserManager<User> _userManager;
        private readonly SignInManager<User> _signInManager;
        private readonly ApplicationDbContext _db;
        private readonly IFileStorageAppService _fileStorage;

        private const long MaxAvatarBytes = 5L * 1024L * 1024L;
        private static readonly HashSet<string> AllowedAvatarContentTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "image/jpeg",
            "image/png",
            "image/webp"
        };
        private const string InternalAvatarPrefix = "users/avatars/";

        public IndexModel(
            UserManager<User> userManager,
            SignInManager<User> signInManager,
            ApplicationDbContext db,
            IFileStorageAppService fileStorage)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _db = db;
            _fileStorage = fileStorage;
        }

        public string Username { get; set; }
        public string Email { get; set; }
        public string EmployeeDisplayName { get; set; }
        public IReadOnlyList<string> RoleNames { get; set; } = Array.Empty<string>();
        public IReadOnlyList<PermissionDisplayItem> EffectivePermissions { get; set; } = Array.Empty<PermissionDisplayItem>();
        public bool HasSystemAdministratorOverride { get; set; }
        public string AvatarUrl { get; set; }
        public bool HasInternalAvatar { get; set; }

        public IReadOnlyList<PermissionGroupDisplayItem> PermissionGroups => EffectivePermissions
            .GroupBy(x => string.IsNullOrWhiteSpace(x.ModuleCode) ? "Other" : x.ModuleCode, StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Select(x =>
            {
                var presentation = GetPermissionModulePresentation(x.Key);
                return new PermissionGroupDisplayItem
                {
                    ModuleCode = x.Key,
                    DisplayNameZh = presentation.DisplayNameZh,
                    DisplayNameEn = presentation.DisplayNameEn,
                    IconClass = presentation.IconClass,
                    Permissions = x.OrderBy(y => y.PermissionCode, StringComparer.OrdinalIgnoreCase).ToArray()
                };
            })
            .ToArray();

        [TempData]
        public string StatusMessage { get; set; } = string.Empty;

        [BindProperty]
        public InputModel Input { get; set; }

        [BindProperty]
        public IFormFile AvatarFile { get; set; }

        public sealed class PermissionGroupDisplayItem
        {
            public string ModuleCode { get; set; } = string.Empty;
            public string DisplayNameZh { get; set; } = string.Empty;
            public string DisplayNameEn { get; set; } = string.Empty;
            public string IconClass { get; set; } = "ki-category";
            public IReadOnlyList<PermissionDisplayItem> Permissions { get; set; } = Array.Empty<PermissionDisplayItem>();
        }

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

        public sealed class PermissionDisplayItem
        {
            public string ModuleCode { get; set; } = string.Empty;
            public string PermissionCode { get; set; } = string.Empty;
            public string PermissionName { get; set; } = string.Empty;
            public string Description { get; set; } = string.Empty;
        }

        public class InputModel
        {
            [Required(ErrorMessage = "請輸入顯示名稱。")]
            [StringLength(100, ErrorMessage = "顯示名稱不可超過 100 個字元。")]
            [Display(Name = "顯示名稱")]
            public string DisplayName { get; set; }

            [Phone(ErrorMessage = "電話號碼格式不正確。")]
            [Display(Name = "電話號碼")]
            public string PhoneNumber { get; set; }

            [StringLength(20)]
            [Display(Name = "偏好語言")]
            public string PreferredLanguage { get; set; }
        }

        private async Task<UserProfile> GetOrCreateProfileAsync(User user)
        {
            var profile = await _db.UserProfiles
                .Include(x => x.Employee)
                .FirstOrDefaultAsync(x => x.UserId == user.Id);

            if (profile != null)
            {
                return profile;
            }

            profile = new UserProfile
            {
                UserId = user.Id,
                DisplayNameOverride = user.Email ?? user.UserName,
                PreferredLanguage = "zh-TW",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            _db.UserProfiles.Add(profile);
            await _db.SaveChangesAsync();
            return profile;
        }

        private async Task LoadAsync(User user)
        {
            var profile = await GetOrCreateProfileAsync(user);

            Username = await _userManager.GetUserNameAsync(user);
            Email = await _userManager.GetEmailAsync(user);
            EmployeeDisplayName = profile.Employee?.DisplayName;
            AvatarUrl = profile.AvatarUrl;
            HasInternalAvatar = IsInternalAvatar(profile.AvatarUrl);

            var roles = await _userManager.GetRolesAsync(user);
            RoleNames = roles
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            HasSystemAdministratorOverride = roles.Any(x =>
                string.Equals(x, "SYSTEM_ADMINISTRATOR", StringComparison.OrdinalIgnoreCase));

            if (HasSystemAdministratorOverride)
            {
                EffectivePermissions = await _db.Permissions
                    .AsNoTracking()
                    .Where(x => x.IsActive)
                    .OrderBy(x => x.ModuleCode)
                    .ThenBy(x => x.SortOrder)
                    .ThenBy(x => x.PermissionCode)
                    .Select(x => new PermissionDisplayItem
                    {
                        ModuleCode = x.ModuleCode,
                        PermissionCode = x.PermissionCode,
                        PermissionName = x.PermissionName,
                        Description = x.Description ?? string.Empty
                    })
                    .ToListAsync();
            }
            else
            {
                var roleIds = await _db.Roles
                    .AsNoTracking()
                    .Where(x => x.Name != null && roles.Contains(x.Name))
                    .Select(x => x.Id)
                    .ToListAsync();

                EffectivePermissions = await _db.RolePermissions
                    .AsNoTracking()
                    .Where(x => roleIds.Contains(x.RoleId) && x.Permission.IsActive)
                    .Select(x => new PermissionDisplayItem
                    {
                        ModuleCode = x.Permission.ModuleCode,
                        PermissionCode = x.Permission.PermissionCode,
                        PermissionName = x.Permission.PermissionName,
                        Description = x.Permission.Description ?? string.Empty
                    })
                    .Distinct()
                    .OrderBy(x => x.ModuleCode)
                    .ThenBy(x => x.PermissionCode)
                    .ToListAsync();
            }

            Input = new InputModel
            {
                DisplayName = !string.IsNullOrWhiteSpace(profile.DisplayNameOverride)
                    ? profile.DisplayNameOverride
                    : (profile.Employee?.DisplayName ?? Email ?? Username),
                PhoneNumber = await _userManager.GetPhoneNumberAsync(user),
                PreferredLanguage = string.IsNullOrWhiteSpace(profile.PreferredLanguage)
                    ? "zh-TW"
                    : profile.PreferredLanguage
            };
        }

        private static bool IsInternalAvatar(string avatarUrl)
        {
            return !string.IsNullOrWhiteSpace(avatarUrl) &&
                   avatarUrl.StartsWith(InternalAvatarPrefix, StringComparison.OrdinalIgnoreCase);
        }

        private async Task ValidateAndSaveAvatarAsync(User user, UserProfile profile)
        {
            if (AvatarFile == null || AvatarFile.Length == 0)
            {
                return;
            }

            if (AvatarFile.Length > MaxAvatarBytes)
            {
                ModelState.AddModelError(nameof(AvatarFile), "頭像檔案不可超過 5 MB。");
                return;
            }

            var extension = Path.GetExtension(AvatarFile.FileName).ToLowerInvariant();
            var allowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                ".jpg", ".jpeg", ".png", ".webp"
            };

            if (!allowedExtensions.Contains(extension) || !AllowedAvatarContentTypes.Contains(AvatarFile.ContentType))
            {
                ModelState.AddModelError(nameof(AvatarFile), "頭像只支援 JPG、PNG、WEBP 圖片。");
                return;
            }

            var previousAvatarUrl = profile.AvatarUrl;

            await using var stream = AvatarFile.OpenReadStream();
            var uploaded = await _fileStorage.UploadAsync(new FileUploadRequestDto
            {
                Content = stream,
                OriginalFileName = AvatarFile.FileName,
                DisplayName = "使用者頭像",
                ContentType = AvatarFile.ContentType,
                FileSizeBytes = AvatarFile.Length,
                Prefix = "users/avatars",
                ModuleCode = "USER_PROFILE",
                ReferenceType = "UserProfile",
                ReferenceId = user.Id,
                FileCategory = "AVATAR",
                Description = "使用者頭像",
                AccessScope = "PRIVATE",
                IsPublic = false,
                IsDownloadable = false,
                UserId = user.Id
            });

            profile.AvatarUrl = uploaded.ObjectName;
            profile.UpdatedAt = DateTime.UtcNow;

            try
            {
                await _db.SaveChangesAsync();
            }
            catch
            {
                try
                {
                    await _fileStorage.DeleteAsync(uploaded.ObjectName, user.Id);
                }
                catch
                {
                }

                throw;
            }

            if (IsInternalAvatar(previousAvatarUrl) &&
                !string.Equals(previousAvatarUrl, uploaded.ObjectName, StringComparison.Ordinal))
            {
                try
                {
                    await _fileStorage.DeleteAsync(previousAvatarUrl, user.Id);
                }
                catch
                {
                    // 新頭像已完成更新，舊檔清理失敗不阻斷個人資料儲存。
                }
            }
        }

        public async Task<IActionResult> OnGetAvatarAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound();
            }

            var avatarUrl = await _db.UserProfiles
                .AsNoTracking()
                .Where(x => x.UserId == user.Id)
                .Select(x => x.AvatarUrl)
                .FirstOrDefaultAsync();

            if (string.IsNullOrWhiteSpace(avatarUrl))
            {
                return NotFound();
            }

            if (Uri.TryCreate(avatarUrl, UriKind.Absolute, out var externalUri) &&
                (externalUri.Scheme == Uri.UriSchemeHttp || externalUri.Scheme == Uri.UriSchemeHttps))
            {
                return Redirect(externalUri.ToString());
            }

            var file = await _fileStorage.TryReadAsync(avatarUrl);
            if (file == null)
            {
                return NotFound();
            }

            Response.Headers.CacheControl = "private, no-store";
            return File(file.Content.ToArray(), file.ContentType);
        }

        public async Task<IActionResult> OnGetAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound("找不到目前登入的使用者。");
            }

            await LoadAsync(user);
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound("找不到目前登入的使用者。");
            }

            if (!ModelState.IsValid)
            {
                await LoadAsync(user);
                return Page();
            }

            var profile = await GetOrCreateProfileAsync(user);
            var normalizedDisplayName = Input.DisplayName?.Trim();
            var normalizedLanguage = string.IsNullOrWhiteSpace(Input.PreferredLanguage)
                ? "zh-TW"
                : Input.PreferredLanguage.Trim();

            if (!string.Equals(profile.DisplayNameOverride, normalizedDisplayName, StringComparison.Ordinal) ||
                !string.Equals(profile.PreferredLanguage, normalizedLanguage, StringComparison.Ordinal))
            {
                profile.DisplayNameOverride = normalizedDisplayName;
                profile.PreferredLanguage = normalizedLanguage;
                profile.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();
            }

            await ValidateAndSaveAvatarAsync(user, profile);
            if (!ModelState.IsValid)
            {
                await LoadAsync(user);
                return Page();
            }

            var currentPhoneNumber = await _userManager.GetPhoneNumberAsync(user);
            if (!string.Equals(Input.PhoneNumber, currentPhoneNumber, StringComparison.Ordinal))
            {
                var setPhoneResult = await _userManager.SetPhoneNumberAsync(user, Input.PhoneNumber);
                if (!setPhoneResult.Succeeded)
                {
                    ModelState.AddModelError(string.Empty, "電話號碼更新失敗，請稍後再試。");
                    await LoadAsync(user);
                    return Page();
                }
            }

            await _signInManager.RefreshSignInAsync(user);
            StatusMessage = "個人檔案已更新。";
            return RedirectToPage();
        }
    }
}
