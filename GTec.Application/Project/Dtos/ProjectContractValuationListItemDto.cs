using System;

namespace GTec.Application.Project.Dtos
{
    public class ProjectContractValuationListItemDto
    {
        public int Id { get; set; }
        public int ProjectContractId { get; set; }
        public int ProjectId { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectNameCN { get; set; } = string.Empty;
        public string ContractNo { get; set; } = string.Empty;
        public string ContractName { get; set; } = string.Empty;
        public string? ContractVendorName { get; set; }
        public string ContractTypeCode { get; set; } = string.Empty;
        public string ContractTypeName { get; set; } = string.Empty;
        public string? CurrencySymbol { get; set; }
        public string CurrencyCode { get; set; } = "TWD";
        public int CurrencyDecimalPlaces { get; set; }
        public string ValuationNo { get; set; } = string.Empty;
        public DateTime? ValuationDate { get; set; }
        public int? ValuationPeriodNo { get; set; }
        public string ValuationName { get; set; } = string.Empty;
        public DateTime? ValuationPeriodStartDate { get; set; }
        public DateTime? ValuationPeriodEndDate { get; set; }
        public DateTime? WorkCompletedDate { get; set; }
        public bool IsFinalPayment { get; set; }
        public string? ProgressComplianceCode { get; set; }
        public string? QualityComplianceCode { get; set; }
        public string? QuantityComplianceCode { get; set; }
        public bool IsPricedByValuationDetail { get; set; }
        public string? InspectionResultDescription { get; set; }
        public decimal TaxRate { get; set; }
        public decimal? ValuationAmountExcludingTax { get; set; }
        public decimal? ValuationTaxAmount { get; set; }
        public decimal? AdvancePaymentDeductionAmount { get; set; }
        public decimal? WithholdingAmount { get; set; }
        public decimal? OriginalContractAmountSnapshot { get; set; }
        public decimal? AdditionAmountSnapshot { get; set; }
        public decimal? ReductionAmountSnapshot { get; set; }
        public decimal? RevisedContractAmountSnapshot { get; set; }
        public decimal? AdvancePaymentPercentSnapshot { get; set; }
        public decimal? ProgressPaymentPercentSnapshot { get; set; }
        public decimal? InstallationPaymentPercentSnapshot { get; set; }
        public decimal? FinalPaymentPercentSnapshot { get; set; }
        public int? PaymentTermDaysSnapshot { get; set; }
        public string? PaymentMethodCode { get; set; }
        public DateTime? CheckIssueDate { get; set; }
        public DateTime? CheckDueDate { get; set; }
        public string? BankAccountLastDigits { get; set; }
        public string? PaymentReferenceNo { get; set; }
        public string? PaymentMethodDescription { get; set; }
        public decimal ValuationAmount { get; set; }
        public decimal? DeductionAmount { get; set; }
        public decimal? RetentionAmount { get; set; }
        public decimal? PayableAmount { get; set; }
        public decimal? PaidAmount { get; set; }
        public DateTime? PaymentDate { get; set; }
        public string ValuationStatusCode { get; set; } = string.Empty;
        public string ValuationStatusName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
