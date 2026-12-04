using System;
namespace GTec.Domain.Entities
{
    public class PurchaseRequestQuotation
    {
        public int Id { get; set; }
        public int PurchaseRequestId { get; set; }
        public int VendorId { get; set; }
        public string VendorNameSnapshot { get; set; } = string.Empty;
        public string? QuotationNo { get; set; }
        public DateTime? QuotationDate { get; set; }
        public int? CurrencyId { get; set; }
        public decimal? QuotedAmount { get; set; }
        public decimal? NegotiatedAmount { get; set; }
        public string? NegotiationNote { get; set; }
        public DateTime? DeliveryDate { get; set; }
        public string? PaymentTermText { get; set; }
        public bool IsSelected { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
