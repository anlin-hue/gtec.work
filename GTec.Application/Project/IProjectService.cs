using GTec.Application.Common.Models;
using GTec.Application.Project.Dtos;

namespace GTec.Application.Project
{
    public interface IProjectService
    {
        Task<PagedResult<ProjectListItemDto>> GetPagedListAsync(ProjectListFilterDto filter, CancellationToken cancellationToken = default);
        Task<ProjectDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ProjectStatusLogDto>> GetStatusLogsAsync(int id, int take = 100, CancellationToken cancellationToken = default);
        Task<ProjectEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(ProjectEditDto input, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task UpdateAsync(ProjectEditDto input, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task SubmitBidAsync(int id, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task<ProjectBidConversionDto?> GetBidConversionByProjectIdAsync(int projectId, CancellationToken cancellationToken = default);
        Task<ProjectBidConversionEditDto> GetBidConversionForCreateAsync(int bidProjectId, CancellationToken cancellationToken = default);
        Task<string> GetNextBidProjectNoAsync(int year, CancellationToken cancellationToken = default);
        Task<int> ConvertBidToFormalProjectAsync(ProjectBidConversionEditDto input, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task StartExecutionAsync(int id, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ProjectListItemDto>> GetActiveListAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<string>> GetProjectYearOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetVendorLookupOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> SearchVendorLookupOptionsAsync(string? keyword, int take = 20, CancellationToken cancellationToken = default);
        Task<LookupOptionDto?> GetVendorLookupOptionByIdAsync(long id, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> SearchEmployeeLookupOptionsAsync(string? keyword, int take = 20, CancellationToken cancellationToken = default);
        Task<LookupOptionDto?> GetEmployeeLookupOptionByIdAsync(long id, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> SearchDepartmentLookupOptionsAsync(string? keyword, int take = 20, CancellationToken cancellationToken = default);
        Task<LookupOptionDto?> GetDepartmentLookupOptionByCodeAsync(string departmentCode, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetLookupOptionsAsync(string codeType, CancellationToken cancellationToken = default);
    }
}
