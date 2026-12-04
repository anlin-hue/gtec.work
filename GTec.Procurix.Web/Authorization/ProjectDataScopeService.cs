using GTec.Application.Common.Authorization;
using GTec.Domain.Authorization;
using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace GTec.Procurix.Web.Authorization
{
    /// <summary>
    /// 將 Site Role、ProjectMemberRole 與 Own／Project scope 權限整併成可供查詢層使用的資料範圍。
    /// </summary>
    public sealed class ProjectDataScopeService : IProjectDataScopeService
    {
        private const string SystemAdministratorRoleName = "SYSTEM_ADMINISTRATOR";
        private readonly ApplicationDbContext _db;
        private readonly IProjectAuthorizationService _projectAuthorizationService;

        public ProjectDataScopeService(
            ApplicationDbContext db,
            IProjectAuthorizationService projectAuthorizationService)
        {
            _db = db;
            _projectAuthorizationService = projectAuthorizationService;
        }

        public Task<ProjectDataAccessContext> BuildContractAccessAsync(
            ClaimsPrincipal user,
            int? projectId = null,
            CancellationToken cancellationToken = default)
        {
            return BuildAsync(
                user,
                ProjectPermissionCodes.ViewContracts,
                ProjectPermissionCodes.ViewOwnContracts,
                ProjectPermissionCodes.ViewProjectContracts,
                projectId,
                cancellationToken);
        }

        public Task<ProjectDataAccessContext> BuildPurchaseRequestAccessAsync(
            ClaimsPrincipal user,
            int? projectId = null,
            CancellationToken cancellationToken = default)
        {
            return BuildAsync(
                user,
                ProjectPermissionCodes.ViewPurchaseRequests,
                ProjectPermissionCodes.ViewOwnPurchaseRequests,
                ProjectPermissionCodes.ViewProjectPurchaseRequests,
                projectId,
                cancellationToken);
        }

        public async Task<ProjectDataScope> GetScopeAsync(
            ClaimsPrincipal user,
            int projectId,
            ProjectScopedDataKind dataKind,
            CancellationToken cancellationToken = default)
        {
            var context = dataKind == ProjectScopedDataKind.Contract
                ? await BuildContractAccessAsync(user, projectId, cancellationToken)
                : await BuildPurchaseRequestAccessAsync(user, projectId, cancellationToken);

            return context.GetScope(projectId);
        }

        private async Task<ProjectDataAccessContext> BuildAsync(
            ClaimsPrincipal user,
            string basePermissionCode,
            string ownScopePermissionCode,
            string projectScopePermissionCode,
            int? requestedProjectId,
            CancellationToken cancellationToken)
        {
            var userId = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            if (string.IsNullOrWhiteSpace(userId))
            {
                return new ProjectDataAccessContext();
            }

            var employeeId = await _db.UserProfiles
                .AsNoTracking()
                .Where(x => x.UserId == userId && x.IsActive)
                .Select(x => x.EmployeeId)
                .SingleOrDefaultAsync(cancellationToken);

            if (await HasGlobalPermissionAsync(userId, basePermissionCode, cancellationToken))
            {
                return new ProjectDataAccessContext
                {
                    UserId = userId,
                    EmployeeId = employeeId,
                    HasGlobalAccess = true
                };
            }

            var projectIds = new List<int>();
            if (requestedProjectId.HasValue && requestedProjectId.Value > 0)
            {
                projectIds.Add(requestedProjectId.Value);
            }
            else if (employeeId.HasValue)
            {
                projectIds = await _db.ProjectMembers
                    .AsNoTracking()
                    .Where(x => x.EmployeeId == employeeId.Value && x.DeletedAt == null)
                    .Select(x => x.ProjectId)
                    .Distinct()
                    .ToListAsync(cancellationToken);
            }

            var scopes = new Dictionary<int, ProjectDataScope>();
            foreach (var projectId in projectIds)
            {
                var snapshot = await _projectAuthorizationService.EvaluateAsync(userId, projectId, cancellationToken);
                if (!snapshot.HasPermission(basePermissionCode))
                {
                    continue;
                }

                var scope = snapshot.HasPermission(projectScopePermissionCode)
                    ? ProjectDataScope.Project
                    : snapshot.HasPermission(ownScopePermissionCode)
                        ? ProjectDataScope.Own
                        : ProjectDataScope.None;

                if (scope != ProjectDataScope.None)
                {
                    scopes[projectId] = scope;
                }
            }

            return new ProjectDataAccessContext
            {
                UserId = userId,
                EmployeeId = employeeId,
                HasGlobalAccess = false,
                ProjectScopes = scopes
            };
        }

        private async Task<bool> HasGlobalPermissionAsync(
            string userId,
            string permissionCode,
            CancellationToken cancellationToken)
        {
            var roles = await (
                from userRole in _db.Set<IdentityUserRole<string>>().AsNoTracking()
                join role in _db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
                where userRole.UserId == userId
                select new { role.Id, RoleCode = role.Name ?? string.Empty })
                .ToListAsync(cancellationToken);

            if (roles.Any(x => string.Equals(x.RoleCode, SystemAdministratorRoleName, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            var roleIds = roles.Select(x => x.Id).ToArray();
            if (roleIds.Length == 0)
            {
                return false;
            }

            return await (
                from rolePermission in _db.RolePermissions.AsNoTracking()
                join permission in _db.Permissions.AsNoTracking()
                    on rolePermission.PermissionId equals permission.Id
                where roleIds.Contains(rolePermission.RoleId)
                    && permission.IsActive
                    && permission.PermissionCode == permissionCode
                select rolePermission.RoleId)
                .AnyAsync(cancellationToken);
        }
    }
}
