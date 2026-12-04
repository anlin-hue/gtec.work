namespace GTec.Application.Project.Dtos
{
    public class ProjectFinanceDetailDto
    {
        public ProjectDto Project { get; set; } = new ProjectDto();
        public int ProjectId { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectNameCN { get; set; } = string.Empty;
        public decimal OwnerContractAmount { get; set; }
        public decimal SubcontractAmount { get; set; }
        public decimal OwnerBilledAmount { get; set; }
        public decimal SubcontractValuationAmount { get; set; }
        public decimal OwnerRemainingAmount { get; set; }
        public decimal SubcontractRemainingAmount { get; set; }
        public decimal EstimatedGrossProfit { get; set; }
        public decimal? EstimatedGrossMarginRate { get; set; }
        public decimal? OwnerBillingPercent { get; set; }
        public decimal? SubcontractValuationPercent { get; set; }
        public decimal? BillingCompletionPercent { get; set; }
        public decimal? BudgetCoveragePercent { get; set; }
        public decimal ChangeAmount { get; set; }
        public int TotalContractCount { get; set; }
        public int OwnerContractCount { get; set; }
        public int SubcontractCount { get; set; }
        public int ContractFileCount { get; set; }
        public int DocumentReadyCount { get; set; }
        public int DocumentRequiredCount { get; set; }
        public decimal DocumentReadyRate { get; set; }
        public bool HasCurrentBudget { get; set; }
        public int? CurrentBudgetId { get; set; }
        public string? CurrentBudgetNo { get; set; }
        public string? CurrentBudgetName { get; set; }
        public int? CurrentBudgetVersion { get; set; }
        public string? CurrentBudgetStatusName { get; set; }
        public decimal BudgetContractAmount { get; set; }
        public decimal BudgetTotalCost { get; set; }
        public decimal BudgetAccumulatedCost { get; set; }
        public decimal BudgetRemainingAmount { get; set; }
        public decimal BudgetVarianceAmount { get; set; }
        public decimal BudgetGrossProfit { get; set; }
        public decimal? BudgetGrossMarginRate { get; set; }
        public decimal? BudgetCostExecutionRate { get; set; }
        public decimal BudgetCostVarianceAmount { get; set; }
        public decimal? BudgetCostVarianceRate { get; set; }
        public decimal ActualCostAmount { get; set; }
        public IReadOnlyList<ProjectBudgetCategorySummaryDto> BudgetCategorySummaries { get; set; } = Array.Empty<ProjectBudgetCategorySummaryDto>();
        public IReadOnlyList<ProjectFinanceContractItemDto> OwnerContracts { get; set; } = Array.Empty<ProjectFinanceContractItemDto>();
        public IReadOnlyList<ProjectFinanceContractItemDto> Subcontracts { get; set; } = Array.Empty<ProjectFinanceContractItemDto>();
        public IReadOnlyList<ProjectFinanceContractItemDto> OtherContracts { get; set; } = Array.Empty<ProjectFinanceContractItemDto>();
        public IReadOnlyList<ProjectContractBillingListItemDto> BillingItems { get; set; } = Array.Empty<ProjectContractBillingListItemDto>();
        public IReadOnlyList<ProjectContractValuationListItemDto> ValuationItems { get; set; } = Array.Empty<ProjectContractValuationListItemDto>();
    }
}
