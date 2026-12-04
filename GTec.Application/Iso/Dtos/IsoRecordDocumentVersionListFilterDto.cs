namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordDocumentVersionListFilterDto
    {
        public int RecordDocumentId { get; set; }
        public string? Keyword { get; set; }
        public string? Status { get; set; }
        public bool? IsCurrent { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 10;
        public string? SortField { get; set; } = "VersionNo";
        public string? SortDirection { get; set; } = "desc";
    }
}
