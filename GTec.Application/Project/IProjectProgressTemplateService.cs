using GTec.Application.Project.Dtos;

namespace GTec.Application.Project
{
    public interface IProjectProgressTemplateService
    {
        Task<ProjectDto?> GetProjectAsync(int projectId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ProjectProgressTemplateListItemDto>> GetListAsync(CancellationToken cancellationToken = default);
        Task<ProjectProgressTemplateEditDto> GetTemplateForCreateAsync(CancellationToken cancellationToken = default);
        Task<ProjectProgressTemplateEditDto> GetTemplateForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateTemplateAsync(ProjectProgressTemplateEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task UpdateTemplateAsync(ProjectProgressTemplateEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task DeleteTemplateAsync(int id, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ProjectProgressTemplateItemListItemDto>> GetItemsAsync(int templateId, CancellationToken cancellationToken = default);
        Task<ProjectProgressTemplateItemEditDto> GetItemForCreateAsync(int templateId, CancellationToken cancellationToken = default);
        Task<ProjectProgressTemplateItemEditDto> GetItemForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateItemAsync(ProjectProgressTemplateItemEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task UpdateItemAsync(ProjectProgressTemplateItemEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task DeleteItemAsync(int id, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetActiveTemplateOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetProgressTypeOptionsAsync(CancellationToken cancellationToken = default);
        Task ApplyTemplateToProjectAsync(ProjectProgressTemplateApplyDto input, int? currentEmployeeId, CancellationToken cancellationToken = default);
    }
}
