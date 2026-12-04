using System.ComponentModel.DataAnnotations;
using GTec.Application.Storage.Dtos;

namespace GTec.Application.Documents.Dtos
{
    public class InternalDocumentVersionListFilterDto
    {
        public int? DocumentId { get; set; }
        public string? Keyword { get; set; }
        public string? Status { get; set; }
        public bool? IsCurrent { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public string? SortField { get; set; }
        public string? SortDirection { get; set; }
    }
    public class InternalDocumentVersionListItemDto
    {
        public int? ApplicableParentVersionId { get; set; }
        public string? ApplicableParentVersionNo { get; set; }
        public int Id { get; set; }
        public int DocumentId { get; set; }
        public string DocumentName { get; set; } = string.Empty;
        public string VersionNo { get; set; } = string.Empty;
        public DateTime PublishDate { get; set; }
        public DateTime? EffectiveDate { get; set; }
        public DateTime? RevisionDate { get; set; }
        public string? ChangeSummary { get; set; }
        public string OriginalFileName { get; set; } = string.Empty;
        public string? DisplayFileName { get; set; }
        public int? FileMasterId { get; set; }
        public string? ObjectName { get; set; }
        public string Status { get; set; } = string.Empty;
        public bool IsCurrent { get; set; }
        public DateTime CreatedAt { get; set; }
    }
    public class InternalDocumentVersionDto : InternalDocumentVersionListItemDto
    {
        public string? Remark { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
    public class InternalDocumentVersionEditDto
    {
        public int? ApplicableParentVersionId { get; set; }
        public int? Id { get; set; }
        [Required]
        public int DocumentId { get; set; }
        [Required(ErrorMessage = "請輸入版本號")]
        [StringLength(50)]
        public string VersionNo { get; set; } = "1.0";
        [Required(ErrorMessage = "請選擇發布日期")]
        public DateTime PublishDate { get; set; } = DateTime.Today;
        public DateTime? EffectiveDate { get; set; }
        public DateTime? RevisionDate { get; set; }
        [StringLength(4000)]
        public string? ChangeSummary { get; set; }
        [StringLength(255)]
        public string? DisplayFileName { get; set; }
        public string Status { get; set; } = "Draft";
        public bool IsCurrent { get; set; }
        [StringLength(2000)]
        public string? Remark { get; set; }
    }
    public class InternalDocumentVersionUploadDto : InternalDocumentVersionEditDto
    {
        public Stream FileContent { get; set; } = Stream.Null;
        public string OriginalFileName { get; set; } = string.Empty;
        public string? ContentType { get; set; }
        public long FileSizeBytes { get; set; }
    }
    public class InternalDocumentDownloadFileDto
    {
        public int DocumentId { get; set; }
        public int VersionId { get; set; }
        public int FileMasterId { get; set; }
        public string ObjectName { get; set; } = string.Empty;
        public string DownloadFileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = "application/octet-stream";
        public bool IsDownloadable { get; set; }
    }
}
