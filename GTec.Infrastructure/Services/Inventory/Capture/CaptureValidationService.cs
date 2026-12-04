using GTec.Application.Inventory;
using GTec.Application.Inventory.Capture;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace GTec.Infrastructure.Services.Inventory.Capture;

public sealed class CaptureValidationService(ApplicationDbContext db, ICaptureAccessService access, IInventoryLocationValidationService storage) : ICaptureValidationService
{
    public async Task<CaptureValidationResult> ValidateDraftAsync(InventoryCaptureDraft d, CaptureValidationStage stage, string userId, CancellationToken ct = default)
    {
        var r = new CaptureValidationResult();
        if (!await access.HasAsync(userId, CapturePermissions.Use, ct)) r.Error("Permission");
        if (!CaptureCodes.DraftStatuses.Contains(d.StatusCode)) r.Error("DraftStatus", "StatusCode");
        if (!CaptureCodes.Sources.Contains(d.SourceType)) r.Error("Source", "SourceType");
        if (d.SortOrder < 1 || d.OriginalCaptureOrder < 1) r.Error("Order", "SortOrder");
        if (d.Specification?.Length > 1000 || d.Note?.Length > 2000) r.Error("TextTooLong");
        if (d.Latitude is < -90 or > 90 || d.Longitude is < -180 or > 180 || d.GpsAccuracy is < 0 or > 999999999.999m) r.Error("Gps");
        if (d.CapturedAt > DateTime.UtcNow.AddMinutes(10)) r.Error("CapturedAt", "CapturedAt");
        if (d.Quantity < 0 || d.Quantity > 99999999999999.9999m || (d.Quantity.HasValue && decimal.Round(d.Quantity.Value, 4) != d.Quantity.Value)) r.Error("Quantity", "Quantity");
        var session = await db.InventoryCaptureSessions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == d.SessionId && !x.IsDeleted, ct);
        if (session == null) r.Error("NotFound", "SessionId");
        else if (!CaptureCodes.SessionEditable(session.StatusCode)) r.Error("SessionReadOnly");
        if (d.LocationCardId.HasValue && !await db.InventoryCaptureLocationCards.AnyAsync(x => x.Id == d.LocationCardId && x.SessionId == d.SessionId, ct)) r.Error("LocationCard");
        if (d.ResponsibleUserId != null && !await db.Users.AnyAsync(x => x.Id == d.ResponsibleUserId, ct)) r.Error("ResponsibleUser", "ResponsibleUserId");
        var item = d.ItemId.HasValue ? await db.LiveProductSkus.AsNoTracking().SingleOrDefaultAsync(x => x.Id == d.ItemId, ct) : null;
        if (d.ItemId.HasValue && (item == null || !item.IsActive || !await db.LiveProducts.AnyAsync(x => x.Id == item.ProductId && x.IsActive, ct))) r.Error("Item", "ItemId");
        if (d.UnitId.HasValue && !await db.Units.AnyAsync(x => x.Id == d.UnitId && x.IsActive, ct)) r.Error("Unit", "UnitId");
        if (d.WarehouseId.HasValue && !await db.Warehouses.AnyAsync(x => x.Id == d.WarehouseId && x.IsActive, ct)) r.Error("Warehouse", "WarehouseId");
        var location = d.WarehouseLocationId.HasValue ? await db.WarehouseLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == d.WarehouseLocationId && x.IsActive, ct) : null;
        try { await storage.ValidateStorageTargetAsync(d.WarehouseLocationId,d.BinId,d.WarehouseId,ct); }
        catch (InventoryStorageException ex) { r.Issues.Add(new(ex.Code,CaptureSeverity.Error,ex.Code.StartsWith("Bin")?"BinId":"WarehouseLocationId",null,ex.Arguments)); }
        if (stage == CaptureValidationStage.Basic)
        {
            if (!d.ItemId.HasValue || !d.Quantity.HasValue || !d.WarehouseLocationId.HasValue) r.Info("IncompleteCapture");
            return r;
        }
        if (d.IsDeleted || d.IsExcluded || d.StatusCode is "Converted" or "Deleted" or "Excluded" or "AiProcessing") r.Error("DraftReadOnly");
        if (stage == CaptureValidationStage.Review)
        {
            if (!await access.HasAsync(userId, CapturePermissions.Review, ct)) r.Error("Permission");
            if (!await db.InventoryCapturePhotos.AnyAsync(x => x.DraftId == d.Id && !x.IsRemoved, ct) && !d.ItemId.HasValue && string.IsNullOrWhiteSpace(d.Note)) r.Error("Evidence");
            if (!d.ItemId.HasValue || d.Quantity is null or <= 0 || !d.UnitId.HasValue || !d.WarehouseId.HasValue || !d.WarehouseLocationId.HasValue) r.Warning("ReceiveIncomplete");
            return r;
        }
        var permission = stage == CaptureValidationStage.DirectReceive ? CapturePermissions.DirectReceive : CapturePermissions.Convert;
        if (stage != CaptureValidationStage.ReceiveReadiness && !await access.HasAsync(userId, permission, ct)) r.Error("Permission");
        if (stage == CaptureValidationStage.FormalReceive && d.StatusCode != "Reviewed") r.Error("DraftStatus", "StatusCode");
        if (stage == CaptureValidationStage.DirectReceive && !CaptureCodes.DraftEditable(d.StatusCode) && d.StatusCode != "Reviewed") r.Error("DraftStatus", "StatusCode");
        if (!d.ItemId.HasValue) r.Error("Item", "ItemId");
        if (item != null && !await db.LiveProducts.AnyAsync(x => x.Id == item.ProductId && x.IsActive && x.InternalProfile != null && x.InternalProfile.IsStockItem, ct)) r.Error("Item", "ItemId");
        if (d.Latitude == null || d.Longitude == null) r.Warning("GpsUnavailable");
        r.Warning("UnknownCost");
        if (d.Quantity is null or <= 0) r.Error("Quantity", "Quantity");
        if (!d.UnitId.HasValue) r.Error("Unit", "UnitId");
        // Existing receipt quantities use SKU base units. Later conversion must apply the common conversion service explicitly.
        if (item != null && d.UnitId.HasValue && item.BaseUnitId != d.UnitId) r.Error("BaseUnit", "UnitId");
        if (!d.WarehouseId.HasValue) r.Error("Warehouse", "WarehouseId");
        if (!d.WarehouseLocationId.HasValue) r.Error("Location", "WarehouseLocationId");
        if (d.ConvertedAt.HasValue || await db.CaptureDraftFormalReceiveLinks.AnyAsync(x => x.DraftId == d.Id, ct)) r.Error("AlreadyConverted");
        return r;
    }
    public async Task<CaptureValidationResult> ValidateCompletionAsync(int sessionId, string userId, CancellationToken ct = default, bool automatic = false)
    {
        var r = new CaptureValidationResult();
        if (!await access.HasAsync(userId, CapturePermissions.Use, ct) || (!automatic && !await access.HasAsync(userId, CapturePermissions.Review, ct)) || (automatic && !await access.HasAsync(userId, CapturePermissions.Convert, ct) && !await access.HasAsync(userId, CapturePermissions.DirectReceive, ct))) r.Error("Permission");
        var s = await db.InventoryCaptureSessions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == sessionId && !x.IsDeleted, ct);
        if (s == null) { r.Error("NotFound"); return r; }
        if (automatic ? !CaptureCodes.SessionEditable(s.StatusCode) : s.StatusCode != "Reviewing") r.Error("SessionStatus");
        var drafts = await db.InventoryCaptureDrafts.AsNoTracking().Where(x => x.SessionId == sessionId).ToListAsync(ct);
        if (drafts.Count == 0) r.Warning("EmptySession");
        var ids = drafts.Select(x => x.Id).ToArray();
        var links = await db.CaptureDraftFormalReceiveLinks.AsNoTracking().Where(x => ids.Contains(x.DraftId)).ToListAsync(ct);
        foreach (var d in drafts)
        {
            var dl = links.Where(x => x.DraftId == d.Id).ToArray();
            if (d.IsDeleted != (d.StatusCode == "Deleted") || d.IsExcluded != (d.StatusCode == "Excluded")) r.Error("StateInconsistent", id: d.Id);
            if (d.StatusCode == "Excluded" && string.IsNullOrWhiteSpace(d.ExcludedReason)) r.Error("ExcludedReason", id: d.Id);
            if (d.StatusCode == "PendingReview") r.Error("PendingReview", id: d.Id);
            else if (d.StatusCode == "Reviewed") r.Error("Unconverted", id: d.Id);
            else if (d.StatusCode is not ("Converted" or "Excluded" or "Deleted")) r.Error("Unprocessed", id: d.Id);
            if (d.StatusCode == "Converted")
            {
                if (d.IsDeleted || d.IsExcluded || d.ConvertedAt == null || d.ConvertedBy == null || dl.Length == 0 || dl.Sum(x => x.Quantity) != d.Quantity || dl.Any(x => x.SourceType != d.SourceType)) r.Error("ConvertedInconsistent", id: d.Id);
                foreach (var link in dl)
                {
                    var receipt = await db.OpeningBalanceItems.AsNoTracking().SingleOrDefaultAsync(x => x.Id == link.OpeningBalanceItemId, ct);
                    if (receipt == null || receipt.Status != "Posted" || receipt.ProductSkuId != d.ItemId || receipt.WarehouseId != d.WarehouseId || receipt.WarehouseLocationId != d.WarehouseLocationId || receipt.BinId != d.BinId) r.Error("ConvertedInconsistent", id: d.Id);
                    if (link.InventoryTransactionId.HasValue && !await db.InventoryTransactions.AnyAsync(x => x.Id == link.InventoryTransactionId && x.OpeningBalanceItemId == link.OpeningBalanceItemId && (x.TransactionType == "OpeningBalance" || x.TransactionType == "Receive"), ct)) r.Error("ConvertedInconsistent", id: d.Id);
                }
            }
            else if (dl.Length > 0 || d.ConvertedAt != null || d.ConvertedBy != null) r.Error("ConvertedInconsistent", id: d.Id);
        }
        // Session-only attachments are valid reference material; detached/mismatched draft references are not.
        if (await db.InventoryCapturePhotos.AnyAsync(x => x.SessionId == sessionId && x.DraftId != null && !ids.Contains(x.DraftId.Value), ct)) r.Error("PhotoOwnership");
        return r;
    }
}
