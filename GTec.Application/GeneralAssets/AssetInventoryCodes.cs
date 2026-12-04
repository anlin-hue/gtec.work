namespace GTec.Application.GeneralAssets
{
    public static class AssetInventoryScopeCodes
    {
        public const string All = "ALL";
        public const string Location = "LOCATION";
        public const string Group = "GROUP";
        public const string Category = "CATEGORY";
    }

    public static class AssetInventoryStatusCodes
    {
        public const string InProgress = "IN_PROGRESS";
        public const string Completed = "COMPLETED";
    }

    public static class AssetInventoryResultCodes
    {
        public const string Normal = "NORMAL";
        public const string NotFound = "NOT_FOUND";
        public const string EmployeeMismatch = "EMPLOYEE_MISMATCH";
        public const string LocationMismatch = "LOCATION_MISMATCH";
        public const string ConditionAbnormal = "CONDITION_ABNORMAL";
        public const string Other = "OTHER";

        public static bool IsDifference(string? code)
            => !string.IsNullOrWhiteSpace(code)
               && !string.Equals(code, Normal, StringComparison.OrdinalIgnoreCase);

        public static bool RequiresMovement(string? code)
            => string.Equals(code, EmployeeMismatch, StringComparison.OrdinalIgnoreCase)
               || string.Equals(code, LocationMismatch, StringComparison.OrdinalIgnoreCase);
    }

    public static class AssetInventoryText
    {
        public static string ScopeName(string? code) => code?.ToUpperInvariant() switch
        {
            AssetInventoryScopeCodes.All => "全部資產",
            AssetInventoryScopeCodes.Location => "指定所在地點",
            AssetInventoryScopeCodes.Group => "指定資產群組",
            AssetInventoryScopeCodes.Category => "指定資產類別",
            _ => code ?? "-"
        };

        public static string StatusName(string? code) => code?.ToUpperInvariant() switch
        {
            AssetInventoryStatusCodes.InProgress => "進行中",
            AssetInventoryStatusCodes.Completed => "已結案",
            _ => code ?? "-"
        };

        public static string ResultName(string? code) => code?.ToUpperInvariant() switch
        {
            AssetInventoryResultCodes.Normal => "正常",
            AssetInventoryResultCodes.NotFound => "找不到",
            AssetInventoryResultCodes.EmployeeMismatch => "使用人不符",
            AssetInventoryResultCodes.LocationMismatch => "所在地點不符",
            AssetInventoryResultCodes.ConditionAbnormal => "設備狀況異常",
            AssetInventoryResultCodes.Other => "其他差異",
            _ => "未盤點"
        };
    }
}
