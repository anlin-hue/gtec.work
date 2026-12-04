using GTec.Application.Common.Models;
using GTec.Application.GeneralAssets.Dtos;

namespace GTec.Application.GeneralAssets
{
    public interface IAssetMaintenanceService
    {
        Task<PagedResult<AssetMaintenanceListItemDto>> GetPagedListAsync(AssetMaintenanceListFilterDto filter, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<AssetMaintenanceListItemDto>> GetListByAssetIdAsync(int assetId, CancellationToken cancellationToken = default);
        Task<AssetMaintenanceDetailsDto?> GetDetailsAsync(int id, CancellationToken cancellationToken = default);
        Task<AssetMaintenanceCreateDto> GetForCreateAsync(int assetId, CancellationToken cancellationToken = default);
        Task<AssetMaintenanceStartDto> GetForStartAsync(int id, CancellationToken cancellationToken = default);
        Task<AssetMaintenanceCompleteDto> GetForCompleteAsync(int id, CancellationToken cancellationToken = default);
        Task<AssetMaintenanceCancelDto> GetForCancelAsync(int id, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<AssetLookupOptionDto>> GetVendorOptionsAsync(CancellationToken cancellationToken = default);
        Task<int> CreateAsync(AssetMaintenanceCreateDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task StartAsync(AssetMaintenanceStartDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task CompleteAsync(AssetMaintenanceCompleteDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task CancelAsync(AssetMaintenanceCancelDto model, long? userId = null, CancellationToken cancellationToken = default);
    }
}
