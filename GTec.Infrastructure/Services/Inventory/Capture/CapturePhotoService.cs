using System.Security.Cryptography;
using MetadataExtractor;
using System.Text.Json;
using GTec.Application.Common.Validation;
using GTec.Application.Inventory.Capture;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
namespace GTec.Infrastructure.Services.Inventory.Capture;

public sealed class CapturePhotoService(ApplicationDbContext db, ICaptureAccessService access, ICaptureAuditService audit,
    ICaptureValidationService validation, IFileStorageAppService storage, ILogger<CapturePhotoService> logger)
    : CaptureServiceSupport(db, access, audit), ICapturePhotoService
{
    private const int MaxBytes = 20 * 1024 * 1024;
    private static readonly FileUploadValidationPolicy Policy = new(MaxBytes, [".jpg", ".jpeg", ".png"], ["image/jpeg", "image/png"], "20 MB");
    public async Task<CapturePhotoReceipt> UploadAsync(CapturePhotoUpload input, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct);
        if (input.DraftSourceType != null && !CaptureCodes.Sources.Contains(input.DraftSourceType)) throw new CaptureRuleException("Source");
        if (!CaptureCodes.PhotoTypes.Contains(input.PhotoType)) throw new CaptureRuleException("PhotoType");
        if (string.IsNullOrWhiteSpace(input.ClientUploadId) || input.ClientUploadId.Length > 64 || input.ClientUploadId.Any(x => !char.IsAsciiLetterOrDigit(x) && x != '-')) throw new CaptureRuleException("UploadId");
        if (input.Latitude is < -90 or > 90 || input.Longitude is < -180 or > 180 || input.GpsAccuracy is < 0 or > 999999999.999m) throw new CaptureRuleException("Gps");
        if (input.CapturedAt > DateTimeOffset.UtcNow.AddMinutes(10)) throw new CaptureRuleException("CapturedAt");
        Length(input.ExifJson, 32768);
        if (input.ExifJson != null) { try { using var doc = JsonDocument.Parse(input.ExifJson); } catch (JsonException) { throw new CaptureRuleException("Exif"); } }
        using var buffer = new MemoryStream(); var chunk = new byte[81920]; int read;
        while ((read = await input.Content.ReadAsync(chunk, ct)) > 0)
        { if (buffer.Length + read > MaxBytes) throw new CaptureRuleException("File"); await buffer.WriteAsync(chunk.AsMemory(0, read), ct); }
        var bytes = buffer.ToArray();
        var png = bytes.Length >= 24 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var jpeg = bytes.Length >= 4 && bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255;
        var ext = Path.GetExtension(input.FileName).ToLowerInvariant();
        if ((ext == ".png" && !png) || (ext != ".png" && !jpeg)) throw new CaptureRuleException("File");
        var mime = png ? "image/png" : "image/jpeg";
        if (FileUploadValidator.Validate(input.FileName, mime, bytes.Length, Policy).Count > 0) throw new CaptureRuleException("File");
        var hash = System.Convert.ToHexString(SHA256.HashData(bytes));
        var existing = await ExistingAsync(input, userId, hash, ct);
        if (existing != null) return existing;
        DateTime? capturedAt = input.CapturedAt?.UtcDateTime;
        string? exif = input.ExifJson;
        if (exif == null) {
            try {
                var metadata = MetadataExtractor.ImageMetadataReader.ReadMetadata(new MemoryStream(bytes));
                // Bounded metadata extraction uses the project's existing MetadataExtractor dependency.
                var exifDirectory = metadata.OfType<MetadataExtractor.Formats.Exif.ExifSubIfdDirectory>().FirstOrDefault();
                if (capturedAt == null && exifDirectory != null && exifDirectory.TryGetDateTime(MetadataExtractor.Formats.Exif.ExifDirectoryBase.TagDateTimeOriginal, out var exifTime)) capturedAt = exifTime;
                var tags = metadata.SelectMany(d => d.Tags.Select(t => new { directory = d.Name, tag = t.Name, value = t.Description })).Take(80).ToArray();
                var json = JsonSerializer.Serialize(tags); if (json.Length <= 32768) exif = json;
            } catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogDebug(ex, "Capture photo has no readable EXIF"); }
        }
        byte[]? previewBytes = null;
        if (input.PreviewContent != null) {
            using var preview = new MemoryStream();
            while ((read = await input.PreviewContent.ReadAsync(chunk, ct)) > 0) {
                if (preview.Length + read > 1024 * 1024) throw new CaptureRuleException("File");
                await preview.WriteAsync(chunk.AsMemory(0, read), ct);
            }
            previewBytes = preview.ToArray();
            if (previewBytes.Length < 4 || previewBytes[0] != 255 || previewBytes[1] != 216 || previewBytes[2] != 255) throw new CaptureRuleException("File");
        }
        FileUploadResultDto? uploaded = null, processed = null;
        try
        {
            return await AtomicAsync(async () =>
            {
                var s = await SessionAsync(input.SessionId, true, ct);
                if (input.SessionVersion != null) Version(s, s.RowVersion, input.SessionVersion);
                InventoryCaptureDraft? d = null; var op = Operation();
                if (input.DraftId.HasValue)
                {
                    d = await Db.InventoryCaptureDrafts.SingleOrDefaultAsync(x => x.Id == input.DraftId && x.SessionId == s.Id, ct) ?? throw new CaptureRuleException("PhotoOwnership");
                    if (input.DraftVersion != null) Version(d, d.RowVersion, input.DraftVersion);
                    EditableDraft(d); await UnconvertedAsync(d, ct); d.UpdatedBy = userId; d.UpdatedAt = DateTime.UtcNow;
                }
                else if (input.PhotoType == "ItemPhoto")
                {
                    d = CaptureDraftService.NewDraft(s, new(input.DraftSourceType ?? s.SourceType, input.CapturedAt, input.Latitude, input.Longitude, input.GpsAccuracy), userId);
                    if (d.WarehouseLocationId.HasValue) d.WarehouseId = await Db.WarehouseLocations.Where(x => x.Id == d.WarehouseLocationId).Select(x => (int?)x.WarehouseId).SingleAsync(ct);
                    Valid(await validation.ValidateDraftAsync(d, CaptureValidationStage.Basic, userId, ct));
                    Db.InventoryCaptureDrafts.Add(d);
                }
                Touch(s, userId);
                // Saving the parent row checks rowversion before creating a storage object. A concurrent completion rolls back.
                await Db.SaveChangesAsync(ct);
                if (d != null && input.DraftId == null) await AuditAsync(userId, d, d.Id, CaptureActions.DraftCreated, null, null, op, ct);
                var sort = (await Db.InventoryCapturePhotos.Where(x => x.SessionId == s.Id).Select(x => (int?)x.SortOrder).MaxAsync(ct) ?? 0) + 1;
                var makePrimary = input.IsPrimary || (d != null && !await Db.InventoryCapturePhotos.AnyAsync(x => x.DraftId == d.Id && !x.IsRemoved, ct));
                if (makePrimary && await Db.InventoryCapturePhotos.AnyAsync(x => x.SessionId == s.Id && x.DraftId == (d == null ? null : (int?)d.Id) && x.IsPrimary, ct)) throw new CaptureRuleException("PrimaryPhoto");
                buffer.Position = 0;
                uploaded = await storage.UploadAsync(new() { Content = buffer, OriginalFileName = input.FileName, ContentType = mime,
                    FileSizeBytes = bytes.Length, Prefix = $"inventory/capture/{s.Id}/photos", ModuleCode = "INVENTORY", ReferenceType = "INVENTORY_CAPTURE",
                    ReferenceId = s.Id.ToString(), FileCategory = "photos", UserId = userId, SortOrder = sort, AccessScope = "PRIVATE", IsPublic = false }, ct);
                if (previewBytes != null) {
                    processed = await storage.UploadAsync(new() { Content = new MemoryStream(previewBytes), OriginalFileName = "preview.jpg", ContentType = "image/jpeg",
                        FileSizeBytes = previewBytes.Length, Prefix = $"inventory/capture/{s.Id}/previews", ModuleCode = "INVENTORY", ReferenceType = "INVENTORY_CAPTURE",
                        ReferenceId = s.Id.ToString(), FileCategory = "photos", UserId = userId, SortOrder = sort, AccessScope = "PRIVATE", IsPublic = false }, ct);
                }
                var photo = new InventoryCapturePhoto { SessionId = s.Id, DraftId = d?.Id, FileMasterId = uploaded.FileMasterId,
                    ProcessedStoragePath = processed?.ObjectName, PhotoType = input.PhotoType, OriginalStoragePath = uploaded.ObjectName, OriginalFilename = input.FileName,
                    ContentType = mime, FileSize = bytes.Length, FileHash = hash, ClientUploadId = input.ClientUploadId,
                    CapturedAt = capturedAt, Latitude = input.Latitude, Longitude = input.Longitude, GpsAccuracy = input.GpsAccuracy,
                    ExifJson = exif, SortOrder = sort, IsPrimary = makePrimary, CreatedBy = userId, CreatedAt = DateTime.UtcNow };
                Db.InventoryCapturePhotos.Add(photo); await Db.SaveChangesAsync(ct);
                await AuditAsync(userId, photo, photo.Id, CaptureActions.PhotoAdded, null, null, op, ct);
                return new CapturePhotoReceipt(photo.Id, d?.Id, input.ClientUploadId, d?.StatusCode ?? "Draft");
            }, ct);
        }
        catch
        {
            if (processed != null) {
                try { await storage.DeleteAsync(processed.ObjectName, userId, CancellationToken.None); }
                catch (Exception cleanup) { logger.LogError(cleanup, "Capture preview compensation failed for {Object}", processed.ObjectName); }
            }
            if (uploaded != null)
            {
                try { await storage.DeleteAsync(uploaded.ObjectName, userId, CancellationToken.None); }
                catch (Exception cleanup) { logger.LogError(cleanup, "Capture storage compensation failed for {Object}", uploaded.ObjectName); }
            }
            // A competing retry can win the unique ClientUploadId after our optimistic conflict.
            var committed = await ExistingAsync(input, userId, hash, ct);
            if (committed != null) return committed;
            throw;
        }
    }
    private async Task<CapturePhotoReceipt?> ExistingAsync(CapturePhotoUpload input, string userId, string hash, CancellationToken ct)
    {
        var p = await Db.InventoryCapturePhotos.AsNoTracking().SingleOrDefaultAsync(x => x.ClientUploadId == input.ClientUploadId, ct);
        if (p == null) return null;
        if (p.IsRemoved) throw new CaptureRuleException("DraftReadOnly");
        if (p.SessionId != input.SessionId || p.CreatedBy != userId || p.FileHash != hash || p.PhotoType != input.PhotoType || (input.DraftId.HasValue && p.DraftId != input.DraftId)) throw new CaptureRuleException("UploadIdentity");
        await SessionAsync(input.SessionId, false, ct);
        var status = p.DraftId.HasValue ? await Db.InventoryCaptureDrafts.Where(x => x.Id == p.DraftId).Select(x => x.StatusCode).SingleAsync(ct) : "Draft";
        return new(p.Id, p.DraftId, input.ClientUploadId, status);
    }
    public async Task<CloudStorageDownloadResult> ReadPreviewAsync(int photoId, string userId, CancellationToken ct = default)
    {
        // The original read enforces session authorization and file activity before preview access.
        await RequireAsync(userId, ct: ct);
        var photo = await Db.InventoryCapturePhotos.AsNoTracking().SingleOrDefaultAsync(x => x.Id == photoId && !x.IsRemoved, ct) ?? throw new CaptureRuleException("NotFound");
        await SessionAsync(photo.SessionId ?? await Db.InventoryCaptureDrafts.Where(x => x.Id == photo.DraftId).Select(x => x.SessionId).SingleAsync(ct), false, ct);
        if (photo.ProcessedStoragePath == null) return await ReadAsync(photoId, userId, ct);
        if (!await Db.FileMasters.AnyAsync(x => x.Id == photo.FileMasterId && x.IsActive, ct)) throw new CaptureRuleException("NotFound");
        var result = await storage.ReadAsync(photo.ProcessedStoragePath, ct); result.ContentType = "image/jpeg"; result.FileName = "preview.jpg"; return result;
    }
    public async Task<CloudStorageDownloadResult> ReadAsync(int photoId, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct);
        var photo = await Db.InventoryCapturePhotos.AsNoTracking().SingleOrDefaultAsync(x => x.Id == photoId && !x.IsRemoved, ct) ?? throw new CaptureRuleException("NotFound");
        var sessionId = photo.SessionId ?? await Db.InventoryCaptureDrafts.Where(x => x.Id == photo.DraftId).Select(x => x.SessionId).SingleAsync(ct);
        await SessionAsync(sessionId, false, ct);
        var file = await Db.FileMasters.AsNoTracking().SingleOrDefaultAsync(x => x.Id == photo.FileMasterId && x.IsActive, ct) ?? throw new CaptureRuleException("NotFound");
        var result = await storage.ReadAsync(file.ObjectName, ct); result.FileName = file.OriginalFileName; result.ContentType = file.ContentType; return result;
    }
}
