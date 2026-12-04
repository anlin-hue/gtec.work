using System.Data;
using System.Text;
using System.Text.Json;
using GTec.Application.Common.Interfaces;
using GTec.Application.Common.Models;
using GTec.Application.Inventory;
using GTec.Application.Inventory.Lookup;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Services.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace GTec.Infrastructure.Services.Inventory;

public sealed class WarehouseMaterialPhotoService(ApplicationDbContext db, IWarehouseMaterialPhotoAccess access,
    IFileStorageAppService storage, ICloudStorageService cloud, IAuditLogService audit, ILogger<WarehouseMaterialPhotoService> logger)
    : IWarehouseMaterialPhotoService
{
    private const string ReferenceType = "WAREHOUSE_MATERIAL_PHOTO";
    private static string Reference(int warehouse, int sku) => FormattableString.Invariant($"{warehouse}:{sku}");
    private IQueryable<WarehouseMaterialPhoto> Active(int warehouse, int sku) => db.Set<WarehouseMaterialPhoto>()
        .Where(p => p.WarehouseId == warehouse && p.ProductSkuId == sku && p.IsActive);

    private IQueryable<WarehouseMaterialPhoto> Readable(int warehouse, int sku) => Active(warehouse, sku).AsNoTracking()
        .Where(p => p.FileMaster.IsActive && p.FileMaster.DeletedAt == null && p.FileMaster.ModuleCode == "INVENTORY"
            && p.FileMaster.ReferenceType == ReferenceType && p.FileMaster.ReferenceId == Reference(warehouse, sku));

    public async Task<IReadOnlyList<WarehousePhoto>> ListAsync(int warehouseId, int skuId, CancellationToken ct)
    {
        await access.RequireAsync(warehouseId, false, ct);
        return await Readable(warehouseId, skuId).OrderByDescending(p => p.IsPrimary).ThenBy(p => p.SortOrder).ThenBy(p => p.Id)
            .Select(p => new WarehousePhoto(p.Id, p.IsPrimary, p.SortOrder)).ToListAsync(ct);
    }

    public async Task<CloudStorageDownloadResult?> ReadAsync(int warehouseId, int skuId, long photoId, CancellationToken ct)
    {
        await access.RequireAsync(warehouseId, false, ct);
        var file = await Readable(warehouseId, skuId).Where(p => p.Id == photoId)
            .Select(p => new { p.FileMaster.ObjectName, p.FileMaster.FileExtension, p.FileMaster.ContentType, p.FileMaster.FileSizeBytes }).SingleOrDefaultAsync(ct);
        if (file == null) return null;
        try { SkuPhotoRules.Validate(file.FileExtension, file.ContentType, file.FileSizeBytes, 0, false, false, null, null); }
        catch (ArgumentException) { return null; }
        var data = await storage.TryReadAsync(file.ObjectName, ct);
        if (data != null) data.ContentType = file.ContentType;
        return data;
    }

    public async Task<IReadOnlyList<WarehousePhotoUploadResult>> UploadAsync(int warehouseId, int skuId, IReadOnlyList<WarehousePhotoUpload> files, CancellationToken ct)
    {
        var actor = await access.RequireAsync(warehouseId, true, ct);
        if (files.Count is < 1 or > SkuPhotoRules.MaxActive) throw new InvalidOperationException("單次請選擇一至五張照片。");
        var results = new List<WarehousePhotoUploadResult>();
        for (var index = 0; index < files.Count; index++)
        {
            var file = files[index];
            try
            {
                await ValidateAsync(file, ct);
                results.Add(new(index, await SavePhotoAsync(warehouseId, skuId, actor, file, ct), null));
            }
            catch (ArgumentException)
            {
                results.Add(new(index, null, "圖片格式或大小不符。"));
            }
            catch (InvalidOperationException error)
            {
                results.Add(new(index, null, error.Message));
            }
            catch (Exception error) when (error is not UnauthorizedAccessException && !ct.IsCancellationRequested)
            {
                logger.LogWarning(error, "Warehouse photo upload failed for {WarehouseId}/{SkuId}", warehouseId, skuId);
                results.Add(new(index, null, "儲存失敗，請重試此照片。"));
            }
        }
        return results;
    }

    private async Task<long> SavePhotoAsync(int warehouse, int sku, string actor, WarehousePhotoUpload file, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        FileUploadResultDto? uploaded = null;
        var committing = false;
        try
        {
            await LockAsync(warehouse, sku, ct);
            await access.RequireAsync(warehouse, true, ct);
            await ValidateSkuAsync(sku, ct);
            var active = await Active(warehouse, sku).OrderBy(p => p.SortOrder).ToListAsync(ct);
            if (active.Count >= SkuPhotoRules.MaxActive) throw new InvalidOperationException("每座倉庫的同一 SKU 最多五張有效照片。");
            var order = (active.LastOrDefault()?.SortOrder ?? 0) + 1;
            uploaded = await storage.UploadAsync(new FileUploadRequestDto
            {
                Content = file.Content, OriginalFileName = file.Name, ContentType = file.ContentType, FileSizeBytes = file.Size,
                ModuleCode = "INVENTORY", ReferenceType = ReferenceType, ReferenceId = Reference(warehouse, sku),
                Prefix = FormattableString.Invariant($"warehouse/material-photos/{warehouse}/{sku}"), FileCategory = "photos",
                UserId = actor, ReportCompensationFailure = true
            }, ct);
            var photo = new WarehouseMaterialPhoto { WarehouseId = warehouse, ProductSkuId = sku, FileMasterId = uploaded.FileMasterId,
                IsPrimary = !active.Any(p => p.IsPrimary), IsActive = true, SortOrder = order, CreatedBy = actor, CreatedAt = DateTime.UtcNow };
            db.Add(photo);
            await db.SaveChangesAsync(ct);
            await AuditAsync("WarehousePhotoUpload", warehouse, sku, actor, new { photo.Id, photo.FileMasterId }, ct);
            await db.SaveChangesAsync(ct);
            ct.ThrowIfCancellationRequested();
            committing = true;
            await tx.CommitAsync(CancellationToken.None);
            return photo.Id;
        }
        catch
        {
            try { await tx.RollbackAsync(CancellationToken.None); }
            catch (Exception error) { logger.LogWarning(error, "Warehouse photo transaction rollback could not be confirmed"); }
            db.ChangeTracker.Clear();
            if (committing && uploaded != null)
                logger.LogError("Warehouse photo commit outcome needs verification for FileMaster {FileMasterId}", uploaded.FileMasterId);
            if (!committing && uploaded != null)
            {
                try { await cloud.DeleteAsync(uploaded.ObjectName, CancellationToken.None); }
                catch (Exception error) { logger.LogError(error, "Warehouse photo storage compensation failed for FileMaster {FileMasterId}", uploaded.FileMasterId); }
            }
            throw;
        }
    }

    public async Task ChangeAsync(int warehouseId, int skuId, string action, long photoId, long[]? order, CancellationToken ct)
    {
        var actor = await access.RequireAsync(warehouseId, true, ct);
        if (action == "delete")
        {
            await DeleteAsync(warehouseId, skuId, photoId, actor, ct);
            return;
        }
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await LockAsync(warehouseId, skuId, ct);
        await access.RequireAsync(warehouseId, true, ct);
        await ValidateSkuAsync(skuId, ct);
        var active = await Active(warehouseId, skuId).Include(p => p.FileMaster).OrderBy(p => p.SortOrder).ThenBy(p => p.Id).ToListAsync(ct);
        if (active.Any(p => p.FileMaster.ModuleCode != "INVENTORY" || p.FileMaster.ReferenceType != ReferenceType
            || p.FileMaster.ReferenceId != Reference(warehouseId, skuId))) throw new InvalidOperationException("照片檔案歸屬不符。");
        if (action == "sort")
        {
            if (order == null || !order.Order().SequenceEqual(active.Select(p => p.Id).Order()))
                throw new InvalidOperationException("照片清單已變更，請重新載入。");
            for (var i = 0; i < order.Length; i++) active.Single(p => p.Id == order[i]).SortOrder = i + 1;
        }
        else
        {
            var selected = active.SingleOrDefault(p => p.Id == photoId) ?? throw new InvalidOperationException("找不到此倉庫的照片。");
            if (action != "primary") throw new InvalidOperationException("不支援此照片操作。");
            foreach (var photo in active) photo.IsPrimary = false;
            await db.SaveChangesAsync(ct);
            selected.IsPrimary = true;
        }
        foreach (var photo in active) { photo.UpdatedAt = DateTime.UtcNow; photo.UpdatedBy = actor; }
        await AuditAsync("WarehousePhoto" + action, warehouseId, skuId, actor, new { photoId, order }, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private const string DeleteAction = "WarehousePhotodelete";
    private const string CleanupAction = "WarehousePhotoDeleteCleanup";

    private async Task DeleteAsync(int warehouse, int sku, long photoId, string actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        FileDeletionTicket? ticket = null;
        var auditId = 0;
        var committing = false;
        try
        {
            await LockAsync(warehouse, sku, ct);
            await access.RequireAsync(warehouse, true, ct);
            var active = await Active(warehouse, sku).Include(p => p.FileMaster)
                .OrderBy(p => p.SortOrder).ThenBy(p => p.Id).ToListAsync(ct);
            var selected = active.SingleOrDefault(p => p.Id == photoId);
            if (selected == null)
            {
                var photoKey = photoId.ToString();
                var scope = Reference(warehouse, sku);
                var prior = await db.AuditLogs.AsNoTracking().SingleOrDefaultAsync(x => x.Action == DeleteAction
                    && x.TargetCode == scope && x.TargetId == photoKey, ct)
                    ?? throw new InvalidOperationException("找不到此倉庫的照片。");
                using var data = JsonDocument.Parse(prior.DataJson!);
                ticket = data.RootElement.GetProperty("Ticket").Deserialize<FileDeletionTicket>();
                await tx.CommitAsync(ct);
                await tx.DisposeAsync();
                if (ticket != null) await CompleteCleanupAsync(warehouse, sku, prior.Id, actor, ticket);
                return;
            }
            var file = selected.FileMaster;
            var prefix = FormattableString.Invariant($"warehouse/material-photos/{warehouse}/{sku}/");
            var pathMatches = file.ObjectName.StartsWith(prefix, StringComparison.Ordinal)
                || file.ObjectName.Contains("/" + prefix, StringComparison.Ordinal);
            if (file.ModuleCode != "INVENTORY" || file.ReferenceType != ReferenceType
                || file.ReferenceId != Reference(warehouse, sku) || !pathMatches)
                throw new InvalidOperationException("照片檔案歸屬不符。");
            db.Remove(selected);
            await db.SaveChangesAsync(ct);
            if (selected.IsPrimary && active.FirstOrDefault(p => p.Id != photoId) is { } next)
            {
                next.IsPrimary = true;
                next.UpdatedAt = DateTime.UtcNow;
                next.UpdatedBy = actor;
            }

            if (!await IsReferencedAsync(file, ct))
            {
                ticket = storage.CreateDeletionTicket(file.Id, file.BucketName, file.ObjectName);
                db.Remove(file);
            }

            await audit.AddPendingAsync(new AuditLogCreateDto
            {
                Action = DeleteAction, TargetType = nameof(WarehouseMaterialPhoto), TargetId = photoId.ToString(),
                TargetCode = Reference(warehouse, sku), ActorUserId = actor,
                DataJson = JsonSerializer.Serialize(new
                {
                    WarehouseId = warehouse, ProductSkuId = sku, PhotoId = photoId, FileMasterId = file.Id,
                    DeletedAt = DateTime.UtcNow, Result = "Succeeded", RetainedSharedFile = ticket == null, Ticket = ticket
                })
            }, ct);
            await db.SaveChangesAsync(ct);
            auditId = db.ChangeTracker.Entries<AuditLog>().Single(x => x.Entity.Action == DeleteAction).Entity.Id;
            ct.ThrowIfCancellationRequested();
            committing = true;
            await tx.CommitAsync(CancellationToken.None);
        }
        catch
        {
            try { await tx.RollbackAsync(CancellationToken.None); }
            catch (Exception rollback) { logger.LogWarning(rollback, "Warehouse photo rollback acknowledgment unavailable for audit {AuditId}", auditId); }
            await tx.DisposeAsync();
            db.ChangeTracker.Clear();
            bool saved;
            try
            {
                saved = committing && await db.AuditLogs.AsNoTracking()
                    .AnyAsync(x => x.Id == auditId && x.Action == DeleteAction, CancellationToken.None);
            }
            catch (Exception probe)
            {
                logger.LogError(probe, "Warehouse photo commit outcome unknown. Audit {AuditId}; retain ticket {Ticket}",
                    auditId, JsonSerializer.Serialize(ticket));
                throw;
            }
            if (!saved) throw;
        }

        await tx.DisposeAsync();
        if (ticket != null) await CompleteCleanupAsync(warehouse, sku, auditId, actor, ticket);
    }

    private async Task CompleteCleanupAsync(int warehouse, int sku, int auditId, string actor, FileDeletionTicket ticket)
    {
        try
        {
            var ct = CancellationToken.None;
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            await LockAsync(warehouse, sku, ct);
            var key = auditId.ToString();
            if (await db.AuditLogs.AsNoTracking().AnyAsync(x => x.Action == CleanupAction && x.TargetId == key, ct)) return;
            var retained = await HasOtherObjectReferenceAsync(ticket.OriginalObjectName, ticket.FileMasterId, ct);
            if (!retained)
            {
                try { await storage.StageDeletionAsync(ticket, ct); }
                catch (FileNotFoundException)
                {
                    // A prior attempt may have removed the live object before it finalized the quarantine.
                    try
                    {
                        using var live = (await cloud.DownloadAsync(ticket.BucketName, ticket.OriginalObjectName, ct)).Content;
                        throw new InvalidOperationException("Storage staging did not complete; the original is still present.");
                    }
                    catch (FileNotFoundException) { }
                }
            }
            await storage.FinalizeDeletionAsync(ticket, ct);
            await audit.AddPendingAsync(new AuditLogCreateDto
            {
                Action = CleanupAction, TargetType = nameof(AuditLog), TargetId = key, ActorUserId = actor,
                Summary = retained ? "共用照片檔案已保留。" : "照片檔案已清理。"
            }, ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (Exception cleanup)
        {
            logger.LogError(cleanup, "Warehouse photo deletion committed. Cleanup pending for audit {AuditId}", auditId);
        }
    }

    private async Task<bool> HasOtherObjectReferenceAsync(string objectName, int excludedFileId, CancellationToken ct)
        => await db.FileMasters.AnyAsync(x => x.Id != excludedFileId && x.ObjectName == objectName, ct)
            || await db.InventoryCapturePhotos.AnyAsync(x => x.OriginalStoragePath == objectName || x.ProcessedStoragePath == objectName, ct);

    private async Task<bool> IsReferencedAsync(FileMaster file, CancellationToken ct)
    {
        if (await HasOtherObjectReferenceAsync(file.ObjectName, file.Id, ct)) return true;

        // Inspect physical foreign keys as well as EF queries, including references outside this module.
        var connection = db.Database.GetDbConnection();
        await using var command = connection.CreateCommand();
        command.Transaction = db.Database.CurrentTransaction!.GetDbTransaction();
        command.CommandText = """
            SELECT fk.object_id, QUOTENAME(s.name) + '.' + QUOTENAME(t.name),
                QUOTENAME(p.name), QUOTENAME(r.name)
            FROM sys.foreign_keys fk
            JOIN sys.foreign_key_columns f ON f.constraint_object_id = fk.object_id
            JOIN sys.tables t ON t.object_id = f.parent_object_id
            JOIN sys.schemas s ON s.schema_id = t.schema_id
            JOIN sys.columns p ON p.object_id = f.parent_object_id AND p.column_id = f.parent_column_id
            JOIN sys.columns r ON r.object_id = f.referenced_object_id AND r.column_id = f.referenced_column_id
            WHERE fk.referenced_object_id = OBJECT_ID(N'doc.FileMaster')
            """;
        var keys = new List<(int Id, string Table, string Parent, string Target)>();
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
                keys.Add((reader.GetInt32(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)));
        if (!keys.Any(x => x.Table == "[inv].[WarehouseMaterialPhoto]"))
            throw new InvalidOperationException("無法確認照片的 FileMaster 關聯，已停止刪除。");

        var id = command.CreateParameter();
        id.ParameterName = "@fileId";
        id.Value = file.Id;
        command.Parameters.Add(id);
        foreach (var key in keys.GroupBy(x => x.Id))
        {
            var join = string.Join(" AND ", key.Select(c => $"p.{c.Parent} = f.{c.Target}"));
            command.CommandText = $"SELECT TOP(1) 1 FROM {key.First().Table} p JOIN doc.FileMaster f ON {join} WHERE f.Id = @fileId";
            if (await command.ExecuteScalarAsync(ct) != null) return true;
        }
        return false;
    }

    private Task LockAsync(int warehouse, int sku, CancellationToken ct)
        => NumberingCommitLock.AcquireAsync(db, "WarehouseMaterialPhoto." + Reference(warehouse, sku), ct);

    private async Task ValidateSkuAsync(int sku, CancellationToken ct)
    {
        if (!await db.LiveProductSkus.AnyAsync(x => x.Id == sku && x.IsActive && x.Product.IsActive, ct))
            throw new InvalidOperationException("品項或產品已停用。");
    }

    private Task AuditAsync(string action, int warehouse, int sku, string actor, object values, CancellationToken ct)
        => audit.AddPendingAsync(new AuditLogCreateDto { Action = action, TargetType = nameof(WarehouseMaterialPhoto),
            TargetCode = Reference(warehouse, sku), ActorUserId = actor, DataJson = JsonSerializer.Serialize(values) }, ct);

    private static async Task ValidateAsync(WarehousePhotoUpload file, CancellationToken ct)
    {
        SkuPhotoRules.Validate(Path.GetExtension(file.Name), file.ContentType, file.Size, 0, false, false, null, null);
        var header = new byte[12];
        var read = await file.Content.ReadAtLeastAsync(header, header.Length, false, ct);
        file.Content.Position = 0;
        var valid = file.ContentType switch
        {
            "image/jpeg" => read >= 3 && header.AsSpan(0, 3).SequenceEqual(new byte[] { 255, 216, 255 }),
            "image/png" => read >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            "image/webp" => read >= 12 && Encoding.ASCII.GetString(header, 0, 4) == "RIFF" && Encoding.ASCII.GetString(header, 8, 4) == "WEBP",
            _ => false
        };
        if (!valid) throw new InvalidOperationException("圖片內容與檔案格式不符。");
    }
}
