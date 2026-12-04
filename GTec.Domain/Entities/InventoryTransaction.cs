namespace GTec.Domain.Entities;

public class InventoryTransaction
{
    public int Id { get; set; }
    public int ProductSkuId { get; set; }
    public int WarehouseLocationId { get; set; }
    /// <summary>Optional movable container; WarehouseLocationId is the fixed Level.</summary>
    public int? BinId { get; set; }
    public int InventoryLotId { get; set; }
    public string InventoryStatus { get; set; } = "Available";
    public string TransactionType { get; set; } = "OpeningBalance";
    public decimal Quantity { get; set; }
    public decimal? UnitCost { get; set; }
    public DateTime OccurredAt { get; set; }
    public int? OpeningBalanceBatchId { get; set; }
    public int? OpeningBalanceItemId { get; set; }
    public int? ReversalOfTransactionId { get; set; }
    public string? Remarks { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
}
