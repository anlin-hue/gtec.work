namespace GTec.Application.Project.Dtos
{
    public class ProjectBudgetCategorySummaryDto
    {
        public string ParentCategoryCode { get; set; } = string.Empty;
        public string ParentCategoryName { get; set; } = string.Empty;
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public decimal TotalCost { get; set; }
        public decimal AccumulatedCost { get; set; }
        public decimal RemainingAmount { get; set; }
        public decimal VarianceAmount { get; set; }
        public decimal CompletionRate { get; set; }
        public int ItemCount { get; set; }
    }
}
