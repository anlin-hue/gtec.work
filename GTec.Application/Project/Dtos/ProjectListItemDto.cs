using System;

namespace GTec.Application.Project.Dtos
{
    public class ProjectListItemDto
    {
        public int Id { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectNameCN { get; set; } = string.Empty;
        public string? ProjectNameEN { get; set; }
        public string ProjectStageCode { get; set; } = "EXECUTING";
        public string ProjectStageName { get; set; } = "執行中";
        public string? BidNo { get; set; }
        public string? BidName { get; set; }
        public string QuotationAuthorizationStatusCode { get; set; } = "DRAFT";
        public int? SelectedQuotationAuthorizationFormId { get; set; }
        public string? TenderAgency { get; set; }
        public DateTime? BidDate { get; set; }
        public DateTime? BidDueDate { get; set; }
        public DateTime? BidOpeningDate { get; set; }
        public decimal? BidAmount { get; set; }
        public string? BidResultCode { get; set; }
        public string? BidResultName { get; set; }
        public string? Year { get; set; }
        public string? OwnerName { get; set; }
        public string? OrdererName { get; set; }
        public string? ProjectManagerName { get; set; }
        public bool IsActive { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public decimal? RevenueContractAmount { get; set; }
        public decimal? BudgetGrossMarginRate { get; set; }

        [Obsolete("Use RevenueContractAmount. This property is retained only for legacy query / view compatibility.")]
        public decimal? ContractAmountLocal
        {
            get => RevenueContractAmount;
            set => RevenueContractAmount = value;
        }

        [Obsolete("Use BudgetGrossMarginRate. This property is retained only for legacy query / view compatibility.")]
        public decimal? GrossMarginRate
        {
            get => BudgetGrossMarginRate;
            set => BudgetGrossMarginRate = value;
        }

        public decimal? ProgressPercent { get; set; }
        public string? ProjectItemSummary { get; set; }
        public string? IssueSummary { get; set; }
        public string? ProjectStatusName { get; set; }
        public int? BidConversionId { get; set; }
        public int? RelatedProjectId { get; set; }
        public string? RelatedProjectNo { get; set; }
        public string? RelatedProjectNameCN { get; set; }
        public DateTime? ConvertedAt { get; set; }
    }
}
