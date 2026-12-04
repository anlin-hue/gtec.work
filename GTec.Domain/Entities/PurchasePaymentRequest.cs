using System;

namespace GTec.Domain.Entities
{
    public class PurchasePaymentRequest
    {
        public int Id { get; set; }
        public string RequestNo { get; set; } = null!;
        public int PurchaseOrderId { get; set; }
        public int? PurchaseOrderReceiptId { get; set; }
        public DateTime RequestDate { get; set; }
        public string? CurrencyCode { get; set; }
        public decimal Amount { get; set; }
        public string Status { get; set; } = "DRAFT";
        public string? Remark { get; set; }
        public string? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? PaidAt { get; set; }
    }
}
