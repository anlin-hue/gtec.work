namespace GTec.Application.GeneralAssets
{
    public static class AssetMaintenanceStatusCodes
    {
        public const string Requested = "REQUESTED";
        public const string InProgress = "IN_PROGRESS";
        public const string Completed = "COMPLETED";
        public const string Cancelled = "CANCELLED";

        public static bool IsOpen(string? statusCode)
            => string.Equals(statusCode, Requested, StringComparison.OrdinalIgnoreCase)
               || string.Equals(statusCode, InProgress, StringComparison.OrdinalIgnoreCase);
    }

    public static class AssetMaintenanceText
    {
        public static string StatusName(string? statusCode) => statusCode switch
        {
            AssetMaintenanceStatusCodes.Requested => "待處理",
            AssetMaintenanceStatusCodes.InProgress => "維修中",
            AssetMaintenanceStatusCodes.Completed => "已完成",
            AssetMaintenanceStatusCodes.Cancelled => "已取消",
            _ => statusCode ?? "-"
        };
    }
}
