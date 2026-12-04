using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Infrastructure.Mvc;

public sealed record PdfPreviewEntry(
    int FileMasterId, string BucketName, string ObjectName, string ContentType,
    string FileName, string OwnerUserId, DateTime CreatedAt, DateTime ExpiresAt);

/// <summary>PDF objects and token metadata survive web instance changes.</summary>
public sealed class PdfPreviewStore
{
    private const string ModuleCode = "PDF_PREVIEW";
    private const string ReferenceType = "PDF_PREVIEW";
    private readonly ICloudStorageService _storage;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PdfPreviewStore> _logger;

    public PdfPreviewStore(ICloudStorageService storage, IServiceScopeFactory scopeFactory,
        ILogger<PdfPreviewStore> logger)
    {
        _storage = storage;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task<string> SaveAsync(FileResult fileResult, string? ownerUserId,
        CancellationToken cancellationToken)
    {
        switch (fileResult)
        {
            case FileContentResult content:
                await using (var input = new MemoryStream(content.FileContents, writable: false))
                {
                    return await SaveStreamAsync(input, fileResult.FileDownloadName, ownerUserId, cancellationToken);
                }
            case FileStreamResult streamed:
                await using (var input = streamed.FileStream)
                await using (var buffer = new MemoryStream())
                {
                    if (input.CanSeek) input.Position = 0;
                    await input.CopyToAsync(buffer, cancellationToken);
                    buffer.Position = 0;
                    return await SaveStreamAsync(buffer, fileResult.FileDownloadName, ownerUserId, cancellationToken);
                }
            default:
                throw new NotSupportedException($"Unsupported PDF FileResult type: {fileResult.GetType().Name}");
        }
    }

    public async Task<string> SaveBytesAsync(byte[] pdfBytes, string fileName, string? ownerUserId,
        CancellationToken cancellationToken)
    {
        await using var input = new MemoryStream(pdfBytes, writable: false);
        return await SaveStreamAsync(input, fileName, ownerUserId, cancellationToken);
    }

    private string ObjectPrefix
    {
        get
        {
            var environmentPrefix = (_storage.EnvironmentPrefix ?? string.Empty).Trim().Trim('/');
            return string.IsNullOrEmpty(environmentPrefix)
                ? "pdf-preview/" : $"{environmentPrefix}/pdf-preview/";
        }
    }

    private async Task<string> SaveStreamAsync(MemoryStream content, string? fileName,
        string? ownerUserId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(ownerUserId))
            throw new ArgumentException("PDF preview requires an authenticated owner.", nameof(ownerUserId));

        // Reuse TEMP lifecycle; bounded cleanup also handles previews never opened again.
        await CleanupExpiredAsync(cancellationToken);
        var token = Guid.NewGuid().ToString("N");
        var now = DateTime.UtcNow;
        var objectName = $"{ObjectPrefix}{now:yyyy/MM/dd}/{token}.pdf";
        var name = Path.GetFileName((fileName ?? string.Empty).Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(name)) name = "PDF 文件.pdf";
        if (name.Length > 255) name = name[..251] + ".pdf";
        if (objectName.Length > 1024)
            throw new InvalidOperationException("PDF preview storage prefix exceeds the existing FileMaster limit.");

        var metadata = new FileMaster
        {
            ModuleCode = ModuleCode,
            ReferenceType = ReferenceType,
            ReferenceId = token,
            FileCategory = "pdf-preview",
            OriginalFileName = name,
            StoredFileName = token + ".pdf",
            DisplayName = name,
            FileExtension = ".pdf",
            ContentType = "application/pdf",
            FileSizeBytes = content.Length,
            BucketName = _storage.BucketName,
            ObjectName = objectName,
            SourceType = "SYSTEM",
            AccessScope = "PRIVATE",
            IsPublic = false,
            IsDownloadable = true,
            IsActive = true,
            CreatedById = ownerUserId,
            CreatedAt = now,
            LastAccessedAt = now,
            StorageLifecycle = "TEMP",
            ExpiresAt = now.AddHours(2)
        };

        // A separate DbContext prevents committing unrelated changes from the calling action.
        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        try
        {
            // Persist the TEMP cleanup record first, including if this instance stops during upload.
            db.FileMasters.Add(metadata);
            await db.SaveChangesAsync(cancellationToken);
            content.Position = 0;
            await _storage.UploadAsync(content, objectName, "application/pdf", cancellationToken);
            return token; // Never redirect before the shared metadata has committed.
        }
        catch
        {
            // Upload may have created an object even if the request subsequently failed.
            using var cleanupTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await _storage.DeleteAsync(metadata.BucketName, objectName, cleanupTimeout.Token); }
            catch (Exception cleanupError)
            {
                _logger.LogWarning(cleanupError, "PDF preview rollback cleanup failed for {ObjectName}", objectName);
            }
            throw;
        }
    }

    public async Task<PdfPreviewEntry?> GetAuthorizedAsync(string token, string? currentUserId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currentUserId) || string.IsNullOrWhiteSpace(token) || token.Length != 32 ||
            !Guid.TryParseExact(token, "N", out var parsed)) return null;
        token = parsed.ToString("N");
        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var prefix = ObjectPrefix;
        var bucket = _storage.BucketName;
        var row = await db.FileMasters.AsNoTracking().FirstOrDefaultAsync(x =>
            x.ModuleCode == ModuleCode && x.ReferenceType == ReferenceType && x.ReferenceId == token &&
            x.BucketName == bucket && x.ObjectName.StartsWith(prefix) &&
            x.IsActive && x.DeletedAt == null && x.StorageLifecycle == "TEMP", cancellationToken);
        // Explicit ordinal comparison avoids database collation changing owner semantics.
        if (row == null || !string.Equals(row.CreatedById, currentUserId, StringComparison.Ordinal)) return null;
        if (row.ExpiresAt == null || row.ExpiresAt <= DateTime.UtcNow)
        {
            await DeleteExpiredAsync(row.Id, cancellationToken);
            return null;
        }
        return new PdfPreviewEntry(row.Id, row.BucketName, row.ObjectName, row.ContentType,
            row.OriginalFileName, row.CreatedById!, row.CreatedAt, row.ExpiresAt.Value);
    }

    public async Task<MemoryStream?> OpenAsync(PdfPreviewEntry entry, CancellationToken cancellationToken)
    {
        if (entry.ExpiresAt <= DateTime.UtcNow)
        {
            await DeleteExpiredAsync(entry.FileMasterId, cancellationToken);
            return null;
        }
        try
        {
            var download = await _storage.DownloadAsync(entry.BucketName, entry.ObjectName, cancellationToken);
            if (entry.ExpiresAt <= DateTime.UtcNow)
            {
                await download.Content.DisposeAsync();
                await DeleteExpiredAsync(entry.FileMasterId, cancellationToken);
                return null;
            }
            download.Content.Position = 0;
            return download.Content; // MVC owns the returned stream and disposes it after sending.
        }
        catch (Exception ex) when (IsMissingObject(ex))
        {
            return null;
        }
    }

    private static bool IsMissingObject(Exception error)
    {
        for (Exception? current = error; current != null; current = current.InnerException)
        {
            if (current is FileNotFoundException || current is DirectoryNotFoundException)
                return true;
        }
        return false;
    }

    private async Task CleanupExpiredAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var now = DateTime.UtcNow;
            var prefix = ObjectPrefix;
            var bucket = _storage.BucketName;
            var ids = await db.FileMasters.AsNoTracking().Where(x =>
                x.ModuleCode == ModuleCode && x.ReferenceType == ReferenceType &&
                x.StorageLifecycle == "TEMP" && x.IsActive && x.DeletedAt == null &&
                x.ExpiresAt != null && x.ExpiresAt <= now && x.BucketName == bucket &&
                x.ObjectName.StartsWith(prefix)).OrderBy(x => x.ExpiresAt)
                .Select(x => x.Id).Take(20).ToListAsync(cancellationToken);
            foreach (var id in ids) await DeleteExpiredAsync(id, cancellationToken);
        }
        catch (Exception ex)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _logger.LogWarning(ex, "PDF preview expired-object sweep failed; existing TEMP management remains available.");
        }
    }

    private async Task DeleteExpiredAsync(int id, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var row = await db.FileMasters.FirstOrDefaultAsync(x => x.Id == id &&
                x.ModuleCode == ModuleCode && x.ReferenceType == ReferenceType &&
                x.IsActive && x.StorageLifecycle == "TEMP", cancellationToken);
            if (row == null || row.ExpiresAt > DateTime.UtcNow) return;
            await _storage.DeleteAsync(row.BucketName, row.ObjectName, cancellationToken);
            row.IsActive = false;
            row.StorageLifecycle = "DELETED";
            row.DeletedAt = DateTime.UtcNow;
            row.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Leave TEMP active on failure so a later request or admin cleanup can retry.
            _logger.LogWarning(ex, "PDF preview expired cleanup failed for FileMaster {FileMasterId}", id);
        }
    }
}
