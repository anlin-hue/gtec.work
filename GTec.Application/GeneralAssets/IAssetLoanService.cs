using GTec.Application.Common.Models;
using GTec.Application.GeneralAssets.Dtos;

namespace GTec.Application.GeneralAssets
{
    public interface IAssetLoanService
    {
        Task<PagedResult<AssetLoanListItemDto>> GetPagedListAsync(AssetLoanListFilterDto filter, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<AssetLoanListItemDto>> GetListByAssetIdAsync(int assetId, CancellationToken cancellationToken = default);
        Task<AssetLoanDetailsDto?> GetDetailsAsync(int id, CancellationToken cancellationToken = default);
        Task<AssetLoanCreateDto> GetForCreateAsync(int assetId, CancellationToken cancellationToken = default);
        Task<AssetLoanReturnDto> GetForReturnAsync(int id, CancellationToken cancellationToken = default);
        Task<AssetLookupOptionDto?> GetEmployeeOptionAsync(int employeeId, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(AssetLoanCreateDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task ReturnAsync(AssetLoanReturnDto model, long? userId = null, CancellationToken cancellationToken = default);
    }
}
