using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Documents.Dtos
{
    public class InternalDocumentListFilterDto
    {
        public int? ParentInternalDocumentId { get; set; }
        public string? SupportTypeCode { get; set; }
        public string? Keyword { get; set; }
        public DateTime? DateFrom { get; set; }
        public DateTime? DateTo { get; set; }
        public string? DocumentType { get; set; }
        public int? RootCategoryId { get; set; }
        public int? CategoryId { get; set; }
        public string? Status { get; set; }
        public string? AccessScope { get; set; }
        public bool? IsActive { get; set; }
        public bool? IsDownloadable { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public string? SortField { get; set; }
        public string? SortDirection { get; set; }
    }
    public class InternalDocumentListItemDto
    {
        public IReadOnlyList<InternalDocumentListItemDto> SopSupports { get; set; } = Array.Empty<InternalDocumentListItemDto>();
        public bool SupportCanDownload { get; set; }
        public string? SupportTypeCode { get; set; }
        public string? SupportTypeName { get; set; }
        public int? ApplicableParentVersionId { get; set; }
        public string? ApplicableParentVersionNo { get; set; }
        public string? ParentCurrentVersionNo { get; set; }
        public string? ParentLifecycle { get; set; }
        public bool ParentCanView { get; set; }
        public bool NeedsParentVersionReview { get; set; }
        public int Id { get; set; }
        public string? DocumentCode { get; set; }
        public string DocumentName { get; set; } = string.Empty;
        public string DocumentType { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string? CurrentVersionNo { get; set; }
        public DateTime? CurrentPublishDate { get; set; }
        public DateTime? CurrentEffectiveDate { get; set; }
        public string? OwnerDepartmentName { get; set; }
        public int? ParentIsoDocumentId { get; set; }
        public string? ParentIsoDocumentCode { get; set; }
        public string? ParentIsoDocumentName { get; set; }
        public int? ParentInternalDocumentId { get; set; }
        public string? ParentInternalDocumentCode { get; set; }
        public string? ParentInternalDocumentName { get; set; }
        public IReadOnlyList<InternalDocumentListItemDto> RelatedForms { get; set; } = Array.Empty<InternalDocumentListItemDto>();
        public string Status { get; set; } = string.Empty;
        public string AccessScope { get; set; } = string.Empty;
        public bool IsDownloadable { get; set; }
        public bool IsActive { get; set; }
        public int SortOrder { get; set; }
        public int VersionCount { get; set; }
        public int? CurrentFileMasterId { get; set; }
        public string? CurrentFileExtension { get; set; }
        public string? CurrentFileName { get; set; }
    }
    public class InternalDocumentDto : InternalDocumentListItemDto
    {
        public string? DocumentNameEn { get; set; }
        public int? OwnerDepartmentId { get; set; }
        public int? OwnerEmployeeId { get; set; }
        public string? OwnerEmployeeName { get; set; }
        public int? CurrentVersionId { get; set; }
        public string? Description { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
    public class InternalDocumentEditDto
    {
        public bool UpdateCurrentApplicableVersion { get; set; }
        public string? SupportTypeCode { get; set; }
        public int? NewApplicableParentVersionId { get; set; }
        public int? Id { get; set; }
        [StringLength(80)]
        public string? DocumentCode { get; set; }
        [Required(ErrorMessage = "請輸入文件名稱")]
        [StringLength(200)]
        public string DocumentName { get; set; } = string.Empty;
        [StringLength(200)]
        public string? DocumentNameEn { get; set; }
        [Required]
        public string DocumentType { get; set; } = "REGULATION";
        public int? RootCategoryId { get; set; }
        [Required(ErrorMessage = "請選擇文件分類")]
        public int? CategoryId { get; set; }
        public int? OwnerDepartmentId { get; set; }
        public int? OwnerEmployeeId { get; set; }
        [Display(Name = "上層辦法／文件")]
        public int? ParentIsoDocumentId { get; set; }
        [Display(Name = "上層公司文件")]
        public int? ParentInternalDocumentId { get; set; }
        public string Status { get; set; } = "Draft";
        public string AccessScope { get; set; } = "INTERNAL";
        public bool IsDownloadable { get; set; } = true;

        [Display(Name = "版本號")]
        [StringLength(50)]
        public string? NewVersionNo { get; set; } = "1.0";

        [Display(Name = "發布日期")]
        [DataType(DataType.Date)]
        public DateTime? NewVersionPublishDate { get; set; } = DateTime.Today;

        [Display(Name = "版本說明")]
        [StringLength(4000)]
        public string? NewVersionChangeSummary { get; set; }

        [StringLength(4000)]
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
    }
    public class InternalDocumentOptionDto
    {
        public string? Status { get; set; }
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string DisplayName => string.IsNullOrWhiteSpace(Code) ? Name : $"{Code} {Name}";
    }
}
