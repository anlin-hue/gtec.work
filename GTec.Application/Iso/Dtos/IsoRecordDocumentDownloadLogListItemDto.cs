namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordDocumentDownloadLogListItemDto
    {
        public int Id { get; set; }
        public int RecordDocumentId { get; set; }
        public int? RecordDocumentVersionId { get; set; }
        public int? FileMasterId { get; set; }
        public string RecordNo { get; set; } = string.Empty;
        public string RecordTitle { get; set; } = string.Empty;
        public string? VersionNo { get; set; }
        public string? DownloadedById { get; set; }
        public string? DownloadedByName { get; set; }
        public DateTime DownloadedAt { get; set; }
        public string? DownloadFileName { get; set; }
        public string? IpAddress { get; set; }
        public string? UserAgent { get; set; }
        public string? Remark { get; set; }
    }
}
