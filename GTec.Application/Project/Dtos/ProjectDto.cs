using System;

namespace GTec.Application.Project.Dtos
{
    public class ProjectDto
    {
        public int Id { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectNameCN { get; set; } = string.Empty;
        public string? ProjectNameEN { get; set; }
        public string? ProjectDescription { get; set; }
        public int? CoverProjectPhotoId { get; set; }
        public string ProjectStageCode { get; set; } = "EXECUTING";
        public string ProjectStageName { get; set; } = "執行中";
        public string? BidNo { get; set; }
        public string? BidName { get; set; }
        public string? TenderAgency { get; set; }
        public DateTime? BidDate { get; set; }
        public DateTime? BidDueDate { get; set; }
        public DateTime? BidOpeningDate { get; set; }
        public decimal? BidAmount { get; set; }
        public string? BidResultCode { get; set; }
        public string? BidResultName { get; set; }
        public string? LostReason { get; set; }
        public string QuotationAuthorizationStatusCode { get; set; } = "DRAFT";
        public int? SelectedQuotationAuthorizationFormId { get; set; }
        public long? OwnerID { get; set; }
        public long? OrdererID { get; set; }
        public long? ProjectManagerID { get; set; }
        public string? ProjectManagerName { get; set; }
        public long? SiteManagerID { get; set; }
        public long? ProjectAssistantID { get; set; }
        public long? ProjectEngineerID { get; set; }
        public string? DepartmentID { get; set; }
        public int? ProjectTypeID { get; set; }
        public string? ProjectTypeName { get; set; }
        public int? ProjectStatusID { get; set; }
        public string? ProjectStatusName { get; set; }
        public int? RecognitionMethodID { get; set; }
        public string? RecognitionMethodName { get; set; }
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
        [Obsolete("Reserved legacy manual amount field. Use BudgetAmountSummary for current budget statistics.")]
        public decimal? BudgetAmount { get; set; }

        [Obsolete("Reserved legacy manual amount field. Use OriginalContractAmountSummary for current contract statistics.")]
        public decimal? ContractAmountOrig { get; set; }

        [Obsolete("Reserved legacy manual amount field. Use CurrentContractAmountSummary for current contract statistics.")]
        public decimal? ContractAmountLocal { get; set; }
        public decimal BudgetAmountSummary { get; set; }
        public decimal OriginalContractAmountSummary { get; set; }
        public decimal CurrentContractAmountSummary { get; set; }
        public int EffectiveContractCount { get; set; }
        public int CurrentBudgetItemCount { get; set; }
        public string? CurrentBudgetReference { get; set; }
        public int? OriginalCurrencyID { get; set; }
        public string? OriginalCurrencyName { get; set; }
        public decimal ExchangeRate { get; set; }
        public decimal? GrossMarginRate { get; set; }
        [Obsolete("Reserved legacy manual margin field. Use BudgetGrossMarginRate from ProjectAmountSummaryService for statistics.")]
        public decimal? LegacyGrossMarginRate { get; set; }

        public decimal? ProgressPercent { get; set; }
        public string? ProjectItemSummary { get; set; }
        public string? IssueSummary { get; set; }
        public bool HasTempPower { get; set; }
        public bool HasTempWater { get; set; }
        public bool HasInsurance { get; set; }
        public bool HasConstPermit { get; set; }
        public string Year { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public long? CreatedBy { get; set; }
        public DateTime CreatedDate { get; set; }
        public long? LastModifiedBy { get; set; }
        public DateTime? LastModifiedDate { get; set; }
    }
}
