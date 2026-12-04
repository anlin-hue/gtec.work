namespace GTec.Application.Procurement.PR
{
    public static class ProcurementInquiryStatusCodes
    {
        public const string Draft = "DRAFT";
        public const string Issued = "ISSUED";
        public const string QuotationCompleted = "QUOTATION_COMPLETED";
        public const string ComparisonCompleted = "COMPARISON_COMPLETED";
        public const string Closed = "CLOSED";
        public const string Cancelled = "CANCELLED";

        public static string GetDisplayName(string? status) => status?.Trim().ToUpperInvariant() switch
        {
            Draft => "草稿",
            Issued => "詢價中",
            QuotationCompleted => "報價完成",
            ComparisonCompleted => "比價完成",
            Closed => "已結束",
            Cancelled => "已取消",
            _ => string.IsNullOrWhiteSpace(status) ? "-" : status
        };
    }

    public static class ProcurementInquiryTaxModes
    {
        public const string Exclusive = "EXCLUSIVE";
        public const string Inclusive = "INCLUSIVE";

        public static string GetDisplayName(string? code) => code?.Trim().ToUpperInvariant() switch
        {
            Inclusive => "含稅",
            Exclusive => "未稅",
            _ => "-"
        };
    }
}
