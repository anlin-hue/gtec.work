using GTec.Application.Project.Dtos;

namespace GTec.Application.Project
{
    public interface IProjectProgressService
    {
        Task<ProjectDto?> GetProjectAsync(int projectId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ProjectProgressListItemDto>> GetListByProjectIdAsync(int projectId, CancellationToken cancellationToken = default);
        Task<ProjectProgressSummaryDto> GetSummaryByProjectIdAsync(int projectId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ProjectProgressLogListItemDto>> GetLogsByProgressIdAsync(int progressId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ProjectProgressLogListItemDto>> GetRecentLogsByProjectIdAsync(int projectId, int take = 5, CancellationToken cancellationToken = default);
        Task<ProjectProgressEditDto> GetForCreateAsync(int projectId, CancellationToken cancellationToken = default);
        Task<ProjectProgressEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(ProjectProgressEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task UpdateAsync(ProjectProgressEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetProgressTypeOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetProgressStatusOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetResponsibleEmployeeOptionsAsync(int projectId, CancellationToken cancellationToken = default);
    }
}
