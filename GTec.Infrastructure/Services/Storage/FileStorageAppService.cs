using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;

namespace GTec.Infrastructure.Services.Storage
{
    public class FileStorageAppService : IFileStorageAppService
    {
        private readonly ICloudStorageService _cloudStorageService;
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<FileStorageAppService> _logger;

        public FileStorageAppService(
            ICloudStorageService cloudStorageService,
            ApplicationDbContext dbContext,
            ILogger<FileStorageAppService> logger)
        {
            _cloudStorageService = cloudStorageService;
            _dbContext = dbContext;
            _logger = logger;
        }

        private readonly HashSet<string> _verifiedDeletions = new(StringComparer.Ordinal);
        private const string DeletionPrefix = "_pending-delete/excel-collection/";
        public FileDeletionTicket CreateDeletionTicket(int fileMasterId, string bucketName, string objectName)
        {
            RequireLiveObject(objectName);
            return new(fileMasterId, string.IsNullOrWhiteSpace(bucketName) ? _cloudStorageService.BucketName : bucketName,
                objectName, DeletionPrefix + Guid.NewGuid().ToString("N"));
        }
        public async Task StageDeletionAsync(FileDeletionTicket ticket, CancellationToken ct = default)
        {
            ValidateTicket(ticket);
            // Copy first: the recoverable bytes must exist before removing the live path.
            await _cloudStorageService.CopyAsync(ticket.BucketName, ticket.OriginalObjectName, ticket.QuarantineObjectName, ct);
            using (var original = (await _cloudStorageService.DownloadAsync(ticket.BucketName, ticket.OriginalObjectName, ct)).Content)
            using (var backup = (await _cloudStorageService.DownloadAsync(ticket.BucketName, ticket.QuarantineObjectName, ct)).Content)
            {
                if (!System.Security.Cryptography.SHA256.HashData(original).SequenceEqual(System.Security.Cryptography.SHA256.HashData(backup)))
                    throw new InvalidOperationException("Deletion backup verification failed.");
            }
            _verifiedDeletions.Add(ticket.QuarantineObjectName);
            await _cloudStorageService.DeleteAsync(ticket.BucketName, ticket.OriginalObjectName, ct);
        }
        public async Task RestoreDeletionAsync(FileDeletionTicket ticket, CancellationToken ct = default)
        {
            ValidateTicket(ticket);
            if (!_verifiedDeletions.Contains(ticket.QuarantineObjectName))
            {
                // Staging never reached removal of the live object; do not restore an incomplete copy over it.
                using var original = (await _cloudStorageService.DownloadAsync(ticket.BucketName, ticket.OriginalObjectName, ct)).Content;
                await _cloudStorageService.DeleteAsync(ticket.BucketName, ticket.QuarantineObjectName, ct);
                return;
            }
            await _cloudStorageService.CopyAsync(ticket.BucketName, ticket.QuarantineObjectName, ticket.OriginalObjectName, ct);
            using (var backup = (await _cloudStorageService.DownloadAsync(ticket.BucketName, ticket.QuarantineObjectName, ct)).Content)
            using (var restored = (await _cloudStorageService.DownloadAsync(ticket.BucketName, ticket.OriginalObjectName, ct)).Content)
            {
                if (!System.Security.Cryptography.SHA256.HashData(backup).SequenceEqual(System.Security.Cryptography.SHA256.HashData(restored)))
                    throw new InvalidOperationException("Deletion restoration verification failed.");
            }
            await _cloudStorageService.DeleteAsync(ticket.BucketName, ticket.QuarantineObjectName, ct);
        }
        public Task FinalizeDeletionAsync(FileDeletionTicket ticket, CancellationToken ct = default)
        {
            ValidateTicket(ticket);
            return _cloudStorageService.DeleteAsync(ticket.BucketName, ticket.QuarantineObjectName, ct);
        }
        private static void ValidateTicket(FileDeletionTicket ticket)
        {
            RequireLiveObject(ticket.OriginalObjectName);
            if (!ticket.QuarantineObjectName.StartsWith(DeletionPrefix, StringComparison.Ordinal))
                throw new InvalidOperationException("Invalid deletion ticket.");
        }
        private static void RequireLiveObject(string objectName)
        {
            if (objectName.StartsWith("_pending-delete/", StringComparison.Ordinal))
                throw new InvalidOperationException("暫存刪除檔案不可供正常流程使用。");
        }

