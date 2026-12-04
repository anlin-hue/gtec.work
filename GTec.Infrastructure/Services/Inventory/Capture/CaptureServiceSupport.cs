using System.Text.Json;
using GTec.Application.Inventory.Capture;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Inventory.Capture;

public abstract class CaptureServiceSupport(ApplicationDbContext db, ICaptureAccessService access, ICaptureAuditService audit)
{
    protected ApplicationDbContext Db => db;
    protected ICaptureAccessService Access => access;
    protected static string Json(object value) => JsonSerializer.Serialize(value);
    protected static string Operation() => Guid.NewGuid().ToString("N");
    protected static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    protected static void Length(string? value, int maximum, string code = "TextTooLong")
    { if (value?.Length > maximum) throw new CaptureRuleException(code); }
    protected async Task RequireAsync(string userId, string permission = CapturePermissions.Use, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || !(await access.HasAsync(userId, permission, ct))) throw new CaptureRuleException("Permission");
    }
    protected async Task ResponsibleAsync(string? userId, CancellationToken ct)
    {
        if (userId != null && !await Db.Users.AnyAsync(x => x.Id == userId, ct)) throw new CaptureRuleException("ResponsibleUser");
    }
    protected async Task<InventoryCaptureSession> SessionAsync(int id, bool editable, CancellationToken ct)
    {
        var s = await Db.InventoryCaptureSessions.SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted, ct) ?? throw new CaptureRuleException("NotFound");
        if (editable && !CaptureCodes.SessionEditable(s.StatusCode)) throw new CaptureRuleException("SessionReadOnly");
        return s;
    }
    protected async Task UnconvertedAsync(InventoryCaptureDraft draft, CancellationToken ct)
    {
        if (draft.ConvertedAt != null || draft.StatusCode == "Converted" || await Db.CaptureDraftFormalReceiveLinks.AnyAsync(x => x.DraftId == draft.Id, ct)) throw new CaptureRuleException("AlreadyConverted");
    }
    protected static void EditableDraft(InventoryCaptureDraft draft)
    {
        if (draft.IsDeleted || draft.IsExcluded || !CaptureCodes.DraftEditable(draft.StatusCode)) throw new CaptureRuleException("DraftReadOnly");
    }
    protected void Version<T>(T entity, byte[] current, string provided) where T : class
    {
        byte[] expected;
        try { expected = System.Convert.FromBase64String(provided ?? ""); }
        catch (FormatException) { throw new CaptureConcurrencyException(); }
        if (expected.Length != 8 || !current.SequenceEqual(expected)) throw new CaptureConcurrencyException();
        Db.Entry(entity).Property("RowVersion").OriginalValue = expected;
    }
    protected void Touch(InventoryCaptureSession s, string userId)
    { s.UpdatedBy = userId; s.UpdatedAt = DateTime.UtcNow; Db.Entry(s).Property(x => x.UpdatedAt).IsModified = true; }
    protected Task AuditAsync(string userId, object entity, int id, string action, string? before, string? reason, string op, CancellationToken ct) =>
        audit.AddPendingAsync(new(userId, entity.GetType().Name, id, action, before, Json(entity), reason, op), ct);
    // Every mutation owns a short transaction. No persistent user lock; SQL rowversion is the write guard.
    protected async Task<T> AtomicAsync<T>(Func<Task<T>> operation, CancellationToken ct, System.Data.IsolationLevel isolation = System.Data.IsolationLevel.ReadCommitted)
    {
        if (Db.Database.CurrentTransaction != null) throw new InvalidOperationException("Capture operation requires its own transaction.");
        await using var tx = await Db.Database.BeginTransactionAsync(isolation, ct);
        try
        {
            var result = await operation();
            await Db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            await tx.RollbackAsync(CancellationToken.None); Db.ChangeTracker.Clear();
            throw new CaptureConcurrencyException(ex);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None); Db.ChangeTracker.Clear(); throw;
        }
    }
    protected static void Valid(CaptureValidationResult result)
    { if (!result.IsValid) throw new CaptureRuleException("ValidationFailed", result); }
    protected async Task LocationExistsAsync(int? id, CancellationToken ct)
    { if (id.HasValue) await new GTec.Infrastructure.Services.Inventory.InventoryLocationValidationService(Db).ValidateLevelLocationAsync(id.Value,ct:ct); }

}
