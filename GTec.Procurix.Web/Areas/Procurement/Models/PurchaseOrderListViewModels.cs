namespace GTec.Procurix.Web.Areas.Procurement.Models
{
    public class PurchaseOrderListItemViewModel
    {
        public int Id { get; set; }
        public string PONo { get; set; } = string.Empty;
        public int? ProcurementCaseId { get; set; }
        public string? ProcurementNo { get; set; }
        public int? ProjectId { get; set; }
        public string? ProjectNo { get; set; }
        public string? ProjectName { get; set; }
        public int VendorId { get; set; }
        public string VendorCode { get; set; } = string.Empty;
        public string VendorName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string StatusDisplayName { get; set; } = string.Empty;
        public string? CurrencyCode { get; set; }
        public decimal? TotalAmount { get; set; }
        public DateTime OrderDate { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public int ItemCount { get; set; }
        public int? ProjectContractId { get; set; }
        public string? ProjectContractNo { get; set; }
        public string? ProjectContractName { get; set; }
        public string? ProjectContractStatusCode { get; set; }
        public bool CanConvertToContract { get; set; }
        public bool CanCancelContractConversion { get; set; }
        public bool CanMarkOrdered { get; set; }
        public bool CanReceive { get; set; }
        public int ReceiptCount { get; set; }
        public int? LatestReceiptId { get; set; }
        public int? LatestPaymentRequestId { get; set; }
        public bool CanCreatePaymentRequest { get; set; }
    }
}
