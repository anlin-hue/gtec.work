using System.Security.Claims;

namespace GTec.Procurix.Web.Authorization
{
    public interface IProjectPagePermissionService
    {
        Task<ProjectPagePermissions> GetAsync(
            ClaimsPrincipal user,
            int projectId,
            CancellationToken cancellationToken = default);
    }
}
