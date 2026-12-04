using GTec.Application.Project.Dtos;

namespace GTec.Application.Project
{
    public interface IProjectContractValuationService
    {
        Task<IReadOnlyList<ProjectContractValuationListItemDto>> GetListByContractIdAsync(int projectContractId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ProjectContractValuationListItemDto>> GetEffectiveListByProjectIdAsync(int projectId, CancellationToken cancellationToken = default);
        Task<ProjectContractValuationListItemDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<ProjectContractValuationEditDto> GetForCreateAsync(int projectContractId, CancellationToken cancellationToken = default);
        Task<ProjectContractValuationEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<bool> CanCreateNextAsync(int projectContractId, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(ProjectContractValuationEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task UpdateAsync(ProjectContractValuationEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task CancelApprovedAsync(int id, string reason, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetValuationStatusOptionsAsync(CancellationToken cancellationToken = default);
    }
}
