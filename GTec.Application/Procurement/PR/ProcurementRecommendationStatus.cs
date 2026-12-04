namespace GTec.Application.Procurement.PR
{
    public static class ProcurementRecommendationStatusCodes
    {
        public const string Draft = "DRAFT";
        public const string PaperApprovalPending = "PAPER_APPROVAL_PENDING";
        public const string Returned = "RETURNED";
        public const string Approved = "APPROVED";

        public static string GetDisplayName(string? status) => status?.Trim().ToUpperInvariant() switch
        {
            Draft => "草稿",
            PaperApprovalPending => "紙本核准中",
            Returned => "退回修改",
            Approved => "採購核定",
            _ => string.IsNullOrWhiteSpace(status) ? "尚未建立" : status
        };
    }
}
