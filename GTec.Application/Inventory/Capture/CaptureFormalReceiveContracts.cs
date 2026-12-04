using GTec.Domain.Entities;
namespace GTec.Application.Inventory.Capture;

public sealed record FormalReceiveSelection(int Id, string Version, string? BinVersion = null, string? SerialNumber = null);
public sealed record FormalReceiveRequest(IReadOnlyList<FormalReceiveSelection> Rows, string ReceiptSource, DateTime ReceiveDate,
    int? SessionId = null, string? SessionVersion = null, Guid OperationId = default, bool Confirmed = false, bool AcceptWarnings = false);
public sealed record FormalReceiveRow(FormalReceiveSelection Selection, int SessionId, string SessionName, int? ItemId, string? ItemCode,
    string? ItemName, string? Specification, decimal? Quantity, int? UnitId, string? Unit, int? WarehouseId, string? Warehouse,
    int? LocationId, string? Location, int? BinId, string? Bin, string SourceType, bool SerialRequired, IReadOnlyList<CaptureIssue> Issues);
public sealed record FormalReceivePreview(int SessionId, string SessionName, string SessionVersion, string ReceiptSource, DateTime ReceiveDate,
    IReadOnlyList<FormalReceiveRow> Rows, IReadOnlyList<CaptureIssue> Issues)
{
    public bool CanPost => Issues.All(x=>x.Severity!=CaptureSeverity.Error) && Rows.All(x=>x.Issues.All(i=>i.Severity!=CaptureSeverity.Error));
}
public sealed record FormalReceiveResult(int BatchId, string BatchCode, int ConvertedCount, int SessionId, string SessionStatus, int RemainingCount, bool Replay);
public interface ICaptureFormalReceiveService
{
    Task<FormalReceivePreview> PreviewAsync(FormalReceiveRequest request, string userId, CancellationToken ct=default);
    Task<FormalReceiveResult> ConvertAsync(FormalReceiveRequest request, string userId, CancellationToken ct=default);
}
