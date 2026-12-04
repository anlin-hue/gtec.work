using System;
using System.Collections.Generic;

namespace GTec.Domain.Entities
{
    public class InternalDocumentMaster
    {
        public int Id { get; set; }
        public string? DocumentCode { get; set; }
        public string DocumentName { get; set; } = string.Empty;
        public string? DocumentNameEn { get; set; }
        public string? SupportTypeCode { get; set; }
        public string DocumentType { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public int? OwnerDepartmentId { get; set; }
        public int? OwnerEmployeeId { get; set; }
        public int? ParentIsoDocumentId { get; set; }
        public int? ParentInternalDocumentId { get; set; }
        public int? CurrentVersionId { get; set; }
        public string? CurrentVersionNo { get; set; }
        public DateTime? CurrentPublishDate { get; set; }
        public DateTime? CurrentEffectiveDate { get; set; }
        public string Status { get; set; } = "Draft";
        public string AccessScope { get; set; } = "INTERNAL";
        public bool IsDownloadable { get; set; } = true;
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public string? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }
        public InternalDocumentCategory Category { get; set; } = null!;
        public Department? OwnerDepartment { get; set; }
        public Employee? OwnerEmployee { get; set; }
        public IsoDocumentMaster? ParentIsoDocument { get; set; }
        public InternalDocumentMaster? ParentInternalDocument { get; set; }
        public ICollection<InternalDocumentMaster> RelatedForms { get; set; } = new List<InternalDocumentMaster>();
        public InternalDocumentVersion? CurrentVersion { get; set; }
        public ICollection<InternalDocumentVersion> Versions { get; set; } = new List<InternalDocumentVersion>();
        public ICollection<InternalDocumentPermission> Permissions { get; set; } = new List<InternalDocumentPermission>();
    }
}
