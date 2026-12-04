using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Domain.Identity;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Pwa.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Pwa.Controllers;

[Area("Pwa")]
[Authorize]
public sealed class ProfileController : Controller
{
    private readonly UserManager<User> _userManager;
    private readonly SignInManager<User> _signInManager;
    private readonly ApplicationDbContext _db;
    private readonly IFileStorageAppService _fileStorage;

    private const long MaxAvatarBytes = 5L * 1024L * 1024L;
    private const string InternalAvatarPrefix = "users/avatars/";
    private static readonly HashSet<string> AllowedAvatarContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/png",
        "image/webp"
    };

    public ProfileController(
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

    [HttpGet("/Pwa/Profile")]
    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return NotFound("找不到目前登入的使用者。");
        }

        return View(await LoadAsync(user));
    }

    [HttpPost("/Pwa/Profile")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(PwaProfileViewModel input)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return NotFound("找不到目前登入的使用者。");
        }

        var profile = await GetOrCreateProfileAsync(user);
        var avatarFile = input.CameraAvatarFile is { Length: > 0 } ? input.CameraAvatarFile : input.GalleryAvatarFile;
        ValidateAvatar(avatarFile);

        if (!ModelState.IsValid)
        {
            var invalidModel = await LoadAsync(user);
            invalidModel.DisplayName = input.DisplayName;
            invalidModel.PhoneNumber = input.PhoneNumber;
            invalidModel.PreferredLanguage = input.PreferredLanguage;
            return View(invalidModel);
        }

        var normalizedDisplayName = input.DisplayName.Trim();
        var normalizedLanguage = string.IsNullOrWhiteSpace(input.PreferredLanguage)
            ? "zh-TW"
            : input.PreferredLanguage.Trim();

        if (!string.Equals(profile.DisplayNameOverride, normalizedDisplayName, StringComparison.Ordinal) ||
            !string.Equals(profile.PreferredLanguage, normalizedLanguage, StringComparison.Ordinal))
        {
            profile.DisplayNameOverride = normalizedDisplayName;
            profile.PreferredLanguage = normalizedLanguage;
            profile.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        if (avatarFile is { Length: > 0 })
        {
            await SaveAvatarAsync(user, profile, avatarFile);
        }

        var currentPhoneNumber = await _userManager.GetPhoneNumberAsync(user);
        if (!string.Equals(input.PhoneNumber, currentPhoneNumber, StringComparison.Ordinal))
        {
            var setPhoneResult = await _userManager.SetPhoneNumberAsync(user, input.PhoneNumber);
            if (!setPhoneResult.Succeeded)
            {
                ModelState.AddModelError(nameof(input.PhoneNumber), "電話號碼更新失敗，請稍後再試。");
                return View(await LoadAsync(user));
            }
        }

        await _signInManager.RefreshSignInAsync(user);
        TempData["SuccessMessage"] = "個人檔案變更完成。";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("/Pwa/Profile/Avatar")]
    public async Task<IActionResult> Avatar()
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

    private async Task<PwaProfileViewModel> LoadAsync(User user)
    {
        var profile = await GetOrCreateProfileAsync(user);
        var roles = await _userManager.GetRolesAsync(user);
        var isSystemAdministrator = roles.Any(x => string.Equals(x, "SYSTEM_ADMINISTRATOR", StringComparison.OrdinalIgnoreCase));

        IReadOnlyList<PwaPermissionDisplayItem> effectivePermissions;
        if (isSystemAdministrator)
        {
            effectivePermissions = await _db.Permissions
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.ModuleCode)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.PermissionCode)
                .Select(x => new PwaPermissionDisplayItem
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

            effectivePermissions = await _db.RolePermissions
                .AsNoTracking()
                .Where(x => roleIds.Contains(x.RoleId) && x.Permission.IsActive)
                .Select(x => new PwaPermissionDisplayItem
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

        return new PwaProfileViewModel
        {
            Username = await _userManager.GetUserNameAsync(user) ?? string.Empty,
            Email = await _userManager.GetEmailAsync(user) ?? string.Empty,
            EmployeeDisplayName = profile.Employee?.DisplayName,
            AvatarUrl = profile.AvatarUrl,
            RoleNames = roles.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray(),
            EffectivePermissions = effectivePermissions,
            HasSystemAdministratorOverride = isSystemAdministrator,
            DisplayName = !string.IsNullOrWhiteSpace(profile.DisplayNameOverride)
                ? profile.DisplayNameOverride
                : (profile.Employee?.DisplayName ?? user.Email ?? user.UserName ?? string.Empty),
            PhoneNumber = await _userManager.GetPhoneNumberAsync(user),
            PreferredLanguage = string.IsNullOrWhiteSpace(profile.PreferredLanguage) ? "zh-TW" : profile.PreferredLanguage
        };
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

    private void ValidateAvatar(IFormFile? avatarFile)
    {
        if (avatarFile == null || avatarFile.Length == 0)
        {
            return;
        }

        if (avatarFile.Length > MaxAvatarBytes)
        {
            ModelState.AddModelError(nameof(PwaProfileViewModel.CameraAvatarFile), "頭像檔案不可超過 5 MB。");
            return;
        }

        var extension = Path.GetExtension(avatarFile.FileName).ToLowerInvariant();
        var allowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp" };
        if (!allowedExtensions.Contains(extension) || !AllowedAvatarContentTypes.Contains(avatarFile.ContentType))
        {
            ModelState.AddModelError(nameof(PwaProfileViewModel.CameraAvatarFile), "頭像只支援 JPG、PNG、WEBP 圖片。");
        }
    }

    private async Task SaveAvatarAsync(User user, UserProfile profile, IFormFile avatarFile)
    {
        var previousAvatarUrl = profile.AvatarUrl;

        await using var stream = avatarFile.OpenReadStream();
        var uploaded = await _fileStorage.UploadAsync(new FileUploadRequestDto
        {
            Content = stream,
            OriginalFileName = avatarFile.FileName,
            DisplayName = "使用者頭像",
            ContentType = avatarFile.ContentType,
            FileSizeBytes = avatarFile.Length,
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
            try { await _fileStorage.DeleteAsync(uploaded.ObjectName, user.Id); } catch { }
            throw;
        }

        if (IsInternalAvatar(previousAvatarUrl) && !string.Equals(previousAvatarUrl, uploaded.ObjectName, StringComparison.Ordinal))
        {
            try { await _fileStorage.DeleteAsync(previousAvatarUrl!, user.Id); } catch { }
        }
    }

    private static bool IsInternalAvatar(string? avatarUrl) =>
        !string.IsNullOrWhiteSpace(avatarUrl) && avatarUrl.StartsWith(InternalAvatarPrefix, StringComparison.OrdinalIgnoreCase);
}
