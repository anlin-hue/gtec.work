namespace GTec.Application.Project
{
    /// <summary>
    /// 專案主檔舊版手動金額欄位清單。
    /// 這些欄位僅保留作為資料庫相容、歷史查核與後續擴充備用，不應再作為 Overview / List / Finance / Report 的統計來源。
    /// </summary>
    public static class ProjectLegacyAmountFieldNames
    {
        public const string BudgetAmount = "Project.BudgetAmount";
        public const string ContractAmountOrig = "Project.ContractAmountOrig";
        public const string ContractAmountLocal = "Project.ContractAmountLocal";
        public const string GrossMarginRate = "Project.GrossMarginRate";

        public const string CompatibilityOnlyNotice = "舊版保留資料，僅供歷史查核或後續擴充參考；不參與目前統計。";
    }
}
