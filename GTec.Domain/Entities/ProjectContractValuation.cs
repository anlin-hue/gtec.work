using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 專案合約下包估驗 / 計價紀錄。
    /// 僅供下包合約使用，屬於支出端 / 成本端的估驗、應付與付款追蹤。
    /// </summary>
    public class ProjectContractValuation
    {
        public int Id { get; set; }
        public int ProjectContractId { get; set; }
        public string ValuationNo { get; set; } = null!;
        public DateTime? ValuationDate { get; set; }
        public int? ValuationPeriodNo { get; set; }
        public string ValuationName { get; set; } = null!;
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
        public string ValuationStatusCode { get; set; } = null!;
        public string? Description { get; set; }
        public bool IsActive { get; set; } = true;
        public int? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }
    }
}
