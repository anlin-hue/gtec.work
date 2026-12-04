namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordDashboardDto
    {
        public IsoRecordDashboardSummaryDto Summary { get; set; } = new();
        public IReadOnlyList<IsoRecordDashboardDepartmentStatDto> DepartmentStats { get; set; } = Array.Empty<IsoRecordDashboardDepartmentStatDto>();
        public IReadOnlyList<IsoRecordDashboardSourceFormStatDto> SourceFormStats { get; set; } = Array.Empty<IsoRecordDashboardSourceFormStatDto>();
        public IReadOnlyList<IsoRecordDashboardRecentRecordDto> RecentRecords { get; set; } = Array.Empty<IsoRecordDashboardRecentRecordDto>();
        public IReadOnlyList<IsoRecordDashboardRetentionDto> RetentionAlerts { get; set; } = Array.Empty<IsoRecordDashboardRetentionDto>();
        public IReadOnlyList<IsoRecordDashboardDownloadDto> RecentDownloads { get; set; } = Array.Empty<IsoRecordDashboardDownloadDto>();
    }

    public class IsoRecordDashboardSummaryDto
    {
        public int TotalRecords { get; set; }
        public int ActiveRecords { get; set; }
        public int ArchivedRecords { get; set; }
        public int DraftRecords { get; set; }
        public int VoidedRecords { get; set; }
        public int ConfidentialRecords { get; set; }
        public int CurrentVersionCount { get; set; }
        public int TotalVersionCount { get; set; }
        public int ThisMonthArchivedCount { get; set; }
        public int RetentionDueSoonCount { get; set; }
        public int RetentionExpiredCount { get; set; }
        public int DownloadCount { get; set; }
        public int ThisMonthDownloadCount { get; set; }
    }

    public class IsoRecordDashboardDepartmentStatDto
    {
        public int DepartmentId { get; set; }
        public string DepartmentCode { get; set; } = string.Empty;
        public string DepartmentName { get; set; } = string.Empty;
        public int RecordCount { get; set; }
        public int ConfidentialCount { get; set; }
        public int DueSoonCount { get; set; }
    }

    public class IsoRecordDashboardSourceFormStatDto
    {
        public int SourceDocumentId { get; set; }
        public string FormCode { get; set; } = string.Empty;
        public string FormName { get; set; } = string.Empty;
        public int RecordCount { get; set; }
        public int DownloadCount { get; set; }
    }

    public class IsoRecordDashboardRecentRecordDto
    {
        public int Id { get; set; }
        public string RecordNo { get; set; } = string.Empty;
        public string RecordTitle { get; set; } = string.Empty;
        public string FormCode { get; set; } = string.Empty;
        public string FormName { get; set; } = string.Empty;
        public string? CurrentVersionNo { get; set; }
        public string? OwnerDepartmentName { get; set; }
        public string? ProjectNo { get; set; }
        public string? ProjectName { get; set; }
        public DateTime RecordDate { get; set; }
        public DateTime CreatedAt { get; set; }
        public string Status { get; set; } = string.Empty;
        public bool IsConfidential { get; set; }
        public string AccessLevel { get; set; } = string.Empty;
    }

    public class IsoRecordDashboardRetentionDto
    {
        public int Id { get; set; }
        public string RecordNo { get; set; } = string.Empty;
        public string RecordTitle { get; set; } = string.Empty;
        public string FormCode { get; set; } = string.Empty;
        public string FormName { get; set; } = string.Empty;
        public string? OwnerDepartmentName { get; set; }
        public DateTime? RetentionUntil { get; set; }
        public int? RetentionYears { get; set; }
        public bool IsExpired { get; set; }
    }

    public class IsoRecordDashboardDownloadDto
    {
        public int Id { get; set; }
        public int RecordDocumentId { get; set; }
        public string RecordNo { get; set; } = string.Empty;
        public string RecordTitle { get; set; } = string.Empty;
        public string? VersionNo { get; set; }
        public string? DownloadFileName { get; set; }
        public string? DownloadedById { get; set; }
        public string? DownloadedByName { get; set; }
        public DateTime DownloadedAt { get; set; }
    }
}
