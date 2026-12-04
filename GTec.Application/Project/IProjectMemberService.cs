using GTec.Application.Project.Dtos;

namespace GTec.Application.Project
{
    public interface IProjectMemberService
    {
        Task<ProjectDto?> GetProjectAsync(int projectId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ProjectMemberListItemDto>> GetListByProjectIdAsync(int projectId, CancellationToken cancellationToken = default);
        Task<ProjectMemberEditDto> GetForCreateAsync(int projectId, CancellationToken cancellationToken = default);
        Task<ProjectMemberEditDto> GetForEditAsync(long id, CancellationToken cancellationToken = default);
        Task<long> CreateAsync(ProjectMemberEditDto input, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task UpdateAsync(ProjectMemberEditDto input, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task DeleteAsync(long id, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetMemberRoleOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> SearchEmployeeLookupOptionsAsync(string? keyword, int take = 20, CancellationToken cancellationToken = default);
        Task<LookupOptionDto?> GetEmployeeLookupOptionByIdAsync(int id, CancellationToken cancellationToken = default);
    }
}
