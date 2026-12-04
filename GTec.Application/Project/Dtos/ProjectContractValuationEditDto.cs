using System;
using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    public class ProjectContractValuationEditDto
    {
        public int? Id { get; set; }

        [Required(ErrorMessage = "缺少合約識別碼")]
        [Display(Name = "所屬合約")]
        public int ProjectContractId { get; set; }

        [Display(Name = "幣別")]
        public string CurrencyCode { get; set; } = "TWD";

        public int CurrencyDecimalPlaces { get; set; } = 0;

        [Required(ErrorMessage = "請輸入估驗編號")]
        [StringLength(50)]
        [Display(Name = "估驗編號")]
        public string ValuationNo { get; set; } = string.Empty;

        [Display(Name = "估驗日期")]
        public DateTime? ValuationDate { get; set; }

        [Display(Name = "估驗期別")]
        [Range(1, int.MaxValue, ErrorMessage = "估驗期別必須大於 0")]
        public int? ValuationPeriodNo { get; set; }

        [Required(ErrorMessage = "請輸入估驗名稱")]
        [StringLength(200)]
        [Display(Name = "估驗名稱")]
        public string ValuationName { get; set; } = string.Empty;

        [Required(ErrorMessage = "請選擇估驗期間起日")]
        [Display(Name = "估驗期間起日")]
        public DateTime? ValuationPeriodStartDate { get; set; }

        [Required(ErrorMessage = "請選擇估驗期間迄日")]
        [Display(Name = "估驗期間迄日")]
        public DateTime? ValuationPeriodEndDate { get; set; }

        [Required(ErrorMessage = "請選擇本次估驗完成日期")]
        [Display(Name = "本次估驗完成日期")]
        public DateTime? WorkCompletedDate { get; set; }
        [Display(Name = "完工尾款")] public bool IsFinalPayment { get; set; }
        [StringLength(30)] [Display(Name = "工程進度檢核")] public string? ProgressComplianceCode { get; set; }
        [StringLength(30)] [Display(Name = "品質／規格檢核")] public string? QualityComplianceCode { get; set; }
        [StringLength(30)] [Display(Name = "數量／規格檢核")] public string? QuantityComplianceCode { get; set; }
        [Display(Name = "依估驗明細表計價")] public bool IsPricedByValuationDetail { get; set; }
        [StringLength(1000)] [Display(Name = "估驗檢核結果／處理說明")] public string? InspectionResultDescription { get; set; }
        [Range(0, 100)] [Display(Name = "稅率（%）")] public decimal TaxRate { get; set; } = 5m;
        [Required(ErrorMessage = "請輸入本期估驗未稅金額")] [Range(0, 999999999999.99)] [Display(Name = "本期估驗未稅金額")] public decimal? ValuationAmountExcludingTax { get; set; }
        [Range(0, 999999999999.99)] [Display(Name = "本期估驗稅額")] public decimal? ValuationTaxAmount { get; set; }
        [Range(0, 999999999999.99)] [Display(Name = "預付款扣回")] public decimal? AdvancePaymentDeductionAmount { get; set; }
        [Range(0, 999999999999.99)] [Display(Name = "代扣款")] public decimal? WithholdingAmount { get; set; }
        [Range(0, 999999999999.99)] [Display(Name = "原始契約金額快照（未稅）")] public decimal? OriginalContractAmountSnapshot { get; set; }
        [Range(0, 999999999999.99)] [Display(Name = "追加金額快照（未稅）")] public decimal? AdditionAmountSnapshot { get; set; }
        [Range(0, 999999999999.99)] [Display(Name = "追減金額快照（未稅）")] public decimal? ReductionAmountSnapshot { get; set; }
        [Range(0, 999999999999.99)] [Display(Name = "變更後契約金額快照（未稅）")] public decimal? RevisedContractAmountSnapshot { get; set; }
        [Range(0, 100)] [Display(Name = "預付款比例快照（%）")] public decimal? AdvancePaymentPercentSnapshot { get; set; }
        [Range(0, 100)] [Display(Name = "期付款比例快照（%）")] public decimal? ProgressPaymentPercentSnapshot { get; set; }
        [Range(0, 100)] [Display(Name = "安裝款比例快照（%）")] public decimal? InstallationPaymentPercentSnapshot { get; set; }
        [Range(0, 100)] [Display(Name = "尾款比例快照（%）")] public decimal? FinalPaymentPercentSnapshot { get; set; }
        [Range(0, 3650)] [Display(Name = "票期天數快照")] public int? PaymentTermDaysSnapshot { get; set; }
        [StringLength(30)] [Display(Name = "付款方式")] public string? PaymentMethodCode { get; set; }
        [Display(Name = "支票開立日")] public DateTime? CheckIssueDate { get; set; }
        [Display(Name = "支票到期日")] public DateTime? CheckDueDate { get; set; }
        [StringLength(20)] [Display(Name = "匯款帳戶末碼")] public string? BankAccountLastDigits { get; set; }
        [StringLength(100)] [Display(Name = "付款參考編號")] public string? PaymentReferenceNo { get; set; }
        [StringLength(500)] [Display(Name = "付款方式說明")] public string? PaymentMethodDescription { get; set; }

        [Required(ErrorMessage = "請輸入估驗金額")]
        [Range(0, 999999999999.99, ErrorMessage = "估驗金額不可小於 0")]
        [Display(Name = "估驗金額")]
        public decimal ValuationAmount { get; set; }

        [Range(0, 999999999999.99, ErrorMessage = "扣款金額不可小於 0")]
        [Display(Name = "扣款金額")]
        public decimal? DeductionAmount { get; set; }

        [Range(0, 999999999999.99, ErrorMessage = "保留款不可小於 0")]
        [Display(Name = "保留款")]
        public decimal? RetentionAmount { get; set; }

        [Range(0, 999999999999.99, ErrorMessage = "應付金額不可小於 0")]
        [Display(Name = "應付金額")]
        public decimal? PayableAmount { get; set; }

        [Range(0, 999999999999.99, ErrorMessage = "已付金額不可小於 0")]
        [Display(Name = "已付金額")]
        public decimal? PaidAmount { get; set; }

        [Display(Name = "付款日期")]
        public DateTime? PaymentDate { get; set; }

        [Required(ErrorMessage = "請選擇估驗狀態")]
        [StringLength(50)]
        [Display(Name = "估驗狀態")]
        public string ValuationStatusCode { get; set; } = string.Empty;

        [StringLength(1000)]
        [Display(Name = "說明")]
        public string? Description { get; set; }

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;
    }
}
