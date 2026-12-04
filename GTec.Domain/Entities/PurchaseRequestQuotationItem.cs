namespace GTec.Domain.Entities
{
    public class PurchaseRequestQuotationItem
    {
        public int Id { get; set; }
        public int PurchaseRequestQuotationId { get; set; }
        public int PurchaseRequestItemId { get; set; }
        public decimal Quantity { get; set; }
        public decimal? QuotedUnitPrice { get; set; }
        public decimal? QuotedAmount { get; set; }
        public decimal? NegotiatedUnitPrice { get; set; }
        public decimal? NegotiatedAmount { get; set; }
        public string? Remark { get; set; }
    }
}
