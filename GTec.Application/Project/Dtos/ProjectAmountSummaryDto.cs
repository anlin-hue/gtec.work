namespace GTec.Application.Project.Dtos
{
    /// <summary>
    /// 專案金額統計 DTO。
    /// 即時統計：合約 / 預算 / 請款等目前狀態，供 Overview、List、Detail、Finance、Report 共用。
    /// 有效資料：合約、請款、估驗均由統計服務以白名單狀態納入，避免草稿與取消資料混入。
    /// 財務公式：收入端合約金額優先採上包合約；無上包時 fallback 到全部有效合約。
    /// 歷史快照：預算版本的 ContractAmountSnapshot 應在建立預算時寫入，不應隨即時統計自動改寫。
    /// </summary>
    public class ProjectAmountSummaryDto
    {
        public int ProjectId { get; set; }

        public decimal OriginalContractAmount { get; set; }
        public decimal CurrentContractAmount { get; set; }
        public int EffectiveContractCount { get; set; }

        public decimal OwnerOriginalContractAmount { get; set; }
        public decimal OwnerCurrentContractAmount { get; set; }
        public int OwnerContractCount { get; set; }

        public decimal SubcontractOriginalAmount { get; set; }
        public decimal SubcontractCurrentAmount { get; set; }
        public int SubcontractCount { get; set; }

        public decimal OtherOriginalContractAmount { get; set; }
        public decimal OtherCurrentContractAmount { get; set; }
        public int OtherContractCount { get; set; }

        public decimal ChangeAmount { get; set; }
        public decimal BilledAmount { get; set; }
        public decimal OwnerBilledAmount { get; set; }
        public decimal SubcontractValuationAmount { get; set; }
        public decimal RevenueOriginalContractAmount { get; set; }
        public decimal RevenueContractAmount { get; set; }
        public decimal RevenueBilledAmount { get; set; }
        public decimal EstimatedGrossProfit { get; set; }
        public decimal? EstimatedGrossMarginRate { get; set; }
        public decimal BudgetGrossProfit { get; set; }
        public decimal? BudgetGrossMarginRate { get; set; }
        public decimal UnbilledAmount { get; set; }
        public int UnbilledContractCount { get; set; }
        public decimal OverdueReceivableAmount { get; set; }
        public int OverdueReceivableCount { get; set; }
        public decimal BillingCompletionPercent { get; set; }
        public decimal? BillingCompletionRate { get; set; }

        public decimal BudgetAmount { get; set; }
        public int? CurrentBudgetId { get; set; }
        public string? CurrentBudgetNo { get; set; }
        public string? CurrentBudgetName { get; set; }
        public int? CurrentBudgetVersion { get; set; }
        public int CurrentBudgetItemCount { get; set; }
        public string? CurrentBudgetReference { get; set; }
        public decimal BudgetCoveragePercent { get; set; }
        public decimal? BudgetCoverageRate { get; set; }

        public static ProjectAmountSummaryDto Empty(int projectId) => new() { ProjectId = projectId };
    }
}
