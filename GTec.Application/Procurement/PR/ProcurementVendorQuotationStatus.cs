namespace GTec.Application.Procurement.PR
{
    public static class ProcurementVendorQuotationStatusCodes
    {
        public const string Draft = "DRAFT";
        public const string Submitted = "SUBMITTED";
        public const string Withdrawn = "WITHDRAWN";

        public static string GetDisplayName(string? status) => status?.Trim().ToUpperInvariant() switch
        {
            Draft => "草稿",
            Submitted => "已報價",
            Withdrawn => "已撤回",
            _ => string.IsNullOrWhiteSpace(status) ? "尚未報價" : status
        };
    }
}
