namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordDocumentPermissionListFilterDto
    {
        public int RecordDocumentId { get; set; }
        public string? Keyword { get; set; }
        public string? PermissionTargetType { get; set; }
        public bool? IsActive { get; set; }
        public string? SortField { get; set; } = "PermissionTargetType";
        public string? SortDirection { get; set; } = "asc";
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 10;
    }
}
