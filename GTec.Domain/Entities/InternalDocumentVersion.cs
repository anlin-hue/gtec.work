using System;

namespace GTec.Domain.Entities
{
    public class InternalDocumentVersion
    {
        public int Id { get; set; }
        public int DocumentId { get; set; }
        public int? ApplicableParentVersionId { get; set; }
        public InternalDocumentVersion? ApplicableParentVersion { get; set; }
        public string VersionNo { get; set; } = string.Empty;
        public DateTime PublishDate { get; set; }
        public DateTime? EffectiveDate { get; set; }
        public DateTime? RevisionDate { get; set; }
        public string? ChangeSummary { get; set; }
        public string OriginalFileName { get; set; } = string.Empty;
        public string? DisplayFileName { get; set; }
        public int? FileMasterId { get; set; }
        public string Status { get; set; } = "Draft";
        public bool IsCurrent { get; set; }
        public int? PublishedByEmployeeId { get; set; }
        public DateTime? PublishedAt { get; set; }
        public string? Remark { get; set; }
        public string? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }
        public InternalDocumentMaster Document { get; set; } = null!;
        public FileMaster? FileMaster { get; set; }
        public Employee? PublishedByEmployee { get; set; }
    }
}
