namespace GTec.Application.Iso.Dtos
{
    public class IsoDocumentVersionListItemDto
    {
        public int Id { get; set; }
        public int DocumentId { get; set; }
        public string DocumentCode { get; set; } = string.Empty;
        public string DocumentName { get; set; } = string.Empty;
        public string VersionNo { get; set; } = string.Empty;
        public DateTime PublishDate { get; set; }
        public DateTime? EffectiveDate { get; set; }
        public DateTime? RevisionDate { get; set; }
        public string? ChangeSummary { get; set; }
        public string OriginalFileName { get; set; } = string.Empty;
        public string? DisplayFileName { get; set; }
        public int? FileMasterId { get; set; }
        public string Status { get; set; } = string.Empty;
        public bool IsCurrent { get; set; }
        public string? PreparedByEmployeeName { get; set; }
        public string? ReviewedByEmployeeName { get; set; }
        public string? ApprovedByEmployeeName { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public string? PublishedByEmployeeName { get; set; }
        public DateTime? PublishedAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
