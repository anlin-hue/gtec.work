namespace GTec.Application.Iso.Dtos
{
    public class IsoDocumentListFilterDto
    {
        public string? Keyword { get; set; }
        public string? DocumentType { get; set; }
        public int? CategoryId { get; set; }
        public int? DocumentLevel { get; set; }
        public string? Status { get; set; }
        public bool? IsActive { get; set; }
        public bool? IsDownloadable { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public string? SortField { get; set; }
        public string? SortDirection { get; set; }
    }
}
