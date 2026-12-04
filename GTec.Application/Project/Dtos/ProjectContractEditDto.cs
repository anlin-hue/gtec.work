using System;
using System.ComponentModel.DataAnnotations;
using GTec.Application.Common.Validation;

namespace GTec.Application.Project.Dtos
{
    public class ProjectContractEditDto : IValidatableObject
    {
        public int? Id { get; set; }

        [Required(ErrorMessage = "請選擇所屬專案")]
        [Display(Name = "所屬專案")]
        public int ProjectId { get; set; }

        [Required(ErrorMessage = "請選擇合約類型")]
        [StringLength(50)]
        [Display(Name = "合約類型")]
        public string ContractTypeCode { get; set; } = string.Empty;

        [Required(ErrorMessage = "請輸入合約編號")]
        [StringLength(50)]
        [Display(Name = "合約編號")]
        public string ContractNo { get; set; } = string.Empty;

        [StringLength(50)]
        [Display(Name = "專案廠商合約編號")]
        public string? ProjectVendorContractNo { get; set; }

        [Required(ErrorMessage = "請輸入合約名稱")]
        [StringLength(200)]
        [Display(Name = "合約名稱")]
        public string ContractName { get; set; } = string.Empty;

        [Display(Name = "來源採購單")]
        public int? SourcePurchaseOrderId { get; set; }

        public string? SourcePurchaseOrderNo { get; set; }

        [Display(Name = "專案廠商")]
        public string? SourceProjectVendorName { get; set; }

        [Display(Name = "業主 / 客戶")]
        public int? OwnerVendorId { get; set; }

        [Display(Name = "合約廠商")]
        public int? ContractVendorId { get; set; }

        [Display(Name = "廠商 / 業主（舊版相容）")]
        public int? VendorId { get; set; }

        [Display(Name = "幣別")]
        public int? CurrencyId { get; set; }

        [Display(Name = "原幣金額")]
        [Range(typeof(decimal), "0", "9999999999999999", ErrorMessage = "原幣金額不可小於 0。")]
        public decimal? OriginalAmount { get; set; }

        [Display(Name = "稅額")]
        [Range(typeof(decimal), "0", "9999999999999999", ErrorMessage = "稅額不可小於 0。")]
        public decimal? TaxAmount { get; set; }

        [Display(Name = "合約總額（含稅）")]
        [Range(typeof(decimal), "0", "9999999999999999", ErrorMessage = "合約總額不可小於 0。")]
        public decimal? TotalAmount { get; set; }

        [Display(Name = "原預算")]
        [Range(typeof(decimal), "0", "9999999999999999", ErrorMessage = "原預算不可小於 0。")]
        public decimal? BudgetAmount { get; set; }

        [Display(Name = "合約金額")]
        [Range(typeof(decimal), "0", "9999999999999999", ErrorMessage = "合約金額不可小於 0。")]
        public decimal? ContractAmount { get; set; }

        [Display(Name = "追加減金額合計")]
        public decimal? ChangeAmount { get; set; }

        [Display(Name = "變更後合約金額")]
        [Range(typeof(decimal), "0", "9999999999999999", ErrorMessage = "變更後合約金額不可小於 0。")]
        public decimal? FinalContractAmount { get; set; }

        [Display(Name = "累計工程款")]
        [Range(typeof(decimal), "0", "9999999999999999", ErrorMessage = "累計工程款不可小於 0。")]
        public decimal? BilledAmount { get; set; }

        [Range(0, 100, ErrorMessage = "計價執行 % 必須介於 0 到 100。")]
        [Display(Name = "計價執行 %")]
        public decimal? BillingPercent { get; set; }

        [Display(Name = "發票數量")]
        [Range(0, int.MaxValue, ErrorMessage = "發票數量不可小於 0。")]
        public int? InvoiceCount { get; set; }

        [Display(Name = "請款總期數")]
        [Range(0, int.MaxValue, ErrorMessage = "請款總期數不可小於 0。")]
        public int? BillingPeriodCount { get; set; }

        [Display(Name = "合約起始日")]
        public DateTime? ContractStartDate { get; set; }

        [Display(Name = "合約結束日")]
        public DateTime? ContractEndDate { get; set; }

        [Display(Name = "簽約日期")]
        public DateTime? SignedDate { get; set; }

        [Display(Name = "下次計價日")]
        public DateTime? NextBillingDate { get; set; }

        [Display(Name = "估驗日")]
        public DateTime? ValuationDate { get; set; }

        [Display(Name = "完工日")]
        public DateTime? CompletionDate { get; set; }

        [Required(ErrorMessage = "請選擇合約狀態")]
        [StringLength(50)]
        [Display(Name = "合約狀態")]
        public string ContractStatusCode { get; set; } = string.Empty;

        [StringLength(1000)]
        [Display(Name = "說明")]
        public string? Description { get; set; }

        [StringLength(1000)]
        [Display(Name = "備註")]
        public string? Remark { get; set; }

        [Display(Name = "工期")]
        public string? ConstructionPeriodText { get; set; }

        [Display(Name = "計價日")]
        public string? BillingDayText { get; set; }

        [Display(Name = "付款條件")]
        public string? PaymentTermText { get; set; }

        [Display(Name = "履約票")]
        public string? PerformanceBondText { get; set; }

        [Display(Name = "預付款")]
        public string? AdvancePaymentText { get; set; }

        [Display(Name = "進度款")]
        public string? ProgressPaymentText { get; set; }

        [Display(Name = "尾款")]
        public string? RetentionPaymentText { get; set; }

        [Display(Name = "保固")]
        public string? WarrantyText { get; set; }

        [Display(Name = "保證款")]
        [Range(typeof(decimal), "0", "9999999999999999", ErrorMessage = "保證款不可小於 0。")]
        public decimal? GuaranteeAmount { get; set; }

        [Display(Name = "保固起日")]
        public DateTime? WarrantyStartDate { get; set; }

        [Display(Name = "保固迄日")]
        public DateTime? WarrantyEndDate { get; set; }

        [Display(Name = "條件說明")]
        public string? TermDescription { get; set; }

        [Display(Name = "請採購單")]
        public bool HasPurchaseOrder { get; set; }

        [Display(Name = "合約")]
        public bool HasContractDocument { get; set; }

        [Display(Name = "估驗單")]
        public bool HasValuationDocument { get; set; }

        [Display(Name = "變更申請單")]
        public bool HasChangeOrderDocument { get; set; }

        [Display(Name = "尾款文件")]
        public bool HasRetentionDocument { get; set; }

        [Display(Name = "保固票")]
        public bool HasWarrantyBond { get; set; }

        [Display(Name = "履約票")]
        public bool HasPerformanceBond { get; set; }

        [Display(Name = "文件備註")]
        public string? DocumentRemark { get; set; }

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var dateRanges = new[]
            {
                DateRangeValidator.Validate(ContractStartDate, ContractEndDate, "合約起始日", "合約結束日", nameof(ContractEndDate)),
                DateRangeValidator.Validate(WarrantyStartDate, WarrantyEndDate, "保固起日", "保固迄日", nameof(WarrantyEndDate))
            };

            foreach (var result in dateRanges.Where(x => x != null))
            {
                yield return result!;
            }
        }
    }
}
