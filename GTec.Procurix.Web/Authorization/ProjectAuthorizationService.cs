using GTec.Domain.Authorization;
using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace GTec.Procurix.Web.Authorization
{
    public sealed class ProjectAuthorizationService : IProjectAuthorizationService
    {
        private const string SystemAdministratorRoleName = "SYSTEM_ADMINISTRATOR";
        private const string CachePrefix = "GTec.ProjectAuthorization:";
        private const string RoleDisplayNameProperty = "DisplayName";

        private readonly ApplicationDbContext _db;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public ProjectAuthorizationService(
            ApplicationDbContext db,
            IHttpContextAccessor httpContextAccessor)
        {
            _db = db;
            _httpContextAccessor = httpContextAccessor;
        }

        public async Task<bool> AuthorizeAsync(
            ClaimsPrincipal user,
            int projectId,
            string permissionCode,
            CancellationToken cancellationToken = default)
        {
            if (user.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(permissionCode))
            {
                return false;
            }

            var snapshot = await EvaluateAsync(user, projectId, cancellationToken);
            return snapshot.HasPermission(permissionCode);
        }

        public Task<ProjectAuthorizationSnapshot> EvaluateAsync(
            ClaimsPrincipal user,
            int projectId,
            CancellationToken cancellationToken = default)
        {
            var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Task.FromResult(new ProjectAuthorizationSnapshot
                {
                    ProjectId = projectId,
                    ProjectExists = false
                });
            }

            return EvaluateAsync(userId, projectId, cancellationToken);
        }

        public async Task<ProjectAuthorizationSnapshot> EvaluateAsync(
            string userId,
            int projectId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userId) || projectId <= 0)
            {
                return new ProjectAuthorizationSnapshot
                {
                    UserId = userId ?? string.Empty,
                    ProjectId = projectId
                };
            }

            var cacheKey = CachePrefix + userId + ":" + projectId;
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext?.Items.TryGetValue(cacheKey, out var cachedValue) == true
                && cachedValue is ProjectAuthorizationSnapshot cachedSnapshot)
            {
                return cachedSnapshot;
            }

            var snapshot = await BuildSnapshotAsync(userId, projectId, cancellationToken);
            if (httpContext != null)
            {
                httpContext.Items[cacheKey] = snapshot;
            }

            return snapshot;
        }

        private async Task<ProjectAuthorizationSnapshot> BuildSnapshotAsync(
            string userId,
            int projectId,
            CancellationToken cancellationToken)
        {
            var userRow = await (
                from user in _db.Users.AsNoTracking()
                join profile in _db.UserProfiles.AsNoTracking()
                    on user.Id equals profile.UserId into profileJoin
                from profile in profileJoin.DefaultIfEmpty()
                join employee in _db.Employees.AsNoTracking()
                    on profile.EmployeeId equals employee.Id into employeeJoin
                from employee in employeeJoin.DefaultIfEmpty()
                where user.Id == userId
                select new
                {
                    user.Id,
                    Email = user.Email ?? user.UserName ?? string.Empty,
                    ProfileExists = profile != null,
                    ProfileIsActive = profile == null || profile.IsActive,
                    DisplayNameOverride = profile != null ? profile.DisplayNameOverride : null,
                    EmployeeId = profile != null ? profile.EmployeeId : null,
                    EmployeeName = employee != null ? employee.DisplayName : null,
                    EmployeeIsActive = employee != null && employee.IsActive
                })
                .SingleOrDefaultAsync(cancellationToken);

            var project = await _db.Projects
                .AsNoTracking()
                .Where(x => x.Id == projectId)
                .Select(x => new
                {
                    x.Id,
                    x.ProjectNo,
                    Name = x.ProjectNameCN
                })
                .SingleOrDefaultAsync(cancellationToken);

            var systemRoles = await (
                from userRole in _db.Set<IdentityUserRole<string>>().AsNoTracking()
                join role in _db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
                where userRole.UserId == userId
                orderby role.Name
                select new ProjectAuthorizationSystemRole
                {
                    RoleId = role.Id,
                    RoleCode = role.Name ?? string.Empty,
                    DisplayName = EF.Property<string?>(role, RoleDisplayNameProperty) ?? role.Name ?? string.Empty
                })
                .ToListAsync(cancellationToken);

            var isSystemAdministrator = systemRoles.Any(x =>
                string.Equals(x.RoleCode, SystemAdministratorRoleName, StringComparison.OrdinalIgnoreCase));

            var globalPermissionRows = await (
                from userRole in _db.Set<IdentityUserRole<string>>().AsNoTracking()
                join rolePermission in _db.RolePermissions.AsNoTracking()
                    on userRole.RoleId equals rolePermission.RoleId
                join permission in _db.Permissions.AsNoTracking()
                    on rolePermission.PermissionId equals permission.Id
                join role in _db.Roles.AsNoTracking()
                    on userRole.RoleId equals role.Id
                where userRole.UserId == userId && permission.IsActive
                select new
                {
                    permission.PermissionCode,
                    RoleCode = role.Name ?? string.Empty,
                    RoleDisplayName = EF.Property<string?>(role, RoleDisplayNameProperty) ?? role.Name ?? string.Empty
                })
                .Distinct()
                .ToListAsync(cancellationToken);

            var globalPermissionCodes = globalPermissionRows
                .Select(x => x.PermissionCode)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var effectiveSources = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in globalPermissionRows)
            {
                AddSource(effectiveSources, row.PermissionCode, $"系統角色：{row.RoleDisplayName} ({row.RoleCode})");
            }

            if (isSystemAdministrator)
            {
                var administratorPermissionCodes = ProjectPermissionCatalog.PermissionCodes
                    .Concat(new[]
                    {
                        ProjectPermissionCodes.ViewProjectDetails,
                        ProjectPermissionCodes.ViewContracts
                    })
                    .Distinct(StringComparer.OrdinalIgnoreCase);

                foreach (var permissionCode in administratorPermissionCodes)
                {
                    globalPermissionCodes.Add(permissionCode);
                    AddSource(effectiveSources, permissionCode, "最高權限：SYSTEM_ADMINISTRATOR");
                }
            }

            var projectRoles = new List<ProjectAuthorizationMemberRole>();
            var projectPermissionSources = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            var projectMemberExists = false;
            var projectMemberEffective = false;
            long? projectMemberId = null;
            DateTime? memberStartDate = null;
            DateTime? memberEndDate = null;
            string? memberInactiveReason = null;

            if (userRow?.EmployeeId is int employeeId)
            {
                var member = await _db.ProjectMembers
                    .AsNoTracking()
                    .Where(x => x.ProjectId == projectId
                        && x.EmployeeId == employeeId
                        && x.DeletedAt == null)
                    .OrderByDescending(x => x.IsActive)
                    .ThenByDescending(x => x.Id)
                    .Select(x => new
                    {
                        x.Id,
                        x.IsActive,
                        x.StartDate,
                        x.EndDate
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (member != null)
                {
                    projectMemberExists = true;
                    projectMemberId = member.Id;
                    memberStartDate = member.StartDate;
                    memberEndDate = member.EndDate;

                    var today = GetTaipeiToday();
                    memberInactiveReason = GetMemberInactiveReason(
                        userRow.ProfileIsActive,
                        userRow.EmployeeIsActive,
                        member.IsActive,
                        member.StartDate,
                        member.EndDate,
                        today);
                    projectMemberEffective = memberInactiveReason == null;

                    // 有效專案成員一律可讀取自己所屬專案與該專案合約。
                    // 這兩項不寫入 ProjectMemberRolePermission，避免 VIEWER 因零項操作矩陣而失去專案唯讀能力。
                    if (projectMemberEffective)
                    {
                        AddSource(effectiveSources, ProjectPermissionCodes.ViewProjectDetails, "有效專案成員");
                        AddSource(effectiveSources, ProjectPermissionCodes.ViewContracts, "有效專案成員");
                    }

                    var roleRows = await (
                        from assignment in _db.ProjectMemberRoles.AsNoTracking()
                        join roleCode in _db.CommonCodes.AsNoTracking()
                            on assignment.MemberRoleId equals roleCode.Id
                        where assignment.ProjectMemberId == member.Id
                        orderby roleCode.SortOrder, roleCode.Name, assignment.Id
                        select new
                        {
                            assignment.Id,
                            assignment.MemberRoleId,
                            assignment.IsPrimary,
                            AssignmentIsActive = assignment.IsActive,
                            assignment.DeletedAt,
                            roleCode.Code,
                            roleCode.Name,
                            RoleIsActive = roleCode.IsActive,
                            roleCode.CodeType
                        })
                        .ToListAsync(cancellationToken);

                    var effectiveRoleIds = roleRows
                        .Where(x => projectMemberEffective
                            && x.AssignmentIsActive
                            && x.DeletedAt == null
                            && x.RoleIsActive
                            && string.Equals(x.CodeType, "PROJECT_MEMBER_ROLE", StringComparison.OrdinalIgnoreCase))
                        .Select(x => x.MemberRoleId)
                        .Distinct()
                        .ToArray();

                    var rolePermissionRows = effectiveRoleIds.Length == 0
                        ? new List<RolePermissionRow>()
                        : await (
                            from rolePermission in _db.ProjectMemberRolePermissions.AsNoTracking()
                            join permission in _db.Permissions.AsNoTracking()
                                on rolePermission.PermissionId equals permission.Id
                            where effectiveRoleIds.Contains(rolePermission.MemberRoleId)
                                && rolePermission.IsActive
                                && rolePermission.DeletedAt == null
                                && permission.IsActive
                            select new RolePermissionRow
                            {
                                MemberRoleId = rolePermission.MemberRoleId,
                                PermissionCode = permission.PermissionCode
                            })
                            .ToListAsync(cancellationToken);

                    var permissionByRole = rolePermissionRows
                        .GroupBy(x => x.MemberRoleId)
                        .ToDictionary(
                            x => x.Key,
                            x => (IReadOnlyList<string>)x.Select(y => y.PermissionCode)
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .OrderBy(y => y)
                                .ToList());

                    foreach (var roleRow in roleRows)
                    {
                        var roleInactiveReason = GetRoleInactiveReason(projectMemberEffective, roleRow.AssignmentIsActive, roleRow.DeletedAt, roleRow.RoleIsActive, roleRow.CodeType);
                        var isEffective = roleInactiveReason == null;
                        IReadOnlyList<string> permissionCodes = isEffective && permissionByRole.TryGetValue(roleRow.MemberRoleId, out var rolePermissions)
                            ? rolePermissions
                            : Array.Empty<string>();

                        projectRoles.Add(new ProjectAuthorizationMemberRole
                        {
                            AssignmentId = roleRow.Id,
                            MemberRoleId = roleRow.MemberRoleId,
                            RoleCode = roleRow.Code,
                            RoleName = roleRow.Name,
                            IsPrimary = roleRow.IsPrimary,
                            IsEffective = isEffective,
                            InactiveReason = roleInactiveReason,
                            PermissionCodes = permissionCodes
                        });

                        if (!isEffective)
                        {
                            continue;
                        }

                        foreach (var permissionCode in permissionCodes)
                        {
                            var source = $"專案角色：{roleRow.Name} ({roleRow.Code})";
                            AddSource(projectPermissionSources, permissionCode, source);
                            AddSource(effectiveSources, permissionCode, source);
                        }
                    }
                }
            }

            var effectivePermissionCodes = effectiveSources.Keys
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            return new ProjectAuthorizationSnapshot
            {
                UserId = userId,
                Email = userRow?.Email ?? string.Empty,
                DisplayName = userRow == null
                    ? string.Empty
                    : (!string.IsNullOrWhiteSpace(userRow.DisplayNameOverride)
                        ? userRow.DisplayNameOverride!
                        : (userRow.EmployeeName ?? userRow.Email)),
                UserExists = userRow != null,
                UserProfileExists = userRow?.ProfileExists == true,
                UserProfileIsActive = userRow?.ProfileIsActive == true,
                EmployeeId = userRow?.EmployeeId,
                EmployeeName = userRow?.EmployeeName,
                EmployeeIsActive = userRow?.EmployeeIsActive == true,
                ProjectId = projectId,
                ProjectExists = project != null,
                ProjectNo = project?.ProjectNo ?? string.Empty,
                ProjectName = project?.Name ?? string.Empty,
                IsSystemAdministrator = isSystemAdministrator,
                SystemRoles = systemRoles,
                GlobalPermissionCodes = globalPermissionCodes,
                ProjectMemberExists = projectMemberExists,
                ProjectMemberIsEffective = projectMemberEffective,
                ProjectMemberId = projectMemberId,
                MemberStartDate = memberStartDate,
                MemberEndDate = memberEndDate,
                ProjectMemberInactiveReason = memberInactiveReason,
                ProjectRoles = projectRoles,
                ProjectPermissionSources = ToReadOnly(projectPermissionSources),
                EffectivePermissionCodes = effectivePermissionCodes,
                EffectivePermissionSources = ToReadOnly(effectiveSources)
            };
        }

        private static DateTime GetTaipeiToday()
        {
            try
            {
                var timeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Taipei");
                return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone).Date;
            }
            catch (TimeZoneNotFoundException)
            {
                return DateTime.UtcNow.AddHours(8).Date;
            }
            catch (InvalidTimeZoneException)
            {
                return DateTime.UtcNow.AddHours(8).Date;
            }
        }

        private static string? GetMemberInactiveReason(
            bool profileIsActive,
            bool employeeIsActive,
            bool memberIsActive,
            DateTime? startDate,
            DateTime? endDate,
            DateTime today)
        {
            if (!profileIsActive)
            {
                return "使用者帳號已停用";
            }

            if (!employeeIsActive)
            {
                return "員工主檔已停用或不存在";
            }

            if (!memberIsActive)
            {
                return "專案成員已停用";
            }

            if (startDate.HasValue && startDate.Value.Date > today)
            {
                return $"尚未到成員生效日（{startDate.Value:yyyy/MM/dd}）";
            }

            if (endDate.HasValue && endDate.Value.Date < today)
            {
                return $"成員期限已結束（{endDate.Value:yyyy/MM/dd}）";
            }

            return null;
        }

        private static string? GetRoleInactiveReason(
            bool memberIsEffective,
            bool assignmentIsActive,
            DateTime? deletedAt,
            bool roleIsActive,
            string codeType)
        {
            if (!memberIsEffective)
            {
                return "專案成員未生效";
            }

            if (deletedAt.HasValue)
            {
                return "角色指派已刪除";
            }

            if (!assignmentIsActive)
            {
                return "角色指派已停用";
            }

            if (!string.Equals(codeType, "PROJECT_MEMBER_ROLE", StringComparison.OrdinalIgnoreCase))
            {
                return "角色類型不正確";
            }

            if (!roleIsActive)
            {
                return "角色代碼已停用";
            }

            return null;
        }

        private static void AddSource(
            IDictionary<string, HashSet<string>> target,
            string permissionCode,
            string source)
        {
            if (!target.TryGetValue(permissionCode, out var sources))
            {
                sources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                target[permissionCode] = sources;
            }

            sources.Add(source);
        }

        private static IReadOnlyDictionary<string, IReadOnlyList<string>> ToReadOnly(
            IDictionary<string, HashSet<string>> source)
        {
            return source.ToDictionary(
                x => x.Key,
                x => (IReadOnlyList<string>)x.Value.OrderBy(y => y).ToList(),
                StringComparer.OrdinalIgnoreCase);
        }

        private sealed class RolePermissionRow
        {
            public int MemberRoleId { get; init; }
            public string PermissionCode { get; init; } = string.Empty;
        }
    }
}
