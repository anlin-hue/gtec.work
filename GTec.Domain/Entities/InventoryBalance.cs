namespace GTec.Domain.Entities;

public class InventoryBalance
{
    public int Id { get; set; }
    public int ProductSkuId { get; set; }
    public int WarehouseLocationId { get; set; }
    /// <summary>Optional movable container; WarehouseLocationId is the fixed Level.</summary>
    public int? BinId { get; set; }
    public int InventoryLotId { get; set; }
    public string InventoryStatus { get; set; } = "Available";
    public decimal Quantity { get; set; }
    public byte[] RowVersion { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}
