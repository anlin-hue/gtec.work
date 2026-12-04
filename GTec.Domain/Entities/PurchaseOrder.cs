using System;

namespace GTec.Domain.Entities
{
    public class PurchaseOrder
    {
        public int Id { get; set; }

        public string PONo { get; set; } = null!;

        public int? ProjectId { get; set; }

        public int? PurchaseRequestId { get; set; }

        public int? ProcurementCaseId { get; set; }

        public int? ProcurementRecommendationId { get; set; }

        public int VendorId { get; set; }

        public string? VendorCodeSnapshot { get; set; }

        public string? VendorNameSnapshot { get; set; }

        public string? ContactPersonSnapshot { get; set; }

        public string? ContactPhoneSnapshot { get; set; }

        public string? ContactEmailSnapshot { get; set; }

        public DateTime OrderDate { get; set; }

        public DateTime? ExpectedDate { get; set; }

        public string Status { get; set; } = null!;

        public string? CurrencyCode { get; set; }

        public decimal? TotalAmount { get; set; }

        public string? PaymentTerms { get; set; }

        public string? ShippingTerms { get; set; }

        public string? DeliveryPlace { get; set; }

        public string? Remark { get; set; }

        public DateTime? ApprovalSubmittedAt { get; set; }
        public string? ApprovalSubmittedById { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public string? ApprovedById { get; set; }

        public DateTime? OrderedAt { get; set; }
        public string? OrderedById { get; set; }
        public DateTime? PartialReceivedAt { get; set; }
        public string? ReceivedById { get; set; }
        public DateTime? ReceivedAt { get; set; }
        public DateTime? AcceptedAt { get; set; }
        public string? AcceptedById { get; set; }
        public DateTime? CompletedAt { get; set; }
        public string? CompletedById { get; set; }

        public bool IsActive { get; set; } = true;

        public string? CreatedById { get; set; }

        public DateTime CreatedAt { get; set; }

        public string? UpdatedById { get; set; }

        public DateTime? UpdatedAt { get; set; }
    }
}
