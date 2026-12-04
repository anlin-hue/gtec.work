namespace GTec.Application.GeneralAssets
{
    /// <summary>
    /// 資產領域代碼。共用資產主檔以此欄位區分不同資產業務領域。
    /// </summary>
    public static class AssetDomainCodes
    {
        public const string It = "IT";
        public const string General = "GENERAL";
        public const string Engineering = "ENGINEERING";
        public const string Vehicle = "VEHICLE";

        public static bool IsKnown(string? code)
        {
            var normalized = code?.Trim().ToUpperInvariant();
            return normalized == It
                || normalized == General
                || normalized == Engineering
                || normalized == Vehicle;
        }
    }

    public static class AssetDomainText
    {
        public static string Name(string? code) => code?.Trim().ToUpperInvariant() switch
        {
            AssetDomainCodes.It => "電腦資產",
            AssetDomainCodes.General => "總務資產",
            AssetDomainCodes.Engineering => "工程資產",
            AssetDomainCodes.Vehicle => "車輛資產",
            _ => code ?? "-"
        };
    }
}
