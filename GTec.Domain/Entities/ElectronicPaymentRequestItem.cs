namespace GTec.Domain.Entities
{
    public class ElectronicPaymentRequestItem
    {
        public int Id { get; set; }
        public int PaymentRequestId { get; set; }
        public int LineNo { get; set; }
        public string Description { get; set; } = null!;
        public string? Spec { get; set; }
        public string? Unit { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal Amount { get; set; }
        public string? Remark { get; set; }
        public ElectronicPaymentRequest PaymentRequest { get; set; } = null!;
    }
}
