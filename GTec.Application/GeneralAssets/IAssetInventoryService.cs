using GTec.Application.Common.Models;
using GTec.Application.GeneralAssets.Dtos;

namespace GTec.Application.GeneralAssets
{
    public interface IAssetInventoryService
    {
        Task<PagedResult<AssetInventoryListItemDto>> GetPagedListAsync(AssetInventoryListFilterDto filter, CancellationToken cancellationToken = default);
        Task<AssetInventoryDetailsDto?> GetDetailsAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(AssetInventoryCreateDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task<AssetInventoryItemEditDto> GetItemForEditAsync(int itemId, CancellationToken cancellationToken = default);
        Task UpdateItemAsync(AssetInventoryItemEditDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task<AssetInventoryResolveDto> GetForResolveAsync(int itemId, CancellationToken cancellationToken = default);
        Task ResolveDifferenceAsync(AssetInventoryResolveDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task<AssetInventoryMovementContextDto> GetDifferenceMovementContextAsync(int itemId, int assetId, CancellationToken cancellationToken = default);
        Task MarkDifferenceResolvedByMovementAsync(int itemId, int movementId, long? userId = null, CancellationToken cancellationToken = default);
        Task CompleteAsync(int inventoryId, long? userId = null, CancellationToken cancellationToken = default);
    }
}
