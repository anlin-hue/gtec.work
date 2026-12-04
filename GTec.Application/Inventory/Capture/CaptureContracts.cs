using GTec.Domain.Entities;
using GTec.Application.Storage.Dtos;

namespace GTec.Application.Inventory.Capture;

public enum CaptureSeverity { Error, Warning, Info }
public enum CaptureValidationStage { Basic, Review, DirectReceive, FormalReceive, ReceiveReadiness }
public sealed record CaptureIssue(string Code, CaptureSeverity Severity, string? Field = null, int? EntityId = null, object[]? Arguments = null)
{
    public string ResourceKey => "Capture.Validation." + Code;
}
public sealed class CaptureValidationResult
{
    public List<CaptureIssue> Issues { get; } = [];
    public bool IsValid => Issues.All(x => x.Severity != CaptureSeverity.Error);
    public void Error(string code, string? field = null, int? id = null) => Issues.Add(new(code, CaptureSeverity.Error, field, id));
    public void Warning(string code, string? field = null, int? id = null) => Issues.Add(new(code, CaptureSeverity.Warning, field, id));
    public void Info(string code, string? field = null, int? id = null) => Issues.Add(new(code, CaptureSeverity.Info, field, id));
}
public sealed class CaptureRuleException : InvalidOperationException
{
    public string Code { get; }
    public CaptureValidationResult? Validation { get; }
    public CaptureRuleException(string code, CaptureValidationResult? validation = null) : base(code) { Code = code; Validation = validation; }
}
public sealed class CaptureConcurrencyException : InvalidOperationException
{
    public string ResourceKey => "Capture.Validation.Concurrency";
    public CaptureConcurrencyException(Exception? inner = null) : base("Concurrency", inner) { }
}
// DTOs intentionally do not expose status, timestamps, source identity, or formal links for editing.
public sealed record CaptureSessionCreate(string? Name, string SourceType, string? ResponsibleUserId = null, bool NameIsGenerated = false, int? WarehouseLocationId = null, string? LocationNote = null);
public sealed record CaptureSessionEdit(string Name, string? ResponsibleUserId);
public sealed record CapturePrimaryLocation(string SourceType, int? WarehouseLocationId = null, int? LocationCardId = null, string? Note = null);
public sealed class CaptureDraftEdit
{
    public int? ItemId { get; set; }
    public int? WarehouseId { get; set; }
    public int? WarehouseLocationId { get; set; }
    public int? BinId { get; set; }
    public decimal? Quantity { get; set; }
    public int? UnitId { get; set; }
    public string? Specification { get; set; }
    public string? Note { get; set; }
    public string? ResponsibleUserId { get; set; }
    public int? LocationCardId { get; set; }
    public int? SortOrder { get; set; }
}
public sealed record CaptureDraftCreate(string SourceType, DateTimeOffset? CapturedAt = null, decimal? Latitude = null, decimal? Longitude = null, decimal? GpsAccuracy = null);
public sealed record CapturePhotoUpload(int SessionId, int? DraftId, string PhotoType, string ClientUploadId,
    string FileName, Stream Content, DateTimeOffset? CapturedAt = null, decimal? Latitude = null, decimal? Longitude = null,
    decimal? GpsAccuracy = null, string? ExifJson = null, bool IsPrimary = false, string? SessionVersion = null, string? DraftVersion = null, Stream? PreviewContent = null, string? DraftSourceType = null);
public sealed record CapturePhotoReceipt(int PhotoId, int? DraftId, string ClientUploadId, string DraftStatus);
public sealed record CaptureLocationCardEdit(string? Note, int StartSequence, int SegmentOrder, int? SuggestedWarehouseLocationId, int? ConfirmedWarehouseLocationId, int? EndSequence = null);
public sealed record CaptureAuditEvent(string UserId, string EntityType, int EntityId, string ActionCode,
    string? BeforeJson, string? AfterJson, string? Reason, string OperationId);

public interface ICaptureAccessService
{
    Task<bool> HasAsync(string userId, string permission, CancellationToken ct = default);
}
public interface ICaptureAuditService
{
    // Queues the shared AuditLog entry in the caller's transaction. Does not save independently.
    Task AddPendingAsync(CaptureAuditEvent entry, CancellationToken ct = default);
}
public interface ICaptureValidationService
{
    Task<CaptureValidationResult> ValidateDraftAsync(InventoryCaptureDraft draft, CaptureValidationStage stage, string userId, CancellationToken ct = default);
    Task<CaptureValidationResult> ValidateCompletionAsync(int sessionId, string userId, CancellationToken ct = default, bool automatic = false);
}
public interface ICaptureSessionService
{
    Task<InventoryCaptureSession> CreateAsync(CaptureSessionCreate input, string userId, CancellationToken ct = default);
    Task<InventoryCaptureSession> GetAsync(int id, string userId, CancellationToken ct = default);
    Task<IReadOnlyList<InventoryCaptureSession>> ListAsync(string? keyword, string userId, int page = 1, CancellationToken ct = default);
    Task<InventoryCaptureSession> UpdateAsync(int id, string version, CaptureSessionEdit input, string userId, CancellationToken ct = default);
    Task<InventoryCaptureSession> SetPrimaryLocationAsync(int id, string version, CapturePrimaryLocation input, string userId, CancellationToken ct = default);
}
public interface ICaptureDraftService
{
    Task<InventoryCaptureDraft> CreateAsync(int sessionId, string sessionVersion, CaptureDraftCreate input, string userId, CancellationToken ct = default);
    Task<InventoryCaptureDraft> GetAsync(int id, string userId, CancellationToken ct = default);
    Task<InventoryCaptureDraft> UpdateAsync(int id, string version, CaptureDraftEdit input, string userId, CancellationToken ct = default);
    Task<InventoryCaptureDraft> UpdateForOfficeAsync(int id, string version, CaptureDraftEdit input, string userId, CancellationToken ct = default);
    Task<string?> EffectiveResponsibleAsync(int id, string userId, CancellationToken ct = default);
}
public interface ICaptureStateService
{
    // Caller owns the transaction; completion validation and finalization remain centralized.
    Task<bool> TryCompleteAfterReceiveAsync(int sessionId, string userId, CancellationToken ct = default);
    Task<InventoryCaptureSession> ChangeSessionAsync(int id, string version, string target, string? reason, string userId, CancellationToken ct = default);
    Task<InventoryCaptureDraft> ChangeDraftAsync(int id, string version, string target, string? reason, string userId, CancellationToken ct = default);
    Task<InventoryCaptureDraft> RestoreDraftAsync(int id, string version, string reason, string userId, CancellationToken ct = default);
}
public interface ICapturePhotoService
{
    // DraftId null + ItemPhoto creates a photo-only draft atomically. Other photos can belong to the session.
    Task<CapturePhotoReceipt> UploadAsync(CapturePhotoUpload input, string userId, CancellationToken ct = default);
    Task<CloudStorageDownloadResult> ReadAsync(int photoId, string userId, CancellationToken ct = default);
    Task<CloudStorageDownloadResult> ReadPreviewAsync(int photoId, string userId, CancellationToken ct = default);
}
public interface ICaptureLocationCardService
{
    Task<InventoryCaptureLocationCard> CreateAsync(int sessionId, string sessionVersion, int photoId, CaptureLocationCardEdit input, string userId, CancellationToken ct = default);
    Task<InventoryCaptureLocationCard> UpdateAsync(int id, string version, CaptureLocationCardEdit input, string userId, CancellationToken ct = default);
}
