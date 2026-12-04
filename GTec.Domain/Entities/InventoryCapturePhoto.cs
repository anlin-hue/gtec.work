namespace GTec.Domain.Entities;

public sealed class InventoryCapturePhoto
{
    public int Id { get; set; }
    public int? SessionId { get; set; }
    public int? DraftId { get; set; }
    public int FileMasterId { get; set; }
    public string PhotoType { get; set; } = null!;
    public string OriginalStoragePath { get; set; } = null!;
    public string? ProcessedStoragePath { get; set; }
    public string OriginalFilename { get; set; } = null!;
    public string ContentType { get; set; } = null!;
    public long FileSize { get; set; }
    public string? FileHash { get; set; }
    public string? ClientUploadId { get; set; }
    public DateTime? CapturedAt { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public decimal? GpsAccuracy { get; set; }
    public string? ExifJson { get; set; }
    public bool IsRemoved { get; set; }
    public DateTime? RemovedAt { get; set; }
    public string? RemovedBy { get; set; }
    public int SortOrder { get; set; }
    public bool IsPrimary { get; set; }
    public string CreatedBy { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
}
