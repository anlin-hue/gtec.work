using GTec.Application.GeneralAssets.Dtos;

namespace GTec.Application.GeneralAssets
{
    public interface IAssetMovementService
    {
        Task<AssetMovementEditDto> GetForCreateAsync(int assetId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<AssetMovementListItemDto>> GetListByAssetIdAsync(int assetId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<AssetLookupOptionDto>> GetMovementTypeOptionsAsync(CancellationToken cancellationToken = default);
        Task<int> CreateAsync(AssetMovementEditDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task<int> CreateForLoanWorkflowAsync(AssetMovementEditDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task<int> CreateForDisposalWorkflowAsync(AssetMovementEditDto model, long? userId = null, CancellationToken cancellationToken = default);
    }
}
