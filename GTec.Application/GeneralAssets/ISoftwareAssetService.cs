using GTec.Application.Common.Models;
using GTec.Application.GeneralAssets.Dtos;

namespace GTec.Application.GeneralAssets
{
    public interface ISoftwareAssetService
    {
        Task<PagedResult<SoftwareAssetListItemDto>> GetPagedListAsync(SoftwareAssetListFilterDto filter, CancellationToken cancellationToken = default);
        Task<SoftwareAssetDetailsDto?> GetByIdAsync(int assetId, CancellationToken cancellationToken = default);
        Task<SoftwareAssetEditDto> GetForEditAsync(int assetId, CancellationToken cancellationToken = default);
        Task<SoftwareAssetEditOptionsDto> GetEditOptionsAsync(CancellationToken cancellationToken = default);
        Task<int> CreateAsync(SoftwareAssetEditDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task UpdateAsync(SoftwareAssetEditDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task DeactivateAsync(int assetId, long? userId = null, CancellationToken cancellationToken = default);
        Task<int> CreateAssignmentAsync(SoftwareAssignmentEditDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task EndAssignmentAsync(int assignmentId, DateTime unassignedAt, long? userId = null, CancellationToken cancellationToken = default);
    }
}