        public async Task<bool> BucketExistsAsync(CancellationToken cancellationToken = default)
        {
            return await _cloudStorageService.BucketExistsAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<FileStorageListItemDto>> ListAsync(
            string prefix,
            int maxResults,
            CancellationToken cancellationToken = default)
        {
            RequireLiveObject(prefix);
            var objects = (await _cloudStorageService.ListObjectsAsync(prefix, maxResults, cancellationToken))
                .Where(x => !x.Name.StartsWith("_pending-delete/", StringComparison.Ordinal)).ToArray();
            var objectNames = objects
                .Select(x => x.Name)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            var fileMasters = objectNames.Count == 0
                ? new List<FileMaster>()
                : await _dbContext.FileMasters
                    .AsNoTracking()
                    .Where(x => objectNames.Contains(x.ObjectName) && x.IsActive)
                    .ToListAsync(cancellationToken);

            var fileMasterMap = fileMasters
                .GroupBy(x => x.ObjectName, StringComparer.Ordinal)
                .ToDictionary(x => x.Key, x => x.OrderByDescending(y => y.CreatedAt).First(), StringComparer.Ordinal);

            return objects.Select(storageObject =>
            {
                fileMasterMap.TryGetValue(storageObject.Name, out var fileMaster);

                var originalFileName = fileMaster?.OriginalFileName ?? storageObject.FileName;
                var displayName = fileMaster?.DisplayName;

                if (string.IsNullOrWhiteSpace(displayName))
                {
                    displayName = originalFileName;
                }

                return new FileStorageListItemDto
                {
                    FileMasterId = fileMaster?.Id,
                    ObjectName = storageObject.Name,
                    DisplayName = displayName ?? storageObject.FileName,
                    OriginalFileName = originalFileName,
                    StoredFileName = fileMaster?.StoredFileName ?? storageObject.FileName,
                    ContentType = fileMaster?.ContentType ?? storageObject.ContentType,
                    FileCategory = fileMaster?.FileCategory ?? string.Empty,
                    AccessScope = fileMaster?.AccessScope ?? string.Empty,
                    SourceType = fileMaster?.SourceType ?? string.Empty,
                    SortOrder = fileMaster?.SortOrder ?? 0,
                    IsPublic = fileMaster?.IsPublic ?? false,
                    IsDownloadable = fileMaster?.IsDownloadable ?? true,
                    SizeText = fileMaster?.FileSizeBytes.ToString() ?? storageObject.SizeText,
                    UpdatedAt = fileMaster?.UpdatedAt ?? storageObject.UpdatedAt,
                    DownloadCount = fileMaster?.DownloadCount ?? 0,
                    HasDatabaseRecord = fileMaster != null
                };
            }).ToList();
        }

        public async Task<FileUploadResultDto> UploadAsync(
            FileUploadRequestDto request,
            CancellationToken cancellationToken = default)
        {
            if (request.Content == null || request.Content == Stream.Null)
            {
                throw new ArgumentException("上傳內容不可為空。", nameof(request));
            }

            if (request.FileSizeBytes <= 0)
            {
                throw new ArgumentException("檔案大小不可為 0。", nameof(request));
            }

            var safeFileName = SanitizeFileName(request.OriginalFileName);
            var extension = NormalizeFileExtension(Path.GetExtension(safeFileName));
            var contentType = string.IsNullOrWhiteSpace(request.ContentType)
                ? "application/octet-stream"
                : Truncate(request.ContentType, 150)!;

            var normalizedPrefix = BuildObjectPrefix(request.Prefix);
            var storedFileName = $"{Guid.NewGuid():N}{extension}";
            var objectName = $"{normalizedPrefix}{DateTime.UtcNow:yyyy/MM/dd}/{storedFileName}";
            var uploaded = false;
            var collectionClock = request.ReferenceType == "CAPTURE_EXCEL" ? System.Diagnostics.Stopwatch.StartNew() : null;

            try
            {
                await _cloudStorageService.UploadAsync(
                    request.Content,
                    objectName,
                    contentType,
                    cancellationToken);

                uploaded = true;
                if (collectionClock != null)
                    _logger.LogInformation("ExcelCollection Stage=SourceFileSaved ElapsedMs={ElapsedMs} ActivityId={ActivityId}",
                        collectionClock.Elapsed.TotalMilliseconds, System.Diagnostics.Activity.Current?.TraceId.ToString());

                var fileMaster = new FileMaster
                {
                    ModuleCode = NormalizeCode(request.ModuleCode, "HOME", 50),
                    ReferenceType = NormalizeCode(request.ReferenceType, "HOME", 50),
                    ReferenceId = NormalizeCode(request.ReferenceId, "HOME", 100),
                    FileCategory = NormalizeCode(request.FileCategory, "downloads", 50),
                    OriginalFileName = Truncate(safeFileName, 255) ?? safeFileName,
                    StoredFileName = Truncate(storedFileName, 255) ?? storedFileName,
                    DisplayName = Truncate(string.IsNullOrWhiteSpace(request.DisplayName) ? safeFileName : request.DisplayName, 255),
                    FileExtension = Truncate(extension, 20) ?? extension,
                    ContentType = contentType,
                    FileSizeBytes = request.FileSizeBytes,
                    BucketName = Truncate(_cloudStorageService.BucketName, 255) ?? string.Empty,
                    ObjectName = Truncate(objectName, 1024) ?? objectName,
                    Checksum = null,
                    VersionNo = Truncate(request.VersionNo, 50),
                    Description = Truncate(request.Description, 4000),
                    SourceType = NormalizeCode(request.SourceType, "UPLOAD", 30),
                    AccessScope = NormalizeCode(request.AccessScope, "PRIVATE", 30),
                    IsPublic = request.IsPublic,
                    IsDownloadable = request.IsDownloadable,
                    IsActive = true,
                    SortOrder = request.SortOrder,
                    DownloadCount = 0,
                    CreatedById = Truncate(request.UserId, 450),
                    CreatedAt = DateTime.UtcNow,
                    UpdatedById = null,
                    UpdatedAt = null,
                    DeletedById = null,
                    DeletedAt = null,
                    StorageLifecycle = string.Equals(request.ReferenceType, "BID_AGENT_WORKSPACE", StringComparison.OrdinalIgnoreCase) ? "WORKSPACE" : "FORMAL",
                    ExpiresAt = string.Equals(request.ReferenceType, "BID_AGENT_WORKSPACE", StringComparison.OrdinalIgnoreCase) ? DateTime.UtcNow.AddDays(7) : null,
                    LastAccessedAt = DateTime.UtcNow,
                    PromotedAt = string.Equals(request.ReferenceType, "BID_AGENT_WORKSPACE", StringComparison.OrdinalIgnoreCase) ? null : DateTime.UtcNow
                };

                _dbContext.FileMasters.Add(fileMaster);
                await _dbContext.SaveChangesAsync(cancellationToken);
                if (collectionClock != null)
                    _logger.LogInformation("ExcelCollection Stage=FileMasterCompleted ElapsedMs={ElapsedMs} ActivityId={ActivityId}",
                        collectionClock.Elapsed.TotalMilliseconds, System.Diagnostics.Activity.Current?.TraceId.ToString());

                return new FileUploadResultDto
                {
                    FileMasterId = fileMaster.Id,
                    OriginalFileName = safeFileName,
                    StoredFileName = storedFileName,
                    ObjectName = objectName
                };
            }
            catch (Exception ex)
            {
                // Strict preparation also tries cleanup when transport failed after writing
                // bytes. The GUID object belongs only to this upload; deletion is safe.
                if (uploaded || request.ReportCompensationFailure)
                {
                    try
                    {
                        await _cloudStorageService.DeleteAsync(objectName, CancellationToken.None);
                    }
                    catch (Exception deleteEx)
                    {
                        _logger.LogWarning(deleteEx, "Failed to delete orphan Cloud Storage object. ObjectName: {ObjectName}", objectName);
                        if (request.ReportCompensationFailure)
                            throw new FileStorageCompensationException(objectName, new AggregateException(ex, deleteEx));
                    }
                }

                throw new InvalidOperationException($"檔案上傳或資料庫寫入失敗：{GetFullExceptionMessage(ex)}", ex);
            }
        }

        public async Task<CloudStorageDownloadResult> DownloadAsync(
            string objectName,
            string? userId,
            string? ipAddress,
            string? userAgent,
            CancellationToken cancellationToken = default)
        {
            RequireLiveObject(objectName);
            if (string.IsNullOrWhiteSpace(objectName))
            {
                throw new ArgumentException("ObjectName 不可為空。", nameof(objectName));
            }

            var fileMaster = await _dbContext.FileMasters
                .FirstOrDefaultAsync(x => x.ObjectName == objectName && x.IsActive, cancellationToken);

            if (fileMaster != null && !fileMaster.IsDownloadable)
            {
                var failureReason = "此檔案目前不允許下載。";

                await WriteDownloadLogAsync(
                    fileMaster,
                    userId,
                    ipAddress,
                    userAgent,
                    false,
                    failureReason,
                    cancellationToken);

                throw new InvalidOperationException(failureReason);
            }

            try
            {
                var bucketName = ResolveBucketName(fileMaster);

                var result = await _cloudStorageService.DownloadAsync(bucketName, objectName, cancellationToken);

                if (fileMaster != null)
                {
                    result.FileName = string.IsNullOrWhiteSpace(fileMaster.OriginalFileName)
                        ? result.FileName
                        : fileMaster.OriginalFileName;

                    fileMaster.DownloadCount += 1;
                    fileMaster.UpdatedById = Truncate(userId, 450);
                    fileMaster.UpdatedAt = DateTime.UtcNow;

                    _dbContext.FileDownloadLogs.Add(CreateDownloadLog(
                        fileMaster,
                        userId,
                        ipAddress,
                        userAgent,
                        true,
                        null));

                    await _dbContext.SaveChangesAsync(cancellationToken);
                }

                return result;
            }
            catch (Exception ex)
            {
                if (fileMaster != null)
                {
                    try
                    {
                        await WriteDownloadLogAsync(
                            fileMaster,
                            userId,
                            ipAddress,
                            userAgent,
                            false,
                            GetFullExceptionMessage(ex),
                            CancellationToken.None);
                    }
                    catch (Exception logEx)
                    {
                        _logger.LogWarning(logEx, "Failed to write FileDownloadLog. ObjectName: {ObjectName}", objectName);
                    }
                }

                throw new InvalidOperationException($"檔案下載失敗：{GetFullExceptionMessage(ex)}", ex);
            }
        }

        public async Task<CloudStorageDownloadResult> ReadAsync(
            string objectName,
            CancellationToken cancellationToken = default)
        {
            RequireLiveObject(objectName);
            if (string.IsNullOrWhiteSpace(objectName))
            {
                throw new ArgumentException("ObjectName 不可為空。", nameof(objectName));
            }

            var fileMaster = await _dbContext.FileMasters
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.ObjectName == objectName && x.IsActive, cancellationToken);

            var bucketName = ResolveBucketName(fileMaster);

            return await _cloudStorageService.DownloadAsync(bucketName, objectName, cancellationToken);
        }

