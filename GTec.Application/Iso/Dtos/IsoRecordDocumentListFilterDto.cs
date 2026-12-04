namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordDocumentListFilterDto
    {
        public string? Keyword { get; set; }
        public int? SourceDocumentId { get; set; }
        public int? OwnerDepartmentId { get; set; }
        public int? ProjectId { get; set; }
        public int? EmployeeId { get; set; }
        public string? ReferenceType { get; set; }
        public string? AccessLevel { get; set; }
        public string? Status { get; set; }
        public bool? IsConfidential { get; set; }
        public bool? IsActive { get; set; }
        public DateTime? RecordDateFrom { get; set; }
        public DateTime? RecordDateTo { get; set; }
        public DateTime? RetentionUntilFrom { get; set; }
        public DateTime? RetentionUntilTo { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public string? SortField { get; set; }
        public string? SortDirection { get; set; }
    }
}
