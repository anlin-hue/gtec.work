using GTec.Application.Common.Models;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Domain.Identity;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize]
    [Route("Admin/[controller]/[action]")]
    [Route("Admin/User/[action]")]
    public class UsersController : Controller
    {
        private const string RoleDisplayNameProperty = "DisplayName";
        private const string RoleDescriptionProperty = "Description";

        private readonly ApplicationDbContext _db;
        private readonly UserManager<User> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IFileStorageAppService _fileStorageAppService;

        public UsersController(
            ApplicationDbContext db,
            UserManager<User> userManager,
            RoleManager<IdentityRole> roleManager,
            IFileStorageAppService fileStorageAppService)
        {
            _db = db;
            _userManager = userManager;
            _roleManager = roleManager;
            _fileStorageAppService = fileStorageAppService;
        }

        [HttpGet]
        [Authorize(Policy = "Admin.Users.View")]
        public async Task<IActionResult> Index(UserListFilterViewModel filter, CancellationToken cancellationToken)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : Math.Min(filter.PageSize, 100);

            var sortField = (filter.SortField ?? "User").Trim();
            if (sortField is not ("User" or "Employee" or "LoginType" or "Role" or "IsActive"))
            {
                sortField = "User";
            }

            var sortDescending = string.Equals(filter.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);
            filter.SortField = sortField;
            filter.SortDirection = sortDescending ? "desc" : "asc";

            var query = from user in _db.Users.AsNoTracking()
                        join profile in _db.UserProfiles.AsNoTracking() on user.Id equals profile.UserId into profileJoin
                        from profile in profileJoin.DefaultIfEmpty()
                        join employee in _db.Employees.AsNoTracking() on profile.EmployeeId equals employee.Id into employeeJoin
                        from employee in employeeJoin.DefaultIfEmpty()
                        select new
                        {
                            User = user,
                            Profile = profile,
                            Employee = employee,
                            IsActive = profile == null || profile.IsActive
                        };

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    (x.User.Email != null && x.User.Email.Contains(keyword)) ||
                    (x.User.UserName != null && x.User.UserName.Contains(keyword)) ||
                    (x.Profile != null && x.Profile.DisplayNameOverride != null && x.Profile.DisplayNameOverride.Contains(keyword)) ||
                    (x.Employee != null && x.Employee.DisplayName.Contains(keyword)) ||
                    (x.Employee != null && x.Employee.Email.Contains(keyword)));
            }

            if (filter.IsActive.HasValue)
            {
                query = query.Where(x => x.IsActive == filter.IsActive.Value);
            }

            if (!string.IsNullOrWhiteSpace(filter.RoleName))
            {
                var roleName = filter.RoleName.Trim();
                var roleUserIds = await (from userRole in _db.Set<IdentityUserRole<string>>().AsNoTracking()
                                         join role in _db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
                                         where role.Name == roleName
                                         select userRole.UserId)
                    .ToListAsync(cancellationToken);

                query = query.Where(x => roleUserIds.Contains(x.User.Id));
            }

            if (!string.IsNullOrWhiteSpace(filter.LoginProvider))
            {
                var provider = filter.LoginProvider.Trim();
                if (string.Equals(provider, "Local", StringComparison.OrdinalIgnoreCase))
                {
                    query = query.Where(x => x.User.PasswordHash != null);
                }
                else
                {
                    var loginUserIds = await _db.Set<IdentityUserLogin<string>>()
                        .AsNoTracking()
                        .Where(x => x.LoginProvider == provider)
                        .Select(x => x.UserId)
                        .Distinct()
                        .ToListAsync(cancellationToken);

                    query = query.Where(x => loginUserIds.Contains(x.User.Id));
                }
            }

            var totalCount = await query.CountAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;

            var userRowsQuery = query.Select(x => new
            {
                x.User,
                x.Profile,
                x.Employee,
                x.IsActive,
                EffectiveDisplayName = x.Profile != null && x.Profile.DisplayNameOverride != null
                    ? x.Profile.DisplayNameOverride
                    : x.Employee != null
                        ? x.Employee.DisplayName
                        : x.User.Email ?? string.Empty,
                EmployeeSortName = x.Employee != null ? x.Employee.DisplayName : string.Empty,
                HasGoogleLogin = _db.Set<IdentityUserLogin<string>>().Any(login => login.UserId == x.User.Id && login.LoginProvider == "Google"),
                FirstRoleDisplayName = (from userRole in _db.Set<IdentityUserRole<string>>()
                                        join role in _db.Roles on userRole.RoleId equals role.Id
                                        where userRole.UserId == x.User.Id
                                        orderby EF.Property<string?>(role, RoleDisplayNameProperty) ?? role.Name
                                        select EF.Property<string?>(role, RoleDisplayNameProperty) ?? role.Name ?? string.Empty)
                    .FirstOrDefault() ?? string.Empty,
                IsEffectivelyActive = x.IsActive && !(x.User.LockoutEnd.HasValue && x.User.LockoutEnd.Value > now)
            });

            userRowsQuery = sortField switch
            {
                "Employee" => sortDescending
                    ? userRowsQuery.OrderByDescending(x => x.EmployeeSortName).ThenByDescending(x => x.User.Email)
                    : userRowsQuery.OrderBy(x => x.EmployeeSortName).ThenBy(x => x.User.Email),
                "LoginType" => sortDescending
                    ? userRowsQuery.OrderByDescending(x => x.HasGoogleLogin ? (x.User.PasswordHash != null ? 3 : 2) : (x.User.PasswordHash != null ? 1 : 0)).ThenByDescending(x => x.EffectiveDisplayName)
                    : userRowsQuery.OrderBy(x => x.HasGoogleLogin ? (x.User.PasswordHash != null ? 3 : 2) : (x.User.PasswordHash != null ? 1 : 0)).ThenBy(x => x.EffectiveDisplayName),
                "Role" => sortDescending
                    ? userRowsQuery.OrderByDescending(x => x.FirstRoleDisplayName).ThenByDescending(x => x.EffectiveDisplayName)
                    : userRowsQuery.OrderBy(x => x.FirstRoleDisplayName).ThenBy(x => x.EffectiveDisplayName),
                "IsActive" => sortDescending
                    ? userRowsQuery.OrderByDescending(x => x.IsEffectivelyActive).ThenByDescending(x => x.EffectiveDisplayName)
                    : userRowsQuery.OrderBy(x => x.IsEffectivelyActive).ThenBy(x => x.EffectiveDisplayName),
                _ => sortDescending
                    ? userRowsQuery.OrderByDescending(x => x.EffectiveDisplayName).ThenByDescending(x => x.User.Email)
                    : userRowsQuery.OrderBy(x => x.EffectiveDisplayName).ThenBy(x => x.User.Email)
            };

            var rows = await userRowsQuery
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .ToListAsync(cancellationToken);

            var userIds = rows.Select(x => x.User.Id).ToList();
            var roleMap = await LoadRoleMapAsync(userIds, cancellationToken);
            var loginMap = await LoadLoginProviderMapAsync(userIds, cancellationToken);

            var items = rows.Select(x => new UserListItemViewModel
            {
                Id = x.User.Id,
                Email = x.User.Email ?? string.Empty,
                UserName = x.User.UserName ?? string.Empty,
                EmailConfirmed = x.User.EmailConfirmed,
                HasPassword = !string.IsNullOrWhiteSpace(x.User.PasswordHash),
                HasUserProfile = x.Profile != null,
                IsActive = x.Profile == null || x.Profile.IsActive,
                IsLockedOut = x.User.LockoutEnd.HasValue && x.User.LockoutEnd.Value > DateTimeOffset.UtcNow,
                LockoutEnd = x.User.LockoutEnd,
                DisplayNameOverride = x.Profile?.DisplayNameOverride,
                EmployeeId = x.Profile?.EmployeeId,
                EmployeeName = x.Employee?.DisplayName,
                EmployeeEmail = x.Employee?.Email,
                DepartmentId = x.Employee?.DepartmentId,
                JobTitle = x.Employee?.JobTitle,
                RoleNames = roleMap.TryGetValue(x.User.Id, out var roles) ? roles : Array.Empty<string>(),
                LoginProviders = loginMap.TryGetValue(x.User.Id, out var providers) ? providers : Array.Empty<string>(),
                CreatedAt = x.Profile?.CreatedAt ?? DateTime.MinValue,
                UpdatedAt = x.Profile?.UpdatedAt
            }).ToList();

            await LoadRoleOptionsAsync(filter.RoleName, cancellationToken);
            ViewBag.Filter = filter;

            return View(new PagedResult<UserListItemViewModel>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            });
        }

        [HttpGet]
        [Authorize(Policy = "Admin.Users.View")]
        public async Task<IActionResult> EmployeeLookup(string? keyword, string? exceptUserId, CancellationToken cancellationToken)
        {
            var query = _db.Employees.AsNoTracking().Where(x => x.IsActive);

            var linkedProfiles = _db.UserProfiles.AsNoTracking().Where(x => x.EmployeeId.HasValue);
            if (!string.IsNullOrWhiteSpace(exceptUserId))
            {
                linkedProfiles = linkedProfiles.Where(x => x.UserId != exceptUserId);
            }

            var linkedEmployeeIds = linkedProfiles.Select(x => x.EmployeeId!.Value);
            query = query.Where(x => !linkedEmployeeIds.Contains(x.Id));

            if (string.IsNullOrWhiteSpace(keyword))
            {
                return Json(Array.Empty<object>());
            }

            var term = keyword.Trim();
            var items = await query
                .Where(x => x.DisplayName.Contains(term)
                    || (x.EmployeeNo != null && x.EmployeeNo.Contains(term))
                    || x.Email.Contains(term)
                    || (x.DepartmentId != null && x.DepartmentId.Contains(term))
                    || (x.JobTitle != null && x.JobTitle.Contains(term)))
                .OrderBy(x => x.DisplayName)
                .ThenBy(x => x.Email)
                .Take(20)
                .Select(x => new
                {
                    id = x.Id,
                    code = x.EmployeeNo ?? string.Empty,
                    text = x.DisplayName,
                    meta = "員工主檔｜" + x.Email
                        + (string.IsNullOrWhiteSpace(x.DepartmentId) ? string.Empty : "｜部門：" + x.DepartmentId)
                        + (string.IsNullOrWhiteSpace(x.JobTitle) ? string.Empty : "｜職稱：" + x.JobTitle)
                })
                .ToListAsync(cancellationToken);

            return Json(items);
        }

        [HttpGet("{id}")]
        [Authorize(Policy = "Admin.Users.View")]
        public async Task<IActionResult> Avatar(string id, CancellationToken cancellationToken)
        {
            var avatarUrl = await _db.UserProfiles.AsNoTracking()
                .Where(x => x.UserId == id)
                .Select(x => x.AvatarUrl)
                .FirstOrDefaultAsync(cancellationToken);

            if (string.IsNullOrWhiteSpace(avatarUrl))
            {
                return NotFound();
            }

            if (Uri.TryCreate(avatarUrl, UriKind.Absolute, out var externalUri)
                && (externalUri.Scheme == Uri.UriSchemeHttp || externalUri.Scheme == Uri.UriSchemeHttps))
            {
                return Redirect(externalUri.ToString());
            }

            var file = await _fileStorageAppService.TryReadAsync(avatarUrl, cancellationToken);
            if (file == null)
            {
                return NotFound();
            }

            Response.Headers.CacheControl = "private, no-store";
            return File(file.Content.ToArray(), file.ContentType);
        }

        [HttpGet("{id}")]
        [Authorize(Policy = "Admin.Users.View")]
        public async Task<IActionResult> Details(string id, CancellationToken cancellationToken)
        {
            var model = await BuildDetailsViewModelAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["UserError"] = "找不到指定的使用者。";
                return RedirectToAction(nameof(Index), new { key = "system_config_01" });
            }

            return View(model);
        }

        [HttpGet]
        [Authorize(Policy = "Admin.Users.Create")]
        public async Task<IActionResult> Create(CancellationToken cancellationToken)
        {
            await LoadEmployeePickerValueAsync(null, cancellationToken);
            await LoadRoleOptionsAsync(null, cancellationToken);

            return View(new UserCreateViewModel
            {
                IsActive = true,
                EmailConfirmed = true,
                PreferredLanguage = "zh-TW",
                RoleNames = new List<string>()
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Admin.Users.Create")]
        public async Task<IActionResult> Create(UserCreateViewModel model, CancellationToken cancellationToken)
        {
            if (model.EmployeeId.HasValue && await IsEmployeeLinkedAsync(model.EmployeeId.Value, null, cancellationToken))
            {
                ModelState.AddModelError(nameof(UserCreateViewModel.EmployeeId), "此員工已關聯其他使用者。");
            }

            ValidateAvatarFile(model.AvatarFile);

            if (!ModelState.IsValid)
            {
                await LoadEmployeePickerValueAsync(model.EmployeeId, cancellationToken);
                await LoadRoleOptionsAsync(model.RoleNames, cancellationToken);
                return View(model);
            }

            var email = model.Email.Trim();
            var exists = await _userManager.FindByEmailAsync(email);
            if (exists != null)
            {
                ModelState.AddModelError(nameof(UserCreateViewModel.Email), "此 Email 已存在於使用者帳號。 ");
                await LoadEmployeePickerValueAsync(model.EmployeeId, cancellationToken);
                await LoadRoleOptionsAsync(model.RoleNames, cancellationToken);
                return View(model);
            }

            var user = new User
            {
                UserName = email,
                Email = email,
                EmailConfirmed = model.EmailConfirmed,
                LockoutEnabled = true
            };

            var createResult = await _userManager.CreateAsync(user, model.Password);
            if (!createResult.Succeeded)
            {
                AddIdentityErrors(createResult);
                await LoadEmployeePickerValueAsync(model.EmployeeId, cancellationToken);
                await LoadRoleOptionsAsync(model.RoleNames, cancellationToken);
                return View(model);
            }

            string? avatarObjectName = null;
            try
            {
                avatarObjectName = await UploadAvatarAsync(user.Id, model.AvatarFile, cancellationToken);
            }
            catch
            {
                await _userManager.DeleteAsync(user);
                ModelState.AddModelError(nameof(UserCreateViewModel.AvatarFile), "頭像上傳失敗，請確認圖片格式與檔案大小後再試一次。");
                await LoadEmployeePickerValueAsync(model.EmployeeId, cancellationToken);
                await LoadRoleOptionsAsync(model.RoleNames, cancellationToken);
                return View(model);
            }

            var now = DateTime.UtcNow;
            _db.UserProfiles.Add(new UserProfile
            {
                UserId = user.Id,
                EmployeeId = model.EmployeeId,
                DisplayNameOverride = model.DisplayNameOverride,
                AvatarUrl = avatarObjectName,
                PreferredLanguage = model.PreferredLanguage,
                IsActive = model.IsActive,
                CreatedAt = now
            });

            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                if (!string.IsNullOrWhiteSpace(avatarObjectName))
                {
                    await TryDeleteManagedAvatarAsync(avatarObjectName, cancellationToken);
                }

                await _userManager.DeleteAsync(user);
                throw;
            }

            await UpdateUserRolesAsync(user, model.RoleNames);
            await ApplyLockoutForActiveStateAsync(user, model.IsActive);

            TempData["UserSuccess"] = "使用者新增成功。";
            return RedirectToAction(nameof(Details), new { id = user.Id, key = "system_config_01" });
        }

        [HttpGet("{id}")]
        [Authorize(Policy = "Admin.Users.Edit")]
        public async Task<IActionResult> Edit(string id, CancellationToken cancellationToken)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                TempData["UserError"] = "找不到指定的使用者。";
                return RedirectToAction(nameof(Index), new { key = "system_config_01" });
            }

            var profile = await EnsureUserProfileAsync(user, cancellationToken);
            var roleNames = await _userManager.GetRolesAsync(user);
            var providers = await _db.Set<IdentityUserLogin<string>>()
                .AsNoTracking()
                .Where(x => x.UserId == user.Id)
                .Select(x => x.LoginProvider)
                .Distinct()
                .ToListAsync(cancellationToken);

            await LoadEmployeePickerValueAsync(profile.EmployeeId, cancellationToken);
            await LoadRoleOptionsAsync(roleNames, cancellationToken);

            return View(new UserEditViewModel
            {
                Id = user.Id,
                Email = user.Email ?? string.Empty,
                UserName = user.UserName,
                DisplayNameOverride = profile.DisplayNameOverride,
                EmployeeId = profile.EmployeeId,
                AvatarUrl = profile.AvatarUrl,
                PreferredLanguage = profile.PreferredLanguage,
                EmailConfirmed = user.EmailConfirmed,
                IsActive = profile.IsActive,
                RoleNames = roleNames.ToList(),
                HasPassword = await _userManager.HasPasswordAsync(user),
                LoginProviders = providers
            });
        }

        [HttpPost("{id}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Admin.Users.Edit")]
        public async Task<IActionResult> Edit(string id, UserEditViewModel model, CancellationToken cancellationToken)
        {
            if (id != model.Id)
            {
                return BadRequest();
            }

            if (model.EmployeeId.HasValue && await IsEmployeeLinkedAsync(model.EmployeeId.Value, model.Id, cancellationToken))
            {
                ModelState.AddModelError(nameof(UserEditViewModel.EmployeeId), "此員工已關聯其他使用者。 ");
            }

            ValidateAvatarFile(model.AvatarFile);

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                TempData["UserError"] = "找不到指定的使用者。";
                return RedirectToAction(nameof(Index), new { key = "system_config_01" });
            }

            if (!ModelState.IsValid)
            {
                model.HasPassword = await _userManager.HasPasswordAsync(user);
                model.LoginProviders = await LoadLoginProvidersAsync(user.Id, cancellationToken);
                await LoadEmployeePickerValueAsync(model.EmployeeId, cancellationToken);
                await LoadRoleOptionsAsync(model.RoleNames, cancellationToken);
                return View(model);
            }

            var email = model.Email.Trim();
            var emailOwner = await _userManager.FindByEmailAsync(email);
            if (emailOwner != null && emailOwner.Id != user.Id)
            {
                ModelState.AddModelError(nameof(UserEditViewModel.Email), "此 Email 已存在於其他使用者帳號。 ");
                model.HasPassword = await _userManager.HasPasswordAsync(user);
                model.LoginProviders = await LoadLoginProvidersAsync(user.Id, cancellationToken);
                await LoadEmployeePickerValueAsync(model.EmployeeId, cancellationToken);
                await LoadRoleOptionsAsync(model.RoleNames, cancellationToken);
                return View(model);
            }

            if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
            {
                var setEmailResult = await _userManager.SetEmailAsync(user, email);
                if (!setEmailResult.Succeeded)
                {
                    AddIdentityErrors(setEmailResult);
                    model.HasPassword = await _userManager.HasPasswordAsync(user);
                    model.LoginProviders = await LoadLoginProvidersAsync(user.Id, cancellationToken);
                    await LoadEmployeePickerValueAsync(model.EmployeeId, cancellationToken);
                    await LoadRoleOptionsAsync(model.RoleNames, cancellationToken);
                    return View(model);
                }

                var setUserNameResult = await _userManager.SetUserNameAsync(user, email);
                if (!setUserNameResult.Succeeded)
                {
                    AddIdentityErrors(setUserNameResult);
                    model.HasPassword = await _userManager.HasPasswordAsync(user);
                    model.LoginProviders = await LoadLoginProvidersAsync(user.Id, cancellationToken);
                    await LoadEmployeePickerValueAsync(model.EmployeeId, cancellationToken);
                    await LoadRoleOptionsAsync(model.RoleNames, cancellationToken);
                    return View(model);
                }
            }

            user.EmailConfirmed = model.EmailConfirmed;
            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                AddIdentityErrors(updateResult);
                model.HasPassword = await _userManager.HasPasswordAsync(user);
                model.LoginProviders = await LoadLoginProvidersAsync(user.Id, cancellationToken);
                await LoadEmployeePickerValueAsync(model.EmployeeId, cancellationToken);
                await LoadRoleOptionsAsync(model.RoleNames, cancellationToken);
                return View(model);
            }

            var profile = await EnsureUserProfileAsync(user, cancellationToken);
            var previousAvatarUrl = profile.AvatarUrl;
            string? newAvatarObjectName = null;

            try
            {
                newAvatarObjectName = await UploadAvatarAsync(user.Id, model.AvatarFile, cancellationToken);
            }
            catch
            {
                ModelState.AddModelError(nameof(UserEditViewModel.AvatarFile), "頭像上傳失敗，請確認圖片格式與檔案大小後再試一次。");
                model.AvatarUrl = profile.AvatarUrl;
                model.HasPassword = await _userManager.HasPasswordAsync(user);
                model.LoginProviders = await LoadLoginProvidersAsync(user.Id, cancellationToken);
                await LoadEmployeePickerValueAsync(model.EmployeeId, cancellationToken);
                await LoadRoleOptionsAsync(model.RoleNames, cancellationToken);
                return View(model);
            }

            profile.EmployeeId = model.EmployeeId;
            profile.DisplayNameOverride = model.DisplayNameOverride;
            if (!string.IsNullOrWhiteSpace(newAvatarObjectName))
            {
                profile.AvatarUrl = newAvatarObjectName;
            }
            profile.PreferredLanguage = model.PreferredLanguage;
            profile.IsActive = model.IsActive;
            profile.UpdatedAt = DateTime.UtcNow;

            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                if (!string.IsNullOrWhiteSpace(newAvatarObjectName))
                {
                    await TryDeleteManagedAvatarAsync(newAvatarObjectName, cancellationToken);
                }
                throw;
            }

            if (!string.IsNullOrWhiteSpace(newAvatarObjectName)
                && !string.IsNullOrWhiteSpace(previousAvatarUrl)
                && !string.Equals(previousAvatarUrl, newAvatarObjectName, StringComparison.Ordinal))
            {
                await TryDeleteManagedAvatarAsync(previousAvatarUrl, cancellationToken);
            }

            await UpdateUserRolesAsync(user, model.RoleNames);
            await ApplyLockoutForActiveStateAsync(user, model.IsActive);

            TempData["UserSuccess"] = "使用者資料更新成功。";
            return RedirectToAction(nameof(Details), new { id = user.Id, key = "system_config_01" });
        }

        [HttpGet("{id}")]
        [Authorize(Policy = "Admin.Users.Delete")]
        public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
        {
            var model = await BuildDetailsViewModelAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["UserError"] = "找不到指定的使用者。";
                return RedirectToAction(nameof(Index), new { key = "system_config_01" });
            }

            return View(model);
        }

        [HttpPost("{id}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Admin.Users.Delete")]
        public async Task<IActionResult> DeleteConfirmed(string id, CancellationToken cancellationToken)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                TempData["UserError"] = "找不到指定的使用者。";
                return RedirectToAction(nameof(Index), new { key = "system_config_01" });
            }

            var profile = await EnsureUserProfileAsync(user, cancellationToken);
            profile.IsActive = false;
            profile.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            await ApplyLockoutForActiveStateAsync(user, false);

            TempData["UserSuccess"] = "使用者已停用。";
            return RedirectToAction(nameof(Index), new { key = "system_config_01" });
        }

        [HttpGet("{id}")]
        [Authorize(Policy = "Admin.Users.Edit")]
        public async Task<IActionResult> ResetPassword(string id, CancellationToken cancellationToken)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                TempData["UserError"] = "找不到指定的使用者。";
                return RedirectToAction(nameof(Index), new { key = "system_config_01" });
            }

            if (await IsGoogleWorkspaceUserAsync(user.Id, cancellationToken))
            {
                TempData["UserError"] = "Google Workspace 帳號不允許設定或重設本機密碼。";
                return RedirectToAction(nameof(Details), new { id = user.Id, key = "system_config_01" });
            }

            return View(new UserResetPasswordViewModel
            {
                Id = user.Id,
                Email = user.Email ?? user.UserName ?? string.Empty
            });
        }

        [HttpPost("{id}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Admin.Users.Edit")]
        public async Task<IActionResult> ResetPassword(string id, UserResetPasswordViewModel model, CancellationToken cancellationToken)
        {
            if (id != model.Id)
            {
                return BadRequest();
            }

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                TempData["UserError"] = "找不到指定的使用者。";
                return RedirectToAction(nameof(Index), new { key = "system_config_01" });
            }

            if (await IsGoogleWorkspaceUserAsync(user.Id, cancellationToken))
            {
                TempData["UserError"] = "Google Workspace 帳號不允許設定或重設本機密碼。";
                return RedirectToAction(nameof(Details), new { id = user.Id, key = "system_config_01" });
            }

            model.Email = user.Email ?? user.UserName ?? string.Empty;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            IdentityResult result;
            if (await _userManager.HasPasswordAsync(user))
            {
                var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                result = await _userManager.ResetPasswordAsync(user, token, model.NewPassword);
            }
            else
            {
                result = await _userManager.AddPasswordAsync(user, model.NewPassword);
            }

            if (!result.Succeeded)
            {
                AddIdentityErrors(result);
                return View(model);
            }

            TempData["UserSuccess"] = "使用者密碼已重設。";
            return RedirectToAction(nameof(Details), new { id = user.Id, key = "system_config_01" });
        }

        private async Task<bool> IsGoogleWorkspaceUserAsync(string userId, CancellationToken cancellationToken)
        {
            return await _db.Set<IdentityUserLogin<string>>()
                .AsNoTracking()
                .AnyAsync(x => x.UserId == userId && x.LoginProvider == "Google", cancellationToken);
        }

        private async Task<UserDetailsViewModel?> BuildDetailsViewModelAsync(string id, CancellationToken cancellationToken)
        {
            var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (user == null)
            {
                return null;
            }

            var profile = await _db.UserProfiles.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == id, cancellationToken);
            var employee = profile?.EmployeeId == null
                ? null
                : await _db.Employees.AsNoTracking().FirstOrDefaultAsync(x => x.Id == profile.EmployeeId.Value, cancellationToken);
            var roleMap = await LoadRoleMapAsync(new[] { id }, cancellationToken);
            var providers = await LoadLoginProviderMapAsync(new[] { id }, cancellationToken);
            var externalLogins = await _db.Set<IdentityUserLogin<string>>()
                .AsNoTracking()
                .Where(x => x.UserId == id)
                .Select(x => new UserLoginInfoViewModel
                {
                    LoginProvider = x.LoginProvider,
                    ProviderDisplayName = x.ProviderDisplayName,
                    ProviderKey = x.ProviderKey
                })
                .ToListAsync(cancellationToken);

            return new UserDetailsViewModel
            {
                Id = user.Id,
                Email = user.Email ?? string.Empty,
                UserName = user.UserName ?? string.Empty,
                EmailConfirmed = user.EmailConfirmed,
                HasPassword = !string.IsNullOrWhiteSpace(user.PasswordHash),
                HasUserProfile = profile != null,
                IsActive = profile == null || profile.IsActive,
                IsLockedOut = user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow,
                LockoutEnd = user.LockoutEnd,
                DisplayNameOverride = profile?.DisplayNameOverride,
                EmployeeId = profile?.EmployeeId,
                EmployeeName = employee?.DisplayName,
                EmployeeEmail = employee?.Email,
                DepartmentId = employee?.DepartmentId,
                JobTitle = employee?.JobTitle,
                RoleNames = roleMap.TryGetValue(id, out var roles) ? roles : Array.Empty<string>(),
                LoginProviders = providers.TryGetValue(id, out var loginProviders) ? loginProviders : Array.Empty<string>(),
                CreatedAt = profile?.CreatedAt ?? DateTime.MinValue,
                UpdatedAt = profile?.UpdatedAt,
                PhoneNumber = user.PhoneNumber,
                PhoneNumberConfirmed = user.PhoneNumberConfirmed,
                TwoFactorEnabled = user.TwoFactorEnabled,
                AccessFailedCount = user.AccessFailedCount,
                PreferredLanguage = profile?.PreferredLanguage,
                AvatarUrl = profile?.AvatarUrl,
                ExternalLogins = externalLogins
            };
        }

        private async Task<UserProfile> EnsureUserProfileAsync(User user, CancellationToken cancellationToken)
        {
            var profile = await _db.UserProfiles.FirstOrDefaultAsync(x => x.UserId == user.Id, cancellationToken);
            if (profile != null)
            {
                return profile;
            }

            var employee = string.IsNullOrWhiteSpace(user.Email)
                ? null
                : await _db.Employees.FirstOrDefaultAsync(x => x.Email == user.Email, cancellationToken);

            profile = new UserProfile
            {
                UserId = user.Id,
                EmployeeId = employee?.Id,
                DisplayNameOverride = employee?.DisplayName ?? user.Email ?? user.UserName,
                PreferredLanguage = "zh-TW",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            _db.UserProfiles.Add(profile);
            await _db.SaveChangesAsync(cancellationToken);

            return profile;
        }

        private async Task<bool> IsEmployeeLinkedAsync(int employeeId, string? exceptUserId, CancellationToken cancellationToken)
        {
            return await _db.UserProfiles.AsNoTracking()
                .AnyAsync(x => x.EmployeeId == employeeId && x.UserId != exceptUserId, cancellationToken);
        }

        private async Task<IReadOnlyList<string>> LoadLoginProvidersAsync(string userId, CancellationToken cancellationToken)
        {
            return await _db.Set<IdentityUserLogin<string>>()
                .AsNoTracking()
                .Where(x => x.UserId == userId)
                .Select(x => x.LoginProvider)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync(cancellationToken);
        }

        private async Task<Dictionary<string, IReadOnlyList<string>>> LoadRoleMapAsync(IEnumerable<string> userIds, CancellationToken cancellationToken)
        {
            var ids = userIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return new Dictionary<string, IReadOnlyList<string>>();
            }

            var rows = await (from userRole in _db.Set<IdentityUserRole<string>>().AsNoTracking()
                              join role in _db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
                              where ids.Contains(userRole.UserId)
                              select new
                              {
                                  userRole.UserId,
                                  RoleDisplayName = EF.Property<string?>(role, RoleDisplayNameProperty) ?? role.Name ?? string.Empty
                              })
                .ToListAsync(cancellationToken);

            return rows
                .GroupBy(x => x.UserId)
                .ToDictionary(
                    x => x.Key,
                    x => (IReadOnlyList<string>)x.Select(item => item.RoleDisplayName).Where(item => !string.IsNullOrWhiteSpace(item)).OrderBy(item => item).ToList());
        }

        private async Task<Dictionary<string, IReadOnlyList<string>>> LoadLoginProviderMapAsync(IEnumerable<string> userIds, CancellationToken cancellationToken)
        {
            var ids = userIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return new Dictionary<string, IReadOnlyList<string>>();
            }

            var rows = await _db.Set<IdentityUserLogin<string>>()
                .AsNoTracking()
                .Where(x => ids.Contains(x.UserId))
                .Select(x => new { x.UserId, x.LoginProvider })
                .ToListAsync(cancellationToken);

            return rows
                .GroupBy(x => x.UserId)
                .ToDictionary(
                    x => x.Key,
                    x => (IReadOnlyList<string>)x.Select(item => item.LoginProvider).Distinct().OrderBy(item => item).ToList());
        }

        private async Task LoadEmployeePickerValueAsync(int? selectedEmployeeId, CancellationToken cancellationToken)
        {
            if (!selectedEmployeeId.HasValue)
            {
                ViewBag.EmployeePickerText = string.Empty;
                return;
            }

            ViewBag.EmployeePickerText = await _db.Employees.AsNoTracking()
                .Where(x => x.Id == selectedEmployeeId.Value)
                .Select(x => (x.EmployeeNo == null || x.EmployeeNo == string.Empty ? string.Empty : x.EmployeeNo + " ")
                    + x.DisplayName)
                .FirstOrDefaultAsync(cancellationToken)
                ?? string.Empty;
        }

        private async Task LoadRoleOptionsAsync(object? selectedValue, CancellationToken cancellationToken)
        {
            var selectedValues = selectedValue switch
            {
                string roleName when !string.IsNullOrWhiteSpace(roleName) => new HashSet<string>(new[] { roleName }, StringComparer.OrdinalIgnoreCase),
                IEnumerable<string> roleNames => new HashSet<string>(roleNames.Where(x => !string.IsNullOrWhiteSpace(x)), StringComparer.OrdinalIgnoreCase),
                _ => new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            };

            var roles = await _db.Roles.AsNoTracking()
                .Where(x => x.Name != null && x.Name != string.Empty)
                .OrderBy(x => EF.Property<string?>(x, RoleDisplayNameProperty) ?? x.Name)
                .ThenBy(x => x.Name)
                .Select(x => new UserRoleOptionViewModel
                {
                    Name = x.Name ?? string.Empty,
                    DisplayName = EF.Property<string?>(x, RoleDisplayNameProperty) ?? x.Name ?? string.Empty,
                    Description = EF.Property<string?>(x, RoleDescriptionProperty),
                    NormalizedName = x.NormalizedName ?? string.Empty
                })
                .ToListAsync(cancellationToken);

            foreach (var role in roles)
            {
                role.Selected = selectedValues.Contains(role.Name);
            }

            ViewBag.RoleOptions = roles
                .Select(x => new SelectListItem
                {
                    Value = x.Name,
                    Text = string.Equals(x.DisplayName, x.Name, StringComparison.OrdinalIgnoreCase)
                        ? x.DisplayName
                        : $"{x.DisplayName} ({x.Name})",
                    Selected = x.Selected
                })
                .ToList();

            ViewBag.RoleAssignmentOptions = roles;
        }

        private async Task UpdateUserRolesAsync(User user, IEnumerable<string>? selectedRoleNames)
        {
            var selected = (selectedRoleNames ?? Array.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var existingRoleNames = await _roleManager.Roles
                .AsNoTracking()
                .Where(x => x.Name != null)
                .Select(x => x.Name!)
                .ToListAsync();

            var existingRoleSet = existingRoleNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
            selected = selected.Where(existingRoleSet.Contains).ToList();

            var current = await _userManager.GetRolesAsync(user);
            var toRemove = current.Except(selected, StringComparer.OrdinalIgnoreCase).ToList();
            var toAdd = selected.Except(current, StringComparer.OrdinalIgnoreCase).ToList();

            if (toRemove.Count > 0)
            {
                await _userManager.RemoveFromRolesAsync(user, toRemove);
            }

            if (toAdd.Count > 0)
            {
                await _userManager.AddToRolesAsync(user, toAdd);
            }
        }

        private void ValidateAvatarFile(IFormFile? avatarFile)
        {
            if (avatarFile == null || avatarFile.Length == 0)
            {
                return;
            }

            const long maxFileSize = 5 * 1024 * 1024;
            if (avatarFile.Length > maxFileSize)
            {
                ModelState.AddModelError("AvatarFile", "頭像檔案不可超過 5 MB。");
                return;
            }

            var extension = Path.GetExtension(avatarFile.FileName).ToLowerInvariant();
            var allowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                ".jpg", ".jpeg", ".png", ".webp"
            };

            var allowedContentTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "image/jpeg", "image/png", "image/webp"
            };

            if (!allowedExtensions.Contains(extension) || !allowedContentTypes.Contains(avatarFile.ContentType))
            {
                ModelState.AddModelError("AvatarFile", "頭像只支援 JPG、PNG、WEBP 圖片。");
            }
        }

        private async Task<string?> UploadAvatarAsync(string targetUserId, IFormFile? avatarFile, CancellationToken cancellationToken)
        {
            if (avatarFile == null || avatarFile.Length == 0)
            {
                return null;
            }

            await using var stream = avatarFile.OpenReadStream();
            var uploadResult = await _fileStorageAppService.UploadAsync(new FileUploadRequestDto
            {
                Content = stream,
                OriginalFileName = avatarFile.FileName,
                DisplayName = "使用者頭像",
                ContentType = avatarFile.ContentType,
                FileSizeBytes = avatarFile.Length,
                Prefix = "users/avatars",
                ModuleCode = "USER_PROFILE",
                ReferenceType = "UserProfile",
                ReferenceId = targetUserId,
                FileCategory = "AVATAR",
                Description = "使用者頭像",
                AccessScope = "PRIVATE",
                IsPublic = false,
                IsDownloadable = false,
                UserId = _userManager.GetUserId(User)
            }, cancellationToken);

            return uploadResult.ObjectName;
        }

        private async Task TryDeleteManagedAvatarAsync(string? avatarUrl, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(avatarUrl)
                || !avatarUrl.StartsWith("users/avatars/", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            try
            {
                await _fileStorageAppService.DeleteAsync(
                    avatarUrl,
                    _userManager.GetUserId(User),
                    cancellationToken);
            }
            catch
            {
                // 頭像替換成功後，舊檔清理失敗不應阻斷使用者資料更新。
            }
        }

        private async Task ApplyLockoutForActiveStateAsync(User user, bool isActive)
        {
            if (isActive)
            {
                user.LockoutEnabled = true;
                user.LockoutEnd = null;
            }
            else
            {
                user.LockoutEnabled = true;
                user.LockoutEnd = DateTimeOffset.MaxValue;
            }

            await _userManager.UpdateAsync(user);
        }

        private void AddIdentityErrors(IdentityResult result)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
        }
    }
}
