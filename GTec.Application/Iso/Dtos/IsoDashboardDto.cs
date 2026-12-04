namespace GTec.Application.Iso.Dtos
{
    public class IsoDashboardDto
    {
        public IsoDashboardSummaryDto Summary { get; set; } = new();
        public IReadOnlyList<IsoDashboardCategoryStatDto> CategoryStats { get; set; } = Array.Empty<IsoDashboardCategoryStatDto>();
        public IReadOnlyList<IsoDashboardRecentDocumentDto> RecentDocuments { get; set; } = Array.Empty<IsoDashboardRecentDocumentDto>();
        public IReadOnlyList<IsoDashboardReviewDocumentDto> UpcomingReviews { get; set; } = Array.Empty<IsoDashboardReviewDocumentDto>();
    }

    public class IsoDashboardSummaryDto
    {
        public int TotalDocuments { get; set; }
        public int StandardDocumentCount { get; set; }
        public int FormCount { get; set; }
        public int PublishedCount { get; set; }
        public int DraftCount { get; set; }
        public int ReviewingCount { get; set; }
        public int DisabledCount { get; set; }
        public int ObsoleteCount { get; set; }
        public int NeedReviewCount { get; set; }
        public int ReviewDueSoonCount { get; set; }
        public int ReviewOverdueCount { get; set; }
        public int DownloadableCount { get; set; }
        public int VersionCount { get; set; }
    }

    public class IsoDashboardCategoryStatDto
    {
        public int CategoryId { get; set; }
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public int DocumentCount { get; set; }
        public int FormCount { get; set; }
        public int PublishedCount { get; set; }
    }

    public class IsoDashboardRecentDocumentDto
    {
        public int Id { get; set; }
        public string DocumentCode { get; set; } = string.Empty;
        public string DocumentName { get; set; } = string.Empty;
        public string DocumentType { get; set; } = string.Empty;
        public bool IsForm { get; set; }
        public string? CurrentVersionNo { get; set; }
        public DateTime? CurrentPublishDate { get; set; }
        public DateTime? CurrentEffectiveDate { get; set; }
        public string Status { get; set; } = string.Empty;
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
    }

    public class IsoDashboardReviewDocumentDto
    {
        public int Id { get; set; }
        public string DocumentCode { get; set; } = string.Empty;
        public string DocumentName { get; set; } = string.Empty;
        public bool IsForm { get; set; }
        public string? CurrentVersionNo { get; set; }
        public DateTime? NextReviewDate { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? OwnerDepartmentName { get; set; }
        public bool IsOverdue { get; set; }
    }
}
