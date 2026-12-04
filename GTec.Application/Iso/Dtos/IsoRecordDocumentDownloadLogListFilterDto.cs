namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordDocumentDownloadLogListFilterDto
    {
        public string? Keyword { get; set; }
        public int? RecordDocumentId { get; set; }
        public int? RecordDocumentVersionId { get; set; }
        public string? DownloadedById { get; set; }
        public DateTime? DownloadedAtFrom { get; set; }
        public DateTime? DownloadedAtTo { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 10;
        public string? SortField { get; set; } = "DownloadedAt";
        public string? SortDirection { get; set; } = "desc";
    }
}
