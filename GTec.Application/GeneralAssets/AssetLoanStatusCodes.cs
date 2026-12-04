namespace GTec.Application.GeneralAssets
{
    public static class AssetLoanStatusCodes
    {
        public const string Borrowed = "BORROWED";
        public const string Returned = "RETURNED";
        public const string OverdueFilter = "OVERDUE";

        public static bool IsOpen(string? statusCode)
            => string.Equals(statusCode, Borrowed, StringComparison.OrdinalIgnoreCase);
    }

    public static class AssetLoanText
    {
        public static string StatusName(string? statusCode, bool isOverdue = false)
        {
            if (isOverdue && string.Equals(statusCode, AssetLoanStatusCodes.Borrowed, StringComparison.OrdinalIgnoreCase))
            {
                return "已逾期";
            }

            return statusCode switch
            {
                AssetLoanStatusCodes.Borrowed => "借用中",
                AssetLoanStatusCodes.Returned => "已歸還",
                _ => statusCode ?? "-"
            };
        }
    }
}
