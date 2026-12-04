namespace GTec.Domain.Entities
{
    public class Project
    {
        public int Id { get; set; }
        public string ProjectNo { get; set; } = null!;
        public string ProjectNameCN { get; set; } = null!;
        public string? ProjectNameEN { get; set; }
        public string? ProjectDescription { get; set; }
        public int? CoverProjectPhotoId { get; set; }
        public ProjectPhoto? CoverProjectPhoto { get; set; }
        public string ProjectStageCode { get; set; } = "EXECUTING";
        public string? BidNo { get; set; }
        public string? BidName { get; set; }
        public string? TenderAgency { get; set; }
        public DateTime? BidDate { get; set; }
        public DateTime? BidDueDate { get; set; }
        public DateTime? BidOpeningDate { get; set; }
        public decimal? BidAmount { get; set; }
        public string? BidResultCode { get; set; }
        public string? LostReason { get; set; }
        public string QuotationAuthorizationStatusCode { get; set; } = "DRAFT";
        public int? SelectedQuotationAuthorizationFormId { get; set; }
        public long? OwnerID { get; set; }
        public long? OrdererID { get; set; }
        public long? ProjectManagerID { get; set; }
        public long? SiteManagerID { get; set; }
        public long? ProjectAssistantID { get; set; }
        public long? ProjectEngineerID { get; set; }
        public string? DepartmentID { get; set; }
        public int? ProjectTypeID { get; set; }
        public int? ProjectStatusID { get; set; }
        public int? RecognitionMethodID { get; set; }
        public string? Capacity { get; set; }
        public string? CapacityUnit { get; set; }
        public string? City { get; set; }
        public string? District { get; set; }
        public string? Country { get; set; }
        public string? Address { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public DateTime? ContractStartDate { get; set; }
        public DateTime? ContractEndDate { get; set; }
        public DateTime? WarrantyStartDate { get; set; }
        public DateTime? WarrantyEndDate { get; set; }
        public DateTime? AwardDate { get; set; }
        public DateTime? KickoffDate { get; set; }
        public DateTime? ActualCompletionDate { get; set; }
        public DateTime? AcceptanceDate { get; set; }
        public DateTime? CloseDate { get; set; }
        public DateTime? LatestRevisionDate { get; set; }
        public int? DurationDays { get; set; }
        [System.Obsolete("Legacy manual amount field. Use ProjectAmountSummaryService.BudgetAmount for current budget statistics.")]
        public decimal? BudgetAmount { get; set; }

        [System.Obsolete("Legacy manual amount field. Use ProjectAmountSummaryService.RevenueOriginalContractAmount for current contract statistics.")]
        public decimal? ContractAmountOrig { get; set; }

        [System.Obsolete("Legacy manual amount field. Use ProjectAmountSummaryService.RevenueContractAmount for current contract statistics.")]
        public decimal? ContractAmountLocal { get; set; }
        public int? OriginalCurrencyID { get; set; }
        public decimal ExchangeRate { get; set; } = 1.0m;
        [System.Obsolete("Legacy manual margin field. Use ProjectAmountSummaryService.BudgetGrossMarginRate for current margin statistics.")]
        public decimal? GrossMarginRate { get; set; }
        public decimal? ProgressPercent { get; set; }
        public string? ProjectItemSummary { get; set; }
        public string? IssueSummary { get; set; }
        public bool HasTempPower { get; set; }
        public bool HasTempWater { get; set; }
        public bool HasInsurance { get; set; }
        public bool HasConstPermit { get; set; }
        public string Year { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public long? CreatedBy { get; set; }
        public DateTime CreatedDate { get; set; }
        public long? LastModifiedBy { get; set; }
        public DateTime? LastModifiedDate { get; set; }
    }
}
