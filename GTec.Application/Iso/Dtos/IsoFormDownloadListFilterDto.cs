namespace GTec.Application.Iso.Dtos
{
    public class IsoFormDownloadListFilterDto
    {
        public string? Keyword { get; set; }
        public int? CategoryId { get; set; }
        public string? FileExtension { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public string? SortField { get; set; }
        public string? SortDirection { get; set; }
    }
}
