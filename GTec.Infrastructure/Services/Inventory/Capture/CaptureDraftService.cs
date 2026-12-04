using GTec.Application.Inventory.Capture;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace GTec.Infrastructure.Services.Inventory.Capture;

public sealed class CaptureDraftService(ApplicationDbContext db, ICaptureAccessService access, ICaptureAuditService audit, ICaptureValidationService validation)
    : CaptureServiceSupport(db, access, audit), ICaptureDraftService
{
    internal static InventoryCaptureDraft NewDraft(InventoryCaptureSession s, CaptureDraftCreate input, string userId)
    {
        var order = s.NextCaptureOrder++;
        return new() { SessionId = s.Id, StatusCode = "Draft", SortOrder = order, OriginalCaptureOrder = order,
            WarehouseLocationId = s.PrimaryWarehouseLocationId, BinId = s.CurrentBinId, LocationCardId = s.ActiveLocationCardId ?? s.PrimaryLocationCardId,
            SourceType = input.SourceType, CapturedBy = userId, CapturedAt = input.CapturedAt?.UtcDateTime ?? DateTime.UtcNow,
            Latitude = input.Latitude, Longitude = input.Longitude, GpsAccuracy = input.GpsAccuracy, CreatedBy = userId, CreatedAt = DateTime.UtcNow };
    }
    public async Task<InventoryCaptureDraft> CreateAsync(int sessionId, string sessionVersion, CaptureDraftCreate input, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct);
        return await AtomicAsync(async () =>
        {
            var s = await SessionAsync(sessionId, true, ct); Version(s, s.RowVersion, sessionVersion);
            var d = NewDraft(s, input, userId);
            if (d.WarehouseLocationId.HasValue) d.WarehouseId = await Db.WarehouseLocations.Where(x => x.Id == d.WarehouseLocationId).Select(x => (int?)x.WarehouseId).SingleAsync(ct);
            Valid(await validation.ValidateDraftAsync(d, CaptureValidationStage.Basic, userId, ct));
            Touch(s, userId); Db.InventoryCaptureDrafts.Add(d); await Db.SaveChangesAsync(ct);
            await AuditAsync(userId, d, d.Id, CaptureActions.DraftCreated, null, null, Operation(), ct); return d;
        }, ct);
    }
    public async Task<InventoryCaptureDraft> GetAsync(int id, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct);
        var d = await Db.InventoryCaptureDrafts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new CaptureRuleException("NotFound");
        await SessionAsync(d.SessionId, false, ct); return d;
    }
    public async Task<string?> EffectiveResponsibleAsync(int id, string userId, CancellationToken ct = default)
    {
        var d = await GetAsync(id, userId, ct); var s = await SessionAsync(d.SessionId, false, ct);
        return d.ResponsibleUserId ?? s.ResponsibleUserId;
    }
    public Task<InventoryCaptureDraft> UpdateAsync(int id, string version, CaptureDraftEdit input, string userId, CancellationToken ct = default) => UpdateCoreAsync(id, version, input, userId, false, ct);
    public Task<InventoryCaptureDraft> UpdateForOfficeAsync(int id, string version, CaptureDraftEdit input, string userId, CancellationToken ct = default) => UpdateCoreAsync(id, version, input, userId, true, ct);
    private async Task<InventoryCaptureDraft> UpdateCoreAsync(int id, string version, CaptureDraftEdit input, string userId, bool office, CancellationToken ct)
    {
        await RequireAsync(userId, ct: ct); if (office) await RequireAsync(userId, CapturePermissions.Review, ct); Length(input.Specification, 1000); Length(input.Note, 2000);
        await ResponsibleAsync(Text(input.ResponsibleUserId), ct);
        return await AtomicAsync(async () =>
        {
            var d = await Db.InventoryCaptureDrafts.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new CaptureRuleException("NotFound");
            var s = await SessionAsync(d.SessionId, true, ct); Version(d, d.RowVersion, version); EditableDraft(d); await UnconvertedAsync(d, ct);
            if (office && !await Db.CaptureOfficeSnapshots.AnyAsync(x => x.DraftId == id, ct)) Db.CaptureOfficeSnapshots.Add(new() { DraftId = id, FieldJson = Json(d), CreatedBy = userId, CreatedAt = DateTime.UtcNow });
            var before = Json(d); var oldUser = d.ResponsibleUserId;
            d.ItemId = input.ItemId; d.WarehouseId = input.WarehouseId; d.WarehouseLocationId = input.WarehouseLocationId; d.BinId = input.BinId; d.LocationCardId = input.LocationCardId;
            d.Quantity = input.Quantity; d.UnitId = input.UnitId; d.Specification = Text(input.Specification); d.Note = Text(input.Note);
            d.ResponsibleUserId = Text(input.ResponsibleUserId); if (input.SortOrder.HasValue) d.SortOrder = input.SortOrder.Value;
            Valid(await validation.ValidateDraftAsync(d, CaptureValidationStage.Basic, userId, ct));
            d.UpdatedAt = DateTime.UtcNow; d.UpdatedBy = userId; Touch(s, userId);
            var op = Operation(); await AuditAsync(userId, d, id, CaptureActions.DraftUpdated, before, null, op, ct);
            if (oldUser != d.ResponsibleUserId) await AuditAsync(userId, d, id, CaptureActions.DraftAssigned, before, null, op, ct);
            return d;
        }, ct, System.Data.IsolationLevel.Serializable);
    }
}
