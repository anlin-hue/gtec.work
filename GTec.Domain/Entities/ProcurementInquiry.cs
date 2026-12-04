using System;

namespace GTec.Domain.Entities
{
    public class ProcurementInquiry
    {
        public int Id { get; set; }
        public int ProcurementCaseId { get; set; }
        public string InquiryNo { get; set; } = string.Empty;
        public int RoundNo { get; set; }
        public string Status { get; set; } = "DRAFT";
        public DateTime InquiryDate { get; set; }
        public DateTime? QuoteDueDate { get; set; }
        public string CurrencyCode { get; set; } = "TWD";
        public string TaxModeCode { get; set; } = "EXCLUSIVE";
        public string? Subject { get; set; }
        public string? ContactUserId { get; set; }
        public string? Description { get; set; }
        public string? Remark { get; set; }
        public bool IsActive { get; set; } = true;
        public string CreatedById { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
