using GTec.Application.Project.Dtos;

namespace GTec.Application.Project
{
    public interface IProjectBudgetService
    {
        Task<ProjectBudgetIndexDto> GetIndexAsync(int projectId, CancellationToken cancellationToken = default);
        Task<ProjectBudgetDetailDto?> GetDetailAsync(int id, CancellationToken cancellationToken = default);
        Task<ProjectBudgetDetailDto?> GetCurrentDetailByProjectIdAsync(int projectId, CancellationToken cancellationToken = default);
        Task<ProjectBudgetEditDto> GetForCreateAsync(int projectId, CancellationToken cancellationToken = default);
        Task<ProjectBudgetEditDto?> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(ProjectBudgetEditDto input, string? userId, CancellationToken cancellationToken = default);
        Task UpdateAsync(ProjectBudgetEditDto input, string? userId, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, string? userId, CancellationToken cancellationToken = default);
        Task SubmitAsync(int id, string? userId, CancellationToken cancellationToken = default);
        Task ApproveAsync(int id, string? userId, CancellationToken cancellationToken = default);
        Task LockAsync(int id, string? userId, CancellationToken cancellationToken = default);
        Task CancelAsync(int id, string? userId, CancellationToken cancellationToken = default);
        Task SetCurrentAsync(int id, string? userId, CancellationToken cancellationToken = default);
        Task<int> CloneAsync(int id, string? userId, CancellationToken cancellationToken = default);
        Task<ProjectBudgetItemEditDto> GetItemForCreateAsync(int projectBudgetId, string? categoryCode = null, CancellationToken cancellationToken = default);
        Task<ProjectBudgetItemEditDto?> GetItemForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateItemAsync(ProjectBudgetItemEditDto input, string? userId, CancellationToken cancellationToken = default);
        Task UpdateItemAsync(ProjectBudgetItemEditDto input, string? userId, CancellationToken cancellationToken = default);
        Task DeleteItemAsync(int id, string? userId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetStatusOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetParentCategoryOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetCategoryOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetApprovalStatusOptionsAsync(CancellationToken cancellationToken = default);
    }
}
