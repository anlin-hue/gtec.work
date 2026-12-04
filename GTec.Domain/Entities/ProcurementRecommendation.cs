using System;

namespace GTec.Domain.Entities
{
    public class ProcurementRecommendation
    {
        public int Id { get; set; }
        public int ProcurementCaseId { get; set; }
        public int ProcurementInquiryId { get; set; }
        public string Status { get; set; } = "DRAFT";
        public string? SelectionReason { get; set; }
        public string? ProcurementComment { get; set; }
        public decimal RecommendedSubtotalAmount { get; set; }
        public string CurrencyCode { get; set; } = "TWD";
        public bool IsActive { get; set; } = true;
        public string? PaperSubmittedById { get; set; }
        public DateTime? PaperSubmittedAt { get; set; }
        public string? ApprovedById { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public string? ReturnedById { get; set; }
        public DateTime? ReturnedAt { get; set; }
        public string? ReturnReason { get; set; }
        public string CreatedById { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
