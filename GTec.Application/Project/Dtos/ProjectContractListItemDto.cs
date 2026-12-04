using System;

namespace GTec.Application.Project.Dtos
{
    public class ProjectContractListItemDto
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public int? CreatedById { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectNameCN { get; set; } = string.Empty;
        public string ContractTypeCode { get; set; } = string.Empty;
        public string ContractTypeName { get; set; } = string.Empty;
        public string ContractNo { get; set; } = string.Empty;
        public string? ProjectVendorContractNo { get; set; }
        public string ContractName { get; set; } = string.Empty;
        public int? SourcePurchaseOrderId { get; set; }
        public string? SourcePurchaseOrderNo { get; set; }
        public int? VendorId { get; set; }
        public string? VendorCode { get; set; }
        public string? VendorName { get; set; }
        public int? OwnerVendorId { get; set; }
        public string? OwnerVendorName { get; set; }
        public int? ContractVendorId { get; set; }
        public string? ContractVendorName { get; set; }
        public int? CurrencyId { get; set; }
        public string? CurrencyCode { get; set; }
        public string? CurrencyName { get; set; }
        public string? CurrencySymbol { get; set; }
        public decimal? OriginalAmount { get; set; }
        public decimal? TaxAmount { get; set; }
        public decimal? TotalAmount { get; set; }
        public decimal? BudgetAmount { get; set; }
        public decimal? ContractAmount { get; set; }
        public decimal? ChangeAmount { get; set; }
        public decimal? FinalContractAmount { get; set; }
        public decimal? BilledAmount { get; set; }
        public decimal? BillingPercent { get; set; }
        public int? InvoiceCount { get; set; }
        public int? BillingPeriodCount { get; set; }
        public DateTime? ContractStartDate { get; set; }
        public DateTime? ContractEndDate { get; set; }
        public DateTime? SignedDate { get; set; }
        public DateTime? NextBillingDate { get; set; }
        public DateTime? ValuationDate { get; set; }
        public DateTime? CompletionDate { get; set; }
        public string ContractStatusCode { get; set; } = string.Empty;
        public string ContractStatusName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? Remark { get; set; }
        public string? ConstructionPeriodText { get; set; }
        public string? BillingDayText { get; set; }
        public string? PaymentTermText { get; set; }
        public string? PerformanceBondText { get; set; }
        public string? AdvancePaymentText { get; set; }
        public string? ProgressPaymentText { get; set; }
        public string? RetentionPaymentText { get; set; }
        public string? WarrantyText { get; set; }
        public decimal? GuaranteeAmount { get; set; }
        public DateTime? WarrantyStartDate { get; set; }
        public DateTime? WarrantyEndDate { get; set; }
        public string? TermDescription { get; set; }
        public bool HasPurchaseOrder { get; set; }
        public bool HasContractDocument { get; set; }
        public bool HasValuationDocument { get; set; }
        public bool HasChangeOrderDocument { get; set; }
        public bool HasRetentionDocument { get; set; }
        public bool HasWarrantyBond { get; set; }
        public bool HasPerformanceBond { get; set; }
        public string? DocumentRemark { get; set; }
        public int ContractFileCount { get; set; }
        public int DocumentReadyCount { get; set; }
        public int DocumentRequiredCount { get; set; } = 7;
        public bool IsActive { get; set; }
    }
}
