using System;

namespace GTec.Domain.Entities
{
    public class ProcurementVendorQuotation
    {
        public int Id { get; set; }
        public int ProcurementInquiryVendorId { get; set; }
        public string QuotationNo { get; set; } = string.Empty;
        public string Status { get; set; } = "DRAFT";
        public DateTime QuotationDate { get; set; }
        public DateTime? ValidUntilDate { get; set; }
        public string CurrencyCode { get; set; } = "TWD";
        public decimal TaxRate { get; set; } = 0.05m;
        public decimal SubtotalAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal FreightAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public DateTime? ExpectedDeliveryDate { get; set; }
        public int? LeadTimeDays { get; set; }
        public string? PaymentTermCode { get; set; }
        public string? PaymentTermText { get; set; }
        public string? DeliveryTermCode { get; set; }
        public string? DeliveryTermText { get; set; }
        public string? WarrantyTermCode { get; set; }
        public string? WarrantyText { get; set; }
        public string? VendorRemark { get; set; }
        public string? InternalRemark { get; set; }
        public bool IsActive { get; set; } = true;
        public string CreatedById { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? SubmittedById { get; set; }
        public DateTime? SubmittedAt { get; set; }
    }
}
