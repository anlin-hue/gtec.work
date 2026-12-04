using System;

namespace GTec.Domain.Entities
{
    public class ProcurementInquiryVendor
    {
        public int Id { get; set; }
        public int ProcurementInquiryId { get; set; }
        public int VendorId { get; set; }
        public string? VendorCodeSnapshot { get; set; }
        public string VendorNameSnapshot { get; set; } = string.Empty;
        public int? VendorContactId { get; set; }
        public string? ContactPersonSnapshot { get; set; }
        public string? ContactPhoneSnapshot { get; set; }
        public string? ContactEmailSnapshot { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
