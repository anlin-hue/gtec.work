namespace GTec.Domain.Entities;

public sealed class InventoryCaptureLocationCard
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public int PhotoId { get; set; }
    public string? Note { get; set; }
    public int StartSequence { get; set; }
    public int? EndSequence { get; set; }
    public int SegmentOrder { get; set; }
    public int? SuggestedWarehouseLocationId { get; set; }
    public int? ConfirmedWarehouseLocationId { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public byte[] RowVersion { get; set; } = null!;
}
