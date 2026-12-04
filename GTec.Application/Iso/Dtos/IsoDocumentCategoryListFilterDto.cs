namespace GTec.Application.Iso.Dtos
{
    public class IsoDocumentCategoryListFilterDto
    {
        public string? Keyword { get; set; }
        public int? ParentCategoryId { get; set; }
        public int? CategoryLevel { get; set; }
        public bool? IsActive { get; set; }
        public string? SortField { get; set; }
        public string? SortDirection { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}
