namespace GTec.Domain.Entities
{
    public class ProjectBudget
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public string BudgetNo { get; set; } = null!;
        public string BudgetName { get; set; } = null!;
        public int BudgetVersion { get; set; }
        public DateTime? BudgetDate { get; set; }
        public string StatusCode { get; set; } = "DRAFT";
        public bool IsCurrent { get; set; }
        public decimal? ContractAmountSnapshot { get; set; }
        public string? Description { get; set; }
        public bool IsActive { get; set; } = true;
        public string? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }

        public Project? Project { get; set; }
        public ICollection<ProjectBudgetItem> Items { get; set; } = new List<ProjectBudgetItem>();
    }
}
