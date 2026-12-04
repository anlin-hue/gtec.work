namespace GTec.Application.Procurement.PR
{
    public static class PurchaseOrderStatusCodes
    {
        public const string Draft = "DRAFT";
        public const string PendingApproval = "PENDING_APPROVAL";
        public const string Approved = "APPROVED";
        public const string Ordered = "ORDERED";
        public const string PartialReceived = "PARTIAL_RECEIVED";
        public const string Received = "RECEIVED";
        public const string Accepted = "ACCEPTED";
        public const string Completed = "COMPLETED";
        public const string Cancelled = "CANCELLED";

        public static string GetDisplayName(string? status) => status?.Trim().ToUpperInvariant() switch
        {
            Draft => "草稿",
            PendingApproval => "待紙本核准",
            Approved => "紙本已核准",
            Ordered => "已下單",
            PartialReceived => "部分到貨",
            Received => "全部到貨",
            Accepted => "驗收完成",
            Completed => "已結案",
            Cancelled => "已取消",
            _ => string.IsNullOrWhiteSpace(status) ? "-" : status
        };
    }
}
