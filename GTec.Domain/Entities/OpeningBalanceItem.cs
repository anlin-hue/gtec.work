namespace GTec.Domain.Entities;

public class OpeningBalanceItem
{
    public int Id { get; set; }
    public int OpeningBalanceBatchId { get; set; }
    public int WarehouseId { get; set; }
    public int? ProductSkuId { get; set; }
    public int? WarehouseLocationId { get; set; }
    /// <summary>Optional movable container; WarehouseLocationId is the fixed Level.</summary>
    public int? BinId { get; set; }
    public int? InventoryLotId { get; set; }
    public string? SerialNumber { get; set; }
    public string? SourceDescription { get; set; }
    public string Status { get; set; } = "Draft";
    public string ValidationStatus { get; set; } = "Blocking";
    public string? ValidationMessage { get; set; }
    // Quantities are in the existing SKU base unit; no second conversion master.
    public decimal AvailableQuantity { get; set; }
    public decimal PendingInspectionQuantity { get; set; }
    public decimal DamagedQuantity { get; set; }
    public decimal ScrapQuantity { get; set; }
    public decimal CountedQuantity { get; private set; }
    public decimal? UnitCost { get; set; }
    public byte[] RowVersion { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}
