using System.Data;
using GTec.Application.Inventory;
using GTec.Application.Inventory.Capture;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
namespace GTec.Infrastructure.Services.Inventory.Capture;

// 654 mobile operations extend the existing core. No second capture model, ledger writer or audit table.
public sealed class CapturePwaService(ApplicationDbContext db, ICaptureAccessService access, ICaptureAuditService audit,
    ICaptureValidationService validation, IInventoryFoundationService receiving, ICaptureStateService states, ILogger<CapturePwaService> logger)
    : CaptureServiceSupport(db, access, audit), ICapturePwaService
{
    public async Task<InventoryCaptureSession> RegenerateNameAsync(int id, string version, string generatedName, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct); Length(generatedName, 200);
        if (Text(generatedName) == null) throw new CaptureRuleException("Name");
        return await AtomicAsync(async () => {
            var s = await SessionAsync(id, true, ct); Version(s, s.RowVersion, version); var before = Json(s);
            s.Name = generatedName.Trim(); s.IsNameManuallyEdited = false; Touch(s, userId);
            await AuditAsync(userId, s, id, CaptureActions.SessionUpdated, before, "UserRequestedNameRegeneration", Operation(), ct); return s;
        }, ct);
    }
    public async Task<InventoryCaptureSession> SetDefaultsAsync(int id, CaptureDefaults input, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct); Length(input.Note, 1000);
        return await AtomicAsync(async () => {
            var s = await SessionAsync(id, true, ct); Version(s, s.RowVersion, input.Version); var before = Json(s);
            var note = Text(input.Note);
            var valid = input.LocationSource switch {
                "None" => input.LocationId == null && note == null,
                "FormalLocation" => input.LocationId > 0 && note == null,
                "LocationCard" => input.LocationId == null && input.LocationCardId > 0 && note == null,
                "Note" => input.LocationId == null && note != null, _ => false };
            if (!valid) throw new CaptureRuleException("PrimaryLocation");
            var changed = s.PrimaryLocationSourceType != input.LocationSource || s.PrimaryWarehouseLocationId != input.LocationId
                || s.PrimaryLocationNote != note || (input.LocationSource == "LocationCard" && s.PrimaryLocationCardId != input.LocationCardId);
            if (changed && (s.IsLocationLocked || s.PrimaryLocationSourceType != "None") && !input.ConfirmReplace) throw new CaptureRuleException("LocationChangeConfirm");
            await LocationExistsAsync(input.LocationId, ct);
            if (input.LocationCardId.HasValue && !await Db.InventoryCaptureLocationCards.AnyAsync(x => x.Id == input.LocationCardId && x.SessionId == id, ct)) throw new CaptureRuleException("LocationCard");
            var warehouse = input.LocationId.HasValue ? await Db.WarehouseLocations.Where(x => x.Id == input.LocationId).Select(x => (int?)x.WarehouseId).SingleAsync(ct) : null;
            // Reuse core ancestry validation for the selected bin.
            var probe = CaptureDraftService.NewDraft(new InventoryCaptureSession { Id = id, NextCaptureOrder = s.NextCaptureOrder }, new(s.SourceType), userId);
            probe.WarehouseId = warehouse; probe.WarehouseLocationId = input.LocationId; probe.BinId = input.BinId;
            Valid(await validation.ValidateDraftAsync(probe, CaptureValidationStage.Basic, userId, ct));
            s.PrimaryLocationSourceType = input.LocationSource; s.PrimaryWarehouseLocationId = input.LocationId;
            s.PrimaryLocationCardId = input.LocationSource == "LocationCard" ? input.LocationCardId : null;
            s.PrimaryLocationNote = note; s.CurrentBinId = input.BinId;
            s.ActiveLocationCardId = input.LocationCardId; s.IsLocationLocked = input.Locked && input.LocationSource == "FormalLocation";
            Touch(s, userId);
            var op = Operation(); await AuditAsync(userId, s, id, CaptureActions.PrimaryLocationChanged, before, null, op, ct);
            await AuditAsync(userId, s, id, CaptureActions.BinChanged, before, null, op, ct); return s;
        }, ct);
    }
    private async Task ApplyAsync(InventoryCaptureDraft d, CaptureDraftEdit input, string userId, string op, CancellationToken ct)
    {
        EditableDraft(d); await UnconvertedAsync(d, ct); Length(input.Note, 2000); Length(input.Specification, 1000);
        var before = Json(d); var item = d.ItemId; var location = d.WarehouseLocationId; var bin = d.BinId; var responsible = d.ResponsibleUserId;
        d.ItemId = input.ItemId; d.WarehouseId = input.WarehouseId; d.WarehouseLocationId = input.WarehouseLocationId;
        d.BinId = input.BinId; d.LocationCardId = input.LocationCardId; d.Quantity = input.Quantity; d.UnitId = input.UnitId;
        d.Specification = Text(input.Specification); d.Note = Text(input.Note); d.ResponsibleUserId = Text(input.ResponsibleUserId);
        Valid(await validation.ValidateDraftAsync(d, CaptureValidationStage.Basic, userId, ct));
        d.UpdatedAt = DateTime.UtcNow; d.UpdatedBy = userId;
        await AuditAsync(userId, d, d.Id, CaptureActions.DraftUpdated, before, null, op, ct);
        if (item != d.ItemId) await AuditAsync(userId, d, d.Id, CaptureActions.ItemChanged, before, null, op, ct);
        if (location != d.WarehouseLocationId) await AuditAsync(userId, d, d.Id, CaptureActions.LocationChanged, before, null, op, ct);
        if (bin != d.BinId) await AuditAsync(userId, d, d.Id, CaptureActions.BinChanged, before, null, op, ct);
        if (responsible != d.ResponsibleUserId) await AuditAsync(userId, d, d.Id, CaptureActions.DraftAssigned, before, null, op, ct);
    }
    public async Task BatchAsync(int sessionId, string version, IReadOnlyList<CaptureDraftChange> changes, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct);
        if (changes.Count is < 1 or > 100 || changes.Select(x => x.Id).Distinct().Count() != changes.Count) throw new CaptureRuleException("Selection");
        await AtomicAsync(async () => {
            var s = await SessionAsync(sessionId, true, ct); Version(s, s.RowVersion, version); var op = Operation();
            foreach (var change in changes.OrderBy(x => x.Id)) {
                var d = await Db.InventoryCaptureDrafts.SingleOrDefaultAsync(x => x.Id == change.Id && x.SessionId == sessionId, ct) ?? throw new CaptureRuleException("NotFound");
                Version(d, d.RowVersion, change.Version); await ApplyAsync(d, change.Input, userId, op, ct);
            }
            Touch(s, userId); return true;
        }, ct, IsolationLevel.Serializable);
    }
    public async Task ReorderAsync(int sessionId, string version, IReadOnlyList<CaptureSortRow> rows, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct);
        if (rows.Count is < 1 or > 500 || rows.Select(x => x.Id).Distinct().Count() != rows.Count) throw new CaptureRuleException("Selection");
        await AtomicAsync(async () => {
            var s = await SessionAsync(sessionId, true, ct); Version(s, s.RowVersion, version); var op = Operation();
            var all = await Db.InventoryCaptureDrafts.Where(x => x.SessionId == sessionId && !x.IsDeleted && !x.IsExcluded && (x.StatusCode == "Draft" || x.StatusCode == "AiCompleted" || x.StatusCode == "PendingReview")).ToListAsync(ct);
            if (all.Count != rows.Count || all.Any(x => !rows.Any(y => y.Id == x.Id))) throw new CaptureRuleException("Selection");
            for (var i = 0; i < rows.Count; i++) {
                var d = all.Single(x => x.Id == rows[i].Id); Version(d, d.RowVersion, rows[i].Version); await UnconvertedAsync(d, ct); var before = Json(d);
                d.SortOrder = i + 1; d.UpdatedAt = DateTime.UtcNow; d.UpdatedBy = userId;
                await AuditAsync(userId, d, d.Id, CaptureActions.SortChanged, before, null, op, ct);
            }
            Touch(s, userId); return true;
        }, ct);
    }
    public async Task PhotoAsync(int draftId, string version, int photoId, bool remove, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct);
        await AtomicAsync(async () => {
            var d = await Db.InventoryCaptureDrafts.SingleOrDefaultAsync(x => x.Id == draftId, ct) ?? throw new CaptureRuleException("NotFound");
            var s = await SessionAsync(d.SessionId, true, ct); Version(d, d.RowVersion, version); EditableDraft(d); await UnconvertedAsync(d, ct);
            var p = await Db.InventoryCapturePhotos.SingleOrDefaultAsync(x => x.Id == photoId && x.DraftId == draftId && !x.IsRemoved, ct) ?? throw new CaptureRuleException("PhotoOwnership");
            var before = Json(p); var oldPrimary = p.IsPrimary;
            d.UpdatedAt = DateTime.UtcNow; d.UpdatedBy = userId; Touch(s, userId);
            if (remove) { p.IsPrimary = false; p.IsRemoved = true; p.RemovedAt = DateTime.UtcNow; p.RemovedBy = userId; }
            else foreach (var other in await Db.InventoryCapturePhotos.Where(x => x.DraftId == draftId && x.IsPrimary).ToListAsync(ct)) other.IsPrimary = false;
            // Flush the old primary before assigning the new one (filtered unique index).
            await Db.SaveChangesAsync(ct);
            if (!remove) p.IsPrimary = true;
            else if (oldPrimary) {
                var next = await Db.InventoryCapturePhotos.Where(x => x.DraftId == draftId && !x.IsRemoved).OrderBy(x => x.SortOrder).FirstOrDefaultAsync(ct);
                if (next != null) next.IsPrimary = true;
            }
            await AuditAsync(userId, p, p.Id, remove ? CaptureActions.PhotoRemoved : CaptureActions.PhotoPrimaryChanged, before, null, Operation(), ct);
            return true;
        }, ct);
    }
    private async Task<CaptureReceiveReceipt> ReceiptAsync(InventoryCaptureDraft d, CancellationToken ct)
    {
        var link = await Db.CaptureDraftFormalReceiveLinks.AsNoTracking().SingleAsync(x => x.DraftId == d.Id, ct);
        var item = await Db.OpeningBalanceItems.AsNoTracking().SingleAsync(x => x.Id == link.OpeningBalanceItemId, ct);
        var batch = await Db.OpeningBalanceBatches.AsNoTracking().SingleAsync(x => x.Id == item.OpeningBalanceBatchId, ct);
        if (item.Status != "Posted" || batch.Status != "Posted") throw new CaptureRuleException("ConvertedInconsistent");
        var sku = await Db.ProductSkus.AsNoTracking().SingleAsync(x => x.Id == item.ProductSkuId, ct);
        var location = await Db.WarehouseLocations.AsNoTracking().SingleAsync(x => x.Id == item.WarehouseLocationId, ct);
        return new(d.Id, batch.Id, item.Id, batch.BatchCode, sku.SkuCode, link.Quantity, location.Id, location.LocationCode,item.BinId,await Db.WarehouseBins.Where(b=>b.Id==item.BinId).Select(b=>b.BinCode).SingleOrDefaultAsync(ct));
    }
    public async Task<CaptureReceiveReceipt> ReceiveAsync(int draftId, CaptureReceiveRequest input, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct); await RequireAsync(userId, CapturePermissions.DirectReceive, ct);
        var op = Operation();
        // Attempt/failure audit survives business rollback; never leaves a partial receipt.
        await audit.AddPendingAsync(new(userId, nameof(InventoryCaptureDraft), draftId, CaptureActions.DirectReceiveAttempt, null,
            Json(new { input.ReceiptSource, input.ReceiveDate }), null, op), ct);
        await Db.SaveChangesAsync(ct);
        try {
            return await AtomicAsync(async () => {
                var d = await Db.InventoryCaptureDrafts.SingleOrDefaultAsync(x => x.Id == draftId, ct) ?? throw new CaptureRuleException("NotFound");
                if (d.StatusCode == "Converted") return await ReceiptAsync(d, ct); // response-loss retry is idempotent per draft
                var s = await SessionAsync(d.SessionId, true, ct); Version(d, d.RowVersion, input.Version); await UnconvertedAsync(d, ct);
                var result = await validation.ValidateDraftAsync(d, CaptureValidationStage.DirectReceive, userId, ct);
                if (string.IsNullOrWhiteSpace(input.ReceiptSource) || !InventoryCodes.BatchTypes.Contains(input.ReceiptSource)
                    || !await Db.CommonCodes.AnyAsync(x => x.CodeType == InventoryCodes.ReceiptSourceCodeType && x.Code == input.ReceiptSource && x.IsActive, ct)) result.Error("ReceiptSource");
                if (input.ReceiveDate == default || input.ReceiveDate > DateTime.UtcNow.AddDays(1)) result.Error("ReceiveDate");
                var sku = d.ItemId.HasValue ? await Db.LiveProductSkus.AsNoTracking().Include(x => x.Product).ThenInclude(x => x.InternalProfile).SingleOrDefaultAsync(x => x.Id == d.ItemId, ct) : null;
                var serial = Text(input.SerialNumber);
                if (serial?.Length > 100 || (sku?.Product.InternalProfile?.IsSerialManaged == true
                    && (d.Quantity != 1 || serial == null || await Db.InventoryLots.AnyAsync(x => x.ProductSkuId == d.ItemId && x.SerialNumber == serial, ct)))
                    || (sku?.Product.InternalProfile?.IsSerialManaged != true && serial != null)) result.Error("SerialNumber");
                Valid(result);
                if (!input.AcceptWarnings && result.Issues.Any(x => x.Severity == CaptureSeverity.Warning)) throw new CaptureRuleException("WarningConfirm", result);
                var before = Json(d);
                // Formal batch is created only now. One single-item batch per direct receive; Session is never a batch.
                var batch = await receiving.CreateBatchAsync(new(d.WarehouseId!.Value, $"PWA-{d.Id}", $"PWA-{d.Id}", input.ReceiptSource, input.ReceiveDate, $"Capture {s.SessionCode} / Draft {d.Id}"), userId, ct);
                var source = Text(d.Note); if (source?.Length > 1000) source = source[..1000];
                var item = await receiving.CreateItemAsync(new(batch.Id, d.ItemId, d.WarehouseLocationId,
                    d.Quantity!.Value, 0, 0, 0, null, Text(input.SerialNumber), source, d.BinId), userId, ct);
                await receiving.PrepareBatchAsync(batch.Id, userId, ct);
                await receiving.PostReceiveAsync(batch.Id, userId, ct);
                var transaction = await Db.InventoryTransactions.SingleAsync(x => x.OpeningBalanceItemId == item.Id && x.TransactionType == "Receive" && x.InventoryStatus == "Available", ct);
                Db.CaptureDraftFormalReceiveLinks.Add(new() { DraftId = d.Id, OpeningBalanceItemId = item.Id, InventoryTransactionId = transaction.Id,
                    SourceType = d.SourceType, Quantity = d.Quantity.Value, OperationId = op, CreatedBy = userId, CreatedAt = DateTime.UtcNow });
                CaptureStateService.FinalizeDirectReceive(d, userId); Touch(s, userId);
                await AuditAsync(userId, d, d.Id, CaptureActions.FormalReceiveConverted, before, null, op, ct);
                await Db.SaveChangesAsync(ct);
                await states.TryCompleteAfterReceiveAsync(s.Id,userId,ct);
                return await ReceiptAsync(d, ct);
            }, ct, IsolationLevel.Serializable);
        }
        catch (Exception ex) {
            logger.LogWarning(ex, "Direct receive failed for Capture Draft {DraftId}, operation {OperationId}", draftId, op);
            try {
                await audit.AddPendingAsync(new(userId, nameof(InventoryCaptureDraft), draftId, CaptureActions.FormalReceiveFailed, null,
                    Json(new { code = ex is CaptureRuleException r ? r.Code : ex is CaptureConcurrencyException ? "Concurrency" : "FormalReceiveFailed" }), null, op), CancellationToken.None);
                await Db.SaveChangesAsync(CancellationToken.None);
            } catch (Exception logError) { logger.LogError(logError, "Capture failure audit unavailable: {OperationId}", op); }
            throw;
        }
    }
}
