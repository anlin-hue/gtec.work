using System.Security.Claims;
using System.Text.Json;
using GTec.Application.Inventory.Capture;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
namespace GTec.Procurix.Web.Areas.Pwa.Services;

public sealed partial class CaptureAiService(ApplicationDbContext db, ICaptureAccessService access, ICaptureDraftService drafts,
    ICaptureAuditService audit, ICaptureValidationService validation, CaptureAiProviderClient client, ILogger<CaptureAiService> logger, IAiProviderRuntimeResolver resolver)
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private static string Actor(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    private async Task Require(ClaimsPrincipal user, string permission, CancellationToken ct)
    { if (!await access.HasAsync(Actor(user), CapturePermissions.Use, ct) || !await access.HasAsync(Actor(user), permission, ct)) throw new CaptureRuleException("Permission"); }
    public async Task<List<AiProviderConfig>> Providers(CancellationToken ct) => (await resolver.GetVisionProvidersAsync(ct)).Where(x=>resolver.GetAvailabilityStatus(x,AiCapability.Vision|AiCapability.Structured).Available).ToList();
    private async Task<AiProviderConfig> RequireProvider(string code,CancellationToken ct)
    {
        var p=await resolver.GetByCodeAsync(code,ct);
        var state=resolver.GetAvailabilityStatus(p,AiCapability.Vision|AiCapability.Structured);
        if(!state.Available)throw new CaptureRuleException(state.Reason);
        return p!;
    }
    private async Task<InventoryCaptureDraft> Editable(int id, ClaimsPrincipal user, CancellationToken ct)
    {
        var d = await drafts.GetAsync(id, Actor(user), ct);
        var s = await db.InventoryCaptureSessions.AsNoTracking().SingleAsync(x => x.Id == d.SessionId, ct);
        if (!CaptureCodes.SessionEditable(s.StatusCode) || d.IsDeleted || d.IsExcluded || !CaptureCodes.DraftEditable(d.StatusCode) || d.ConvertedAt != null || await db.CaptureDraftFormalReceiveLinks.AnyAsync(x => x.DraftId == id, ct)) throw new CaptureRuleException("DraftReadOnly");
        return d;
    }
    private static void Version(byte[] value, string provided)
    { if (Convert.ToBase64String(value) != provided) throw new CaptureConcurrencyException(); }
    private async Task<string> Snapshot(int id, CancellationToken ct) => JsonSerializer.Serialize(await db.InventoryCapturePhotos.AsNoTracking()
        .Where(x => x.DraftId == id && !x.IsRemoved && x.PhotoType == "ItemPhoto").OrderBy(x => x.Id)
        .Select(x => new PhotoInput(x.Id, x.FileMasterId, x.FileHash, x.FileSize)).ToListAsync(ct));
    public sealed record PhotoInput(int Id, int FileMasterId, string? Hash, long Size);
    private Task Audit(InventoryCaptureAiExecution e, ClaimsPrincipal user, string action, string? before, string? after, CancellationToken ct) =>
        audit.AddPendingAsync(new(Actor(user), nameof(InventoryCaptureAiExecution), e.Id, action, before, after, null, e.ClientRequestId.ToString("N")), ct);
    // Completion, shared usage row and shared audit record commit atomically.
    private async Task Finish(InventoryCaptureAiExecution e, ClaimsPrincipal user, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        e.CompletedAt = DateTime.UtcNow; e.DurationMs = Math.Max(0, (long)(e.CompletedAt.Value - e.StartedAt).TotalMilliseconds);
        e.Stage = "Finished";
        var usageUser = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, e.CreatedBy), new Claim(ClaimTypes.Name, await db.Users.Where(x => x.Id == e.CreatedBy).Select(x => x.UserName).FirstOrDefaultAsync(ct) ?? e.CreatedBy) }));
        await AiUsageLogWriter.WriteAsync(db, usageUser, e.Provider, e.Model, "Inventory.Capture.AI", "CaptureAI", e.InputTokens, e.OutputTokens, e.CachedInputTokens,
            e.CostUsd, null, null, e.DurationMs, e.Status == "Completed", nameof(InventoryCaptureAiExecution), e.Id.ToString(),
            httpStatusCode: e.HttpStatusCode, requestId: e.ProviderRequestId, errorMessage: e.ErrorCode, cancellationToken: ct, requireTable: true, updateExisting: true);
        await Audit(e, user, CaptureActions.AiExecuted, null, JsonSerializer.Serialize(new { e.DraftId, e.Status, e.ErrorCode, e.DurationMs, e.CostUsd, e.UsageAvailable }), ct);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    private async Task Recover(int draftId, ClaimsPrincipal user, CancellationToken ct)
    {
        var expired = await db.InventoryCaptureAiExecutions.Where(x => x.DraftId == draftId && x.Status == "Running" && x.ExpiresAt < DateTime.UtcNow).ToListAsync(ct);
        foreach (var e in expired)
        {
            e.Status = "Interrupted"; e.ErrorCode = "AiInterrupted";
            try { await Finish(e, user, ct); }
            catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); }
        }
    }
    public async Task<InventoryCaptureAiExecution> Start(int draftId, CaptureAiStart input, ClaimsPrincipal user, CancellationToken ct)
    {
        await Require(user, CapturePermissions.AiSingle, ct);
        if (input.ClientRequestId == Guid.Empty || string.IsNullOrWhiteSpace(input.Provider)) throw new CaptureRuleException("Input");
        await drafts.GetAsync(draftId, Actor(user), ct);
        await Recover(draftId, user, ct);
        var same = await db.InventoryCaptureAiExecutions.AsNoTracking().SingleOrDefaultAsync(x => x.ClientRequestId == input.ClientRequestId, ct);
        if (same != null) { if (same.DraftId != draftId || same.CreatedBy != Actor(user)) throw new CaptureRuleException("Permission"); return same; }
        var p = await RequireProvider(input.Provider,ct);
        if (p.Model.Length > 120 || p.Code.Length > 40) throw new CaptureRuleException("AiProviderUnavailable");
        if (!p.SupportsVision || !p.SupportsStructuredOutput) throw new CaptureRuleException("AiVisionUnsupported");
        if (p.Code.ToUpperInvariant() is not ("OPENAI" or "GEMINI" or "DEEPSEEK")) throw new CaptureRuleException("AiProviderUnavailable");
        InventoryCaptureAiExecution e;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            // Cross-instance lock. Serialize admission with ordinary draft writes/receipt finalization.
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT Id FROM inv.InventoryCaptureDraft WITH (UPDLOCK,HOLDLOCK) WHERE Id={draftId}", ct);
            var d = await Editable(draftId, user, ct); Version(d.RowVersion, input.Version);
            if (await db.InventoryCaptureAiExecutions.AnyAsync(x => x.DraftId == draftId && x.Status == "Running", ct)) throw new CaptureRuleException("AiRunning");
            if (input.RetryOfId.HasValue && !await db.InventoryCaptureAiExecutions.AnyAsync(x => x.Id == input.RetryOfId && x.DraftId == draftId && x.Status != "Running", ct)) throw new CaptureRuleException("Input");
            var snapshot = await Snapshot(draftId, ct); var images = JsonSerializer.Deserialize<List<PhotoInput>>(snapshot)!;
            if (images.Count == 0) throw new CaptureRuleException("AiNoPhotos");
            if (images.Count > 8 || images.Sum(x => x.Size) > 20 * 1024 * 1024) throw new CaptureRuleException("AiPhotoLimit");
            e = new() { DraftId = draftId, OperationId = input.OperationId, ClientRequestId = input.ClientRequestId, RetryOfId = input.RetryOfId, CreatedBy = Actor(user), Provider = p.Code, Model = p.Model,
                StartedAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddMinutes(10), DraftVersion = input.Version, PhotoSnapshotJson = snapshot };
            db.InventoryCaptureAiExecutions.Add(e);
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && (sql.Number == 2601 || sql.Number == 2627))
            { await tx.RollbackAsync(ct); db.ChangeTracker.Clear(); var duplicate = await db.InventoryCaptureAiExecutions.AsNoTracking().SingleOrDefaultAsync(x => x.ClientRequestId == input.ClientRequestId && x.CreatedBy == Actor(user) && x.DraftId == draftId, ct); if (duplicate != null) return duplicate; throw new CaptureRuleException("AiRunning"); }
            await AiUsageLogWriter.WriteAsync(db, user, e.Provider, e.Model, "Inventory.Capture.AI", "CaptureAI", 0, 0, 0,
                null, null, null, 0, false, nameof(InventoryCaptureAiExecution), e.Id.ToString(), errorMessage: "AiRunning", cancellationToken: ct, requireTable: true);
            await Audit(e, user, input.RetryOfId.HasValue ? CaptureActions.Retry : CaptureActions.AiStarted, null, JsonSerializer.Serialize(new { e.DraftId, e.Provider, e.Model, e.PhotoSnapshotJson, e.RetryOfId }), ct);
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        // Do not abandon billable processing when the browser disconnects. Bound the whole execution.
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(6)); var work = deadline.Token;
        try
        {
            var ids = JsonSerializer.Deserialize<List<PhotoInput>>(e.PhotoSnapshotJson)!.Select(x => x.Id).ToArray();
            var text = await client.ExecuteAsync(p, e, ids, Actor(user), async token => { e.Stage = "Analyzing"; await db.SaveChangesAsync(token); }, work);
            e.Stage = "Structuring"; await db.SaveChangesAsync(work);
            var result = JsonSerializer.Deserialize<CaptureAiResult>(text, Json) ?? throw new CaptureRuleException("AiInvalidResult");
            // IDs and candidate lists supplied by AI are always discarded.
            result.SchemaVersion = 1; result.UnitId = null; result.Items = []; result.Warnings ??= [];
            if (result.Quantity is <= 0 || result.Quantity > 99999999999999m || (result.Quantity.HasValue && decimal.Round(result.Quantity.Value, 4) != result.Quantity.Value)) { result.Quantity = null; result.Warnings.Add("QuantityUncertain"); }
            if (result.Confidence is < 0 or > 1) result.Confidence = null;
            string? Limit(string? s, int max) => string.IsNullOrWhiteSpace(s) ? null : s.Trim()[..Math.Min(s.Trim().Length, max)];
            result.ItemName = Limit(result.ItemName, 200); result.ItemCode = Limit(result.ItemCode, 100); result.Barcode = Limit(result.Barcode, 100);
            result.Unit = Limit(result.Unit, 100); result.Specification = Limit(result.Specification, 1000); result.Note = Limit(result.Note, 2000); result.Evidence = Limit(result.Evidence, 2000);
            result.Warnings = result.Warnings.Take(20).Select(x => Limit(x, 500) ?? "").ToList();
            e.Stage = "Matching"; await db.SaveChangesAsync(work);
            var code = result.ItemCode; var barcode = result.Barcode; var name = result.ItemName;
            result.Items = await MatchItems(name, code, barcode, work);
            if (result.Unit != null) { var units = await db.Units.Where(x => x.IsActive && (x.UnitCode == result.Unit || x.UnitName == result.Unit)).Select(x => x.Id).Take(2).ToListAsync(work); if (units.Count == 1) result.UnitId = units[0]; }
            if (!e.UsageAvailable) result.Warnings.Add("UsageUnavailable");
            if (e.CostUsd == null) result.Warnings.Add("CostUnavailable");
            if (e.PhotoSnapshotJson != await Snapshot(draftId, work)) result.Warnings.Add("PhotosChanged");
            e.ResultJson = JsonSerializer.Serialize(result); e.Status = "Completed";
        }
        catch (OperationCanceledException) { e.Status = "TimedOut"; e.ErrorCode = "AiTimeout"; }
        catch (JsonException) { e.Status = "Failed"; e.ErrorCode = "AiInvalidResult"; }
        catch (Exception ex) { e.Status = "Failed"; e.ErrorCode = ex is CaptureRuleException rule ? rule.Code : "AiFailed"; logger.LogWarning("Capture AI {ExecutionId} failed: {ErrorCode}", e.Id, e.ErrorCode); }
        using var finishDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await Finish(e, user, finishDeadline.Token);
        return e;
    }
    public async Task<(int Total, List<InventoryCaptureAiExecution> Rows)> History(int draftId, int page, ClaimsPrincipal user, CancellationToken ct)
    {
        await Require(user, CapturePermissions.AiLog, ct); await drafts.GetAsync(draftId, Actor(user), ct); await Recover(draftId, user, ct);
        var query = db.InventoryCaptureAiExecutions.AsNoTracking().Where(x => x.DraftId == draftId);
        return (await query.CountAsync(ct), await query.OrderByDescending(x => x.Id).Skip((Math.Clamp(page, 1, 100000) - 1) * 20).Take(20).ToListAsync(ct));
    }
    public async Task<InventoryCaptureAiExecution> Status(Guid requestId, ClaimsPrincipal user, CancellationToken ct)
    {
        await Require(user, CapturePermissions.AiSingle, ct);
        var e = await db.InventoryCaptureAiExecutions.AsNoTracking().SingleOrDefaultAsync(x => x.ClientRequestId == requestId && x.CreatedBy == Actor(user) && x.Purpose == "Item", ct) ?? throw new CaptureRuleException("NotFound");
        await drafts.GetAsync(e.DraftId!.Value, Actor(user), ct); await Recover(e.DraftId!.Value, user, ct);
        return await db.InventoryCaptureAiExecutions.AsNoTracking().SingleAsync(x => x.Id == e.Id, ct);
    }
    public async Task<IReadOnlyList<string>> Apply(int executionId, CaptureAiApply input, ClaimsPrincipal user, CancellationToken ct)
    {
        await Require(user, CapturePermissions.AiSingle, ct);
        if (input.OfficeReview) await Require(user, CapturePermissions.Review, ct);
        if (input.Field is not ("All" or "ItemId" or "Quantity" or "UnitId" or "Specification" or "Note")) throw new CaptureRuleException("Input");
        var e = await db.InventoryCaptureAiExecutions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == executionId && x.Status == "Completed" && x.Purpose == "Item", ct) ?? throw new CaptureRuleException("AiResultUnavailable");
        await Editable(e.DraftId!.Value, user, ct);
        var r = JsonSerializer.Deserialize<CaptureAiResult>(e.ResultJson!, Json)!;
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT Id FROM inv.InventoryCaptureSession WITH (UPDLOCK,HOLDLOCK) WHERE Id=(SELECT SessionId FROM inv.InventoryCaptureDraft WHERE Id={e.DraftId})", ct);
        await Editable(e.DraftId!.Value, user, ct);
        var d = await db.InventoryCaptureDrafts.SingleAsync(x => x.Id == e.DraftId, ct); Version(d.RowVersion, input.Version);
        if (e.PhotoSnapshotJson != await Snapshot(d.Id, ct)) throw new CaptureRuleException("AiPhotosChanged");
        if (input.OfficeReview && !await db.CaptureOfficeSnapshots.AnyAsync(x => x.DraftId == d.Id, ct)) db.CaptureOfficeSnapshots.Add(new() { DraftId = d.Id, FieldJson = JsonSerializer.Serialize(d), CreatedBy = Actor(user), CreatedAt = DateTime.UtcNow });
        var before = JsonSerializer.Serialize(d); var applied = new List<string>(); bool Wants(string f) => input.Field == "All" || input.Field == f;
        if (Wants("ItemId") && d.ItemId == null && input.ItemId.HasValue)
        { if (!r.Items.Any(x => x.Id == input.ItemId) || !await db.LiveProductSkus.AnyAsync(x => x.Id == input.ItemId && x.IsActive && x.Product.IsActive, ct)) throw new CaptureRuleException("Item"); d.ItemId = input.ItemId; applied.Add("ItemId"); }
        if (Wants("Quantity") && d.Quantity == null && r.Quantity.HasValue) { d.Quantity = r.Quantity; applied.Add("Quantity"); }
        if (Wants("UnitId") && d.UnitId == null && r.UnitId.HasValue) { d.UnitId = r.UnitId; applied.Add("UnitId"); }
        if (Wants("Specification") && string.IsNullOrWhiteSpace(d.Specification) && r.Specification != null) { d.Specification = r.Specification; applied.Add("Specification"); }
        if (Wants("Note") && string.IsNullOrWhiteSpace(d.Note) && r.Note != null) { d.Note = r.Note; applied.Add("Note"); }
        var valid = await validation.ValidateDraftAsync(d, CaptureValidationStage.Basic, Actor(user), ct); if (!valid.IsValid) throw new CaptureRuleException("ValidationFailed", valid);
        if (applied.Count > 0) { d.UpdatedAt = DateTime.UtcNow; d.UpdatedBy = Actor(user); var s = await db.InventoryCaptureSessions.SingleAsync(x => x.Id == d.SessionId, ct); s.UpdatedAt = DateTime.UtcNow; s.UpdatedBy = Actor(user); }
        await Audit(e, user, CaptureActions.AiSuggestionApplied, before, JsonSerializer.Serialize(new { Draft = d, Fields = applied, Requested = input.Field }), ct);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return applied;
    }
}
