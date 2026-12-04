using System;

namespace GTec.Domain.Entities
{
    public class PurchaseRequest
    {
        public int Id { get; set; }
        public string RequestNo { get; set; } = null!;
        public int? ProjectId { get; set; }
        public string RequesterId { get; set; } = null!;
        public int? DepartmentId { get; set; }
        public string? AccountingTypeCode { get; set; }
        public string? AccountingSourceCode { get; set; }
        public int? AccountingDepartmentId { get; set; }
        public string? AccountingCode { get; set; }
        public string? AccountingName { get; set; }
        public DateTime RequestDate { get; set; }
        public DateTime? RequiredDate { get; set; }
        public string? DeliveryLocationCode { get; set; }
        public string? DeliveryLocation { get; set; }
        public string RequestCategoryCode { get; set; } = "OTHER";
        public string Status { get; set; } = null!;
        public string? Priority { get; set; }
        public int? CurrencyId { get; set; }
        public string? CurrencyCode { get; set; }
        public decimal? BudgetAmount { get; set; }
        public decimal? TotalAmount { get; set; }
        public string? Description { get; set; }
        public string? Remark { get; set; }
        public string? PaperApprovalNo { get; set; }
        public DateTime? PaperApprovedAt { get; set; }
        public string? PaperApprovedBy { get; set; }
        public bool IsActive { get; set; } = true;
        public string? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
