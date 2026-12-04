namespace GTec.Application.Project.Dtos
{
    public class ProjectFinanceContractItemDto
    {
        public int Id { get; set; }
        public string ContractTypeCode { get; set; } = string.Empty;
        public string ContractTypeName { get; set; } = string.Empty;
        public string ContractNo { get; set; } = string.Empty;
        public string ContractName { get; set; } = string.Empty;
        public string? OwnerVendorName { get; set; }
        public string? ContractVendorName { get; set; }
        public string? CurrencyCode { get; set; }
        public decimal ContractAmount { get; set; }
        public decimal ChangeAmount { get; set; }
        public decimal FinalContractAmount { get; set; }
        public decimal BilledAmount { get; set; }
        public decimal BillingPercent { get; set; }
        public decimal RemainingAmount { get; set; }
        public int BillingPeriodCount { get; set; }
        public int InvoiceCount { get; set; }
        public int ContractFileCount { get; set; }
        public int DocumentReadyCount { get; set; }
        public int DocumentRequiredCount { get; set; }
        public string ContractStatusName { get; set; } = string.Empty;
    }
}
