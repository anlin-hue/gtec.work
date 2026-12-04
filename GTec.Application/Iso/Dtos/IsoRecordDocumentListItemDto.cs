namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordDocumentListItemDto
    {
        public int Id { get; set; }
        public string RecordNo { get; set; } = string.Empty;
        public string RecordTitle { get; set; } = string.Empty;
        public string FormCode { get; set; } = string.Empty;
        public string FormName { get; set; } = string.Empty;
        public string? SourceVersionNo { get; set; }
        public string OwnerDepartmentName { get; set; } = string.Empty;
        public string? ProjectNo { get; set; }
        public string? ProjectName { get; set; }
        public int? EmployeeId { get; set; }
        public string? EmployeeNo { get; set; }
        public string? EmployeeName { get; set; }
        public string ReferenceType { get; set; } = string.Empty;
        public string ReferenceNo { get; set; } = string.Empty;
        public DateTime RecordDate { get; set; }
        public int SequenceNo { get; set; }
        public string? CurrentVersionNo { get; set; }
        public int? CurrentFileMasterId { get; set; }
        public string? CurrentFileExtension { get; set; }
        public int VersionCount { get; set; }
        public int? RetentionYears { get; set; }
        public DateTime? RetentionUntil { get; set; }
        public string AccessLevel { get; set; } = string.Empty;
        public bool IsConfidential { get; set; }
        public string Status { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }
}
