using System.ComponentModel.DataAnnotations;

namespace GTec.Procurix.Web.Areas.Masters.Models;

public sealed class SmartImportViewModel
{
    [Required(ErrorMessage = "請選擇匯入類型")]
    [Display(Name = "匯入類型")]
    public string ImportType { get; set; } = "SUBCONTRACT";

    [Required(ErrorMessage = "請貼上要解析的資料")]
    [Display(Name = "貼上資料")]
    public string SourceText { get; set; } = string.Empty;

    public bool IsParsed { get; set; }
    public List<string> Warnings { get; set; } = [];
    public List<string> UnmappedLines { get; set; } = [];

    public int? ProjectId { get; set; }
    [Display(Name = "專案編號")] public string? ProjectNo { get; set; }
    [Display(Name = "專案名稱")] public string? ProjectName { get; set; }
    public int? VendorId { get; set; }
    [Display(Name = "廠商／業主名稱")] public string? VendorName { get; set; }
    [Display(Name = "統一編號")] public string? TaxIdNumber { get; set; }
    public int? ProjectContractId { get; set; }
    [Display(Name = "所屬合約編號")] public string? ParentContractNo { get; set; }

    [Display(Name = "合約編號")] public string? ContractNo { get; set; }
    [Display(Name = "合約名稱")] public string? ContractName { get; set; }
    [Display(Name = "幣別代碼")] public string? CurrencyCode { get; set; } = "TWD";
    [Display(Name = "未稅金額")] public decimal? OriginalAmount { get; set; }
    [Display(Name = "稅額")] public decimal? TaxAmount { get; set; }
    [Display(Name = "含稅總額")] public decimal? TotalAmount { get; set; }
    [Display(Name = "簽約日期")] public DateTime? SignedDate { get; set; }
    [Display(Name = "合約開始日")] public DateTime? ContractStartDate { get; set; }
    [Display(Name = "合約結束日")] public DateTime? ContractEndDate { get; set; }
    [Display(Name = "付款條件")] public string? PaymentTermText { get; set; }
    [Display(Name = "進度款／估驗條件")] public string? ProgressPaymentText { get; set; }
    [Display(Name = "保固條件")] public string? WarrantyText { get; set; }
    [Display(Name = "備註")] public string? Remark { get; set; }

    [Display(Name = "變更編號")] public string? ChangeNo { get; set; }
    [Display(Name = "變更類型")] public string? ChangeTypeCode { get; set; }
    [Display(Name = "變更日期")] public DateTime? ChangeDate { get; set; }
    [Display(Name = "變更金額")] public decimal? ChangeAmount { get; set; }
    [Display(Name = "變更說明")] public string? ChangeDescription { get; set; }

    [Display(Name = "估驗編號")] public string? ValuationNo { get; set; }
    [Display(Name = "估驗名稱")] public string? ValuationName { get; set; }
    [Display(Name = "估驗日期")] public DateTime? ValuationDate { get; set; }
    [Display(Name = "估驗期別")] public int? ValuationPeriodNo { get; set; }
    [Display(Name = "估驗期間起日")] public DateTime? ValuationPeriodStartDate { get; set; }
    [Display(Name = "估驗期間迄日")] public DateTime? ValuationPeriodEndDate { get; set; }
    [Display(Name = "本次完成日期")] public DateTime? WorkCompletedDate { get; set; }
    [Display(Name = "本期估驗未稅金額")] public decimal? ValuationAmountExcludingTax { get; set; }
    [Display(Name = "本期估驗稅額")] public decimal? ValuationTaxAmount { get; set; }
    [Display(Name = "扣款金額")] public decimal? DeductionAmount { get; set; }
    [Display(Name = "保留款")] public decimal? RetentionAmount { get; set; }
    [Display(Name = "應付金額")] public decimal? PayableAmount { get; set; }
    [Display(Name = "估驗說明")] public string? ValuationDescription { get; set; }
}
