using System.Text.Json;
using GTec.Application.Storage;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using Microsoft.Extensions.Options;

namespace GTec.Infrastructure.Services.Storage
{
    /// <summary>
    /// Development / Local 專用的檔案儲存實作。
    /// 以本機檔案系統模擬 Cloud Storage 的 object / bucket 行為，
    /// 讓本機開發不需要 Google ADC；Cloud Run 仍使用 GoogleCloudStorageService。
    /// </summary>
    public sealed class LocalFileStorageService : ICloudStorageService
    {
        private const string MetadataSuffix = ".gtecmeta.json";
        private readonly StorageOptions _options;
        private readonly string _rootPath;

        public LocalFileStorageService(IOptions<StorageOptions> options)
        {
            _options = options.Value;
            _rootPath = Path.Combine(Directory.GetCurrentDirectory(), "App_Data", "LocalStorage");
        }

        public Task CopyAsync(string bucketName, string source, string destination, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var from = GetObjectPath(bucketName, RequireObjectName(source));
            var to = GetObjectPath(bucketName, RequireObjectName(destination));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(from, to, overwrite: true);
            if (File.Exists(from + MetadataSuffix)) File.Copy(from + MetadataSuffix, to + MetadataSuffix, overwrite: true);
            return Task.CompletedTask;
        }

        public string BucketName => string.IsNullOrWhiteSpace(_options.BucketName)
            ? "local"
            : _options.BucketName.Trim();

        public string EnvironmentPrefix => _options.EnvironmentPrefix;

        public Task<bool> BucketExistsAsync(CancellationToken cancellationToken = default)
            => BucketExistsAsync(BucketName, cancellationToken);

        public Task<bool> BucketExistsAsync(string bucketName, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Directory.CreateDirectory(GetBucketPath(bucketName));
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<CloudStorageObjectDto>> ListObjectsAsync(
            string? prefix,
            int maxResults,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (maxResults <= 0) return Task.FromResult<IReadOnlyList<CloudStorageObjectDto>>(Array.Empty<CloudStorageObjectDto>());

            var bucketPath = GetBucketPath(BucketName);
            Directory.CreateDirectory(bucketPath);
            var normalizedPrefix = NormalizeObjectName(prefix ?? string.Empty);

            var items = Directory
                .EnumerateFiles(bucketPath, "*", SearchOption.AllDirectories)
                .Where(path => !path.EndsWith(MetadataSuffix, StringComparison.OrdinalIgnoreCase))
                .Select(path =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var objectName = Path.GetRelativePath(bucketPath, path).Replace('\\', '/');
                    if (!string.IsNullOrWhiteSpace(normalizedPrefix)
                        && !objectName.StartsWith(normalizedPrefix, StringComparison.Ordinal))
                    {
                        return null;
                    }

                    var info = new FileInfo(path);
                    var metadata = ReadMetadata(path);
                    return new CloudStorageObjectDto
                    {
                        Name = objectName,
                        FileName = Path.GetFileName(objectName),
                        ContentType = metadata?.ContentType ?? GetContentType(objectName),
                        SizeText = info.Length.ToString(),
                        UpdatedAt = info.LastWriteTimeUtc
                    };
                })
                .Where(x => x != null)
                .Take(maxResults)
                .Cast<CloudStorageObjectDto>()
                .ToList();

            return Task.FromResult<IReadOnlyList<CloudStorageObjectDto>>(items);
        }

        public async Task<string> UploadAsync(
            Stream stream,
            string objectName,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            if (stream == null || stream == Stream.Null)
                throw new ArgumentException("上傳內容不可為空。", nameof(stream));

            var normalizedObjectName = RequireObjectName(objectName);
            var targetPath = GetObjectPath(BucketName, normalizedObjectName);
            Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);

            await using (var output = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await stream.CopyToAsync(output, cancellationToken);
            }

            var metadata = new LocalStorageMetadata
            {
                ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType,
                UpdatedAt = DateTime.UtcNow
            };
            await File.WriteAllTextAsync(targetPath + MetadataSuffix, JsonSerializer.Serialize(metadata), cancellationToken);

            return normalizedObjectName;
        }


