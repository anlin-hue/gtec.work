using System.Security.Claims;

namespace GTec.Procurix.Web.Authorization
{
    public interface IProjectAuthorizationService
    {
        Task<bool> AuthorizeAsync(
            ClaimsPrincipal user,
            int projectId,
            string permissionCode,
            CancellationToken cancellationToken = default);

        Task<ProjectAuthorizationSnapshot> EvaluateAsync(
            ClaimsPrincipal user,
            int projectId,
            CancellationToken cancellationToken = default);

        Task<ProjectAuthorizationSnapshot> EvaluateAsync(
            string userId,
            int projectId,
            CancellationToken cancellationToken = default);
    }
}
