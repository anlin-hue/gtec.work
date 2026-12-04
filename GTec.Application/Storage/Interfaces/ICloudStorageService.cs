using GTec.Application.Storage.Dtos;

namespace GTec.Application.Storage.Interfaces
{
    public interface ICloudStorageService
    {
        Task CopyAsync(string bucketName, string source, string destination, CancellationToken cancellationToken = default);

        string BucketName { get; }

        string EnvironmentPrefix { get; }

        Task<bool> BucketExistsAsync(CancellationToken cancellationToken = default);

        Task<bool> BucketExistsAsync(
            string bucketName,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<CloudStorageObjectDto>> ListObjectsAsync(
            string? prefix,
            int maxResults,
            CancellationToken cancellationToken = default);

        Task<string> UploadAsync(
            Stream stream,
            string objectName,
            string contentType,
            CancellationToken cancellationToken = default);

        Task<string> CreateV4UploadSignedUrlAsync(
            string objectName,
            string contentType,
            TimeSpan validFor,
            CancellationToken cancellationToken = default);

        Task DownloadToAsync(
            string objectName,
            Stream destination,
            CancellationToken cancellationToken = default);

        Task<CloudStorageDownloadResult> DownloadAsync(
            string objectName,
            CancellationToken cancellationToken = default);

        Task<CloudStorageDownloadResult> DownloadAsync(
            string bucketName,
            string objectName,
            CancellationToken cancellationToken = default);

        Task DeleteAsync(
            string objectName,
            CancellationToken cancellationToken = default);

        Task DeleteAsync(
            string bucketName,
            string objectName,
            CancellationToken cancellationToken = default);
    }
}
