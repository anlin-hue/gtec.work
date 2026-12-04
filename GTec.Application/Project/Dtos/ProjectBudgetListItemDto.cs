namespace GTec.Application.Project.Dtos
{
    public class ProjectBudgetListItemDto
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectNameCN { get; set; } = string.Empty;
        public string BudgetNo { get; set; } = string.Empty;
        public string BudgetName { get; set; } = string.Empty;
        public int BudgetVersion { get; set; }
        public DateTime? BudgetDate { get; set; }
        public string StatusCode { get; set; } = string.Empty;
        public string StatusName { get; set; } = string.Empty;
        public bool IsCurrent { get; set; }
        public bool IsOfficial { get; set; }
        public bool IsLocked { get; set; }
        public bool CanEdit { get; set; }
        public decimal ContractAmountSnapshot { get; set; }
        public decimal TotalCost { get; set; }
        public decimal AccumulatedCost { get; set; }
        public decimal RemainingAmount { get; set; }
        public decimal VarianceAmount { get; set; }
        public decimal BudgetGrossProfit { get; set; }
        public decimal BudgetGrossMarginRate { get; set; }
        public int ItemCount { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
