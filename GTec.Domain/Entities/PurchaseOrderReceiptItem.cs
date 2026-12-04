namespace GTec.Domain.Entities
{
    public class PurchaseOrderReceiptItem
    {
        public int Id { get; set; }
        public int PurchaseOrderReceiptId { get; set; }
        public int PurchaseOrderItemId { get; set; }
        public decimal Quantity { get; set; }
    }
}
