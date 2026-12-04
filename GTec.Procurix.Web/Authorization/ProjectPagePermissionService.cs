using System.Security.Claims;

namespace GTec.Procurix.Web.Authorization
{
    public sealed class ProjectPagePermissionService : IProjectPagePermissionService
    {
        private readonly IProjectAuthorizationService _projectAuthorizationService;

        public ProjectPagePermissionService(IProjectAuthorizationService projectAuthorizationService)
        {
            _projectAuthorizationService = projectAuthorizationService;
        }

        public async Task<ProjectPagePermissions> GetAsync(
            ClaimsPrincipal user,
            int projectId,
            CancellationToken cancellationToken = default)
        {
            var snapshot = await _projectAuthorizationService.EvaluateAsync(user, projectId, cancellationToken);
            return ProjectPagePermissions.FromSnapshot(snapshot);
        }
    }
}
