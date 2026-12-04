namespace GTec.Application.Iso.Dtos
{
    public class IsoDocumentDto
    {
        public int Id { get; set; }
        public string DocumentCode { get; set; } = string.Empty;
        public string DocumentName { get; set; } = string.Empty;
        public string? DocumentNameEn { get; set; }
        public string DocumentType { get; set; } = string.Empty;
        public bool IsForm { get; set; }
        public int CategoryId { get; set; }
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public int DocumentLevel { get; set; }
        public string? ProcessCode { get; set; }
        public string? FormNo { get; set; }
        public int? ParentDocumentId { get; set; }
        public string? ParentDocumentCode { get; set; }
        public string? ParentDocumentName { get; set; }
        public int? OwnerDepartmentId { get; set; }
        public string? OwnerDepartmentCode { get; set; }
        public string? OwnerDepartmentName { get; set; }
        public int? OwnerEmployeeId { get; set; }
        public string? OwnerEmployeeName { get; set; }
        public int? CurrentVersionId { get; set; }
        public int? CurrentFileMasterId { get; set; }
        public string? CurrentFileName { get; set; }
        public string? CurrentFileExtension { get; set; }
        public string? CurrentVersionNo { get; set; }
        public DateTime? CurrentPublishDate { get; set; }
        public DateTime? CurrentEffectiveDate { get; set; }
        public string Status { get; set; } = string.Empty;
        public bool IsDownloadable { get; set; }
        public bool IsControlled { get; set; }
        public bool NeedReview { get; set; }
        public int? ReviewCycleMonths { get; set; }
        public DateTime? LastReviewDate { get; set; }
        public DateTime? NextReviewDate { get; set; }
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }
        public int VersionCount { get; set; }
        public IReadOnlyList<IsoDocumentListItemDto> RelatedForms { get; set; } = Array.Empty<IsoDocumentListItemDto>();
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
