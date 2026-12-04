using GTec.Application.Common.Authorization;
using System.Security.Claims;

namespace GTec.Procurix.Web.Authorization
{
    public enum ProjectScopedDataKind
    {
        Contract = 1,
        PurchaseRequest = 2
    }

    public interface IProjectDataScopeService
    {
        Task<ProjectDataAccessContext> BuildContractAccessAsync(
            ClaimsPrincipal user,
            int? projectId = null,
            CancellationToken cancellationToken = default);

        Task<ProjectDataAccessContext> BuildPurchaseRequestAccessAsync(
            ClaimsPrincipal user,
            int? projectId = null,
            CancellationToken cancellationToken = default);

        Task<ProjectDataScope> GetScopeAsync(
            ClaimsPrincipal user,
            int projectId,
            ProjectScopedDataKind dataKind,
            CancellationToken cancellationToken = default);
    }
}
