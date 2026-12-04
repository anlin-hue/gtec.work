namespace GTec.Domain.Entities
{
    public class ProjectContractValuationAttachment
    {
        public long Id { get; set; }
        public int ProjectContractValuationId { get; set; }
        public int FileMasterId { get; set; }
        public string AttachmentTypeCode { get; set; } = "OTHER";
        public string? Title { get; set; }
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public string? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }
    }
}
