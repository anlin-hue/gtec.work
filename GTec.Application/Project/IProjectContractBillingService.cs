using GTec.Application.Project.Dtos;

namespace GTec.Application.Project
{
    public interface IProjectContractBillingService
    {
        Task<IReadOnlyList<ProjectContractBillingListItemDto>> GetListByContractIdAsync(int projectContractId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ProjectContractBillingListItemDto>> GetEffectiveListByProjectIdAsync(int projectId, CancellationToken cancellationToken = default);
        Task<ProjectContractBillingListItemDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<ProjectContractBillingEditDto> GetForCreateAsync(int projectContractId, CancellationToken cancellationToken = default);
        Task<ProjectContractBillingEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(ProjectContractBillingEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task UpdateAsync(ProjectContractBillingEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetBillingStatusOptionsAsync(CancellationToken cancellationToken = default);
    }
}
