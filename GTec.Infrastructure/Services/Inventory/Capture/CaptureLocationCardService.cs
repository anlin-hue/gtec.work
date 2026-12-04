using GTec.Application.Inventory.Capture;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace GTec.Infrastructure.Services.Inventory.Capture;

public sealed class CaptureLocationCardService(ApplicationDbContext db, ICaptureAccessService access, ICaptureAuditService audit)
    : CaptureServiceSupport(db, access, audit), ICaptureLocationCardService
{
    private async Task ApplyAsync(InventoryCaptureLocationCard card, CaptureLocationCardEdit input, string userId, CancellationToken ct)
    {
        Length(input.Note, 1000); if (input.StartSequence < 1 || input.SegmentOrder < 1) throw new CaptureRuleException("Order");
        await LocationExistsAsync(input.SuggestedWarehouseLocationId, ct); await LocationExistsAsync(input.ConfirmedWarehouseLocationId, ct);
        if (card.ConfirmedWarehouseLocationId != input.ConfirmedWarehouseLocationId) await RequireAsync(userId, CapturePermissions.Review, ct);
        if (input.EndSequence.HasValue && input.EndSequence.Value < input.StartSequence) throw new CaptureRuleException("OfficeSegmentRange");
        if (await Db.InventoryCaptureLocationCards.AnyAsync(x => x.SessionId == card.SessionId && x.Id != card.Id && (x.StartSequence == input.StartSequence || (input.EndSequence != null && x.StartSequence > input.StartSequence && x.StartSequence <= input.EndSequence) || (x.EndSequence != null && x.StartSequence < input.StartSequence && x.EndSequence >= input.StartSequence)), ct)) throw new CaptureRuleException("OfficeSegmentRange");
        card.EndSequence = input.EndSequence;
        card.Note = Text(input.Note); card.StartSequence = input.StartSequence; card.SegmentOrder = input.SegmentOrder;
        card.SuggestedWarehouseLocationId = input.SuggestedWarehouseLocationId; card.ConfirmedWarehouseLocationId = input.ConfirmedWarehouseLocationId;
    }
    public async Task<InventoryCaptureLocationCard> CreateAsync(int sessionId, string sessionVersion, int photoId, CaptureLocationCardEdit input, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct);
        return await AtomicAsync(async () =>
        {
            var s = await SessionAsync(sessionId, true, ct); Version(s, s.RowVersion, sessionVersion);
            if (!await Db.InventoryCapturePhotos.AnyAsync(x => x.Id == photoId && x.SessionId == sessionId && x.PhotoType == "LocationCard" && x.DraftId == null, ct)) throw new CaptureRuleException("LocationCard");
            if (await Db.InventoryCaptureLocationCards.AnyAsync(x => x.PhotoId == photoId || (x.SessionId == sessionId && x.SegmentOrder == input.SegmentOrder), ct)) throw new CaptureRuleException("LocationCardDuplicate");
            var card = new InventoryCaptureLocationCard { SessionId = sessionId, PhotoId = photoId, CreatedBy = userId, CreatedAt = DateTime.UtcNow };
            await ApplyAsync(card, input, userId, ct); Touch(s, userId);
            Db.InventoryCaptureLocationCards.Add(card); await Db.SaveChangesAsync(ct);
            await AuditAsync(userId, card, card.Id, CaptureActions.LocationCardCreated, null, null, Operation(), ct); return card;
        }, ct);
    }
    public async Task<InventoryCaptureLocationCard> UpdateAsync(int id, string version, CaptureLocationCardEdit input, string userId, CancellationToken ct = default)
    {
        await RequireAsync(userId, ct: ct);
        return await AtomicAsync(async () =>
        {
            var card = await Db.InventoryCaptureLocationCards.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new CaptureRuleException("NotFound");
            var s = await SessionAsync(card.SessionId, true, ct); Version(card, card.RowVersion, version); var before = Json(card);
            if (await Db.InventoryCaptureLocationCards.AnyAsync(x => x.Id != id && x.SessionId == s.Id && x.SegmentOrder == input.SegmentOrder, ct)) throw new CaptureRuleException("LocationCardDuplicate");
            await ApplyAsync(card, input, userId, ct); card.UpdatedAt = DateTime.UtcNow; card.UpdatedBy = userId; Touch(s, userId);
            await AuditAsync(userId, card, id, CaptureActions.LocationCardUpdated, before, null, Operation(), ct); return card;
        }, ct);
    }
}
