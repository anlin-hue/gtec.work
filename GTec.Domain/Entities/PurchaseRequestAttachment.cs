using System;
namespace GTec.Domain.Entities
{
    public class PurchaseRequestAttachment
    {
        public int Id { get; set; }
        public int PurchaseRequestId { get; set; }
        public int? PurchaseRequestItemId { get; set; }
        public int FileMasterId { get; set; }
        public string AttachmentTypeCode { get; set; } = "OTHER";
        public string? Title { get; set; }
        public string? Description { get; set; }
        public string SourceSideCode { get; set; } = "REQUESTER";
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public string? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
