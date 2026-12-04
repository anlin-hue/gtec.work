namespace GTec.Application.Procurement.PR
{
    public static class ProcurementCaseStatusCodes
    {
        public const string Open = "PROCUREMENT_OPEN";
        public const string Quotation = "PROCUREMENT_QUOTATION";
        public const string Comparison = "PROCUREMENT_COMPARISON";
        public const string Proposal = "PROCUREMENT_PROPOSAL";
        public const string Approved = "PROCUREMENT_APPROVED";
        public const string Ordered = "PROCUREMENT_ORDERED";
        public const string Contracting = "PROCUREMENT_CONTRACTING";
        public const string Receiving = "PROCUREMENT_RECEIVING";
        public const string Accepted = "PROCUREMENT_ACCEPTED";
        public const string Completed = "PROCUREMENT_COMPLETED";
        public const string Cancelled = "PROCUREMENT_CANCELLED";

        public static string GetDisplayName(string? status) => status?.Trim().ToUpperInvariant() switch
        {
            Open => "採購辦理中",
            Quotation => "詢價 / 報價",
            Comparison => "比價 / 議價",
            Proposal => "採購建議",
            Approved => "採購已核定",
            Ordered => "已建立採購單",
            Contracting => "下包合約辦理中",
            Receiving => "到貨驗收中",
            Accepted => "驗收完成",
            Completed => "已結案",
            Cancelled => "已取消",
            _ => string.IsNullOrWhiteSpace(status) ? "-" : status
        };
    }

    public static class PurchasePaymentRequestStatusCodes
    {
        public const string Draft = "DRAFT";
        public const string PendingApproval = "PENDING_APPROVAL";
        public const string SentToFinance = "SENT_TO_FINANCE";
        public const string Paid = "PAID";

        public static string GetDisplayName(string? status) => status?.Trim().ToUpperInvariant() switch
        {
            Draft => "草稿",
            PendingApproval => "待紙本簽核",
            SentToFinance => "簽核完成／已送財務",
            Paid => "財務已付款",
            _ => string.IsNullOrWhiteSpace(status) ? "-" : status
        };
    }

    public static class ProcurementResultTypes
    {
        public const string PurchaseOrder = "PURCHASE_ORDER";
        public const string Subcontract = "SUBCONTRACT";

        public static string GetDisplayName(string? resultType) => resultType?.Trim().ToUpperInvariant() switch
        {
            PurchaseOrder => "採購單 PO",
            Subcontract => "下包合約",
            _ => "尚未決定"
        };
    }
}
