using System;

namespace GTec.Domain.Entities
{
    public class PurchaseOrderItem
    {
        public int Id { get; set; }

        public int PurchaseOrderId { get; set; }

        public int LineNo { get; set; }

        public int? PurchaseRequestItemId { get; set; }

        public int? ProcurementRecommendationItemId { get; set; }

        public int? ProcurementVendorQuotationId { get; set; }

        public int? ProcurementVendorQuotationItemId { get; set; }

        public int? ProductSkuId { get; set; }

        public string Description { get; set; } = null!;

        public string? Spec { get; set; }

        public string? BrandModel { get; set; }

        public string? Unit { get; set; }

        public decimal Quantity { get; set; }

        public decimal UnitPrice { get; set; }

        public decimal Amount { get; set; }

        public decimal ReceivedQuantity { get; set; }
        public decimal AcceptedQuantity { get; set; }

        public DateTime? ExpectedDate { get; set; }

        public string? Remark { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }

        public DateTime? UpdatedAt { get; set; }
    }
}
