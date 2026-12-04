using GTec.Domain.Authorization;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace GTec.Procurix.Web.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize]
    [Route("Admin/[controller]/[action]")]
    public sealed class ProjectRolePermissionsController : Controller
    {
        private const string ProjectMemberRoleCodeType = "PROJECT_MEMBER_ROLE";
        private readonly ApplicationDbContext _db;

        public ProjectRolePermissionsController(ApplicationDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        [Authorize(Policy = "Admin.Roles.AssignPermissions")]
        public async Task<IActionResult> Index(int? memberRoleId, CancellationToken cancellationToken)
        {
            var model = await BuildViewModelAsync(memberRoleId, cancellationToken);
            if (model == null)
            {
                TempData["ProjectRolePermissionError"] = "找不到 PROJECT_MEMBER_ROLE，請先確認專案角色代碼清單。";
                return RedirectToAction("Index", "Roles", new { area = "Admin", key = "system_config_02" });
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Admin.Roles.AssignPermissions")]
        public async Task<IActionResult> Save(
            int selectedMemberRoleId,
            List<int>? selectedPermissionIds,
            string? submitMode,
            CancellationToken cancellationToken)
        {
            var role = await _db.CommonCodes
                .SingleOrDefaultAsync(x => x.Id == selectedMemberRoleId && x.CodeType == ProjectMemberRoleCodeType, cancellationToken);

            if (role == null)
            {
                TempData["ProjectRolePermissionError"] = "找不到指定的專案角色。";
                return RedirectToAction(nameof(Index), new { key = "system_config_05" });
            }

            var catalogCodes = ProjectPermissionCatalog.PermissionCodes.ToArray();
            var validPermissions = await _db.Permissions
                .Where(x => catalogCodes.Contains(x.PermissionCode) && x.IsActive)
                .Select(x => new { x.Id, x.PermissionCode })
                .ToListAsync(cancellationToken);

            var validPermissionIds = validPermissions.Select(x => x.Id).ToHashSet();
            HashSet<int> desiredPermissionIds;

            if (string.Equals(submitMode, "restore-preset", StringComparison.OrdinalIgnoreCase))
            {
                var presetCodes = ProjectMemberRolePermissionMatrix.Find(role.Code)?.PermissionCodes
                    ?? Array.Empty<string>();
                var presetCodeSet = presetCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
                desiredPermissionIds = validPermissions
                    .Where(x => presetCodeSet.Contains(x.PermissionCode))
                    .Select(x => x.Id)
                    .ToHashSet();
            }
            else
            {
                desiredPermissionIds = (selectedPermissionIds ?? new List<int>())
                    .Where(validPermissionIds.Contains)
                    .ToHashSet();
            }

            var rows = await _db.ProjectMemberRolePermissions
                .Where(x => x.MemberRoleId == role.Id && validPermissionIds.Contains(x.PermissionId))
                .OrderByDescending(x => x.DeletedAt == null)
                .ThenByDescending(x => x.UpdatedAt ?? x.CreatedAt)
                .ThenByDescending(x => x.Id)
                .ToListAsync(cancellationToken);

            var auditEmployeeId = await GetCurrentEmployeeIdAsync(cancellationToken);
            var now = DateTime.UtcNow;

            foreach (var permissionId in validPermissionIds)
            {
                var permissionRows = rows.Where(x => x.PermissionId == permissionId).ToList();
                var currentRow = permissionRows.FirstOrDefault(x => x.DeletedAt == null);

                if (desiredPermissionIds.Contains(permissionId))
                {
                    if (currentRow != null)
                    {
                        if (!currentRow.IsActive)
                        {
                            currentRow.IsActive = true;
                            currentRow.UpdatedAt = now;
                            currentRow.UpdatedById = auditEmployeeId;
                        }

                        continue;
                    }

                    var historyRow = permissionRows.FirstOrDefault();
                    if (historyRow != null)
                    {
                        historyRow.IsActive = true;
                        historyRow.DeletedAt = null;
                        historyRow.DeletedById = null;
                        historyRow.UpdatedAt = now;
                        historyRow.UpdatedById = auditEmployeeId;
                    }
                    else
                    {
                        _db.ProjectMemberRolePermissions.Add(new ProjectMemberRolePermission
                        {
                            MemberRoleId = role.Id,
                            PermissionId = permissionId,
                            IsActive = true,
                            CreatedAt = now,
                            CreatedById = auditEmployeeId
                        });
                    }
                }
                else if (currentRow != null)
                {
                    currentRow.IsActive = false;
                    currentRow.DeletedAt = now;
                    currentRow.DeletedById = auditEmployeeId;
                    currentRow.UpdatedAt = now;
                    currentRow.UpdatedById = auditEmployeeId;
                }
            }

            await _db.SaveChangesAsync(cancellationToken);

            TempData["ProjectRolePermissionSuccess"] = string.Equals(submitMode, "restore-preset", StringComparison.OrdinalIgnoreCase)
                ? $"已將「{role.Name}」恢復為 236 建議權限矩陣。"
                : $"已儲存「{role.Name}」的專案角色權限。";

            return RedirectToAction(nameof(Index), new { memberRoleId = role.Id, key = "system_config_05" });
        }

        private async Task<ProjectRolePermissionEditViewModel?> BuildViewModelAsync(
            int? selectedMemberRoleId,
            CancellationToken cancellationToken)
        {
            var roles = await _db.CommonCodes
                .AsNoTracking()
                .Where(x => x.CodeType == ProjectMemberRoleCodeType)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name)
                .ToListAsync(cancellationToken);

            if (roles.Count == 0)
            {
                return null;
            }

            var selectedRole = roles.FirstOrDefault(x => x.Id == selectedMemberRoleId)
                ?? roles.FirstOrDefault(x => x.IsActive)
                ?? roles[0];

            var catalogCodes = ProjectPermissionCatalog.PermissionCodes.ToArray();
            var databasePermissions = await _db.Permissions
                .AsNoTracking()
                .Where(x => catalogCodes.Contains(x.PermissionCode))
                .ToListAsync(cancellationToken);

            var databasePermissionByCode = databasePermissions
                .ToDictionary(x => x.PermissionCode, StringComparer.OrdinalIgnoreCase);

            var currentRows = await _db.ProjectMemberRolePermissions
                .AsNoTracking()
                .Where(x => x.IsActive && x.DeletedAt == null)
                .Select(x => new { x.MemberRoleId, x.PermissionId })
                .ToListAsync(cancellationToken);

            var activeDatabasePermissionIds = databasePermissions
                .Where(x => x.IsActive)
                .Select(x => x.Id)
                .ToHashSet();

            var effectiveCurrentRows = currentRows
                .Where(x => activeDatabasePermissionIds.Contains(x.PermissionId))
                .ToList();

            var currentIdsByRole = effectiveCurrentRows
                .GroupBy(x => x.MemberRoleId)
                .ToDictionary(x => x.Key, x => x.Select(y => y.PermissionId).ToHashSet());

            var selectedIds = currentIdsByRole.TryGetValue(selectedRole.Id, out var selectedRoleIds)
                ? selectedRoleIds
                : new HashSet<int>();

            var preset = ProjectMemberRolePermissionMatrix.Find(selectedRole.Code);
            var presetCodes = (preset?.PermissionCodes ?? Array.Empty<string>())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var groups = ProjectPermissionCatalog.MatrixPermissions
                .OrderBy(x => x.SortOrder)
                .GroupBy(x => x.GroupName)
                .Select(group => new ProjectRolePermissionGroupViewModel
                {
                    GroupName = group.Key,
                    Permissions = group.Select(definition =>
                    {
                        databasePermissionByCode.TryGetValue(definition.PermissionCode, out var permission);
                        return new ProjectRolePermissionItemViewModel
                        {
                            Id = permission?.Id ?? definition.Id,
                            PermissionCode = definition.PermissionCode,
                            PermissionName = definition.PermissionName,
                            ShortName = definition.ShortName,
                            Description = definition.Description,
                            SortOrder = definition.SortOrder,
                            ExistsInDatabase = permission?.IsActive == true,
                            IsSelected = permission != null && selectedIds.Contains(permission.Id),
                            IsPreset = presetCodes.Contains(definition.PermissionCode)
                        };
                    }).ToList()
                })
                .ToList();

            var currentCodesByRole = effectiveCurrentRows
                .Join(databasePermissions.Where(x => x.IsActive),
                    row => row.PermissionId,
                    permission => permission.Id,
                    (row, permission) => new { row.MemberRoleId, permission.PermissionCode })
                .GroupBy(x => x.MemberRoleId)
                .ToDictionary(
                    x => x.Key,
                    x => x.Select(y => y.PermissionCode).ToHashSet(StringComparer.OrdinalIgnoreCase));

            var roleItems = roles.Select(role =>
            {
                var rolePreset = ProjectMemberRolePermissionMatrix.Find(role.Code);
                var rolePresetSet = (rolePreset?.PermissionCodes ?? Array.Empty<string>())
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                var roleCurrentSet = currentCodesByRole.TryGetValue(role.Id, out var codes)
                    ? codes
                    : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                return new ProjectRolePermissionRoleItemViewModel
                {
                    Id = role.Id,
                    Code = role.Code,
                    Name = role.Name,
                    Description = role.Description,
                    SortOrder = role.SortOrder,
                    IsActive = role.IsActive,
                    CurrentPermissionCount = roleCurrentSet.Count,
                    PresetPermissionCount = rolePresetSet.Count,
                    MatchesPreset = roleCurrentSet.SetEquals(rolePresetSet)
                };
            }).ToList();

            var selectedCurrentCodes = currentCodesByRole.TryGetValue(selectedRole.Id, out var selectedCodes)
                ? selectedCodes
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            return new ProjectRolePermissionEditViewModel
            {
                SelectedMemberRoleId = selectedRole.Id,
                SelectedRoleCode = selectedRole.Code,
                SelectedRoleName = selectedRole.Name,
                SelectedRoleDescription = selectedRole.Description,
                SelectedRoleIsActive = selectedRole.IsActive,
                PresetSummary = preset?.Summary ?? "此角色尚未定義 236 建議矩陣。",
                SelectedPermissionIds = selectedIds.ToList(),
                Roles = roleItems,
                Groups = groups,
                MissingPresetPermissionCodes = presetCodes.Except(selectedCurrentCodes, StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList(),
                ExtraPermissionCodes = selectedCurrentCodes.Except(presetCodes, StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList()
            };
        }

        private async Task<long?> GetCurrentEmployeeIdAsync(CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return null;
            }

            return await _db.UserProfiles
                .AsNoTracking()
                .Where(x => x.UserId == userId)
                .Select(x => x.EmployeeId.HasValue ? (long?)x.EmployeeId.Value : null)
                .SingleOrDefaultAsync(cancellationToken);
        }
    }
}
