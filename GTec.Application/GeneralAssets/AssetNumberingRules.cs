namespace GTec.Application.GeneralAssets
{
    public static class AssetNumberingRules
    {
        public const string DefaultCompanyCode = "GTEC";

        private static readonly IReadOnlyDictionary<string, string> CompanyPrefixes =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["GTEC"] = "GTC"
            };

        private static readonly IReadOnlyDictionary<string, string> CategoryPrefixes =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["NOTEBOOK"] = "CNB",
                ["DESKTOP"] = "CPC",
                ["MONITOR"] = "CMO",
                ["PRINTER"] = "CPR",
                ["NAS"] = "CNA",
                ["NETWORK"] = "CNE",
                ["FIREWALL"] = "CFW",
                ["PBX"] = "CPB",
                ["VIDEO_CONFERENCE"] = "CVC",
                ["OTHER"] = "COT",

                // GENERAL / 辦公家具
                ["OFFICE_DESK"] = "GDK",
                ["OFFICE_CHAIR"] = "GCH",
                ["MEETING_TABLE"] = "GMT",
                ["MEETING_CHAIR"] = "GMC",
                ["FILE_CABINET"] = "GFC",
                ["MOBILE_PEDESTAL"] = "GMP",
                ["SOFA"] = "GSF",
                ["COFFEE_TABLE"] = "GCT",
                ["SHELF"] = "GSH",
                ["OTHER_FURNITURE"] = "GOF",

                // GENERAL / 辦公設備
                ["SHREDDER"] = "GSD",
                ["PROJECTOR"] = "GPJ",
                ["LARGE_DISPLAY"] = "GLD",
                ["TELEVISION"] = "GTV",
                ["WATER_DISPENSER"] = "GWD",
                ["REFRIGERATOR"] = "GRF",
                ["MICROWAVE"] = "GMW",
                ["COFFEE_MACHINE"] = "GCM",
                ["FAN"] = "GFN",
                ["DEHUMIDIFIER"] = "GDH",
                ["AIR_PURIFIER"] = "GAP",
                ["ROBOT_VACUUM"] = "GRV",
                ["OTHER_OFFICE_EQUIPMENT"] = "GOE"
            };

        public static bool TryGetCompanyPrefix(string companyCode, out string prefix)
        {
            if (CompanyPrefixes.TryGetValue(companyCode, out var value))
            {
                prefix = value;
                return true;
            }

            prefix = string.Empty;
            return false;
        }

        public static bool TryGetCategoryPrefix(string categoryCode, out string prefix)
        {
            if (CategoryPrefixes.TryGetValue(categoryCode, out var value))
            {
                prefix = value;
                return true;
            }

            prefix = string.Empty;
            return false;
        }

        public static bool IsComputerCategory(string? categoryCode)
            => string.Equals(categoryCode, "NOTEBOOK", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(categoryCode, "DESKTOP", StringComparison.OrdinalIgnoreCase);

        public static char GetMonthCode(int month)
        {
            if (month < 1 || month > 12)
            {
                throw new ArgumentOutOfRangeException(nameof(month));
            }

            return (char)('A' + month - 1);
        }
    }
}