        public Task<string> CreateV4UploadSignedUrlAsync(
            string objectName,
            string contentType,
            TimeSpan validFor,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException("Local Storage 不支援瀏覽器 Signed URL 直傳；大型標案請在 Cloud Run / Cloud Storage 環境使用。" );

        public async Task DownloadToAsync(
            string objectName,
            Stream destination,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var normalizedObjectName = RequireObjectName(objectName);
            var sourcePath = GetObjectPath(BucketName, normalizedObjectName);
            if (!File.Exists(sourcePath))
                throw new FileNotFoundException($"Local Storage 找不到檔案：{normalizedObjectName}", sourcePath);
            await using var input = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
            await input.CopyToAsync(destination, cancellationToken);
        }

        public Task<CloudStorageDownloadResult> DownloadAsync(
            string objectName,
            CancellationToken cancellationToken = default)
            => DownloadAsync(BucketName, objectName, cancellationToken);

        public async Task<CloudStorageDownloadResult> DownloadAsync(
            string bucketName,
            string objectName,
            CancellationToken cancellationToken = default)
        {
            var normalizedObjectName = RequireObjectName(objectName);
            var sourcePath = GetObjectPath(bucketName, normalizedObjectName);
            if (!File.Exists(sourcePath))
                throw new FileNotFoundException($"Local Storage 找不到檔案：{normalizedObjectName}", sourcePath);

            var memory = new MemoryStream();
            await using (var input = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true))
            {
                await input.CopyToAsync(memory, cancellationToken);
            }
            memory.Position = 0;

            var metadata = ReadMetadata(sourcePath);
            return new CloudStorageDownloadResult
            {
                Content = memory,
                ContentType = metadata?.ContentType ?? GetContentType(normalizedObjectName),
                FileName = Path.GetFileName(normalizedObjectName)
            };
        }

        public Task DeleteAsync(string objectName, CancellationToken cancellationToken = default)
            => DeleteAsync(BucketName, objectName, cancellationToken);

        public Task DeleteAsync(string bucketName, string objectName, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var normalizedObjectName = RequireObjectName(objectName);
            var path = GetObjectPath(bucketName, normalizedObjectName);
            if (File.Exists(path)) File.Delete(path);
            var metadataPath = path + MetadataSuffix;
            if (File.Exists(metadataPath)) File.Delete(metadataPath);
            return Task.CompletedTask;
        }

        private string GetBucketPath(string? bucketName)
        {
            var safeBucket = string.IsNullOrWhiteSpace(bucketName) ? "local" : bucketName.Trim();
            foreach (var invalid in Path.GetInvalidFileNameChars())
                safeBucket = safeBucket.Replace(invalid, '_');

            var fullPath = Path.GetFullPath(Path.Combine(_rootPath, safeBucket));
            var root = Path.GetFullPath(_rootPath) + Path.DirectorySeparatorChar;
            if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Local Storage Bucket 路徑不合法。");
            return fullPath;
        }

        private string GetObjectPath(string? bucketName, string objectName)
        {
            var bucketPath = GetBucketPath(bucketName);
            var relativePath = NormalizeObjectName(objectName).Replace('/', Path.DirectorySeparatorChar);
            var fullPath = Path.GetFullPath(Path.Combine(bucketPath, relativePath));
            var bucketRoot = Path.GetFullPath(bucketPath) + Path.DirectorySeparatorChar;
            if (!fullPath.StartsWith(bucketRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Local Storage ObjectName 路徑不合法。");
            return fullPath;
        }

        private static string RequireObjectName(string? objectName)
        {
            var normalized = NormalizeObjectName(objectName ?? string.Empty);
            if (string.IsNullOrWhiteSpace(normalized))
                throw new ArgumentException("Object name 不可為空。", nameof(objectName));
            return normalized;
        }

        private static string NormalizeObjectName(string value)
        {
            var normalized = value.Replace('\\', '/').Trim().TrimStart('/');
            if (normalized.Split('/', StringSplitOptions.RemoveEmptyEntries).Any(x => x == ".."))
                throw new InvalidOperationException("ObjectName 不可包含上層路徑。");
            return normalized;
        }

        private static LocalStorageMetadata? ReadMetadata(string filePath)
        {
            try
            {
                var metadataPath = filePath + MetadataSuffix;
                if (!File.Exists(metadataPath)) return null;
                return JsonSerializer.Deserialize<LocalStorageMetadata>(File.ReadAllText(metadataPath));
            }
            catch
            {
                return null;
            }
        }

        private static string GetContentType(string fileName)
        {
            return Path.GetExtension(fileName).ToLowerInvariant() switch
            {
                ".pdf" => "application/pdf",
                ".txt" => "text/plain",
                ".csv" => "text/csv",
                ".json" => "application/json",
                ".zip" => "application/zip",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".gif" => "image/gif",
                ".webp" => "image/webp",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                _ => "application/octet-stream"
            };
        }

        private sealed class LocalStorageMetadata
        {
            public string ContentType { get; set; } = "application/octet-stream";
            public DateTime UpdatedAt { get; set; }
        }
    }
}
