using GTec.Application.Storage;
using Google.Apis.Auth.OAuth2;
using System.Net.Http;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using Google.Cloud.Storage.V1;
using Microsoft.Extensions.Options;
using System.IO;

namespace GTec.Infrastructure.Services.Storage
{
    public class GoogleCloudStorageService : ICloudStorageService
    {
        private readonly StorageOptions _options;
        private StorageClient? _storageClient;

        public GoogleCloudStorageService(IOptions<StorageOptions> options)
        {
            _options = options.Value;
        }

        public async Task CopyAsync(string bucketName, string source, string destination, CancellationToken cancellationToken = default)
        {
            bucketName = RequireBucketName(bucketName);
            await GetStorageClient().CopyObjectAsync(bucketName, source, bucketName, destination, cancellationToken: cancellationToken);
        }

        public string BucketName => _options.BucketName;

        public string EnvironmentPrefix => _options.EnvironmentPrefix;

        public async Task<bool> BucketExistsAsync(CancellationToken cancellationToken = default)
        {
            return await BucketExistsAsync(_options.BucketName, cancellationToken);
        }

        public async Task<bool> BucketExistsAsync(
            string bucketName,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(bucketName))
            {
                return false;
            }

            try
            {
                var storageClient = GetStorageClient();
                await storageClient.GetBucketAsync(bucketName, cancellationToken: cancellationToken);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public async Task<IReadOnlyList<CloudStorageObjectDto>> ListObjectsAsync(
            string? prefix,
            int maxResults,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(_options.BucketName))
            {
                return Array.Empty<CloudStorageObjectDto>();
            }

            var items = new List<CloudStorageObjectDto>();

            try
            {
                var storageClient = GetStorageClient();
                var objects = storageClient.ListObjectsAsync(_options.BucketName, prefix);

                await foreach (var storageObject in objects.WithCancellation(cancellationToken))
                {
                    items.Add(new CloudStorageObjectDto
                    {
                        Name = storageObject.Name ?? string.Empty,
                        FileName = Path.GetFileName(storageObject.Name ?? string.Empty),
                        ContentType = storageObject.ContentType ?? "application/octet-stream",
                        SizeText = storageObject.Size?.ToString() ?? "0",
                        UpdatedAt = storageObject.Updated
                    });

                    if (items.Count >= maxResults)
                    {
                        break;
                    }
                }
            }
            catch
            {
                return Array.Empty<CloudStorageObjectDto>();
            }

            return items;
        }

        public async Task<string> UploadAsync(
            Stream stream,
            string objectName,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            var bucketName = RequireBucketName(_options.BucketName);

            if (string.IsNullOrWhiteSpace(objectName))
            {
                throw new ArgumentException("Object name 不可為空。", nameof(objectName));
            }

            try
            {
                var storageClient = GetStorageClient();

                await storageClient.UploadObjectAsync(
                    bucket: bucketName,
                    objectName: objectName,
                    contentType: string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType,
                    source: stream,
                    cancellationToken: cancellationToken);

                return objectName;
            }
            catch (InvalidOperationException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Cloud Storage 上傳失敗：{ex.Message}", ex);
            }
        }


        public Task<string> CreateV4UploadSignedUrlAsync(
            string objectName,
            string contentType,
            TimeSpan validFor,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var bucketName = RequireBucketName(_options.BucketName);
            if (string.IsNullOrWhiteSpace(objectName))
                throw new ArgumentException("Object name 不可為空。", nameof(objectName));

            var headers = new Dictionary<string, IEnumerable<string>>
            {
                ["Content-Type"] = new[] { string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType }
            };
            var signer = UrlSigner.FromCredential(GoogleCredential.GetApplicationDefault());
            var template = UrlSigner.RequestTemplate
                .FromBucket(bucketName)
                .WithObjectName(objectName)
                .WithHttpMethod(HttpMethod.Put)
                .WithContentHeaders(headers);
            var options = UrlSigner.Options.FromDuration(validFor);
            return Task.FromResult(signer.Sign(template, options));
        }

