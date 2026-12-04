namespace GTec.Application.Iso.Dtos
{
    public class IsoFormDownloadListItemDto
    {
        public int DocumentId { get; set; }
        public int? DocumentVersionId { get; set; }
        public string DocumentCode { get; set; } = string.Empty;
        public string DocumentName { get; set; } = string.Empty;
        public string? DocumentNameEn { get; set; }
        public string? CategoryCode { get; set; }
        public string? CategoryName { get; set; }
        public string? VersionNo { get; set; }
        public DateTime? PublishDate { get; set; }
        public DateTime? EffectiveDate { get; set; }
        public string? OriginalFileName { get; set; }
        public string? DisplayFileName { get; set; }
        public int? FileMasterId { get; set; }
        public string? FileExtension { get; set; }
        public long? FileSizeBytes { get; set; }
        public int DownloadCount { get; set; }
        public string Status { get; set; } = string.Empty;
        public bool HasFile => FileMasterId.HasValue;
        public bool CanDownload { get; set; }
    }
}
