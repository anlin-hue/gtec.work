using System;

namespace GTec.Domain.Entities
{
    public class ProcurementVendorQuotationItem
    {
        public int Id { get; set; }
        public int ProcurementVendorQuotationId { get; set; }
        public int ProcurementInquiryItemId { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal LineAmount { get; set; }
        public DateTime? ExpectedDeliveryDate { get; set; }
        public string? BrandModel { get; set; }
        public string? Remark { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
