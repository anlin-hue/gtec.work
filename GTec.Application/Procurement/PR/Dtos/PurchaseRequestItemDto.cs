namespace GTec.Application.Procurement.PR.Dtos
{
    public class PurchaseRequestItemDto
    {
        public int Id { get; set; }
        public int PurchaseRequestId { get; set; }
        public int LineNo { get; set; }

        public int? ProductSkuId { get; set; }
        public string MaterialCode { get; set; } = string.Empty;
        public string MaterialName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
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
        public string? Remark { get; set; }
    }
}