        public async Task DownloadToAsync(
            string objectName,
            Stream destination,
            CancellationToken cancellationToken = default)
        {
            var bucketName = RequireBucketName(_options.BucketName);
            if (string.IsNullOrWhiteSpace(objectName))
                throw new ArgumentException("Object name 不可為空。", nameof(objectName));
            if (destination == null || !destination.CanWrite)
                throw new ArgumentException("Destination stream 必須可寫入。", nameof(destination));

            var storageClient = GetStorageClient();
            await storageClient.DownloadObjectAsync(bucketName, objectName, destination, cancellationToken: cancellationToken);
        }

        public async Task<CloudStorageDownloadResult> DownloadAsync(
            string objectName,
            CancellationToken cancellationToken = default)
        {
            return await DownloadAsync(_options.BucketName, objectName, cancellationToken);
        }

        public async Task<CloudStorageDownloadResult> DownloadAsync(
            string bucketName,
            string objectName,
            CancellationToken cancellationToken = default)
        {
            bucketName = RequireBucketName(bucketName);

            if (string.IsNullOrWhiteSpace(objectName))
            {
                throw new ArgumentException("Object name 不可為空。", nameof(objectName));
            }

            MemoryStream? memoryStream = null;
            try
            {
                var storageClient = GetStorageClient();

                var storageObject = await storageClient.GetObjectAsync(
                    bucket: bucketName,
                    objectName: objectName,
                    cancellationToken: cancellationToken);

                memoryStream = new MemoryStream();

                await storageClient.DownloadObjectAsync(
                    bucket: bucketName,
                    objectName: objectName,
                    destination: memoryStream,
                    cancellationToken: cancellationToken);

                memoryStream.Position = 0;

                return new CloudStorageDownloadResult
                {
                    Content = memoryStream,
                    ContentType = storageObject.ContentType ?? "application/octet-stream",
                    FileName = Path.GetFileName(objectName)
                };
            }
            catch (Google.GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
            {
                memoryStream?.Dispose();
                throw new FileNotFoundException("Cloud Storage object does not exist.", objectName, ex);
            }
            catch (Exception ex)
            {
                memoryStream?.Dispose();
                cancellationToken.ThrowIfCancellationRequested();
                throw new InvalidOperationException($"Cloud Storage 下載失敗：Bucket={bucketName}, ObjectName={objectName}, Error={ex.Message}", ex);
            }
        }

        public async Task DeleteAsync(
            string objectName,
            CancellationToken cancellationToken = default)
        {
            await DeleteAsync(_options.BucketName, objectName, cancellationToken);
        }

        public async Task DeleteAsync(
            string bucketName,
            string objectName,
            CancellationToken cancellationToken = default)
        {
            bucketName = RequireBucketName(bucketName);

            if (string.IsNullOrWhiteSpace(objectName))
            {
                throw new ArgumentException("Object name 不可為空。", nameof(objectName));
            }

            try
            {
                var storageClient = GetStorageClient();

                await storageClient.DeleteObjectAsync(
                    bucket: bucketName,
                    objectName: objectName,
                    cancellationToken: cancellationToken);
            }
            catch (Google.GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Cloud Storage 刪除失敗：Bucket={bucketName}, ObjectName={objectName}, Error={ex.Message}", ex);
            }
        }

        private static string RequireBucketName(string? bucketName)
        {
            if (string.IsNullOrWhiteSpace(bucketName))
            {
                throw new InvalidOperationException("Storage:BucketName 尚未設定。");
            }

            return bucketName.Trim();
        }

        private StorageClient GetStorageClient()
        {
            if (_storageClient != null)
            {
                return _storageClient;
            }

            try
            {
                _storageClient = StorageClient.Create();
                return _storageClient;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    "找不到 Google Cloud 認證。若在本機執行，請使用 gcloud auth application-default login；若在 Docker 本機執行，請掛載 ADC 憑證；若部署到 Cloud Run，請確認 Cloud Run Service Account 有 Storage Object Admin 權限。",
                    ex);
            }
        }
    }
}
