namespace GTec.Domain.Entities
{
    public class ProjectBudgetItem
    {
        public int Id { get; set; }
        public int ProjectBudgetId { get; set; }
        public string ParentCategoryCode { get; set; } = null!;
        public string CategoryCode { get; set; } = null!;
        public string? ItemCode { get; set; }
        public string ItemName { get; set; } = null!;
        public string? VendorName { get; set; }
        public string? BrandName { get; set; }
        public string? Description { get; set; }
        public string? Unit { get; set; }
        public decimal? Quantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal TotalCost { get; set; }
        public decimal AccumulatedCost { get; set; }
        public decimal? RemainingAmount { get; set; }
        public decimal? VarianceAmount { get; set; }
        public decimal? CompletionRate { get; set; }
        public string ApprovalStatusCode { get; set; } = "UNAPPROVED";
        public int SortOrder { get; set; }
        public string? Remark { get; set; }
        public bool IsActive { get; set; } = true;
        public string? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }

        public ProjectBudget? ProjectBudget { get; set; }
    }
}
