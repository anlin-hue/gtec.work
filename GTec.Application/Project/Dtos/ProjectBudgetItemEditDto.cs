using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    public class ProjectBudgetItemEditDto
    {
        public int Id { get; set; }
        public int ProjectBudgetId { get; set; }
        public int ProjectId { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectNameCN { get; set; } = string.Empty;
        public string BudgetNo { get; set; } = string.Empty;
        public string BudgetName { get; set; } = string.Empty;
        public bool IsBudgetLocked { get; set; }

        [Required(ErrorMessage = "請選擇大分類")]
        [StringLength(50)]
        public string ParentCategoryCode { get; set; } = "MATERIAL_EQUIPMENT";

        [Required(ErrorMessage = "請選擇細分類")]
        [StringLength(50)]
        public string CategoryCode { get; set; } = "DOMESTIC_PURCHASE";

        [StringLength(50)]
        public string? ItemCode { get; set; }

        [Required(ErrorMessage = "請輸入項目名稱")]
        [StringLength(200)]
        public string ItemName { get; set; } = string.Empty;

        [StringLength(200)]
        public string? VendorName { get; set; }

        [StringLength(200)]
        public string? BrandName { get; set; }

        [StringLength(1000)]
        public string? Description { get; set; }

        [StringLength(50)]
        public string? Unit { get; set; }

        [Range(0, 999999999)]
        public decimal? Quantity { get; set; }

        [Range(0, 999999999999)]
        public decimal? UnitPrice { get; set; }

        [Range(0, 999999999999)]
        public decimal TotalCost { get; set; }

        [Range(0, 999999999999)]
        public decimal AccumulatedCost { get; set; }

        [Range(0, 999999999999)]
        public decimal? RemainingAmount { get; set; }

        public decimal? VarianceAmount { get; set; }
        public decimal? CompletionRate { get; set; }

        [Required]
        [StringLength(50)]
        public string ApprovalStatusCode { get; set; } = "UNAPPROVED";

        public int SortOrder { get; set; }

        [StringLength(1000)]
        public string? Remark { get; set; }
    }
}
