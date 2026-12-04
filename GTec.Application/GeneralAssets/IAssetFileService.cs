using GTec.Application.GeneralAssets.Dtos;
using GTec.Application.Storage.Dtos;

namespace GTec.Application.GeneralAssets
{
    public interface IAssetFileService
    {
        Task<IReadOnlyList<AssetFileListItemDto>> GetListByAssetIdAsync(int assetId, CancellationToken cancellationToken = default);
        Task<AssetFileUploadDto> GetForUploadAsync(int assetId, string? fileCategory = null, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<AssetLookupOptionDto>> GetFileCategoryOptionsAsync(CancellationToken cancellationToken = default);
        Task<int> UploadAsync(AssetFileUploadDto input, Stream content, string originalFileName, string? contentType, long fileSizeBytes, string? userId, CancellationToken cancellationToken = default);
        Task<CloudStorageDownloadResult> DownloadAsync(int fileMasterId, string? userId, string? ipAddress, string? userAgent, CancellationToken cancellationToken = default);
        Task DeleteAsync(int assetId, int fileMasterId, string? userId, CancellationToken cancellationToken = default);
    }
}
