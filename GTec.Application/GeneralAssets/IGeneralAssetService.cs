using GTec.Application.Common.Models;
using GTec.Application.GeneralAssets.Dtos;

namespace GTec.Application.GeneralAssets
{
    public interface IGeneralAssetService
    {
        Task<PagedResult<AssetListItemDto>> GetPagedListAsync(AssetListFilterDto filter, CancellationToken cancellationToken = default);
        Task<AssetDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<AssetEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<AssetEditDto> GetForCopyCreateAsync(int id, CancellationToken cancellationToken = default);
        Task<AssetEditOptionsDto> GetEditOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<AssetLookupOptionDto>> SearchProjectLookupOptionsAsync(string? keyword, int take = 20, CancellationToken cancellationToken = default);
        Task<AssetNumberResultDto> GenerateNumberAsync(int companyId, int assetCategoryId, DateTime? purchaseDate = null, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(AssetEditDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task UpdateAsync(AssetEditDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task DeactivateAsync(int id, long? userId = null, CancellationToken cancellationToken = default);
    }
}
