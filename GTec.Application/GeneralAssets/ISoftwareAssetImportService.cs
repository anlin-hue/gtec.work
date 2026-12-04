using GTec.Application.GeneralAssets.Dtos;

namespace GTec.Application.GeneralAssets
{
    public interface ISoftwareAssetImportService
    {
        Task<int> StageAsync(
            string sourceFileName,
            IReadOnlyCollection<SoftwareAssetImportRowInputDto> rows,
            long? userId = null,
            CancellationToken cancellationToken = default);

        Task<SoftwareAssetImportBatchDto?> GetBatchAsync(
            int batchId,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<SoftwareAssetImportBatchListItemDto>> GetRecentBatchesAsync(
            int take = 20,
            CancellationToken cancellationToken = default);

        Task<int> ImportAsync(
            int batchId,
            long? userId = null,
            CancellationToken cancellationToken = default);

        Task CancelAsync(
            int batchId,
            long? userId = null,
            CancellationToken cancellationToken = default);
    }
}
