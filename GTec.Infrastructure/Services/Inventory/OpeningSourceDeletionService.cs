using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GTec.Application.Common.Interfaces;
using GTec.Application.Common.Models;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GTec.Infrastructure.Services.Inventory;

public sealed class OpeningSourceDeletionService(
    ApplicationDbContext db,
    IFileStorageAppService storage,
    IAuditLogService audit,
    ILogger<OpeningSourceDeletionService> logger)
{
    public async Task<(int[] DraftIds, string Version)> PreviewAsync(int documentId, CancellationToken ct)
    {
        var items = await (from sourceRow in db.OpeningBalanceSourceRows.AsNoTracking()
            join item in db.OpeningBalanceItems.AsNoTracking() on sourceRow.OpeningBalanceItemId equals item.Id
            where sourceRow.SourceDocumentId == documentId
            orderby item.Id
            select new { item.Id, item.RowVersion }).ToListAsync(ct);
        var snapshot = string.Join("|", items.Select(x => $"{x.Id}:{Convert.ToBase64String(x.RowVersion)}"));
        return (items.Select(x => x.Id).ToArray(), Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(snapshot))));
    }

    public async Task<bool> DeleteAsync(int batchId, int documentId, string version, string? actor, CancellationToken ct)
    {
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
        {
            var document = await db.OpeningBalanceSourceDocuments.SingleOrDefaultAsync(
                x => x.Id == documentId && x.OpeningBalanceBatchId == batchId && x.DeletedAt == null, ct)
                ?? throw new InvalidOperationException("找不到可刪除的來源文件。");
            if (!await db.OpeningBalanceBatches.AnyAsync(x => x.Id == batchId && x.Status == "Draft", ct))
                throw new InvalidOperationException("只有草稿批次可以刪除來源文件。");

            var (itemIds, currentVersion) = await PreviewAsync(documentId, ct);
            if (currentVersion != version)
                throw new InvalidOperationException("關聯草稿已變更，請重新核對後再刪除。");
            await StageDeletionAsync(batchId, document, itemIds, actor, ct);
            await transaction.CommitAsync(ct);
        }
        return await RetryAsync(batchId, documentId, actor, CancellationToken.None);
    }

    internal async Task ReplaceRowsAsync(int batchId, int newDocumentId, int oldDocumentId, string version,
        string? worksheet, int? page, string actor, CancellationToken ct)
    {
        if (newDocumentId == oldDocumentId || db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("必須選擇不同的原始匯入來源。");
        var documents = await db.OpeningBalanceSourceDocuments.Where(x => x.OpeningBalanceBatchId == batchId &&
            x.DeletedAt == null && (x.Id == newDocumentId || x.Id == oldDocumentId)).ToListAsync(ct);
        if (documents.Count != 2 || documents[0].DocumentType != documents[1].DocumentType)
            throw new InvalidOperationException("取代來源不屬於此批次，或文件格式不同。");
        var (_, currentVersion) = await PreviewAsync(oldDocumentId, ct);
        if (currentVersion != version)
            throw new InvalidOperationException("原匯入的關聯草稿已變更，請重新預覽。");
        var ids = await db.OpeningBalanceSourceRows.Where(x => x.SourceDocumentId == oldDocumentId &&
            x.WorksheetName == worksheet && x.PageNumber == page).Select(x => x.OpeningBalanceItemId).ToArrayAsync(ct);
        var drafts = await db.OpeningBalanceItems.Where(x => x.OpeningBalanceBatchId == batchId && ids.Contains(x.Id)).ToListAsync(ct);
        if (drafts.Count == 0 || drafts.Count != ids.Length ||
            drafts.Any(x => x.Status == "Posted" || x.InventoryLotId != null) ||
            await db.OpeningBalanceAttachments.AnyAsync(x => ids.Contains(x.OpeningBalanceItemId), ct) ||
            await db.OpeningBalanceAiAnalyses.AnyAsync(x => ids.Contains(x.OpeningBalanceItemId), ct) ||
            await db.OpeningBalanceImageCandidates.AnyAsync(x => x.OpeningBalanceItemId.HasValue && ids.Contains(x.OpeningBalanceItemId.Value), ct))
            throw new InvalidOperationException("原匯入沒有可安全取代的草稿。");
        db.OpeningBalanceItems.RemoveRange(drafts);
        var oldDocument = documents.Single(x => x.Id == oldDocumentId);
        await RecordAsync(oldDocument, "Inventory.OpeningSourceReplaced", actor,
            JsonSerializer.Serialize(new { BatchId = batchId, NewDocumentId = newDocumentId, Worksheet = worksheet, Page = page, DraftIds = ids }), ct);
    }

    private async Task StageDeletionAsync(int batchId, OpeningBalanceSourceDocument document, int[] itemIds, string? actor, CancellationToken ct)
    {
        var items = await db.OpeningBalanceItems.Where(x => itemIds.Contains(x.Id)).ToListAsync(ct);
        var image = document.DocumentType == "Image"
            ? await db.OpeningBalanceImages.SingleOrDefaultAsync(x => x.FileMasterId == document.FileMasterId &&
                x.OpeningBalanceBatchId == batchId && x.ClientUploadId == null, ct)
            : null;
        var imageId = image?.Id ?? 0;
        if (image?.Status == GTec.Domain.Inventory.OpeningImageStatus.Recognizing)
            throw new InvalidOperationException("來源圖片正在辨識，請在作業結束後再刪除。");
        if (items.Any(x => x.OpeningBalanceBatchId != batchId || x.Status == "Posted" || x.InventoryLotId != null) ||
            await db.OpeningBalanceAttachments.AnyAsync(x => itemIds.Contains(x.OpeningBalanceItemId), ct) ||
            await db.OpeningBalanceAiAnalyses.AnyAsync(x => itemIds.Contains(x.OpeningBalanceItemId), ct) ||
            await db.OpeningBalanceImageCandidates.AnyAsync(x => x.OpeningBalanceImageId != imageId &&
                x.OpeningBalanceItemId.HasValue && itemIds.Contains(x.OpeningBalanceItemId.Value), ct))
            throw new InvalidOperationException("關聯明細已有其他來源或正式紀錄，無法刪除。");

        if (image != null)
        {
            var candidates = await db.OpeningBalanceImageCandidates.Where(x => x.OpeningBalanceImageId == imageId).ToListAsync(ct);
            if (candidates.Any(x => x.OpeningBalanceItemId is int id && !itemIds.Contains(id)))
                throw new InvalidOperationException("來源圖片的草稿關聯已變更，請重新核對。");
            db.OpeningBalanceImageCandidates.RemoveRange(candidates);
            db.OpeningBalanceImages.Remove(image);
        }
        db.OpeningBalanceItems.RemoveRange(items);
        var sessions = await db.OpeningBalanceExcelImports.Where(x => x.SourceDocumentId == document.Id).ToListAsync(ct);
        db.OpeningBalanceExcelImports.RemoveRange(sessions);
        document.DeletedAt = DateTime.UtcNow;
        var file = await db.FileMasters.SingleAsync(x => x.Id == document.FileMasterId, ct);
        document.CleanupPending = OwnsFile(document, file) &&
            !await db.OpeningBalanceAttachments.AnyAsync(x => x.FileMasterId == file.Id, ct) &&
            !await db.OpeningBalanceImages.AnyAsync(x => x.FileMasterId == file.Id && x.Id != imageId, ct);
        await RecordAsync(document, "Inventory.OpeningSourceDeleted", actor,
            JsonSerializer.Serialize(new { BatchId = batchId, DraftIds = itemIds, document.FileMasterId, document.CleanupPending }), ct);
    }

    public async Task<bool> RetryAsync(int batchId, int documentId, string? actor, CancellationToken ct)
    {
        var document = await db.OpeningBalanceSourceDocuments.SingleOrDefaultAsync(
            x => x.Id == documentId && (x.OpeningBalanceBatchId == batchId || x.RemovedBatchId == batchId) && x.DeletedAt != null, ct)
            ?? throw new InvalidOperationException("找不到待清理的來源文件。");
        if (!document.CleanupPending) return true;
        var file = await db.FileMasters.SingleAsync(x => x.Id == document.FileMasterId, ct);
        if (!OwnsFile(document, file) ||
            await db.OpeningBalanceAttachments.AnyAsync(x => x.FileMasterId == file.Id, ct) ||
            await db.OpeningBalanceImages.AnyAsync(x => x.FileMasterId == file.Id, ct))
            throw new InvalidOperationException("此檔案仍被其他紀錄使用，未清理實體檔案。");
        try
        {
            if (file.IsActive) await storage.DeleteAsync(file.ObjectName, actor, ct);
            document.CleanupPending = false;
            await RecordAsync(document, "Inventory.OpeningSourceCleanup", actor, null, ct);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Opening source cleanup pending for document {DocumentId}", documentId);
            db.ChangeTracker.Clear();
            await RecordAsync(document, "Inventory.OpeningSourceCleanupFailed", actor, null, ct);
            return false;
        }
    }

    public async Task<string> BatchVersionAsync(OpeningBalanceBatch batch, CancellationToken ct)
    {
        var items = await db.OpeningBalanceItems.AsNoTracking().Where(x => x.OpeningBalanceBatchId == batch.Id)
            .OrderBy(x => x.Id).Select(x => new { x.Id, x.RowVersion }).ToListAsync(ct);
        var sources = await db.OpeningBalanceSourceDocuments.AsNoTracking().Where(x => x.OpeningBalanceBatchId == batch.Id)
            .OrderBy(x => x.Id).Select(x => new { x.Id, x.ParseStatus, x.ParseAttempt, x.DeletedAt }).ToListAsync(ct);
        var snapshot = JsonSerializer.Serialize(new { batch.RowVersion, Items = items, Sources = sources });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(snapshot)));
    }

    public async Task<bool> DeleteBatchAsync(int batchId, string version, string? actor, CancellationToken ct)
    {
        int[] pending;
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
        {
            var batch = await db.OpeningBalanceBatches.SingleOrDefaultAsync(x => x.Id == batchId && x.Status == "Draft", ct)
                ?? throw new InvalidOperationException("只有未放行的草稿批次可以刪除。");
            if (await BatchVersionAsync(batch, ct) != version)
                throw new InvalidOperationException("批次或關聯資料已更新，請重新確認。");
            if (await db.OpeningMaterialDecisions.AnyAsync(x => x.OpeningBalanceBatchId == batchId, ct) ||
                await db.InventoryTransactions.AnyAsync(x => x.OpeningBalanceBatchId == batchId, ct))
                throw new InvalidOperationException("批次含既有物料決策或正式交易，請保留紀錄。");

            var documents = await db.OpeningBalanceSourceDocuments.Where(x => x.OpeningBalanceBatchId == batchId).ToListAsync(ct);
            foreach (var document in documents)
            {
                if (document.DeletedAt == null)
                {
                    var (ids, _) = await PreviewAsync(document.Id, ct);
                    await StageDeletionAsync(batchId, document, ids, actor, ct);
                }
                document.OpeningBalanceBatchId = null;
                document.RemovedBatchId = batchId;
            }
            var remaining = await db.OpeningBalanceItems.Where(x => x.OpeningBalanceBatchId == batchId).ToListAsync(ct);
            var remainingIds = remaining.Select(x => x.Id).ToArray();
            if (remaining.Any(x => x.Status == "Posted" || x.InventoryLotId != null) ||
                await db.OpeningBalanceAttachments.AnyAsync(x => remainingIds.Contains(x.OpeningBalanceItemId), ct) ||
                await db.OpeningBalanceAiAnalyses.AnyAsync(x => remainingIds.Contains(x.OpeningBalanceItemId), ct) ||
                await db.OpeningBalanceImages.AnyAsync(x => x.OpeningBalanceBatchId == batchId, ct))
                throw new InvalidOperationException("批次含其他歷史附件或來源，不能自動清理。");
            db.OpeningBalanceItems.RemoveRange(remaining);
            var sessions = await db.OpeningBalanceExcelImports.Where(x => x.OpeningBalanceBatchId == batchId).ToListAsync(ct);
            db.OpeningBalanceExcelImports.RemoveRange(sessions);
            db.OpeningBalanceBatches.Remove(batch);
            await audit.AddAsync(new AuditLogCreateDto
            {
                Action = "Inventory.OpeningBatchDeleted", TargetType = nameof(OpeningBalanceBatch),
                TargetId = batchId.ToString(), TargetCode = batch.BatchCode, ActorUserId = actor,
                DataJson = JsonSerializer.Serialize(new { SourceIds = documents.Select(x => x.Id), RemainingDraftIds = remainingIds })
            }, ct);
            await transaction.CommitAsync(ct);
            pending = documents.Where(x => x.CleanupPending).Select(x => x.Id).ToArray();
        }
        var complete = true;
        foreach (var documentId in pending)
            if (!await RetryAsync(batchId, documentId, actor, CancellationToken.None)) complete = false;
        return complete;
    }

    private static bool OwnsFile(OpeningBalanceSourceDocument document, FileMaster file) =>
        document.DocumentType == "Image" ? file.ReferenceType == "OPENING_BALANCE_IMAGE" : file.ReferenceType == "OPENING_BALANCE_SOURCE";

    private Task RecordAsync(OpeningBalanceSourceDocument document, string action, string? actor, string? data, CancellationToken ct) =>
        audit.AddAsync(new AuditLogCreateDto
        {
            Action = action,
            TargetType = nameof(OpeningBalanceSourceDocument),
            TargetId = document.Id.ToString(),
            ActorUserId = actor,
            DataJson = data
        }, ct);
}
