using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Iso
{
    public class IsoRecordAccessService : IIsoRecordAccessService
    {
        private static readonly HashSet<string> AdminRoleNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "Admin",
            "Administrator",
            "Administrators",
            "SuperAdmin",
            "SystemAdmin",
            "系統管理員",
            "管理員",
            "ISOAdmin",
            "IsoAdmin",
            "ISO管理員",
            "ISO.Record.Admin",
            "IsoRecordAdmin"
        };

        private readonly ApplicationDbContext _db;

        public IsoRecordAccessService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IsoRecordAccessResultDto> GetRecordAccessAsync(
            int recordDocumentId,
            string? currentUserId,
            CancellationToken cancellationToken = default)
        {
            var userScope = await BuildUserScopeAsync(currentUserId, cancellationToken);
            var record = await _db.IsoRecordDocuments
                .AsNoTracking()
                .Include(x => x.SourceDocument)
                .Where(x => x.Id == recordDocumentId)
                .Select(x => new RecordScope
                {
                    Id = x.Id,
                    SourceDocumentId = x.SourceDocumentId,
                    SourceCategoryId = x.SourceDocument.CategoryId,
                    OwnerDepartmentId = x.OwnerDepartmentId,
                    ProjectId = x.ProjectId,
                    AccessLevel = x.AccessLevel,
                    CreatedById = x.CreatedById,
                    IsActive = x.IsActive,
                    DeletedAt = x.DeletedAt
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (record == null || !record.IsActive || record.DeletedAt.HasValue)
            {
                return new IsoRecordAccessResultDto
                {
                    RecordDocumentId = recordDocumentId,
                    Reason = "找不到指定的 ISO 記錄文件，或文件已停用。"
                };
            }

            if (userScope.IsAdmin)
            {
                return CreateFullAccess(record.Id, record.SourceDocumentId, "ISO 記錄管理員");
            }

            var targetKeys = userScope.TargetKeys;
            var specificPermissions = await _db.IsoRecordDocumentPermissions
                .AsNoTracking()
                .Where(x => x.RecordDocumentId == record.Id && x.IsActive)
                .ToListAsync(cancellationToken);

            if (specificPermissions.Count > 0)
            {
                var matchedSpecific = specificPermissions
                    .Where(x => targetKeys.Contains(TargetKey(x.PermissionTargetType, x.PermissionTargetId)))
                    .ToList();

                return CreateAccessFromSpecificPermissions(record.Id, record.SourceDocumentId, matchedSpecific, "單檔權限設定");
            }

            var sourceRules = await _db.IsoRecordDocumentDefaultPermissions
                .AsNoTracking()
                .Where(x => x.IsActive && !x.DeletedAt.HasValue && x.SourceDocumentId == record.SourceDocumentId)
                .OrderBy(x => x.Priority)
                .ToListAsync(cancellationToken);

            if (sourceRules.Count > 0)
            {
                var matchedSourceRules = sourceRules
                    .Where(x => targetKeys.Contains(TargetKey(x.PermissionTargetType, x.PermissionTargetId)))
                    .ToList();

                return CreateAccessFromDefaultPermissions(record.Id, record.SourceDocumentId, matchedSourceRules, "來源標準表單預設權限");
            }

            var categoryRules = record.SourceCategoryId.HasValue
                ? await _db.IsoRecordDocumentDefaultPermissions
                    .AsNoTracking()
                    .Where(x => x.IsActive && !x.DeletedAt.HasValue && !x.SourceDocumentId.HasValue && x.CategoryId == record.SourceCategoryId.Value)
                    .OrderBy(x => x.Priority)
                    .ToListAsync(cancellationToken)
                : new List<GTec.Domain.Entities.IsoRecordDocumentDefaultPermission>();

            if (categoryRules.Count > 0)
            {
                var matchedCategoryRules = categoryRules
                    .Where(x => targetKeys.Contains(TargetKey(x.PermissionTargetType, x.PermissionTargetId)))
                    .ToList();

                return CreateAccessFromDefaultPermissions(record.Id, record.SourceDocumentId, matchedCategoryRules, "ISO 分類預設權限");
            }

            return CreateAccessFromAccessLevel(record, userScope);
        }

        public async Task<IsoRecordAccessResultDto> GetCreateAccessAsync(
            int sourceDocumentId,
            string? currentUserId,
            CancellationToken cancellationToken = default)
        {
            var userScope = await BuildUserScopeAsync(currentUserId, cancellationToken);
            var sourceDocument = await _db.IsoDocumentMasters
                .AsNoTracking()
                .Where(x => x.Id == sourceDocumentId && x.IsActive)
                .Select(x => new
                {
                    x.Id,
                    x.CategoryId
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (sourceDocument == null)
            {
                return new IsoRecordAccessResultDto
                {
                    SourceDocumentId = sourceDocumentId,
                    Reason = "找不到指定的來源標準表單。"
                };
            }

            if (userScope.IsAdmin)
            {
                return new IsoRecordAccessResultDto
                {
                    SourceDocumentId = sourceDocumentId,
                    CanCreate = true,
                    CanView = true,
                    CanDownload = true,
                    CanEdit = true,
                    CanVoid = true,
                    CanManagePermission = true,
                    Reason = "ISO 記錄管理員"
                };
            }

            var targetKeys = userScope.TargetKeys;

            var sourceRules = await _db.IsoRecordDocumentDefaultPermissions
                .AsNoTracking()
                .Where(x => x.IsActive && !x.DeletedAt.HasValue && x.SourceDocumentId == sourceDocumentId)
                .OrderBy(x => x.Priority)
                .ToListAsync(cancellationToken);

            if (sourceRules.Count > 0)
            {
                var matched = sourceRules
                    .Where(x => targetKeys.Contains(TargetKey(x.PermissionTargetType, x.PermissionTargetId)))
                    .ToList();

                return CreateAccessFromDefaultPermissions(null, sourceDocumentId, matched, "來源標準表單預設權限");
            }

            var categoryRules = await _db.IsoRecordDocumentDefaultPermissions
                .AsNoTracking()
                .Where(x => x.IsActive && !x.DeletedAt.HasValue && !x.SourceDocumentId.HasValue && x.CategoryId == sourceDocument.CategoryId)
                .OrderBy(x => x.Priority)
                .ToListAsync(cancellationToken);

            if (categoryRules.Count > 0)
            {
                var matched = categoryRules
                    .Where(x => targetKeys.Contains(TargetKey(x.PermissionTargetType, x.PermissionTargetId)))
                    .ToList();

                return CreateAccessFromDefaultPermissions(null, sourceDocumentId, matched, "ISO 分類預設權限");
            }

            return new IsoRecordAccessResultDto
            {
                SourceDocumentId = sourceDocumentId,
                CanCreate = !string.IsNullOrWhiteSpace(currentUserId),
                Reason = string.IsNullOrWhiteSpace(currentUserId)
                    ? "尚未登入，無法歸檔。"
                    : "未設定預設權限，允許已登入使用者歸檔。"
            };
        }

        public async Task<IReadOnlyCollection<int>?> GetAccessibleRecordDocumentIdsAsync(
            string? currentUserId,
            string action,
            CancellationToken cancellationToken = default)
        {
            var userScope = await BuildUserScopeAsync(currentUserId, cancellationToken);

            if (userScope.IsAdmin)
            {
                return null;
            }

            var records = await _db.IsoRecordDocuments
                .AsNoTracking()
                .Include(x => x.SourceDocument)
                .Where(x => x.IsActive && !x.DeletedAt.HasValue)
                .Select(x => new RecordScope
                {
                    Id = x.Id,
                    SourceDocumentId = x.SourceDocumentId,
                    SourceCategoryId = x.SourceDocument.CategoryId,
                    OwnerDepartmentId = x.OwnerDepartmentId,
                    ProjectId = x.ProjectId,
                    AccessLevel = x.AccessLevel,
                    CreatedById = x.CreatedById,
                    IsActive = x.IsActive,
                    DeletedAt = x.DeletedAt
                })
                .ToListAsync(cancellationToken);

            if (records.Count == 0)
            {
                return Array.Empty<int>();
            }

            var recordIds = records.Select(x => x.Id).ToList();
            var sourceDocumentIds = records.Select(x => x.SourceDocumentId).Distinct().ToList();
            var categoryIds = records.Select(x => x.SourceCategoryId).Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToList();

            var specificPermissions = await _db.IsoRecordDocumentPermissions
                .AsNoTracking()
                .Where(x => recordIds.Contains(x.RecordDocumentId) && x.IsActive)
                .ToListAsync(cancellationToken);

            var defaultPermissions = await _db.IsoRecordDocumentDefaultPermissions
                .AsNoTracking()
                .Where(x => x.IsActive && !x.DeletedAt.HasValue &&
                    ((x.SourceDocumentId.HasValue && sourceDocumentIds.Contains(x.SourceDocumentId.Value)) ||
                     (x.CategoryId.HasValue && categoryIds.Contains(x.CategoryId.Value))))
                .OrderBy(x => x.Priority)
                .ToListAsync(cancellationToken);

            var allowedIds = new List<int>();

            foreach (var record in records)
            {
                if (CanPerform(record, userScope, action, specificPermissions, defaultPermissions))
                {
                    allowedIds.Add(record.Id);
                }
            }

            return allowedIds;
        }

        private async Task<UserScope> BuildUserScopeAsync(string? currentUserId, CancellationToken cancellationToken)
        {
            var scope = new UserScope
            {
                UserId = currentUserId
            };

            if (string.IsNullOrWhiteSpace(currentUserId))
            {
                return scope;
            }

            scope.TargetKeys.Add(TargetKey("User", currentUserId));

            var roles = await _db.UserRoles
                .AsNoTracking()
                .Where(x => x.UserId == currentUserId)
                .Join(_db.Roles.AsNoTracking(), ur => ur.RoleId, r => r.Id, (ur, r) => new { r.Id, r.Name })
                .ToListAsync(cancellationToken);

            foreach (var role in roles)
            {
                if (!string.IsNullOrWhiteSpace(role.Id))
                {
                    scope.RoleIds.Add(role.Id);
                    scope.TargetKeys.Add(TargetKey("Role", role.Id));
                }

                if (!string.IsNullOrWhiteSpace(role.Name))
                {
                    scope.RoleNames.Add(role.Name);
                }
            }

            scope.IsAdmin = scope.RoleNames.Any(x => AdminRoleNames.Contains(x));

            var userEmail = await _db.Users
                .AsNoTracking()
                .Where(x => x.Id == currentUserId)
                .Select(x => x.Email)
                .FirstOrDefaultAsync(cancellationToken);

            var employeeIds = await _db.UserProfiles
                .AsNoTracking()
                .Where(x => x.UserId == currentUserId && x.EmployeeId.HasValue)
                .Select(x => x.EmployeeId!.Value)
                .ToListAsync(cancellationToken);

            var employeeQuery = _db.Employees.AsNoTracking().Where(x => x.IsActive);

            if (employeeIds.Count > 0 && !string.IsNullOrWhiteSpace(userEmail))
            {
                employeeQuery = employeeQuery.Where(x => employeeIds.Contains(x.Id) || x.Email == userEmail);
            }
            else if (employeeIds.Count > 0)
            {
                employeeQuery = employeeQuery.Where(x => employeeIds.Contains(x.Id));
            }
            else if (!string.IsNullOrWhiteSpace(userEmail))
            {
                employeeQuery = employeeQuery.Where(x => x.Email == userEmail);
            }
            else
            {
                employeeQuery = employeeQuery.Where(x => false);
            }

            var departmentCodes = await employeeQuery
                .Where(x => x.DepartmentId != null && x.DepartmentId != "")
                .Select(x => x.DepartmentId!)
                .Distinct()
                .ToListAsync(cancellationToken);

            if (departmentCodes.Count > 0)
            {
                var departments = await _db.Departments
                    .AsNoTracking()
                    .Where(x => departmentCodes.Contains(x.DepartmentCode) || departmentCodes.Contains(x.Id.ToString()))
                    .Select(x => x.Id)
                    .ToListAsync(cancellationToken);

                foreach (var departmentId in departments)
                {
                    scope.DepartmentIds.Add(departmentId);
                    scope.TargetKeys.Add(TargetKey("Department", departmentId.ToString()));
                }
            }

            var projectIds = await _db.ProjectUsers
                .AsNoTracking()
                .Where(x => x.UserId == currentUserId && x.IsActive)
                .Select(x => x.ProjectId)
                .Distinct()
                .ToListAsync(cancellationToken);

            foreach (var projectId in projectIds)
            {
                scope.ProjectIds.Add(projectId);
            }

            return scope;
        }

        private static IsoRecordAccessResultDto CreateFullAccess(int recordDocumentId, int sourceDocumentId, string reason)
        {
            return new IsoRecordAccessResultDto
            {
                RecordDocumentId = recordDocumentId,
                SourceDocumentId = sourceDocumentId,
                CanView = true,
                CanDownload = true,
                CanCreate = true,
                CanEdit = true,
                CanVoid = true,
                CanManagePermission = true,
                Reason = reason
            };
        }

        private static IsoRecordAccessResultDto CreateAccessFromSpecificPermissions(
            int recordDocumentId,
            int sourceDocumentId,
            IReadOnlyCollection<GTec.Domain.Entities.IsoRecordDocumentPermission> permissions,
            string reason)
        {
            return new IsoRecordAccessResultDto
            {
                RecordDocumentId = recordDocumentId,
                SourceDocumentId = sourceDocumentId,
                CanView = permissions.Any(x => x.CanView),
                CanDownload = permissions.Any(x => x.CanDownload),
                CanEdit = permissions.Any(x => x.CanEdit),
                CanVoid = permissions.Any(x => x.CanVoid),
                CanManagePermission = permissions.Any(x => x.CanManagePermission),
                Reason = reason
            };
        }

        private static IsoRecordAccessResultDto CreateAccessFromDefaultPermissions(
            int? recordDocumentId,
            int sourceDocumentId,
            IReadOnlyCollection<GTec.Domain.Entities.IsoRecordDocumentDefaultPermission> permissions,
            string reason)
        {
            return new IsoRecordAccessResultDto
            {
                RecordDocumentId = recordDocumentId,
                SourceDocumentId = sourceDocumentId,
                CanView = permissions.Any(x => x.CanView),
                CanDownload = permissions.Any(x => x.CanDownload),
                CanCreate = permissions.Any(x => x.CanCreate),
                CanEdit = permissions.Any(x => x.CanEdit),
                CanVoid = permissions.Any(x => x.CanVoid),
                CanManagePermission = permissions.Any(x => x.CanManagePermission),
                Reason = reason
            };
        }

        private static IsoRecordAccessResultDto CreateAccessFromAccessLevel(RecordScope record, UserScope userScope)
        {
            var isCreator = !string.IsNullOrWhiteSpace(userScope.UserId) && string.Equals(record.CreatedById, userScope.UserId, StringComparison.OrdinalIgnoreCase);
            var isOwnerDepartment = userScope.DepartmentIds.Contains(record.OwnerDepartmentId);
            var isProjectMember = record.ProjectId.HasValue && userScope.ProjectIds.Contains(record.ProjectId.Value);
            var isPublic = string.Equals(record.AccessLevel, "Public", StringComparison.OrdinalIgnoreCase);
            var isDepartment = string.Equals(record.AccessLevel, "Department", StringComparison.OrdinalIgnoreCase) && isOwnerDepartment;
            var isProject = string.Equals(record.AccessLevel, "Project", StringComparison.OrdinalIgnoreCase) && isProjectMember;
            var isPrivate = string.Equals(record.AccessLevel, "Private", StringComparison.OrdinalIgnoreCase) && isCreator;
            var allowByAccessLevel = isPublic || isDepartment || isProject || isPrivate || isCreator;

            return new IsoRecordAccessResultDto
            {
                RecordDocumentId = record.Id,
                SourceDocumentId = record.SourceDocumentId,
                CanView = allowByAccessLevel,
                CanDownload = allowByAccessLevel && !string.Equals(record.AccessLevel, "Private", StringComparison.OrdinalIgnoreCase),
                CanEdit = isCreator || isOwnerDepartment || isProjectMember,
                CanVoid = isCreator || isOwnerDepartment,
                CanManagePermission = isCreator,
                Reason = "存取層級 / 歸屬部門 / 歸屬專案 / 建立者"
            };
        }

        private static bool CanPerform(
            RecordScope record,
            UserScope userScope,
            string action,
            IReadOnlyCollection<GTec.Domain.Entities.IsoRecordDocumentPermission> specificPermissions,
            IReadOnlyCollection<GTec.Domain.Entities.IsoRecordDocumentDefaultPermission> defaultPermissions)
        {
            var specificRules = specificPermissions.Where(x => x.RecordDocumentId == record.Id).ToList();
            if (specificRules.Count > 0)
            {
                var matched = specificRules.Where(x => userScope.TargetKeys.Contains(TargetKey(x.PermissionTargetType, x.PermissionTargetId))).ToList();
                return EvaluateSpecific(matched, action);
            }

            var sourceRules = defaultPermissions.Where(x => x.SourceDocumentId == record.SourceDocumentId).OrderBy(x => x.Priority).ToList();
            if (sourceRules.Count > 0)
            {
                var matched = sourceRules.Where(x => userScope.TargetKeys.Contains(TargetKey(x.PermissionTargetType, x.PermissionTargetId))).ToList();
                return EvaluateDefault(matched, action);
            }

            var categoryRules = record.SourceCategoryId.HasValue
                ? defaultPermissions.Where(x => !x.SourceDocumentId.HasValue && x.CategoryId == record.SourceCategoryId.Value).OrderBy(x => x.Priority).ToList()
                : new List<GTec.Domain.Entities.IsoRecordDocumentDefaultPermission>();

            if (categoryRules.Count > 0)
            {
                var matched = categoryRules.Where(x => userScope.TargetKeys.Contains(TargetKey(x.PermissionTargetType, x.PermissionTargetId))).ToList();
                return EvaluateDefault(matched, action);
            }

            var access = CreateAccessFromAccessLevel(record, userScope);
            return EvaluateAccess(access, action);
        }

        private static bool EvaluateSpecific(IEnumerable<GTec.Domain.Entities.IsoRecordDocumentPermission> permissions, string action)
        {
            return NormalizeAction(action) switch
            {
                "download" => permissions.Any(x => x.CanDownload),
                "edit" => permissions.Any(x => x.CanEdit),
                "void" => permissions.Any(x => x.CanVoid),
                "managepermission" => permissions.Any(x => x.CanManagePermission),
                _ => permissions.Any(x => x.CanView)
            };
        }

        private static bool EvaluateDefault(IEnumerable<GTec.Domain.Entities.IsoRecordDocumentDefaultPermission> permissions, string action)
        {
            return NormalizeAction(action) switch
            {
                "download" => permissions.Any(x => x.CanDownload),
                "create" => permissions.Any(x => x.CanCreate),
                "edit" => permissions.Any(x => x.CanEdit),
                "void" => permissions.Any(x => x.CanVoid),
                "managepermission" => permissions.Any(x => x.CanManagePermission),
                _ => permissions.Any(x => x.CanView)
            };
        }

        private static bool EvaluateAccess(IsoRecordAccessResultDto access, string action)
        {
            return NormalizeAction(action) switch
            {
                "download" => access.CanDownload,
                "create" => access.CanCreate,
                "edit" => access.CanEdit,
                "void" => access.CanVoid,
                "managepermission" => access.CanManagePermission,
                _ => access.CanView
            };
        }

        private static string NormalizeAction(string action)
        {
            return string.IsNullOrWhiteSpace(action)
                ? "view"
                : action.Trim().Replace(" ", string.Empty).ToLowerInvariant();
        }

        private static string TargetKey(string targetType, string targetId)
        {
            return $"{targetType.Trim().ToLowerInvariant()}:{targetId.Trim().ToLowerInvariant()}";
        }

        private class UserScope
        {
            public string? UserId { get; set; }
            public bool IsAdmin { get; set; }
            public HashSet<string> RoleIds { get; } = new(StringComparer.OrdinalIgnoreCase);
            public HashSet<string> RoleNames { get; } = new(StringComparer.OrdinalIgnoreCase);
            public HashSet<int> DepartmentIds { get; } = new();
            public HashSet<int> ProjectIds { get; } = new();
            public HashSet<string> TargetKeys { get; } = new(StringComparer.OrdinalIgnoreCase);
        }

        private class RecordScope
        {
            public int Id { get; set; }
            public int SourceDocumentId { get; set; }
            public int? SourceCategoryId { get; set; }
            public int OwnerDepartmentId { get; set; }
            public int? ProjectId { get; set; }
            public string AccessLevel { get; set; } = "Department";
            public string? CreatedById { get; set; }
            public bool IsActive { get; set; }
            public DateTime? DeletedAt { get; set; }
        }
    }
}
