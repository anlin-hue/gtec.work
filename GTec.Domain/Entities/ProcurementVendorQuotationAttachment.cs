using System;

namespace GTec.Domain.Entities
{
    public class ProcurementVendorQuotationAttachment
    {
        public int Id { get; set; }
        public int ProcurementVendorQuotationId { get; set; }
        public int FileMasterId { get; set; }
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public string CreatedById { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public string? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }
    }
}
