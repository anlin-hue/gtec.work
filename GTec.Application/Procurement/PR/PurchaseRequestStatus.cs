using System;

namespace GTec.Application.Procurement.PR
{
    public static class PurchaseRequestStatusCodes
    {
        public const string Draft = "PR_DRAFT";
        public const string PendingPaperApproval = "PR_PENDING_PAPER_APPROVAL";
        public const string Returned = "PR_RETURNED";
        public const string ProcurementStarted = "PR_PROCUREMENT_STARTED";
        public const string ProcurementProcessing = ProcurementStarted;
        public const string Approved = "PR_APPROVED";
        public const string Ordered = "PR_ORDERED";
        public const string Completed = "PR_COMPLETED";
        public const string Cancelled = "PR_CANCELLED";
        public const string Submitted = PendingPaperApproval;
        public const string Rejected = Returned;

        // 相容既有資料庫舊狀態代碼，避免 DRAFT／RETURNED 被新版 PR_* 常數誤判。
        public static bool IsDraft(string? status) => Matches(status, Draft, "DRAFT");
        public static bool IsReturned(string? status) => Matches(status, Returned, "RETURNED", "REJECTED", "PR_REJECTED");
        public static bool IsSubmitted(string? status) => Matches(status, Submitted, "SUBMITTED", "PENDING_PAPER_APPROVAL");
        public static bool IsApproved(string? status) => Matches(status, Approved, "APPROVED");
        public static bool IsProcurementStarted(string? status) => Matches(status, ProcurementStarted, "PROCUREMENT_STARTED", "PR_PROCUREMENT_PROCESSING");
        public static bool IsEditableByOwner(string? status) => IsDraft(status) || IsReturned(status);

        private static bool Matches(string? status, params string[] candidates)
        {
            var value = status?.Trim();
            if (string.IsNullOrWhiteSpace(value)) return false;
            foreach (var candidate in candidates)
            {
                if (string.Equals(value, candidate, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
    }
}
