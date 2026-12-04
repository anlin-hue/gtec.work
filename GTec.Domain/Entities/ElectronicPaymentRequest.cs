using System;
using System.Collections.Generic;

namespace GTec.Domain.Entities
{
    public class ElectronicPaymentRequest
    {
        public int Id { get; set; }
        public string RequestNo { get; set; } = null!;
        public string RequestType { get; set; } = "GENERAL";
        public string? DepartmentProjectCode { get; set; }
        public int? VendorId { get; set; }
        public string PaymentTarget { get; set; } = null!;
        public DateTime RequestDate { get; set; }
        public string CurrencyCode { get; set; } = "TWD";
        public decimal Amount { get; set; }
        public string Status { get; set; } = "DRAFT";
        public string? Remark { get; set; }
        public string? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? PaidAt { get; set; }
        public ICollection<ElectronicPaymentRequestItem> Items { get; set; } = new List<ElectronicPaymentRequestItem>();
    }
}
