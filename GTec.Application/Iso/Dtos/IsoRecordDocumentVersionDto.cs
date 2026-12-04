namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordDocumentVersionDto
    {
        public int Id { get; set; }
        public int RecordDocumentId { get; set; }
        public string RecordNo { get; set; } = string.Empty;
        public string RecordTitle { get; set; } = string.Empty;
        public string FormCode { get; set; } = string.Empty;
        public string FormName { get; set; } = string.Empty;
        public string VersionNo { get; set; } = string.Empty;
        public int? FileMasterId { get; set; }
        public string? OriginalFileName { get; set; }
        public string? DisplayFileName { get; set; }
        public string? ChangeReason { get; set; }
        public string? ChangeSummary { get; set; }
        public bool IsCurrent { get; set; }
        public string Status { get; set; } = string.Empty;
        public int? ArchivedByEmployeeId { get; set; }
        public DateTime? ArchivedAt { get; set; }
        public int? ApprovedByEmployeeId { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public string? Remark { get; set; }
        public int DownloadCount { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
