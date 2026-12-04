namespace GTec.Domain.Entities;

public class OpeningBalanceBatch
{
    public int Id { get; set; }
    public int WarehouseId { get; set; }
    public string BatchCode { get; set; } = null!;
    public string BatchName { get; set; } = null!;
    public string BatchType { get; set; } = GTec.Domain.Inventory.InventoryCodes.General;
    public string Status { get; set; } = "Draft";
    public DateTime OpeningDate { get; set; }
    public DateTime? PostedAt { get; set; }
    public string? PostedBy { get; set; }
    public string? Remarks { get; set; }
    public byte[] RowVersion { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}
