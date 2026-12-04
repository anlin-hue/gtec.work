using System;

namespace GTec.Application.Project.Dtos
{
    public class ProjectContractBillingListItemDto
    {
        public int Id { get; set; }
        public int ProjectContractId { get; set; }
        public int ProjectId { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectNameCN { get; set; } = string.Empty;
        public string ContractNo { get; set; } = string.Empty;
        public string ContractName { get; set; } = string.Empty;
        public string ContractTypeCode { get; set; } = string.Empty;
        public string ContractTypeName { get; set; } = string.Empty;
        public string? CurrencySymbol { get; set; }
        public string BillingNo { get; set; } = string.Empty;
        public DateTime? BillingDate { get; set; }
        public int? BillingPeriodNo { get; set; }
        public string BillingName { get; set; } = string.Empty;
        public decimal BillingAmount { get; set; }
        public decimal? TaxAmount { get; set; }
        public decimal? TotalAmount { get; set; }
        public string? InvoiceNo { get; set; }
        public DateTime? InvoiceDate { get; set; }
        public decimal? InvoiceAmount { get; set; }
        public decimal? RetentionAmount { get; set; }
        public string BillingStatusCode { get; set; } = string.Empty;
        public string BillingStatusName { get; set; } = string.Empty;
        public DateTime? ExpectedPaymentDate { get; set; }
        public DateTime? ActualPaymentDate { get; set; }
        public DateTime? NextBillingDate { get; set; }
        public string? Description { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
