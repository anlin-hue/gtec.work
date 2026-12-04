using GTec.Application.Inventory;
using GTec.Application.Inventory.Capture;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace GTec.Infrastructure.Services.Inventory.Capture;

public sealed class CaptureSessionService(ApplicationDbContext db, ICaptureAccessService access, ICaptureAuditService audit,IInventoryLocationValidationService storage)
    : CaptureServiceSupport(db, access, audit), ICaptureSessionService
{
    public async Task<InventoryCaptureSession> CreateAsync(CaptureSessionCreate input, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct);
        if (!CaptureCodes.Sources.Contains(input.SourceType)) throw new CaptureRuleException("Source");
        var name = Text(input.Name); Length(name, 200); Length(input.LocationNote, 1000);
        if (input.WarehouseLocationId.HasValue && Text(input.LocationNote) != null) throw new CaptureRuleException("PrimaryLocation");
        await LocationExistsAsync(input.WarehouseLocationId, ct); await ResponsibleAsync(Text(input.ResponsibleUserId), ct);
        return await AtomicAsync(async () =>
        {
            var code = $"CAP-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}";
            var session = new InventoryCaptureSession { SessionCode = code, Name = name ?? code, IsNameManuallyEdited = name != null && !input.NameIsGenerated,
                StatusCode = "Collecting", SourceType = input.SourceType, PrimaryLocationSourceType = input.WarehouseLocationId.HasValue ? "FormalLocation" : Text(input.LocationNote) != null ? "Note" : "None",
                PrimaryWarehouseLocationId = input.WarehouseLocationId, PrimaryLocationNote = Text(input.LocationNote), NextCaptureOrder = 1,
                ResponsibleUserId = Text(input.ResponsibleUserId) ?? userId, CreatedBy = userId, CreatedAt = DateTime.UtcNow };
            Db.InventoryCaptureSessions.Add(session); await Db.SaveChangesAsync(ct);
            await AuditAsync(userId, session, session.Id, CaptureActions.SessionCreated, null, null, Operation(), ct);
            return session;
        }, ct);
    }
    public async Task<InventoryCaptureSession> GetAsync(int id, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct);
        return await Db.InventoryCaptureSessions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted, ct) ?? throw new CaptureRuleException("NotFound");
    }
    public async Task<IReadOnlyList<InventoryCaptureSession>> ListAsync(string? keyword, string userId, int page = 1, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct);
        var query = Db.InventoryCaptureSessions.AsNoTracking().Where(x => !x.IsDeleted);
        var word = Text(keyword); Length(word, 200);
        if (word != null) query = query.Where(x => x.Name.Contains(word) || x.SessionCode.Contains(word));
        return await query.OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt).ThenByDescending(x => x.Id).Skip((Math.Clamp(page, 1, 100000) - 1) * 20).Take(20).ToListAsync(ct);
    }
    public async Task<InventoryCaptureSession> UpdateAsync(int id, string version, CaptureSessionEdit input, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct); var name = Text(input.Name) ?? throw new CaptureRuleException("Name");
        Length(name, 200); var responsible = Text(input.ResponsibleUserId); await ResponsibleAsync(responsible, ct);
        return await AtomicAsync(async () =>
        {
            var s = await SessionAsync(id, true, ct); Version(s, s.RowVersion, version); var before = Json(s); var oldUser = s.ResponsibleUserId;
            s.Name = name; s.IsNameManuallyEdited = true; s.ResponsibleUserId = responsible; Touch(s, userId);
            var op = Operation(); await AuditAsync(userId, s, id, CaptureActions.SessionUpdated, before, null, op, ct);
            if (oldUser != responsible) await AuditAsync(userId, s, id, CaptureActions.ResponsibleChanged, before, null, op, ct);
            return s;
        }, ct);
    }
    public async Task<InventoryCaptureSession> SetPrimaryLocationAsync(int id, string version, CapturePrimaryLocation input, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct); Length(input.Note, 1000);
        var note = Text(input.Note);
        var valid = input.SourceType switch
        {
            "None" => input.WarehouseLocationId == null && input.LocationCardId == null && note == null,
            "FormalLocation" => input.WarehouseLocationId > 0 && input.LocationCardId == null && note == null,
            "LocationCard" => input.LocationCardId > 0 && input.WarehouseLocationId == null && note == null,
            "Note" => note != null && input.WarehouseLocationId == null && input.LocationCardId == null,
            _ => false
        };
        if (!valid) throw new CaptureRuleException("PrimaryLocation");
        return await AtomicAsync(async () =>
        {
            var s = await SessionAsync(id, true, ct); Version(s, s.RowVersion, version); var before = Json(s);
            await storage.ValidateStorageTargetAsync(input.WarehouseLocationId,s.PrimaryWarehouseLocationId==input.WarehouseLocationId?s.CurrentBinId:null,ct:ct);
            if (input.LocationCardId.HasValue && !await Db.InventoryCaptureLocationCards.AnyAsync(x => x.Id == input.LocationCardId && x.SessionId == id, ct)) throw new CaptureRuleException("LocationCard");
            if (s.PrimaryWarehouseLocationId != input.WarehouseLocationId) { s.CurrentBinId = null; s.IsLocationLocked = false; }
            if (input.SourceType == "LocationCard") s.ActiveLocationCardId = input.LocationCardId;
            s.PrimaryLocationSourceType = input.SourceType; s.PrimaryWarehouseLocationId = input.WarehouseLocationId;
            s.PrimaryLocationCardId = input.LocationCardId; s.PrimaryLocationNote = note; Touch(s, userId);
            await AuditAsync(userId, s, id, CaptureActions.PrimaryLocationChanged, before, null, Operation(), ct); return s;
        }, ct);
    }
}
