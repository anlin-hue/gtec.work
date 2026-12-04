namespace GTec.Application.Project
{
    /// <summary>
    /// 專案金額統計共用白名單狀態。
    /// 供統計服務、查詢排序與 Overview / Finance 等頁面共用，避免各處自行判斷有效資料。
    /// </summary>
    public static class ProjectAmountSummaryRuleCodes
    {
        public static readonly string[] EffectiveContractStatusCodes =
        {
            "SIGNED",
            "ACTIVE",
            "COMPLETED"
        };

        public static readonly string[] EffectiveBillingStatusCodes =
        {
            "SUBMITTED",
            "APPROVED",
            "INVOICED",
            "PAID"
        };

        public static readonly string[] OverdueReceivableBillingStatusCodes =
        {
            "SUBMITTED",
            "APPROVED",
            "INVOICED"
        };

        public static readonly string[] EffectiveValuationStatusCodes =
        {
            "SUBMITTED",
            "APPROVED",
            "PAYABLE",
            "PAID"
        };

        public static readonly string[] EffectiveBudgetStatusCodes =
        {
            "APPROVED",
            "LOCKED"
        };
    }
}
