using System;

namespace GTec.Domain.Entities
{
    public class ProcurementCase
    {
        public int Id { get; set; }
        public string ProcurementNo { get; set; } = null!;
        public int PurchaseRequestId { get; set; }
        public string Status { get; set; } = "PROCUREMENT_OPEN";
        public string? BuyerUserId { get; set; }
        public DateTime StartedAt { get; set; }
        public string StartedByUserId { get; set; } = null!;
        public string? ResultType { get; set; }
        public int? ProjectContractId { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
