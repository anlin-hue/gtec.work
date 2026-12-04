using GTec.Domain.Entities;
namespace GTec.Application.Inventory.Capture;

public sealed record CaptureDefaults(string Version, string LocationSource, int? LocationId, int? LocationCardId,
    string? Note, int? BinId, bool Locked, bool ConfirmReplace = false);
public sealed record CaptureDraftChange(int Id, string Version, CaptureDraftEdit Input);
public sealed record CaptureSortRow(int Id, string Version);
public sealed record CaptureReceiveRequest(string Version, string ReceiptSource, DateTime ReceiveDate,
    string? SerialNumber = null, bool AcceptWarnings = false);
public sealed record CaptureReceiveReceipt(int DraftId, int BatchId, int ItemId, string ReceiptCode,
    string? ItemCode, decimal Quantity, int LocationId, string? LocationCode, int? BinId = null, string? BinCode = null);
public interface ICapturePwaService
{
    Task<InventoryCaptureSession> SetDefaultsAsync(int id, CaptureDefaults input, string userId, CancellationToken ct = default);
    Task<InventoryCaptureSession> RegenerateNameAsync(int id, string version, string generatedName, string userId, CancellationToken ct = default);
    Task BatchAsync(int sessionId, string version, IReadOnlyList<CaptureDraftChange> changes, string userId, CancellationToken ct = default);
    Task ReorderAsync(int sessionId, string version, IReadOnlyList<CaptureSortRow> rows, string userId, CancellationToken ct = default);
    Task PhotoAsync(int draftId, string version, int photoId, bool remove, string userId, CancellationToken ct = default);
    Task<CaptureReceiveReceipt> ReceiveAsync(int draftId, CaptureReceiveRequest input, string userId, CancellationToken ct = default);
}
