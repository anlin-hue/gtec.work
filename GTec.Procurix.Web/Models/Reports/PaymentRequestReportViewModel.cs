namespace GTec.Procurix.Web.Models.Reports;

public class PaymentRequestReportViewModel
{
    public string RequestNo { get; set; } = string.Empty;
    public DateTime RequestDate { get; set; }
    public string? DepartmentProjectText { get; set; }
    public string? PaymentTarget { get; set; }
    public string? VendorName { get; set; }
    public string? CurrencyCode { get; set; }
    public decimal Amount { get; set; }
    public string? Remark { get; set; }
    public string? PaymentTerms { get; set; }
    public string? PONo { get; set; }
    public string? ReceiptNo { get; set; }
    public string Status { get; set; } = string.Empty;
    public string StatusDisplayName { get; set; } = string.Empty;
    public DateTime? PaidAt { get; set; }
    public List<PaymentRequestReportItemViewModel> Items { get; set; } = new();
}

public class PaymentRequestReportItemViewModel
{
    public int LineNo { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? Spec { get; set; }
    public string? Unit { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
    public string? Remark { get; set; }
}
