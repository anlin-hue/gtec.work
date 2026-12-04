using System;

namespace GTec.Domain.Entities
{
    public class ProcurementInquiryItem
    {
        public int Id { get; set; }
        public int ProcurementInquiryId { get; set; }
        public int PurchaseRequestItemId { get; set; }
        public int LineNo { get; set; }
        public string DescriptionSnapshot { get; set; } = string.Empty;
        public string? SpecSnapshot { get; set; }
        public decimal Quantity { get; set; }
        public string? UnitSnapshot { get; set; }
        public DateTime? RequiredDate { get; set; }
        public string? DeliveryLocationSnapshot { get; set; }
        public string? Remark { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
