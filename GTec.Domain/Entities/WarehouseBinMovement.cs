namespace GTec.Domain.Entities;

/// <summary>Append-only container position history; does not rewrite inventory transactions.</summary>
public sealed class WarehouseBinMovement
{
    public int Id { get; set; }
    public int BinId { get; set; }
    public int? FromWarehouseLocationId { get; set; }
    public int? ToWarehouseLocationId { get; set; }
    public DateTime MovedAt { get; set; }
    public string? MovedBy { get; set; }
    public string Reason { get; set; } = null!;
    public string? Remark { get; set; }
    // Reuses the capture/formal-receipt correlation convention (nvarchar(64)).
    public string? OperationId { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
}
