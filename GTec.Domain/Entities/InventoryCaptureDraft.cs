namespace GTec.Domain.Entities;

public sealed class InventoryCaptureDraft
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public string StatusCode { get; set; } = null!;
    public string? PreviousStatusCode { get; set; }
    public string? DeletedFromStatusCode { get; set; }
    public int SortOrder { get; set; }
    public int OriginalCaptureOrder { get; set; }
    public string? ResponsibleUserId { get; set; }
    public int? ItemId { get; set; }
    public int? WarehouseId { get; set; }
    public int? WarehouseLocationId { get; set; }
    public int? LocationCardId { get; set; }
    // FK to movable WarehouseBin; never a WarehouseLocation Id.
    public int? BinId { get; set; }
    public decimal? Quantity { get; set; }
    public int? UnitId { get; set; }
    public string? Specification { get; set; }
    public string? Note { get; set; }
    // Excel raw values, row index and validation; no formal master matching.
    public string? SourceDataJson { get; set; }
    public string CapturedBy { get; set; } = null!;
    public DateTime CapturedAt { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public decimal? GpsAccuracy { get; set; }
    public string SourceType { get; set; } = null!;
    public bool IsExcluded { get; set; }
    public string? ExcludedReason { get; set; }
    public string? ExcludedBy { get; set; }
    public DateTime? ExcludedAt { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }
    public DateTime? ConvertedAt { get; set; }
    public string? ConvertedBy { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public byte[] RowVersion { get; set; } = null!;
}
