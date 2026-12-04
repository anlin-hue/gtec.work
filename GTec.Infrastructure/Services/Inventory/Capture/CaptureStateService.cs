using GTec.Application.Inventory.Capture;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace GTec.Infrastructure.Services.Inventory.Capture;

public sealed class CaptureStateService(ApplicationDbContext db, ICaptureAccessService access, ICaptureAuditService audit, ICaptureValidationService validation)
    : CaptureServiceSupport(db, access, audit), ICaptureStateService
{
    internal static void FinalizeDirectReceive(InventoryCaptureDraft draft, string userId)
    {
        if (!CaptureTransitions.DirectReceive(draft.StatusCode)) throw new CaptureRuleException("DraftReadOnly");
        draft.StatusCode = "Converted"; draft.ConvertedAt = DateTime.UtcNow; draft.ConvertedBy = userId;
        draft.UpdatedAt = DateTime.UtcNow; draft.UpdatedBy = userId;
    }
    public async Task<bool> TryCompleteAfterReceiveAsync(int sessionId, string userId, CancellationToken ct = default)
    {
        if (Db.Database.CurrentTransaction == null) throw new InvalidOperationException("Completion requires the receive transaction.");
        var result = await validation.ValidateCompletionAsync(sessionId,userId,ct,automatic:true);
        if (!result.IsValid) return false;
        var s = await SessionAsync(sessionId,true,ct); var before = Json(s);
        s.StatusCode="Completed"; s.CompletedAt=DateTime.UtcNow; s.CompletedBy=userId; Touch(s,userId);
        await AuditAsync(userId,s,s.Id,CaptureActions.SessionCompleted,before,"AutomaticAfterReceive",Operation(),ct);
        await Db.SaveChangesAsync(ct); return true;
    }
    public async Task<InventoryCaptureSession> ChangeSessionAsync(int id, string version, string target, string? reason, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct); Length(reason, 1000);
        return await AtomicAsync(async () =>
        {
            var s = await SessionAsync(id, false, ct); Version(s, s.RowVersion, version);
            var from = s.StatusCode; var before = Json(s); var action = CaptureActions.SessionStateChanged;
            if (!CaptureCodes.SessionStatuses.Contains(target) || !CaptureTransitions.Session(from, target)) throw new CaptureRuleException("Transition");
            if (target is "Reviewing" or "Completed") await RequireAsync(userId, CapturePermissions.Review, ct);
            if (from == "Completed" && target == "Reviewing")
            {
                await RequireAsync(userId, CapturePermissions.Restore, ct);
                if (Text(reason) == null) throw new CaptureRuleException("Reason");
                s.ReopenedAt = DateTime.UtcNow; s.ReopenedBy = userId; s.ReopenReason = Text(reason); action = CaptureActions.SessionReopened;
            }
            if (target == "Completed")
            {
                Valid(await validation.ValidateCompletionAsync(id, userId, ct));
                s.CompletedAt = DateTime.UtcNow; s.CompletedBy = userId; action = CaptureActions.SessionCompleted;
            }
            if (target == "Archived")
            {
                await RequireAsync(userId, CapturePermissions.ManageAll, ct);
                s.ArchivedAt = DateTime.UtcNow; s.ArchivedBy = userId; action = CaptureActions.SessionArchived;
            }
            s.StatusCode = target; Touch(s, userId);
            await AuditAsync(userId, s, id, action, before, Text(reason), Operation(), ct); return s;
        }, ct);
    }
    public async Task<InventoryCaptureDraft> ChangeDraftAsync(int id, string version, string target, string? reason, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct); Length(reason, 1000);
        return await AtomicAsync(async () =>
        {
            var d = await Db.InventoryCaptureDrafts.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new CaptureRuleException("NotFound");
            var s = await SessionAsync(d.SessionId, true, ct); Version(d, d.RowVersion, version);
            if (d.StatusCode is "Converted" or "Deleted" || d.IsDeleted || ((d.StatusCode == "Excluded" || d.IsExcluded) && target != "Deleted")) throw new CaptureRuleException("DraftReadOnly");
            await UnconvertedAsync(d, ct);
            var from = d.StatusCode; var before = Json(d); var action = CaptureActions.DraftStateChanged;
            // Conversion has no public status setter: the receipt finalizer creates links/receipts atomically.
            if (target == "Converted") throw new CaptureRuleException("ConversionNotAvailable");
            if (target == "Deleted")
            {
                if (Text(reason) == null) throw new CaptureRuleException("Reason");
                if (from == "Reviewed") await RequireAsync(userId, CapturePermissions.Review, ct);
                d.IsExcluded = false;
                d.DeletedFromStatusCode = from; d.IsDeleted = true; d.DeletedAt = DateTime.UtcNow; d.DeletedBy = userId; action = CaptureActions.DraftDeleted;
            }
            else if (target == "Excluded")
            {
                if (from is not ("Draft" or "PendingReview" or "Reviewed")) throw new CaptureRuleException("Transition");
                if (from == "Reviewed") await RequireAsync(userId, CapturePermissions.Review, ct);
                if (Text(reason) == null) throw new CaptureRuleException("ExcludedReason");
                d.PreviousStatusCode = from; d.IsExcluded = true; d.ExcludedReason = Text(reason); d.ExcludedAt = DateTime.UtcNow; d.ExcludedBy = userId; action = CaptureActions.DraftExcluded;
            }
            else
            {
                if (!CaptureTransitions.Draft(from, target)) throw new CaptureRuleException("Transition");
                if ((target is "AiProcessing" or "AiCompleted") && !await Access.HasAsync(userId, CapturePermissions.AiSingle, ct) && !await Access.HasAsync(userId, CapturePermissions.AiBatch, ct)) throw new CaptureRuleException("Permission");
                if (target == "Reviewed" || from == "Reviewed")
                {
                    await RequireAsync(userId, CapturePermissions.Review, ct);
                    if (s.StatusCode != "Reviewing") throw new CaptureRuleException("SessionStatus");
                    if (target == "Reviewed") { Valid(await validation.ValidateDraftAsync(d, CaptureValidationStage.Review, userId, ct)); Valid(await validation.ValidateDraftAsync(d, CaptureValidationStage.ReceiveReadiness, userId, ct)); action = CaptureActions.Reviewed; }
                    else { if (Text(reason) == null) throw new CaptureRuleException("Reason"); action = CaptureActions.ReviewRevoked; }
                }
            }
            d.StatusCode = target; d.UpdatedAt = DateTime.UtcNow; d.UpdatedBy = userId; Touch(s, userId);
            await AuditAsync(userId, d, id, action, before, Text(reason), Operation(), ct); return d;
        }, ct);
    }
    public async Task<InventoryCaptureDraft> RestoreDraftAsync(int id, string version, string reason, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct); await RequireAsync(userId, CapturePermissions.Restore, ct); Length(reason, 1000);
        if (Text(reason) == null) throw new CaptureRuleException("Reason");
        return await AtomicAsync(async () =>
        {
            var d = await Db.InventoryCaptureDrafts.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new CaptureRuleException("NotFound");
            var s = await SessionAsync(d.SessionId, true, ct); Version(d, d.RowVersion, version); var before = Json(d);
            if (d.StatusCode is not ("Deleted" or "Excluded") || d.ConvertedAt != null || await Db.CaptureDraftFormalReceiveLinks.AnyAsync(x => x.DraftId == id, ct)) throw new CaptureRuleException("Transition");
            if (await Db.CaptureDraftRelations.AnyAsync(x => x.SourceDraftId == id, ct)) throw new CaptureRuleException("OfficeRelationSource");
            var previous = d.StatusCode == "Deleted" ? d.DeletedFromStatusCode : d.PreviousStatusCode;
            // Reviewed always restores to PendingReview so changed evidence is explicitly reviewed again.
            d.StatusCode = previous == "Draft" ? "Draft" : "PendingReview";
            d.IsDeleted = false; d.DeletedAt = null; d.DeletedBy = null; d.DeletedFromStatusCode = null;
            d.IsExcluded = false; d.ExcludedReason = null; d.ExcludedBy = null; d.ExcludedAt = null; d.PreviousStatusCode = null;
            d.UpdatedAt = DateTime.UtcNow; d.UpdatedBy = userId; Touch(s, userId);
            await AuditAsync(userId, d, id, CaptureActions.DraftRestored, before, reason, Operation(), ct); return d;
        }, ct);
    }
}
