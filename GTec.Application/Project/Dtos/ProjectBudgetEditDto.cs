using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    public class ProjectBudgetEditDto
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectNameCN { get; set; } = string.Empty;

        [Required(ErrorMessage = "請輸入預算編號")]
        [StringLength(50)]
        public string BudgetNo { get; set; } = string.Empty;

        [Required(ErrorMessage = "請輸入預算名稱")]
        [StringLength(200)]
        public string BudgetName { get; set; } = string.Empty;

        [Range(1, 999)]
        public int BudgetVersion { get; set; } = 1;

        public DateTime? BudgetDate { get; set; }

        [Required]
        [StringLength(50)]
        public string StatusCode { get; set; } = "DRAFT";

        public bool IsCurrent { get; set; }
        public bool IsLocked { get; set; }
        public bool CanEdit { get; set; } = true;

        [Range(0, 999999999999)]
        public decimal? ContractAmountSnapshot { get; set; }

        [StringLength(1000)]
        public string? Description { get; set; }
    }
}
