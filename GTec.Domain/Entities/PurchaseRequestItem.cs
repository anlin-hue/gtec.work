using System;

namespace GTec.Domain.Entities
{
    public class PurchaseRequestItem
    {
        public int Id { get; set; }
        public int PurchaseRequestId { get; set; }
        public int LineNo { get; set; }
        public int? ProductSkuId { get; set; }
        public string Description { get; set; } = null!;
        public string? Spec { get; set; }
        public int? UnitId { get; set; }
        public string? Unit { get; set; }
        public decimal Quantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal? Amount { get; set; }
        public decimal? BudgetAmount { get; set; }
        public DateTime? RequiredDate { get; set; }
        public string? DeliveryLocationCode { get; set; }
        public string? DeliveryLocation { get; set; }
        public bool? IsApproved { get; set; }
        public decimal? ApprovedQuantity { get; set; }
        public decimal? ApprovedUnitPrice { get; set; }
        public decimal? ApprovedAmount { get; set; }
        public string? Remark { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
