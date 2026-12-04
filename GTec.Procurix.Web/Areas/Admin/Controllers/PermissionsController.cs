using GTec.Application.Common.Models;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize]
    [Route("Admin/[controller]/[action]")]
    [Route("Admin/Permission/[action]")]
    public class PermissionsController : Controller
    {
        private const string RoleDisplayNameProperty = "DisplayName";

        private readonly ApplicationDbContext _db;
        private readonly RoleManager<IdentityRole> _roleManager;

        public PermissionsController(ApplicationDbContext db, RoleManager<IdentityRole> roleManager)
        {
            _db = db;
            _roleManager = roleManager;
        }

        [HttpGet]
        [Authorize(Policy = "Admin.Permissions.View")]
        public async Task<IActionResult> Index(PermissionListFilterViewModel filter, CancellationToken cancellationToken)
        {
            await EnsureDefaultPermissionsAsync(cancellationToken);

            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : Math.Min(filter.PageSize, 100);

            var sortField = (filter.SortField ?? "ModuleCode").Trim();
            if (sortField is not ("ModuleCode" or "PermissionCode" or "PermissionName" or "RoleCount" or "IsActive"))
            {
                sortField = "ModuleCode";
            }

            var sortDescending = string.Equals(filter.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);
            filter.SortField = sortField;
            filter.SortDirection = sortDescending ? "desc" : "asc";

            var query = _db.Permissions.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.ModuleCode.Contains(keyword) ||
                    x.PermissionCode.Contains(keyword) ||
                    x.PermissionName.Contains(keyword) ||
                    (x.Description != null && x.Description.Contains(keyword)));
            }

            if (!string.IsNullOrWhiteSpace(filter.ModuleCode))
            {
                var moduleCode = filter.ModuleCode.Trim();
                query = query.Where(x => x.ModuleCode == moduleCode);
            }

            if (filter.IsActive.HasValue)
            {
                query = query.Where(x => x.IsActive == filter.IsActive.Value);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var permissionRowsQuery = query.Select(x => new
            {
                Permission = x,
                RoleCount = _db.RolePermissions.Count(rolePermission => rolePermission.PermissionId == x.Id)
            });

            permissionRowsQuery = sortField switch
            {
                "PermissionCode" => sortDescending
                    ? permissionRowsQuery.OrderByDescending(x => x.Permission.PermissionCode).ThenByDescending(x => x.Permission.ModuleCode)
                    : permissionRowsQuery.OrderBy(x => x.Permission.PermissionCode).ThenBy(x => x.Permission.ModuleCode),
                "PermissionName" => sortDescending
                    ? permissionRowsQuery.OrderByDescending(x => x.Permission.PermissionName).ThenByDescending(x => x.Permission.PermissionCode)
                    : permissionRowsQuery.OrderBy(x => x.Permission.PermissionName).ThenBy(x => x.Permission.PermissionCode),
                "RoleCount" => sortDescending
                    ? permissionRowsQuery.OrderByDescending(x => x.RoleCount).ThenByDescending(x => x.Permission.ModuleCode).ThenByDescending(x => x.Permission.PermissionCode)
                    : permissionRowsQuery.OrderBy(x => x.RoleCount).ThenBy(x => x.Permission.ModuleCode).ThenBy(x => x.Permission.PermissionCode),
                "IsActive" => sortDescending
                    ? permissionRowsQuery.OrderByDescending(x => x.Permission.IsActive).ThenByDescending(x => x.Permission.ModuleCode).ThenByDescending(x => x.Permission.PermissionCode)
                    : permissionRowsQuery.OrderBy(x => x.Permission.IsActive).ThenBy(x => x.Permission.ModuleCode).ThenBy(x => x.Permission.PermissionCode),
                _ => sortDescending
                    ? permissionRowsQuery.OrderByDescending(x => x.Permission.ModuleCode).ThenByDescending(x => x.Permission.SortOrder).ThenByDescending(x => x.Permission.PermissionCode)
                    : permissionRowsQuery.OrderBy(x => x.Permission.ModuleCode).ThenBy(x => x.Permission.SortOrder).ThenBy(x => x.Permission.PermissionCode)
            };

            var rows = await permissionRowsQuery
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .ToListAsync(cancellationToken);

            var items = rows.Select(x => new PermissionListItemViewModel
            {
                Id = x.Permission.Id,
                ModuleCode = x.Permission.ModuleCode,
                PermissionCode = x.Permission.PermissionCode,
                PermissionName = x.Permission.PermissionName,
                Description = x.Permission.Description,
                SortOrder = x.Permission.SortOrder,
                IsSystemPermission = x.Permission.IsSystemPermission,
                IsActive = x.Permission.IsActive,
                RoleCount = x.RoleCount
            }).ToList();

            await LoadModuleOptionsAsync(filter.ModuleCode, cancellationToken);
            ViewBag.Filter = filter;

            return View(new PagedResult<PermissionListItemViewModel>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            });
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Admin.Permissions.View")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var model = await BuildDetailsViewModelAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["PermissionError"] = "找不到指定的權限。";
                return RedirectToAction(nameof(Index), new { key = "system_config_03" });
            }

            return View(model);
        }

        [HttpGet]
        [Authorize(Policy = "Admin.Permissions.Create")]
        public IActionResult Create()
        {
            return View(new PermissionEditViewModel
            {
                IsActive = true,
                SortOrder = 0
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Admin.Permissions.Create")]
        public async Task<IActionResult> Create(PermissionEditViewModel model, CancellationToken cancellationToken)
        {
            NormalizeModel(model);

            if (await _db.Permissions.AsNoTracking().AnyAsync(x => x.PermissionCode == model.PermissionCode, cancellationToken))
            {
                ModelState.AddModelError(nameof(PermissionEditViewModel.PermissionCode), "此權限代碼已存在。 ");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var permission = new Permission
            {
                ModuleCode = model.ModuleCode,
                PermissionCode = model.PermissionCode,
                PermissionName = model.PermissionName,
                Description = model.Description,
                SortOrder = model.SortOrder,
                IsSystemPermission = model.IsSystemPermission,
                IsActive = model.IsActive,
                CreatedAt = DateTime.UtcNow
            };

            _db.Permissions.Add(permission);
            await _db.SaveChangesAsync(cancellationToken);

            TempData["PermissionSuccess"] = "權限已新增。";
            return RedirectToAction(nameof(Index), new { key = "system_config_03" });
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Admin.Permissions.Edit")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            var permission = await _db.Permissions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (permission == null)
            {
                TempData["PermissionError"] = "找不到指定的權限。";
                return RedirectToAction(nameof(Index), new { key = "system_config_03" });
            }

            var roleCount = await _db.RolePermissions.AsNoTracking().CountAsync(x => x.PermissionId == id, cancellationToken);

            return View(new PermissionEditViewModel
            {
                Id = permission.Id,
                ModuleCode = permission.ModuleCode,
                PermissionCode = permission.PermissionCode,
                PermissionName = permission.PermissionName,
                Description = permission.Description,
                SortOrder = permission.SortOrder,
                IsSystemPermission = permission.IsSystemPermission,
                IsActive = permission.IsActive,
                RoleCount = roleCount,
                CreatedAt = permission.CreatedAt,
                UpdatedAt = permission.UpdatedAt
            });
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Admin.Permissions.Edit")]
        public async Task<IActionResult> Edit(int id, PermissionEditViewModel model, CancellationToken cancellationToken)
        {
            if (id != model.Id)
            {
                return NotFound();
            }

            NormalizeModel(model);

            var permission = await _db.Permissions.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (permission == null)
            {
                TempData["PermissionError"] = "找不到指定的權限。";
                return RedirectToAction(nameof(Index), new { key = "system_config_03" });
            }

            model.RoleCount = await _db.RolePermissions.AsNoTracking().CountAsync(x => x.PermissionId == id, cancellationToken);
            model.CreatedAt = permission.CreatedAt;
            model.UpdatedAt = permission.UpdatedAt;
            var originalPermissionCode = permission.PermissionCode;

            if (await _db.Permissions.AsNoTracking().AnyAsync(x => x.Id != id && x.PermissionCode == model.PermissionCode, cancellationToken))
            {
                ModelState.AddModelError(nameof(PermissionEditViewModel.PermissionCode), "此權限代碼已存在。 ");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            permission.ModuleCode = model.ModuleCode;
            permission.PermissionCode = model.PermissionCode;
            permission.PermissionName = model.PermissionName;
            permission.Description = model.Description;
            permission.SortOrder = model.SortOrder;
            permission.IsSystemPermission = model.IsSystemPermission;
            permission.IsActive = model.IsActive;
            permission.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
            await SyncRoleClaimsForPermissionAsync(permission.Id, originalPermissionCode, cancellationToken);

            TempData["PermissionSuccess"] = "權限已更新。";
            return RedirectToAction(nameof(Details), new { id = permission.Id, key = "system_config_03" });
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Admin.Permissions.Delete")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var permission = await _db.Permissions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (permission == null)
            {
                TempData["PermissionError"] = "找不到指定的權限。";
                return RedirectToAction(nameof(Index), new { key = "system_config_03" });
            }

            var roleCount = await _db.RolePermissions.AsNoTracking().CountAsync(x => x.PermissionId == id, cancellationToken);

            return View(new PermissionDeleteViewModel
            {
                Id = permission.Id,
                ModuleCode = permission.ModuleCode,
                PermissionCode = permission.PermissionCode,
                PermissionName = permission.PermissionName,
                IsSystemPermission = permission.IsSystemPermission,
                RoleCount = roleCount
            });
        }

        [HttpPost("{id:int}")]
        [ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Admin.Permissions.Delete")]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            var permission = await _db.Permissions.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (permission == null)
            {
                TempData["PermissionError"] = "找不到指定的權限。";
                return RedirectToAction(nameof(Index), new { key = "system_config_03" });
            }

            var roleCount = await _db.RolePermissions.AsNoTracking().CountAsync(x => x.PermissionId == id, cancellationToken);
            if (permission.IsSystemPermission || roleCount > 0)
            {
                TempData["PermissionError"] = "系統預設權限或已被角色使用的權限不可刪除。";
                return RedirectToAction(nameof(Delete), new { id = permission.Id, key = "system_config_03" });
            }

            _db.Permissions.Remove(permission);
            await _db.SaveChangesAsync(cancellationToken);

            TempData["PermissionSuccess"] = "權限已刪除。";
            return RedirectToAction(nameof(Index), new { key = "system_config_03" });
        }

        private async Task<PermissionDetailsViewModel?> BuildDetailsViewModelAsync(int id, CancellationToken cancellationToken)
        {
            var permission = await _db.Permissions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (permission == null)
            {
                return null;
            }

            var roles = await (from rolePermission in _db.RolePermissions.AsNoTracking()
                               join role in _db.Roles.AsNoTracking() on rolePermission.RoleId equals role.Id
                               where rolePermission.PermissionId == id
                               orderby EF.Property<string?>(role, RoleDisplayNameProperty) ?? role.Name
                               select new PermissionRoleItemViewModel
                               {
                                   RoleId = role.Id,
                                   RoleName = role.Name ?? string.Empty,
                                   RoleDisplayName = EF.Property<string?>(role, RoleDisplayNameProperty) ?? role.Name ?? string.Empty,
                                   CreatedAt = rolePermission.CreatedAt
                               })
                .ToListAsync(cancellationToken);

            return new PermissionDetailsViewModel
            {
                Id = permission.Id,
                ModuleCode = permission.ModuleCode,
                PermissionCode = permission.PermissionCode,
                PermissionName = permission.PermissionName,
                Description = permission.Description,
                SortOrder = permission.SortOrder,
                IsSystemPermission = permission.IsSystemPermission,
                IsActive = permission.IsActive,
                RoleCount = roles.Count,
                CreatedAt = permission.CreatedAt,
                UpdatedAt = permission.UpdatedAt,
                Roles = roles
            };
        }

        private async Task LoadModuleOptionsAsync(string? selectedModuleCode, CancellationToken cancellationToken)
        {
            var modules = await _db.Permissions.AsNoTracking()
                .Select(x => x.ModuleCode)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync(cancellationToken);

            ViewBag.ModuleOptions = modules.Select(x => new SelectListItem
            {
                Text = x,
                Value = x,
                Selected = string.Equals(x, selectedModuleCode, StringComparison.OrdinalIgnoreCase)
            }).ToList();
        }

        private static void NormalizeModel(PermissionEditViewModel model)
        {
            model.ModuleCode = model.ModuleCode?.Trim() ?? string.Empty;
            model.PermissionCode = model.PermissionCode?.Trim() ?? string.Empty;
            model.PermissionName = model.PermissionName?.Trim() ?? string.Empty;
            model.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();
        }

        private async Task EnsureDefaultPermissionsAsync(CancellationToken cancellationToken)
        {
            if (await _db.Permissions.AnyAsync(cancellationToken))
            {
                return;
            }

            // 實際預設資料由 EF Core HasData / Migration 建立；此方法保留為未執行 Migration 時的保護點。
        }

        private async Task SyncRoleClaimsForPermissionAsync(int permissionId, string originalPermissionCode, CancellationToken cancellationToken)
        {
            var rows = await (from rolePermission in _db.RolePermissions.AsNoTracking()
                              join permission in _db.Permissions.AsNoTracking() on rolePermission.PermissionId equals permission.Id
                              where rolePermission.PermissionId == permissionId
                              select new
                              {
                                  rolePermission.RoleId,
                                  permission.PermissionCode,
                                  permission.IsActive
                              })
                .ToListAsync(cancellationToken);

            foreach (var row in rows)
            {
                var role = await _roleManager.FindByIdAsync(row.RoleId);
                if (role == null)
                {
                    continue;
                }

                var claims = await _roleManager.GetClaimsAsync(role);
                foreach (var oldClaim in claims.Where(x => x.Type == "Permission" && x.Value == originalPermissionCode && x.Value != row.PermissionCode).ToList())
                {
                    await _roleManager.RemoveClaimAsync(role, oldClaim);
                }

                var existing = claims.FirstOrDefault(x => x.Type == "Permission" && x.Value == row.PermissionCode);
                if (row.IsActive && existing == null)
                {
                    await _roleManager.AddClaimAsync(role, new System.Security.Claims.Claim("Permission", row.PermissionCode));
                }
                else if (!row.IsActive && existing != null)
                {
                    await _roleManager.RemoveClaimAsync(role, existing);
                }
            }
        }
    }
}
