namespace GTec.Application.Project
{
    /// <summary>
    /// 專案金額統計來源說明文字。
    /// 統一供專案、合約、預算、財務與報表頁面顯示，避免各畫面自行描述造成誤解。
    /// </summary>
    public static class ProjectAmountSummarySourceLabels
    {
        public const string EffectiveContractStatusText = "有效合約狀態：SIGNED / ACTIVE / COMPLETED。";
        public const string EffectiveBillingStatusText = "有效請款狀態：SUBMITTED / APPROVED / INVOICED / PAID。";
        public const string EffectiveValuationStatusText = "有效估驗狀態：SUBMITTED / APPROVED / PAID。";
        public const string CurrentBudgetStatusText = "目前有效預算版本：IsCurrent = true，且狀態為 APPROVED / LOCKED。";
        public const string LegacyProjectAmountField = "舊版保留資料，僅供歷史查核或後續擴充參考；不參與目前合約、預算與財務統計。";

        public const string RevenueContractAmount = "由合約資料統計，優先納入有效上包合約；若無上包合約，則以全部有效合約合計。";
        public const string RevenueOriginalContractAmount = "由合約資料統計，優先納入有效上包合約原始金額；若無上包合約，則以全部有效合約原始金額合計。";
        public const string CurrentContractAmount = "由合約資料統計，取有效合約目前金額；優先採變更後金額，其次為合約金額 / 總金額 / 原始金額。";
        public const string BudgetAmount = "由預算資料統計，僅納入目前有效且已核准 / 鎖定的預算版本有效項目。";
        public const string BillingAmount = "由請款資料統計，僅納入有效請款紀錄。";
        public const string OverdueReceivableAmount = "由請款資料統計，僅納入已送出 / 已核准 / 已開立且逾期未收款紀錄。";
        public const string BudgetContractSnapshot = "建立預算時由當下有效收入端合約目前金額自動帶入，作為此預算版本的歷史快照；後續合約異動不會自動改寫。";
        public const string BudgetGrossMargin = "由收入端合約金額與目前有效預算版本統計；無收入端合約金額時顯示「-」。";
        public const string EstimatedGrossMargin = "由收入端合約金額與有效下包合約金額統計；無收入端合約金額時顯示「-」。";
    }
}
