using System;
using System.Globalization;

namespace GTec.Application.Common.Validation
{
    public static class ProjectNoYearResolver
    {
        public static bool TryResolveYear(string? projectNo, out string year)
        {
            year = string.Empty;
            var normalizedProjectNo = projectNo?.Trim();

            if (string.IsNullOrWhiteSpace(normalizedProjectNo) || normalizedProjectNo.Length < 2)
            {
                return false;
            }

            if (!char.IsDigit(normalizedProjectNo[0]) || !char.IsDigit(normalizedProjectNo[1]))
            {
                return false;
            }

            var shortYearText = normalizedProjectNo.Substring(0, 2);
            var shortYear = int.Parse(shortYearText, CultureInfo.InvariantCulture);
            year = (2000 + shortYear).ToString(CultureInfo.InvariantCulture);
            return true;
        }

        public static string ResolveYearOrThrow(string? projectNo, string fieldName = "專案編號")
        {
            if (TryResolveYear(projectNo, out var year))
            {
                return year;
            }

            throw new InvalidOperationException($"{fieldName}前兩碼必須為西元年度後兩碼，例如 26D001 會推算為 2026。");
        }

        public static bool IsYearMatched(string? projectNo, string? year)
        {
            return TryResolveYear(projectNo, out var resolvedYear)
                && string.Equals((year ?? string.Empty).Trim(), resolvedYear, StringComparison.Ordinal);
        }
    }
}
