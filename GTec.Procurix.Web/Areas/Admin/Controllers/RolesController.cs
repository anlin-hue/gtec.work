using GTec.Application.Common.Models;
using GTec.Domain.Entities;
using GTec.Domain.Identity;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace GTec.Procurix.Web.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize]
    [Route("Admin/[controller]/[action]")]
    [Route("Admin/Role/[action]")]
    public class RolesController : Controller
    {
        private const string SystemAdministratorRoleName = "SYSTEM_ADMINISTRATOR";
        private const string RoleDisplayNameProperty = "DisplayName";
        private const string RoleDescriptionProperty = "Description";

        private readonly ApplicationDbContext _db;
        private readonly RoleManager<IdentityRole> _roleManager;

        public RolesController(ApplicationDbContext db, RoleManager<IdentityRole> roleManager)
        {
            _db = db;
            _roleManager = roleManager;
        }

        [HttpGet]
        [Authorize(Policy = "Admin.Roles.View")]
        public async Task<IActionResult> Index(RoleListFilterViewModel filter, CancellationToken cancellationToken)
        {
            await EnsureSystemAdministratorPermissionsAsync();

            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : Math.Min(filter.PageSize, 100);

            var sortField = (filter.SortField ?? "DisplayName").Trim();
            if (sortField is not ("DisplayName" or "Description" or "UserCount"))
            {
                sortField = "DisplayName";
            }

            var sortDescending = string.Equals(filter.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);
            filter.SortField = sortField;
            filter.SortDirection = sortDescending ? "desc" : "asc";

            var query = _db.Roles.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    (x.Name != null && x.Name.Contains(keyword)) ||
                    (x.NormalizedName != null && x.NormalizedName.Contains(keyword)) ||
                    (EF.Property<string?>(x, RoleDisplayNameProperty) != null && EF.Property<string?>(x, RoleDisplayNameProperty)!.Contains(keyword)) ||
                    (EF.Property<string?>(x, RoleDescriptionProperty) != null && EF.Property<string?>(x, RoleDescriptionProperty)!.Contains(keyword)));
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var roleRowsQuery = query.Select(x => new
            {
                x.Id,
                Name = x.Name ?? string.Empty,
                NormalizedName = x.NormalizedName ?? string.Empty,
                x.ConcurrencyStamp,
                DisplayName = EF.Property<string?>(x, RoleDisplayNameProperty),
                Description = EF.Property<string?>(x, RoleDescriptionProperty),
                UserCount = _db.Set<IdentityUserRole<string>>().Count(userRole => userRole.RoleId == x.Id)
            });

            roleRowsQuery = sortField switch
            {
                "Description" => sortDescending
                    ? roleRowsQuery.OrderByDescending(x => x.Description).ThenByDescending(x => x.DisplayName ?? x.Name).ThenByDescending(x => x.Name)
                    : roleRowsQuery.OrderBy(x => x.Description).ThenBy(x => x.DisplayName ?? x.Name).ThenBy(x => x.Name),
                "UserCount" => sortDescending
                    ? roleRowsQuery.OrderByDescending(x => x.UserCount).ThenByDescending(x => x.DisplayName ?? x.Name).ThenByDescending(x => x.Name)
                    : roleRowsQuery.OrderBy(x => x.UserCount).ThenBy(x => x.DisplayName ?? x.Name).ThenBy(x => x.Name),
                _ => sortDescending
                    ? roleRowsQuery.OrderByDescending(x => x.DisplayName ?? x.Name).ThenByDescending(x => x.Name)
                    : roleRowsQuery.OrderBy(x => x.DisplayName ?? x.Name).ThenBy(x => x.Name)
            };

            var roles = await roleRowsQuery
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .ToListAsync(cancellationToken);

            var items = roles.Select(x => new RoleListItemViewModel
            {
                Id = x.Id,
                Name = x.Name,
                DisplayName = NormalizeRoleDisplayName(x.DisplayName, x.Name),
                Description = NormalizeOptionalText(x.Description),
                NormalizedName = x.NormalizedName,
                ConcurrencyStamp = x.ConcurrencyStamp,
                UserCount = x.UserCount
            }).ToList();

            ViewBag.Filter = filter;

            return View(new PagedResult<RoleListItemViewModel>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            });
        }

        [HttpGet("{id}")]
        [Authorize(Policy = "Admin.Roles.View")]
        public async Task<IActionResult> Details(string id, CancellationToken cancellationToken)
        {
            var model = await BuildDetailsViewModelAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["RoleError"] = "找不到指定的角色。";
                return RedirectToAction(nameof(Index), new { key = "system_config_02" });
            }

            return View(model);
        }

        [HttpGet]
        [Authorize(Policy = "Admin.Roles.Create")]
        public IActionResult Create()
        {
            return View(new RoleCreateViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Admin.Roles.Create")]
        public async Task<IActionResult> Create(RoleCreateViewModel model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var roleName = model.Name.Trim();
            if (await _roleManager.RoleExistsAsync(roleName))
            {
                ModelState.AddModelError(nameof(RoleCreateViewModel.Name), "此角色代碼已存在。 ");
                return View(model);
            }

            var role = new IdentityRole(roleName);
            var result = await _roleManager.CreateAsync(role);
            if (!result.Succeeded)
            {
                AddIdentityErrors(result);
                return View(model);
            }

            SetRoleMetadata(role, model.DisplayName, model.Description);
            await _db.SaveChangesAsync(cancellationToken);

            TempData["RoleSuccess"] = $"角色「{GetRoleEffectiveDisplayName(role)}」已新增。";
            return RedirectToAction(nameof(Index), new { key = "system_config_02" });
        }

        [HttpGet("{id}")]
        [Authorize(Policy = "Admin.Roles.Edit")]
        public async Task<IActionResult> Edit(string id, CancellationToken cancellationToken)
        {
            var role = await _roleManager.FindByIdAsync(id);
            if (role == null)
            {
                TempData["RoleError"] = "找不到指定的角色。";
                return RedirectToAction(nameof(Index), new { key = "system_config_02" });
            }

            var userCount = await CountUsersInRoleAsync(role.Id, cancellationToken);

            return View(new RoleEditViewModel
            {
                Id = role.Id,
                Name = role.Name ?? string.Empty,
                DisplayName = GetRoleEffectiveDisplayName(role),
                Description = GetRoleDescription(role),
                CurrentName = role.Name,
                NormalizedName = role.NormalizedName,
                UserCount = userCount
            });
        }

        [HttpPost("{id}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Admin.Roles.Edit")]
        public async Task<IActionResult> Edit(string id, RoleEditViewModel model, CancellationToken cancellationToken)
        {
            if (id != model.Id)
            {
                return NotFound();
            }

            var role = await _roleManager.FindByIdAsync(id);
            if (role == null)
            {
                TempData["RoleError"] = "找不到指定的角色。";
                return RedirectToAction(nameof(Index), new { key = "system_config_02" });
            }

            model.CurrentName = role.Name;
            model.NormalizedName = role.NormalizedName;
            model.UserCount = await CountUsersInRoleAsync(role.Id, cancellationToken);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var roleName = model.Name.Trim();
            var existingRole = await _roleManager.FindByNameAsync(roleName);
            if (existingRole != null && existingRole.Id != role.Id)
            {
                ModelState.AddModelError(nameof(RoleEditViewModel.Name), "此角色代碼已存在。 ");
                return View(model);
            }

            role.Name = roleName;
            SetRoleMetadata(role, model.DisplayName, model.Description);
            var result = await _roleManager.UpdateAsync(role);
            if (!result.Succeeded)
            {
                AddIdentityErrors(result);
                return View(model);
            }

            TempData["RoleSuccess"] = $"角色「{GetRoleEffectiveDisplayName(role)}」已更新。";
            return RedirectToAction(nameof(Details), new { id = role.Id, key = "system_config_02" });
        }

        [HttpGet("{id}")]
        [Authorize(Policy = "Admin.Roles.Delete")]
        public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
        {
            var role = await _roleManager.FindByIdAsync(id);
            if (role == null)
            {
                TempData["RoleError"] = "找不到指定的角色。";
                return RedirectToAction(nameof(Index), new { key = "system_config_02" });
            }

            return View(new RoleDeleteViewModel
            {
                Id = role.Id,
                Name = role.Name ?? string.Empty,
                DisplayName = GetRoleEffectiveDisplayName(role),
                Description = GetRoleDescription(role),
                NormalizedName = role.NormalizedName ?? string.Empty,
                UserCount = await CountUsersInRoleAsync(role.Id, cancellationToken)
            });
        }

        [HttpPost("{id}")]
        [ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Admin.Roles.Delete")]
        public async Task<IActionResult> DeleteConfirmed(string id, CancellationToken cancellationToken)
        {
            var role = await _roleManager.FindByIdAsync(id);
            if (role == null)
            {
                TempData["RoleError"] = "找不到指定的角色。";
                return RedirectToAction(nameof(Index), new { key = "system_config_02" });
            }

            var userCount = await CountUsersInRoleAsync(role.Id, cancellationToken);
            if (userCount > 0)
            {
                TempData["RoleError"] = $"角色「{GetRoleEffectiveDisplayName(role)}」目前仍有 {userCount} 位使用者，請先移除角色關聯後再刪除。";
                return RedirectToAction(nameof(Delete), new { id = role.Id, key = "system_config_02" });
            }

            var result = await _roleManager.DeleteAsync(role);
            if (!result.Succeeded)
            {
                TempData["RoleError"] = string.Join(" ", result.Errors.Select(x => x.Description));
                return RedirectToAction(nameof(Delete), new { id = role.Id, key = "system_config_02" });
            }

            TempData["RoleSuccess"] = "角色已刪除。";
            return RedirectToAction(nameof(Index), new { key = "system_config_02" });
        }


        [HttpGet("{id}")]
        [Authorize(Policy = "Admin.Roles.AssignPermissions")]
        public async Task<IActionResult> Permissions(string id, CancellationToken cancellationToken)
        {
            var model = await BuildRolePermissionsViewModelAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["RoleError"] = "找不到指定的角色。";
                return RedirectToAction(nameof(Index), new { key = "system_config_02" });
            }

            return View(model);
        }

        [HttpPost("{id}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Admin.Roles.AssignPermissions")]
        public async Task<IActionResult> Permissions(string id, RolePermissionEditViewModel model, CancellationToken cancellationToken)
        {
            if (id != model.RoleId)
            {
                return NotFound();
            }

            var role = await _roleManager.FindByIdAsync(id);
            if (role == null)
            {
                TempData["RoleError"] = "找不到指定的角色。";
                return RedirectToAction(nameof(Index), new { key = "system_config_02" });
            }

            var selectedIds = model.SelectedPermissionIds.Distinct().ToList();
            var validPermissionIds = await _db.Permissions
                .AsNoTracking()
                .Where(x => x.IsActive && selectedIds.Contains(x.Id))
                .Select(x => x.Id)
                .ToListAsync(cancellationToken);

            var existingRows = await _db.RolePermissions
                .Where(x => x.RoleId == role.Id)
                .ToListAsync(cancellationToken);

            var validSet = validPermissionIds.ToHashSet();
            var existingSet = existingRows.Select(x => x.PermissionId).ToHashSet();

            var rowsToRemove = existingRows.Where(x => !validSet.Contains(x.PermissionId)).ToList();
            if (rowsToRemove.Count > 0)
            {
                _db.RolePermissions.RemoveRange(rowsToRemove);
            }

            string? currentUserId = null;
            foreach (var permissionId in validSet.Where(x => !existingSet.Contains(x)))
            {
                _db.RolePermissions.Add(new RolePermission
                {
                    RoleId = role.Id,
                    PermissionId = permissionId,
                    CreatedAt = DateTime.UtcNow,
                    CreatedById = currentUserId
                });
            }

            await _db.SaveChangesAsync(cancellationToken);
            await SyncRolePermissionClaimsAsync(role, cancellationToken);

            TempData["RoleSuccess"] = $"角色「{GetRoleEffectiveDisplayName(role)}」的權限已更新。";
            return RedirectToAction(nameof(Details), new { id = role.Id, key = "system_config_02" });
        }

        private async Task<RoleDetailsViewModel?> BuildDetailsViewModelAsync(string id, CancellationToken cancellationToken)
        {
            var role = await _roleManager.FindByIdAsync(id);
            if (role == null)
            {
                return null;
            }

            var users = await (from userRole in _db.Set<IdentityUserRole<string>>().AsNoTracking()
                               join user in _db.Users.AsNoTracking() on userRole.UserId equals user.Id
                               join profile in _db.UserProfiles.AsNoTracking() on user.Id equals profile.UserId into profileJoin
                               from profile in profileJoin.DefaultIfEmpty()
                               join employee in _db.Employees.AsNoTracking() on profile.EmployeeId equals employee.Id into employeeJoin
                               from employee in employeeJoin.DefaultIfEmpty()
                               where userRole.RoleId == role.Id
                               orderby user.Email
                               select new RoleUserItemViewModel
                               {
                                   Id = user.Id,
                                   Email = user.Email ?? string.Empty,
                                   DisplayName = profile != null && !string.IsNullOrWhiteSpace(profile.DisplayNameOverride)
                                       ? profile.DisplayNameOverride!
                                       : (employee != null ? employee.DisplayName : (user.Email ?? user.UserName ?? string.Empty)),
                                   EmployeeName = employee != null ? employee.DisplayName : null,
                                   DepartmentId = employee != null ? employee.DepartmentId : null,
                                   IsActive = profile == null || profile.IsActive
                               })
                .ToListAsync(cancellationToken);

            return new RoleDetailsViewModel
            {
                Id = role.Id,
                Name = role.Name ?? string.Empty,
                DisplayName = GetRoleEffectiveDisplayName(role),
                Description = GetRoleDescription(role),
                NormalizedName = role.NormalizedName ?? string.Empty,
                ConcurrencyStamp = role.ConcurrencyStamp,
                UserCount = users.Count,
                Users = users
            };
        }


        private async Task<RolePermissionEditViewModel?> BuildRolePermissionsViewModelAsync(string id, CancellationToken cancellationToken)
        {
            var role = await _roleManager.FindByIdAsync(id);
            if (role == null)
            {
                return null;
            }

            var selectedPermissionIds = await _db.RolePermissions
                .AsNoTracking()
                .Where(x => x.RoleId == role.Id)
                .Select(x => x.PermissionId)
                .ToListAsync(cancellationToken);

            var selectedSet = selectedPermissionIds.ToHashSet();
            var permissions = await _db.Permissions
                .AsNoTracking()
                .OrderBy(x => x.ModuleCode)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.PermissionCode)
                .ToListAsync(cancellationToken);

            return new RolePermissionEditViewModel
            {
                RoleId = role.Id,
                RoleName = role.Name ?? string.Empty,
                RoleDisplayName = GetRoleEffectiveDisplayName(role),
                RoleDescription = GetRoleDescription(role),
                SelectedPermissionIds = selectedPermissionIds,
                Modules = permissions
                    .GroupBy(x => x.ModuleCode)
                    .Select(group => new RolePermissionModuleViewModel
                    {
                        ModuleCode = group.Key,
                        Permissions = group.Select(permission => new RolePermissionItemViewModel
                        {
                            Id = permission.Id,
                            PermissionCode = permission.PermissionCode,
                            PermissionName = permission.PermissionName,
                            Description = permission.Description,
                            IsActive = permission.IsActive,
                            IsSelected = selectedSet.Contains(permission.Id)
                        }).ToList()
                    })
                    .ToList()
            };
        }

        private async Task SyncRolePermissionClaimsAsync(IdentityRole role, CancellationToken cancellationToken)
        {
            var permissionCodes = await (from rolePermission in _db.RolePermissions.AsNoTracking()
                                         join permission in _db.Permissions.AsNoTracking() on rolePermission.PermissionId equals permission.Id
                                         where rolePermission.RoleId == role.Id && permission.IsActive
                                         select permission.PermissionCode)
                .Distinct()
                .ToListAsync(cancellationToken);

            var desiredClaimValues = permissionCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var currentClaims = await _roleManager.GetClaimsAsync(role);
            var currentPermissionClaims = currentClaims.Where(x => x.Type == "Permission").ToList();

            foreach (var claim in currentPermissionClaims.Where(x => !desiredClaimValues.Contains(x.Value)).ToList())
            {
                await _roleManager.RemoveClaimAsync(role, claim);
            }

            var currentClaimValues = currentPermissionClaims.Select(x => x.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var permissionCode in desiredClaimValues.Where(x => !currentClaimValues.Contains(x)))
            {
                await _roleManager.AddClaimAsync(role, new Claim("Permission", permissionCode));
            }
        }

        private string GetRoleEffectiveDisplayName(IdentityRole role)
        {
            return NormalizeRoleDisplayName(
                _db.Entry(role).Property<string?>(RoleDisplayNameProperty).CurrentValue,
                role.Name ?? string.Empty);
        }

        private string? GetRoleDescription(IdentityRole role)
        {
            return NormalizeOptionalText(_db.Entry(role).Property<string?>(RoleDescriptionProperty).CurrentValue);
        }

        private void SetRoleMetadata(IdentityRole role, string? displayName, string? description)
        {
            _db.Entry(role).Property<string?>(RoleDisplayNameProperty).CurrentValue = NormalizeRoleDisplayName(displayName, role.Name ?? string.Empty);
            _db.Entry(role).Property<string?>(RoleDescriptionProperty).CurrentValue = NormalizeOptionalText(description);
        }

        private static string NormalizeRoleDisplayName(string? displayName, string roleName)
        {
            return string.IsNullOrWhiteSpace(displayName) ? roleName : displayName.Trim();
        }

        private static string? NormalizeOptionalText(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private async Task<int> CountUsersInRoleAsync(string roleId, CancellationToken cancellationToken)
        {
            return await _db.Set<IdentityUserRole<string>>()
                .AsNoTracking()
                .CountAsync(x => x.RoleId == roleId, cancellationToken);
        }

        private async Task EnsureSystemAdministratorPermissionsAsync()
        {
            var systemAdministratorRole = await _roleManager.FindByNameAsync(SystemAdministratorRoleName);
            if (systemAdministratorRole == null)
            {
                return;
            }

            var permissionIds = await _db.Permissions
                .AsNoTracking()
                .Where(x => x.IsActive)
                .Select(x => x.Id)
                .ToListAsync();

            if (permissionIds.Count == 0)
            {
                return;
            }

            var existingPermissionIds = await _db.RolePermissions
                .AsNoTracking()
                .Where(x => x.RoleId == systemAdministratorRole.Id)
                .Select(x => x.PermissionId)
                .ToListAsync();

            var existingSet = existingPermissionIds.ToHashSet();
            foreach (var permissionId in permissionIds.Where(x => !existingSet.Contains(x)))
            {
                _db.RolePermissions.Add(new RolePermission
                {
                    RoleId = systemAdministratorRole.Id,
                    PermissionId = permissionId,
                    CreatedAt = DateTime.UtcNow
                });
            }

            if (_db.ChangeTracker.HasChanges())
            {
                await _db.SaveChangesAsync();
                await SyncRolePermissionClaimsAsync(systemAdministratorRole, CancellationToken.None);
            }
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
