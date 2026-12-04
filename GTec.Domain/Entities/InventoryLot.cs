namespace GTec.Domain.Entities;

public class InventoryLot
{
    public int Id { get; set; }
    public int ProductSkuId { get; set; }
    public string LotCode { get; set; } = null!;
    public string SourceType { get; set; } = "OpeningBalance";
    public string? SourceReference { get; set; }
    public string? SerialNumber { get; set; }
    public DateTime ReceivedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}