        public async Task<CloudStorageDownloadResult?> TryReadAsync(
            string objectName,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(objectName))
            {
                return null;
            }

            try
            {
                return await ReadAsync(objectName, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to read Cloud Storage object. ObjectName: {ObjectName}", objectName);
                return null;
            }
        }

        public async Task DeleteAsync(
            string objectName,
            string? userId,
            CancellationToken cancellationToken = default)
        {
            RequireLiveObject(objectName);
            if (string.IsNullOrWhiteSpace(objectName))
            {
                throw new ArgumentException("ObjectName 不可為空。", nameof(objectName));
            }

            var fileMaster = await _dbContext.FileMasters
                .FirstOrDefaultAsync(x => x.ObjectName == objectName && x.IsActive, cancellationToken);

            var bucketName = ResolveBucketName(fileMaster);

            await _cloudStorageService.DeleteAsync(bucketName, objectName, cancellationToken);

            if (fileMaster != null)
            {
                fileMaster.IsActive = false;
                fileMaster.DeletedById = Truncate(userId, 450);
                fileMaster.DeletedAt = DateTime.UtcNow;
                fileMaster.UpdatedById = Truncate(userId, 450);
                fileMaster.UpdatedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync(cancellationToken);
            }
        }

        private async Task WriteDownloadLogAsync(
            FileMaster fileMaster,
            string? userId,
            string? ipAddress,
            string? userAgent,
            bool isSuccess,
            string? failureReason,
            CancellationToken cancellationToken)
        {
            _dbContext.FileDownloadLogs.Add(CreateDownloadLog(
                fileMaster,
                userId,
                ipAddress,
                userAgent,
                isSuccess,
                failureReason));

            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        private static FileDownloadLog CreateDownloadLog(
            FileMaster fileMaster,
            string? userId,
            string? ipAddress,
            string? userAgent,
            bool isSuccess,
            string? failureReason)
        {
            return new FileDownloadLog
            {
                FileMasterId = fileMaster.Id,
                AccessType = "DOWNLOAD",
                ObjectName = Truncate(fileMaster.ObjectName, 1024),
                OriginalFileName = Truncate(fileMaster.OriginalFileName, 255),
                UserId = Truncate(userId, 450),
                DownloadedAt = DateTime.UtcNow,
                IpAddress = Truncate(ipAddress, 64),
                UserAgent = Truncate(userAgent, 512),
                IsSuccess = isSuccess,
                FailureReason = Truncate(failureReason, 1000)
            };
        }

        private string ResolveBucketName(FileMaster? fileMaster)
        {
            if (!string.IsNullOrWhiteSpace(fileMaster?.BucketName))
            {
                return fileMaster.BucketName.Trim();
            }

            return _cloudStorageService.BucketName;
        }

        private string BuildObjectPrefix(string? prefix)
        {
            var environmentPrefix = NormalizePrefix(_cloudStorageService.EnvironmentPrefix, ensureTrailingSlash: false);
            var requestPrefix = NormalizePrefix(prefix, ensureTrailingSlash: false);

            requestPrefix = StripBucketName(requestPrefix);
            requestPrefix = StripEnvironmentPrefix(requestPrefix, environmentPrefix);

            var combinedPrefix = string.IsNullOrWhiteSpace(environmentPrefix)
                ? requestPrefix
                : string.IsNullOrWhiteSpace(requestPrefix)
                    ? environmentPrefix
                    : $"{environmentPrefix}/{requestPrefix}";

            return string.IsNullOrWhiteSpace(combinedPrefix)
                ? string.Empty
                : $"{combinedPrefix}/";
        }

        private string StripBucketName(string prefix)
        {
            var bucketName = NormalizePrefix(_cloudStorageService.BucketName, ensureTrailingSlash: false);

            if (string.IsNullOrWhiteSpace(prefix) || string.IsNullOrWhiteSpace(bucketName))
            {
                return prefix;
            }

            if (prefix.StartsWith($"gs://{bucketName}/", StringComparison.OrdinalIgnoreCase))
            {
                return prefix[$"gs://{bucketName}/".Length..];
            }

            if (prefix.Equals(bucketName, StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }

            if (prefix.StartsWith($"{bucketName}/", StringComparison.OrdinalIgnoreCase))
            {
                return prefix[(bucketName.Length + 1)..];
            }

            return prefix;
        }

        private static string StripEnvironmentPrefix(string prefix, string environmentPrefix)
        {
            if (string.IsNullOrWhiteSpace(prefix) || string.IsNullOrWhiteSpace(environmentPrefix))
            {
                return prefix;
            }

            if (prefix.Equals(environmentPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }

            if (prefix.StartsWith($"{environmentPrefix}/", StringComparison.OrdinalIgnoreCase))
            {
                return prefix[(environmentPrefix.Length + 1)..];
            }

            return prefix;
        }

        private static string NormalizePrefix(string? prefix, bool ensureTrailingSlash)
        {
            var value = (prefix ?? string.Empty).Trim().Replace("\\", "/");

            while (value.Contains("//", StringComparison.Ordinal) && !value.StartsWith("gs://", StringComparison.OrdinalIgnoreCase))
            {
                value = value.Replace("//", "/", StringComparison.Ordinal);
            }

            if (value.StartsWith("gs://", StringComparison.OrdinalIgnoreCase))
            {
                var scheme = "gs://";
                var path = value[scheme.Length..];

                while (path.Contains("//", StringComparison.Ordinal))
                {
                    path = path.Replace("//", "/", StringComparison.Ordinal);
                }

                value = $"{scheme}{path}";
            }

            value = value.Trim('/');

            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            if (ensureTrailingSlash && !value.EndsWith("/", StringComparison.Ordinal))
            {
                value += "/";
            }

            return value;
        }

        private static string SanitizeFileName(string fileName)
        {
            var name = Path.GetFileName(fileName);
            name = Regex.Replace(name, @"[^a-zA-Z0-9_\-.\u4e00-\u9fff]", "_");

            return string.IsNullOrWhiteSpace(name)
                ? $"upload_{DateTime.UtcNow:yyyyMMddHHmmss}"
                : name;
        }

        private static string NormalizeFileExtension(string? extension)
        {
            if (string.IsNullOrWhiteSpace(extension))
            {
                return ".bin";
            }

            return extension.StartsWith(".", StringComparison.Ordinal)
                ? extension
                : $".{extension}";
        }

        private static string NormalizeCode(string? value, string defaultValue, int maxLength)
        {
            var normalized = string.IsNullOrWhiteSpace(value)
                ? defaultValue
                : value.Trim();

            return Truncate(normalized, maxLength) ?? defaultValue;
        }

        private static string? Truncate(string? value, int maxLength)
        {
            if (string.IsNullOrEmpty(value))
            {
                return value;
            }

            return value.Length <= maxLength
                ? value
                : value[..maxLength];
        }

        private static string GetFullExceptionMessage(Exception ex)
        {
            var messages = new List<string>();
            var current = ex;

            while (current != null)
            {
                if (!string.IsNullOrWhiteSpace(current.Message))
                {
                    messages.Add(current.Message);
                }

                current = current.InnerException;
            }

            return string.Join(" | ", messages.Distinct());
        }
    }
}
