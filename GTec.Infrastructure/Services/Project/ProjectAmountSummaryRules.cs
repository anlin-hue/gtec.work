using GTec.Application.Project;

namespace GTec.Infrastructure.Services.Project
{
    /// <summary>
    /// 專案金額統計共用規則。
    /// 即時統計統一採白名單狀態，避免草稿、審核中、取消或終止資料混入 Overview / List / Finance / Report。
    /// </summary>
    internal static class ProjectAmountSummaryRules
    {
        public static readonly string[] EffectiveContractStatusCodes = ProjectAmountSummaryRuleCodes.EffectiveContractStatusCodes;

        public static readonly string[] EffectiveBillingStatusCodes = ProjectAmountSummaryRuleCodes.EffectiveBillingStatusCodes;

        public static readonly string[] OverdueReceivableBillingStatusCodes = ProjectAmountSummaryRuleCodes.OverdueReceivableBillingStatusCodes;

        public static readonly string[] EffectiveValuationStatusCodes = ProjectAmountSummaryRuleCodes.EffectiveValuationStatusCodes;

        public static readonly string[] EffectiveBudgetStatusCodes = ProjectAmountSummaryRuleCodes.EffectiveBudgetStatusCodes;

        public static bool IsEffectiveContract(string? statusCode)
        {
            var normalized = Normalize(statusCode);
            return EffectiveContractStatusCodes.Contains(normalized, StringComparer.OrdinalIgnoreCase);
        }

        public static bool IsEffectiveBilling(string? statusCode)
        {
            var normalized = Normalize(statusCode);
            return EffectiveBillingStatusCodes.Contains(normalized, StringComparer.OrdinalIgnoreCase);
        }

        public static bool IsEffectiveValuation(string? statusCode)
        {
            var normalized = Normalize(statusCode);
            return EffectiveValuationStatusCodes.Contains(normalized, StringComparer.OrdinalIgnoreCase);
        }

        public static bool IsEffectiveBudget(string? statusCode)
        {
            var normalized = Normalize(statusCode);
            return EffectiveBudgetStatusCodes.Contains(normalized, StringComparer.OrdinalIgnoreCase);
        }

        private static string Normalize(string? statusCode)
        {
            return (statusCode ?? string.Empty).Trim().ToUpperInvariant();
        }
    }
}
