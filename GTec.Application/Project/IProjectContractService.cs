using GTec.Application.Common.Authorization;
using GTec.Application.Common.Models;
using GTec.Application.Project.Dtos;

namespace GTec.Application.Project
{
    public interface IProjectContractService
    {
        Task<PagedResult<ProjectContractListItemDto>> GetPagedListAsync(ProjectContractListFilterDto filter, CancellationToken cancellationToken = default);
        Task<PagedResult<ProjectContractListItemDto>> GetPagedListAsync(ProjectContractListFilterDto filter, ProjectDataAccessContext access, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ProjectContractListItemDto>> GetListByProjectIdAsync(int projectId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ProjectContractListItemDto>> GetListByProjectIdAsync(int projectId, ProjectDataAccessContext access, CancellationToken cancellationToken = default);
        Task<ProjectContractSummaryDto> GetSummaryByProjectIdAsync(int projectId, CancellationToken cancellationToken = default);
        Task<ProjectContractSummaryDto> GetSummaryByProjectIdAsync(int projectId, ProjectDataAccessContext access, CancellationToken cancellationToken = default);
        Task<ProjectContractListItemDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<ProjectContractListItemDto?> GetByIdAsync(int id, ProjectDataAccessContext access, CancellationToken cancellationToken = default);
        Task<ProjectContractEditDto> GetForCreateAsync(int? projectId = null, string? contractTypeCode = null, CancellationToken cancellationToken = default);
        Task<ProjectContractEditDto> GetForCreateFromPurchaseOrderAsync(int purchaseOrderId, CancellationToken cancellationToken = default);
        Task<ProjectContractEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(ProjectContractEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task UpdateAsync(ProjectContractEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task<bool> CanCancelPurchaseOrderConversionAsync(int id, CancellationToken cancellationToken = default);
        Task<bool> CanCloseAsync(int id, CancellationToken cancellationToken = default);
        Task<ProjectContractCloseCheckDto> GetCloseCheckAsync(int id, CancellationToken cancellationToken = default);
        Task CloseAsync(int id, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task CancelPurchaseOrderConversionAsync(int id, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetContractTypeOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetContractStatusOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetCurrencyOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> SearchProjectLookupOptionsAsync(string? keyword, int take = 20, CancellationToken cancellationToken = default);
        Task<LookupOptionDto?> GetProjectLookupOptionByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> SearchVendorLookupOptionsAsync(string? keyword, int take = 20, CancellationToken cancellationToken = default);
        Task<LookupOptionDto?> GetVendorLookupOptionByIdAsync(int id, CancellationToken cancellationToken = default);
    }
}
