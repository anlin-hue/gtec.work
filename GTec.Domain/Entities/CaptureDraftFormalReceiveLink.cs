namespace GTec.Domain.Entities;

public sealed class CaptureDraftFormalReceiveLink
{
    public int Id { get; set; }
    public int DraftId { get; set; }
    public int OpeningBalanceItemId { get; set; }
    public int? InventoryTransactionId { get; set; }
    public string SourceType { get; set; } = null!;
    public decimal Quantity { get; set; }
    public string OperationId { get; set; } = null!;
    public string CreatedBy { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
}
