namespace GTec.Domain.Entities
{
    public class ProcurementRecommendationItem
    {
        public int Id { get; set; }
        public int ProcurementRecommendationId { get; set; }
        public int ProcurementInquiryItemId { get; set; }
        public int ProcurementInquiryVendorId { get; set; }
        public int ProcurementVendorQuotationId { get; set; }
        public int ProcurementVendorQuotationItemId { get; set; }
        public string VendorCodeSnapshot { get; set; } = string.Empty;
        public string VendorNameSnapshot { get; set; } = string.Empty;
        public string DescriptionSnapshot { get; set; } = string.Empty;
        public string? SpecSnapshot { get; set; }
        public decimal Quantity { get; set; }
        public string? UnitSnapshot { get; set; }
        public decimal RecommendedUnitPrice { get; set; }
        public decimal RecommendedAmount { get; set; }
        public string? ItemReason { get; set; }
    }
}
