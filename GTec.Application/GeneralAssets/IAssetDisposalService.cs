using GTec.Application.Common.Models;
using GTec.Application.GeneralAssets.Dtos;

namespace GTec.Application.GeneralAssets
{
    public interface IAssetDisposalService
    {
        Task<PagedResult<AssetDisposalListItemDto>> GetPagedListAsync(AssetDisposalListFilterDto filter, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<AssetDisposalListItemDto>> GetListByAssetIdAsync(int assetId, CancellationToken cancellationToken = default);
        Task<AssetDisposalDetailsDto?> GetDetailsAsync(int id, CancellationToken cancellationToken = default);
        Task<AssetDisposalCreateDto> GetForCreateAsync(int assetId, CancellationToken cancellationToken = default);
        Task<AssetDisposalConfirmDto> GetForConfirmAsync(int id, CancellationToken cancellationToken = default);
        Task<AssetDisposalCancelDto> GetForCancelAsync(int id, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<AssetLookupOptionDto>> GetVendorOptionsAsync(CancellationToken cancellationToken = default);
        Task<int> CreateAsync(AssetDisposalCreateDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task ConfirmAsync(AssetDisposalConfirmDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task CancelAsync(AssetDisposalCancelDto model, long? userId = null, CancellationToken cancellationToken = default);
    }
}
