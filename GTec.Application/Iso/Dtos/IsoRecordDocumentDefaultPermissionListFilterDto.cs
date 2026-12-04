namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordDocumentDefaultPermissionListFilterDto
    {
        public string? Keyword { get; set; }
        public int? CategoryId { get; set; }
        public int? SourceDocumentId { get; set; }
        public string? PermissionTargetType { get; set; }
        public bool? IsActive { get; set; }
        public string? SortField { get; set; } = "Priority";
        public string? SortDirection { get; set; } = "asc";
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 10;
    }
}
