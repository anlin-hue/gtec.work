using System.ComponentModel.DataAnnotations;

namespace GTec.Procurix.Web.Areas.ElectronicForms.Models;

public static class ElectronicPaymentRequestStatusCodes
{
    public const string Draft = "DRAFT";
    public const string PendingApproval = "PENDING_APPROVAL";
    public const string SentToFinance = "SENT_TO_FINANCE";
    public const string Paid = "PAID";
    public const string Cancelled = "CANCELLED";
    public const string Voided = "VOIDED";

    public static string Display(string? status) => status?.Trim().ToUpperInvariant() switch
    {
        Draft => "草稿",
        PendingApproval => "待紙本簽核",
        SentToFinance => "簽核完成／已送財務",
        Paid => "財務已付款",
        Cancelled => "已取消",
        Voided => "已作廢",
        _ => string.IsNullOrWhiteSpace(status) ? "-" : status
    };
}

public class ElectronicPaymentRequestListItemViewModel
{
    public int Id { get; set; }
    public string RequestNo { get; set; } = "";
    public DateTime RequestDate { get; set; }
    public string DepartmentProjectCode { get; set; } = "";
    public string PaymentTarget { get; set; } = "";
    public string CurrencyCode { get; set; } = "TWD";
    public decimal Amount { get; set; }
    public string Status { get; set; } = "";
    public string StatusDisplayName => ElectronicPaymentRequestStatusCodes.Display(Status);
}

public class ElectronicPaymentRequestIndexViewModel
{
    public string? Keyword { get; set; }
    public string? Status { get; set; }
    public int PageIndex { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalCount { get; set; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)Math.Max(1, PageSize)));
    public List<ElectronicPaymentRequestListItemViewModel> Items { get; set; } = new();
}

public class ElectronicPaymentRequestItemInputModel
{
    public string? Description { get; set; }
    public string? Spec { get; set; }
    public string? Unit { get; set; }
    public decimal Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public string? Remark { get; set; }
}

public class ElectronicPaymentRequestCreateViewModel
{
    [Required]
    [Display(Name = "歸屬類型")]
    public string DepartmentProjectType { get; set; } = "PROJECT";
    [Required]
    [Display(Name = "請款日期")]
    public DateTime RequestDate { get; set; } = DateTime.Today;

    [Required]
    [Display(Name = "專案編號／成本中心")]
    public string? DepartmentProjectCode { get; set; }

    [Required]
    [Display(Name = "支付對象")]
    public string PaymentTarget { get; set; } = "";

    [Required]
    [StringLength(3)]
    [Display(Name = "幣別")]
    public string CurrencyCode { get; set; } = "TWD";

    [Display(Name = "請款備註")]
    public string? Remark { get; set; }

    public List<ElectronicPaymentRequestItemInputModel> Items { get; set; } = new();
}

public class ElectronicPaymentRequestDetailsViewModel
{
    public int Id { get; set; }
    public string RequestNo { get; set; } = "";
    public DateTime RequestDate { get; set; }
    public string? DepartmentProjectCode { get; set; }
    public string PaymentTarget { get; set; } = "";
    public string CurrencyCode { get; set; } = "TWD";
    public decimal Amount { get; set; }
    public string Status { get; set; } = "";
    public string StatusDisplayName => ElectronicPaymentRequestStatusCodes.Display(Status);
    public string? Remark { get; set; }
    public List<ElectronicPaymentRequestItemDetailsViewModel> Items { get; set; } = new();
    public List<ElectronicPaymentRequestHistoryItemViewModel> History { get; set; } = new();
}


public class ElectronicPaymentRequestHistoryItemViewModel
{
    public int Id { get; set; }
    public string? OldStatus { get; set; }
    public string? NewStatus { get; set; }
    public string? Action { get; set; }
    public string? StepName { get; set; }
    public string? ChangedByName { get; set; }
    public DateTime ChangedAt { get; set; }
    public string? Remark { get; set; }
}

public class ElectronicPaymentRequestReportViewModel
{
    public int Id { get; set; }
    public string RequestNo { get; set; } = "";
    public DateTime RequestDate { get; set; }
    public string? DepartmentProjectCode { get; set; }
    public string PaymentTarget { get; set; } = "";
    public string CurrencyCode { get; set; } = "TWD";
    public decimal Amount { get; set; }
    public string Status { get; set; } = "";
    public string StatusDisplayName => ElectronicPaymentRequestStatusCodes.Display(Status);
    public string? Remark { get; set; }
    public List<ElectronicPaymentRequestItemDetailsViewModel> Items { get; set; } = new();
    public List<ElectronicPaymentRequestHistoryItemViewModel> History { get; set; } = new();
}

public class ElectronicPaymentRequestItemDetailsViewModel
{
    public int LineNo { get; set; }
    public string Description { get; set; } = "";
    public string? Spec { get; set; }
    public string? Unit { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
    public string? Remark { get; set; }
}
