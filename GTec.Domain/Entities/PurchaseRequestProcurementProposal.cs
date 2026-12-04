using System;
namespace GTec.Domain.Entities
{
    public class PurchaseRequestProcurementProposal
    {
        public int Id { get; set; }
        public int PurchaseRequestId { get; set; }
        public string? ProposalText { get; set; }
        public DateTime? ExpectedDeliveryDate { get; set; }
        public string? PaymentTermText { get; set; }
        public string? PreparedByUserId { get; set; }
        public DateTime? PreparedAt { get; set; }
        public string? Remark { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
