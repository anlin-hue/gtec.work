using System;
namespace GTec.Domain.Entities
{
    public class InternalDocumentPermission
    {
        public int Id { get; set; }
        public int DocumentId { get; set; }
        public string SubjectType { get; set; } = "Department";
        public string SubjectId { get; set; } = string.Empty;
        public bool CanView { get; set; } = true;
        public bool CanDownload { get; set; } = true;
        public bool IsActive { get; set; } = true;
        public string? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }
        public InternalDocumentMaster Document { get; set; } = null!;
    }
}
