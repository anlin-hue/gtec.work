using GTec.Application.Storage.Dtos;

namespace GTec.Application.Storage.Interfaces
{
    public interface IFileStorageAppService
    {
        FileDeletionTicket CreateDeletionTicket(int fileMasterId, string bucketName, string objectName);
        Task StageDeletionAsync(FileDeletionTicket ticket, CancellationToken ct = default);
        Task RestoreDeletionAsync(FileDeletionTicket ticket, CancellationToken ct = default);
        Task FinalizeDeletionAsync(FileDeletionTicket ticket, CancellationToken ct = default);

        Task<bool> BucketExistsAsync(CancellationToken cancellationToken = default);

        Task<IReadOnlyList<FileStorageListItemDto>> ListAsync(
            string prefix,
            int maxResults,
            CancellationToken cancellationToken = default);

        Task<FileUploadResultDto> UploadAsync(
            FileUploadRequestDto request,
            CancellationToken cancellationToken = default);

        Task<CloudStorageDownloadResult> DownloadAsync(
            string objectName,
            string? userId,
            string? ipAddress,
            string? userAgent,
            CancellationToken cancellationToken = default);

        Task<CloudStorageDownloadResult> ReadAsync(
            string objectName,
            CancellationToken cancellationToken = default);

        Task<CloudStorageDownloadResult?> TryReadAsync(
            string objectName,
            CancellationToken cancellationToken = default);

        Task DeleteAsync(
            string objectName,
            string? userId,
            CancellationToken cancellationToken = default);
    }
}
