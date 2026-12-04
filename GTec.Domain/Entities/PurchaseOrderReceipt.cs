using System;

namespace GTec.Domain.Entities
{
    public class PurchaseOrderReceipt
    {
        public int Id { get; set; }
        public string ReceiptNo { get; set; } = null!;
        public int PurchaseOrderId { get; set; }
        public DateTime ReceiptDate { get; set; }
        public string? Remark { get; set; }
        public string? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
