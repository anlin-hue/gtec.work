using System;
namespace GTec.Domain.Entities
{
    public class PurchaseRequestSuggestedVendor
    {
        public int Id { get; set; }
        public int PurchaseRequestId { get; set; }
        public int? PurchaseRequestItemId { get; set; }
        public int? VendorId { get; set; }
        public string VendorNameSnapshot { get; set; } = string.Empty;
        public string? VendorShortNameSnapshot { get; set; }
        public string? ContactPerson { get; set; }
        public string? ContactPhone { get; set; }
        public decimal? Quantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal? Amount { get; set; }
        public string? Remark { get; set; }
        public bool IsPreferred { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
