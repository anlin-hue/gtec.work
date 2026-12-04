using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace GTec.Procurix.Web.Authorization
{
    public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
    {
        private const string SystemAdministratorRole = "SYSTEM_ADMINISTRATOR";
        private const string PermissionCachePrefix = "GTec.PermissionCodes:";
        private const string SystemAdministratorCachePrefix = "GTec.IsSystemAdministrator:";

        private readonly ApplicationDbContext _db;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public PermissionAuthorizationHandler(
            ApplicationDbContext db,
            IHttpContextAccessor httpContextAccessor)
        {
            _db = db;
            _httpContextAccessor = httpContextAccessor;
        }

        protected override async Task HandleRequirementAsync(
            AuthorizationHandlerContext context,
            PermissionRequirement requirement)
        {
            if (context.User.Identity?.IsAuthenticated != true)
            {
                return;
            }

            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return;
            }

            // SYSTEM_ADMINISTRATOR 是唯一的最高權限角色。
            // 最高權限與一般 Permission 均以資料庫即時狀態為準，不信任登入 Cookie 內可能已過期的 Role / Permission Claim。
            if (await IsSystemAdministratorAsync(userId))
            {
                context.Succeed(requirement);
                return;
            }

            var permissionCodes = await GetPermissionCodesAsync(userId);
            if (permissionCodes.Contains(requirement.PermissionCode))
            {
                context.Succeed(requirement);
                return;
            }

            // 496: Agent 小工具可由專案成員角色 Permission 開放；仍以 Permission Matrix 判斷，不硬編碼角色名稱。
            if (requirement.PermissionCode.StartsWith("AgentTools.", StringComparison.OrdinalIgnoreCase)
                && await HasActiveProjectMemberPermissionAsync(userId, requirement.PermissionCode))
            {
                context.Succeed(requirement);
            }
        }

        private async Task<bool> HasActiveProjectMemberPermissionAsync(string userId, string permissionCode)
        {
            var now = DateTime.UtcNow;
            return await (
                from profile in _db.UserProfiles.AsNoTracking()
                join member in _db.ProjectMembers.AsNoTracking() on profile.EmployeeId equals (int?)member.EmployeeId
                join assignment in _db.ProjectMemberRoles.AsNoTracking() on member.Id equals assignment.ProjectMemberId
                join matrix in _db.ProjectMemberRolePermissions.AsNoTracking() on assignment.MemberRoleId equals matrix.MemberRoleId
                join permission in _db.Permissions.AsNoTracking() on matrix.PermissionId equals permission.Id
                where profile.UserId == userId && profile.IsActive && member.IsActive && member.DeletedAt == null
                      && (!member.StartDate.HasValue || member.StartDate <= now)
                      && (!member.EndDate.HasValue || member.EndDate >= now)
                      && assignment.IsActive && assignment.DeletedAt == null
                      && matrix.IsActive && matrix.DeletedAt == null
                      && permission.IsActive && permission.PermissionCode == permissionCode
                select member.Id).AnyAsync();
        }


        private async Task<bool> IsSystemAdministratorAsync(string userId)
        {
            var httpContext = _httpContextAccessor.HttpContext;
            var cacheKey = SystemAdministratorCachePrefix + userId;

            if (httpContext?.Items.TryGetValue(cacheKey, out var cachedValue) == true
                && cachedValue is bool cachedIsSystemAdministrator)
            {
                return cachedIsSystemAdministrator;
            }

            var isSystemAdministrator = await (
                from userRole in _db.Set<IdentityUserRole<string>>().AsNoTracking()
                join role in _db.Set<IdentityRole>().AsNoTracking()
                    on userRole.RoleId equals role.Id
                where userRole.UserId == userId
                      && role.NormalizedName == SystemAdministratorRole
                select userRole.RoleId)
                .AnyAsync();

            if (httpContext != null)
            {
                httpContext.Items[cacheKey] = isSystemAdministrator;
            }

            return isSystemAdministrator;
        }

        private async Task<HashSet<string>> GetPermissionCodesAsync(string userId)
        {
            var httpContext = _httpContextAccessor.HttpContext;
            var cacheKey = PermissionCachePrefix + userId;

            if (httpContext?.Items.TryGetValue(cacheKey, out var cachedValue) == true
                && cachedValue is HashSet<string> cachedPermissionCodes)
            {
                return cachedPermissionCodes;
            }

            var permissionCodes = await (
                from userRole in _db.Set<IdentityUserRole<string>>().AsNoTracking()
                join rolePermission in _db.RolePermissions.AsNoTracking()
                    on userRole.RoleId equals rolePermission.RoleId
                join permission in _db.Permissions.AsNoTracking()
                    on rolePermission.PermissionId equals permission.Id
                where userRole.UserId == userId && permission.IsActive
                select permission.PermissionCode)
                .Distinct()
                .ToListAsync();

            var result = permissionCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (httpContext != null)
            {
                httpContext.Items[cacheKey] = result;
            }

            return result;
        }
    }
}
