namespace GTec.Procurix.Web.Models.Home
{
    public class ProcurementLabPageViewModel
    {
        public string ScenarioCode { get; set; } = "S01";
        public string ScenarioName { get; set; } = string.Empty;
        public string ScenarioPurpose { get; set; } = string.Empty;
        public string ScenarioEffect { get; set; } = string.Empty;
        public string ScenarioFlow { get; set; } = string.Empty;
        public int MinStepCount { get; set; }
        public int MaxStepCount { get; set; }
        public string SystemVersion { get; set; } = string.Empty;
        public bool IsOpenAiConfigured { get; set; }
        public string OpenAiModel { get; set; } = string.Empty;
        public bool IsDeepSeekConfigured { get; set; }
        public string DeepSeekModel { get; set; } = string.Empty;
        public bool IsAnyAiConfigured => IsOpenAiConfigured || IsDeepSeekConfigured;
        public string? InitialLabJson { get; set; }
        public long? InitialLabId { get; set; }
        public int ReusableLabCount { get; set; }
    }



    public class ProcurementLabPoolIndexViewModel
    {
        public string ScenarioCode { get; set; } = string.Empty;
        public string ScenarioName { get; set; } = string.Empty;
        public string Keyword { get; set; } = string.Empty;
        public bool? Enabled { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public int TotalCount { get; set; }
        public int EnabledCount { get; set; }
        public IReadOnlyList<ProcurementLabPoolRowViewModel> Rows { get; set; } = Array.Empty<ProcurementLabPoolRowViewModel>();
        public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)Math.Max(1, PageSize)));
        public int FromRow => TotalCount == 0 ? 0 : ((PageIndex - 1) * PageSize) + 1;
        public int ToRow => Math.Min(TotalCount, PageIndex * PageSize);
    }

    public class ProcurementLabPoolRowViewModel
    {
        public long Id { get; set; }
        public string SystemVersion { get; set; } = string.Empty;
        public string PromptVersion { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public long TotalTokens { get; set; }
        public decimal? EstimatedCostUsd { get; set; }
        public decimal? EstimatedCostTwd { get; set; }
        public bool IsEnabled { get; set; }
        public DateTime CreatedAt { get; set; }
        public string CreatedByName { get; set; } = string.Empty;
    }

    public class ProcurementLabStepPlanItem
    {
        public int StepNo { get; init; }
        public string FlowNode { get; init; } = string.Empty;
        public string Title { get; init; } = string.Empty;
        public string Instruction { get; init; } = string.Empty;
    }

    public class ProcurementLabScenarioDefinition
    {
        public string Code { get; init; } = string.Empty;
        public string Category { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string Purpose { get; init; } = string.Empty;
        public string Effect { get; init; } = string.Empty;
        public string Flow { get; init; } = string.Empty;
        public IReadOnlyList<string> RequiredFlowNodes { get; init; } = Array.Empty<string>();
        public int MinStepCount { get; init; }
        public int MaxStepCount { get; init; }
        public bool RequiresProject { get; init; }
        public bool RequiresCompany { get; init; }
        public bool IsEnabled { get; init; }
    }

    public static class ProcurementLabScenarioCatalog
    {
        private static readonly IReadOnlyDictionary<string, ProcurementLabScenarioDefinition> Items =
            new Dictionary<string, ProcurementLabScenarioDefinition>(StringComparer.OrdinalIgnoreCase)
            {
                ["S01"] = new()
                {
                    Code = "S01",
                    Category = "基本 1 對 1",
                    Name = "非專案請購 1 對 1一般採購",
                    Purpose = "建立 1 筆非專案請購、1 個品項、1 家得標廠商、1 張一般 PO。逐步確認 PR／採購案件／詢價／採購建議／PO／驗收／請款／付款狀態皆正確；付款後再確認最後履約物件完成時自動同步結案。",
                    Effect = "PO 顯示已結案；採購案件與請購單同步結案；StatusLog 可完整追溯，且已結案資料唯讀。",
                    Flow = "成本中心請購 → 紙本核准 → 採購接手 → 第一輪詢價／比價 → 採購建議核准 → PO → 到貨／驗收 → 請款 → 財務付款 → 結案",
                    RequiredFlowNodes = new[] { "成本中心請購", "紙本核准", "採購接手", "第一輪詢價／比價", "採購建議核准", "PO", "到貨／驗收", "請款", "財務付款", "結案" },
                    MinStepCount = 10,
                    MaxStepCount = 18,
                    RequiresProject = false,
                    IsEnabled = true
                },
                ["S02"] = new()
                {
                    Code = "S02",
                    Category = "基本 1 對 1",
                    Name = "專案請購 1 對 1一般採購",
                    Purpose = "以 Project 歸屬建立 1 筆請購並完整走完一般採購。沿途驗證 PM／PA／SITE／採購／財務的欄位可見性、專案金額與文件來源。",
                    Effect = "專案關聯、權限、金額與狀態一致；最後 PO、採購案件與請購單皆進入正確終態。",
                    Flow = "專案請購 → 紙本核准 → 採購接手 → 詢比議價 → 採購建議 → PO → 驗收 → 請款 → 付款 → 結案",
                    RequiredFlowNodes = new[] { "專案請購", "紙本核准", "採購接手", "詢比議價", "採購建議", "PO", "驗收", "請款", "付款", "結案" },
                    MinStepCount = 10,
                    MaxStepCount = 18,
                    RequiresProject = true,
                    IsEnabled = true
                },
                ["S03"] = new()
                {
                    Code = "S03",
                    Category = "基本 1 對 1",
                    Name = "專案請購 1 對 1轉下包合約",
                    Purpose = "建立 1 筆專案請購，選商後建立 PO 並轉下包合約。至少執行 2 期估驗，最後一期標記完工／尾款；所有估驗付款後開啟結案 Checklist 並執行確定結案。",
                    Effect = "下包合約已結案且唯讀；對應 PO 顯示合約已結案；若為最後履約物件，採購案件與請購單同步結案。",
                    Flow = "專案請購 → 採購 → PO → 轉下包合約 → 多期估驗 → 完工／尾款估驗 → 各期付款 → 合約結案 → 整案結案",
                    RequiredFlowNodes = new[] { "專案請購", "採購", "PO", "轉下包合約", "多期估驗", "完工／尾款估驗", "各期付款", "合約結案", "整案結案" },
                    MinStepCount = 9,
                    MaxStepCount = 17,
                    RequiresProject = true,
                    IsEnabled = true
                },
                ["S04"] = new()
                {
                    Code = "S04",
                    Category = "詢比議價",
                    Name = "二輪詢價後完整一般採購",
                    Purpose = "第一輪完成後不定案，建立第二輪；第二輪完成選商後繼續走完 PO 到結案。確認未定案品項正確帶入下一輪、第一輪歷程不被覆蓋。",
                    Effect = "詢價輪次與定案來源完整；最終 PO、案件、請購正常結案。",
                    Flow = "請購 → 第一輪詢價未定案 → 第二輪詢價定案 → 採購建議 → PO → 驗收 → 請款 → 付款 → 結案",
                    RequiredFlowNodes = new[] { "請購", "第一輪詢價未定案", "第二輪詢價定案", "採購建議", "PO", "驗收", "請款", "付款", "結案" },
                    MinStepCount = 9,
                    MaxStepCount = 17,
                    RequiresProject = false,
                    IsEnabled = true
                },
                ["S05"] = new()
                {
                    Code = "S05",
                    Category = "詢比議價",
                    Name = "三輪詢價後完整一般採購",
                    Purpose = "連續建立三輪詢價，前兩輪皆不定案，第三輪完成選商後走完後續流程。確認最多三輪限制與每輪完成條件。",
                    Effect = "第三輪可正常定案，不能建立第四輪；後續履約與整案結案正常。",
                    Flow = "請購 → 第一輪 → 第二輪 → 第三輪定案 → 採購建議 → PO → 驗收 → 請款 → 付款 → 結案",
                    RequiredFlowNodes = new[] { "請購", "第一輪", "第二輪", "第三輪定案", "採購建議", "PO", "驗收", "請款", "付款", "結案" },
                    MinStepCount = 10,
                    MaxStepCount = 18,
                    RequiresProject = false,
                    IsEnabled = true
                },
                ["S06"] = new()
                {
                    Code = "S06",
                    Category = "詢比議價",
                    Name = "多品項分輪定案後完整採購",
                    Purpose = "同一請購建立多個品項，第一輪只定案部分品項，其餘進第二輪。確認已定案品項不再出現在下一輪，最後依定案結果建立 PO 並全部履約完成。",
                    Effect = "所有品項只有一個有效定案來源；所有 PO 完成後才允許案件／請購結案。",
                    Flow = "多品項請購 → 第一輪部分品項定案 → 剩餘品項第二輪定案 → 多 PO → 各自履約／付款 → 整案結案",
                    RequiredFlowNodes = new[] { "多品項請購", "第一輪部分品項定案", "剩餘品項第二輪定案", "多 PO", "各自履約／付款", "整案結案" },
                    MinStepCount = 6,
                    MaxStepCount = 14,
                    RequiresProject = false,
                    IsEnabled = true
                },
                ["S07"] = new()
                {
                    Code = "S07",
                    Category = "分批採購",
                    Name = "請購 10，先採 8 再採 2",
                    Purpose = "同一請購品項數量 10。第一次只採購 8，確認剩餘可採購量為 2 且整案不可提前結案；第二次再採 2，兩張 PO 分別完成驗收、請款與付款。",
                    Effect = "累計有效採購量正好 10；第一批完成時案件仍未結案；第二批完成後 PO、案件、請購進入終態。",
                    Flow = "請購 Qty 10 → 第一批採購 Qty 8 → PO1 履約／付款 → 第二批採購 Qty 2 → PO2 履約／付款 → 整案結案",
                    RequiredFlowNodes = new[] { "請購 Qty 10", "第一批採購 Qty 8", "PO1 履約／付款", "第二批採購 Qty 2", "PO2 履約／付款", "整案結案" },
                    MinStepCount = 6,
                    MaxStepCount = 14,
                    RequiresProject = false,
                    IsEnabled = true
                },
                ["S08"] = new()
                {
                    Code = "S08",
                    Category = "分批採購",
                    Name = "請購 10，A 廠商 8＋B 廠商 2",
                    Purpose = "同一品項拆給兩家廠商。確認每家 PO 的來源品項、數量、成交價與剩餘可採量；並在已採 8 時嘗試再採 3，應被阻擋後改為 2。",
                    Effect = "總有效採購量不得超過 10；兩張 PO 均完成後才同步結案。",
                    Flow = "請購 Qty 10 → 分商定案 → A 廠商 PO Qty 8 → B 廠商 PO Qty 2 → 各自履約／付款 → 整案結案",
                    RequiredFlowNodes = new[] { "請購 Qty 10", "分商定案", "A 廠商 PO Qty 8", "B 廠商 PO Qty 2", "各自履約／付款", "整案結案" },
                    MinStepCount = 6,
                    MaxStepCount = 14,
                    RequiresProject = false,
                    IsEnabled = true
                },
                ["S09"] = new()
                {
                    Code = "S09",
                    Category = "分商／多品項",
                    Name = "多品項分不同廠商完整採購",
                    Purpose = "至少建立 3 個請購品項，分別由不同廠商承作。確認採購建議與 PO 正確拆分，且每個品項的請購量、已採量與剩餘量獨立計算。",
                    Effect = "多張 PO 來源正確且互不干擾；最後一張完成前案件不結案，全部完成後同步結案。",
                    Flow = "多品項請購 → 各品項不同廠商定案 → 多張 PO → 各自驗收／請款／付款 → 整案結案",
                    RequiredFlowNodes = new[] { "多品項請購", "各品項不同廠商定案", "多張 PO", "各自驗收／請款／付款", "整案結案" },
                    MinStepCount = 5,
                    MaxStepCount = 13,
                    RequiresProject = false,
                    IsEnabled = true
                },
                ["S10"] = new()
                {
                    Code = "S10",
                    Category = "混合履約",
                    Name = "一般 PO＋下包合約混合完整流程",
                    Purpose = "同一採購案件同時保留一般 PO 與轉下包合約 PO。先完成其中一路，確認採購案件仍不得結案；再完成另一履約物件並執行合約結案。",
                    Effect = "各履約路徑狀態獨立；只有所有一般 PO 與下包合約皆完成後，案件／請購才同步結案。",
                    Flow = "同一請購／案件 → 一部分一般 PO → 一部分 PO 轉下包合約 → 一般 PO 驗收付款＋合約多期估驗付款 → 合約結案 → 整案結案",
                    RequiredFlowNodes = new[] { "同一請購／案件", "一部分一般 PO", "一部分 PO 轉下包合約", "一般 PO 驗收付款＋合約多期估驗付款", "合約結案", "整案結案" },
                    MinStepCount = 6,
                    MaxStepCount = 14,
                    RequiresProject = true,
                    IsEnabled = true
                },
                ["S11"] = new()
                {
                    Code = "S11",
                    Category = "多 PO",
                    Name = "同案件多張一般 PO 分別付款",
                    Purpose = "同一採購案件建立至少 3 張一般 PO。每張分別驗收與付款，每完成一張都檢查案件仍維持進行中；最後一張付款完成後檢查終態同步。",
                    Effect = "已付款 PO 不被錯誤顯示成案件已完成前的終態；最後一張完成後所有符合條件 PO 顯示已結案。",
                    Flow = "請購 → 分拆成多張一般 PO → PO1 付款 → PO2 付款 → PO3 付款 → 整案結案",
                    RequiredFlowNodes = new[] { "請購", "分拆成多張一般 PO", "PO1 付款", "PO2 付款", "PO3 付款", "整案結案" },
                    MinStepCount = 6,
                    MaxStepCount = 14,
                    RequiresProject = false,
                    IsEnabled = true
                },
                ["S12"] = new()
                {
                    Code = "S12",
                    Category = "分批履約",
                    Name = "單一 PO 分批到貨／驗收後完整結案",
                    Purpose = "建立數量型 PO，先只完成部分到貨與驗收，確認剩餘數量與請款限制；再完成剩餘驗收後進請款付款。",
                    Effect = "部分驗收不能提前視為 PO 完成；全部驗收與付款後才能進入終態。",
                    Flow = "請購 → PO → 第一次部分到貨／驗收 → 第二次完成剩餘到貨／驗收 → 請款 → 付款 → 結案",
                    RequiredFlowNodes = new[] { "請購", "PO", "第一次部分到貨／驗收", "第二次完成剩餘到貨／驗收", "請款", "付款", "結案" },
                    MinStepCount = 7,
                    MaxStepCount = 15,
                    RequiresProject = false,
                    IsEnabled = true
                },
                ["S13"] = new()
                {
                    Code = "S13",
                    Category = "多次請款",
                    Name = "同一一般 PO 多次請款／付款",
                    Purpose = "同一 PO 建立至少 2 次有效請款。第一筆付款後確認 PO 不提前結案；第二筆完成後確認累計應付／已付金額、PaidAt 與狀態。",
                    Effect = "每次付款資料獨立可追溯；最後應付款完成後才允許 PO／案件／請購終結。",
                    Flow = "請購 → PO → 驗收 → 第一次請款／付款 → 第二次請款／付款 → 最終結案",
                    RequiredFlowNodes = new[] { "請購", "PO", "驗收", "第一次請款／付款", "第二次請款／付款", "最終結案" },
                    MinStepCount = 6,
                    MaxStepCount = 14,
                    RequiresProject = false,
                    IsEnabled = true
                },
                ["S14"] = new()
                {
                    Code = "S14",
                    Category = "退回重送",
                    Name = "請購退回修正後走完整流程",
                    Purpose = "請購第一次送簽後執行退回並填原因，修改後再次送簽。確認原編號、退回原因與歷程保留，後續走完整採購直到結案。",
                    Effect = "退回不造成重複請購或遺失資料；最終狀態與 StatusLog 完整。",
                    Flow = "請購建立 → 送簽退回 → 修改 → 再送簽 → 採購 → PO → 驗收 → 請款 → 付款 → 結案",
                    RequiredFlowNodes = new[] { "請購建立", "送簽退回", "修改", "再送簽", "採購", "PO", "驗收", "請款", "付款", "結案" },
                    MinStepCount = 10,
                    MaxStepCount = 18,
                    RequiresProject = false,
                    IsEnabled = true
                },
                ["S15"] = new()
                {
                    Code = "S15",
                    Category = "退回重送",
                    Name = "採購建議退回修正後走完整流程",
                    Purpose = "採購建議第一次送核後退回，修正選商／說明後重新核准。確認不會提前或重複產生正式 PO，再完成後續履約。",
                    Effect = "採購建議歷程完整且正式 PO 唯一；最終整案正常結案。",
                    Flow = "請購 → 詢比議價 → 採購建議退回 → 修正再核准 → PO → 履約 → 請款 → 付款 → 結案",
                    RequiredFlowNodes = new[] { "請購", "詢比議價", "採購建議退回", "修正再核准", "PO", "履約", "請款", "付款", "結案" },
                    MinStepCount = 9,
                    MaxStepCount = 17,
                    RequiresProject = false,
                    IsEnabled = true
                },
                ["S16"] = new()
                {
                    Code = "S16",
                    Category = "作廢重採",
                    Name = "PO 作廢後釋放數量再採購至結案",
                    Purpose = "先建立有效 PO，再於未付款且允許的狀態作廢並輸入原因。確認作廢 PO 不列入有效採購量、原請購數量重新釋放可採，之後重新採購建立新 PO 並完成履約到結案。",
                    Effect = "作廢資料與原因完整保留且不計入已採量；新 PO 可正常完成驗收、請款與付款，最後採購案件與請購單同步結案。",
                    Flow = "請購 → 建立 PO → 未付款前作廢 → 採購數量釋放 → 重新採購／新 PO → 驗收 → 請款 → 付款 → 結案",
                    RequiredFlowNodes = new[] { "請購", "建立 PO", "未付款前作廢", "採購數量釋放", "重新採購／新 PO", "驗收", "請款", "付款", "結案" },
                    MinStepCount = 9,
                    MaxStepCount = 18,
                    RequiresProject = false,
                    RequiresCompany = false,
                    IsEnabled = true
                },
                ["S17"] = new()
                {
                    Code = "S17",
                    Category = "下包合約",
                    Name = "下包保留款／暫扣款處理後結案",
                    Purpose = "以專案請購建立 PO 並轉下包合約，進行多期估驗並產生保留款或暫扣款。第一次執行結案檢查時必須因未結清而失敗；完成保留／暫扣處理與完工付款後再次檢查並結案。",
                    Effect = "保留款／暫扣款未結清時確定結案不可執行；全部結清且完工付款完成後 Checklist 全部通過，合約、PO、採購案件與請購單依規則同步終態。",
                    Flow = "請購 → PO → 下包合約 → 多期估驗 → 產生保留／暫扣 → 付款 → 結案檢查失敗 → 結清保留／暫扣 → 完工付款 → 合約／整案結案",
                    RequiredFlowNodes = new[] { "請購", "PO", "下包合約", "多期估驗", "產生保留／暫扣", "付款", "結案檢查失敗", "結清保留／暫扣", "完工付款", "合約／整案結案" },
                    MinStepCount = 10,
                    MaxStepCount = 20,
                    RequiresProject = true,
                    RequiresCompany = false,
                    IsEnabled = true
                },
                ["S18"] = new()
                {
                    Code = "S18",
                    Category = "下包合約",
                    Name = "下包多期估驗與累計金額邊界",
                    Purpose = "以專案請購建立下包合約，至少執行 3 期估驗；過程中刻意嘗試一筆會讓累計估驗超過最終合約金額的資料並確認系統阻擋，最後使累計精準等於最終合約未稅金額後完成付款與結案。",
                    Effect = "系統不得允許超額估驗；累計不足時即使標記完工也不能結案；累計精準達額且全部付款後才可完成合約與整案結案。",
                    Flow = "請購 → PO → 合約 → 估驗 1／2／N → 超額估驗阻擋 → 完工估驗 → 全部付款 → 合約結案 → 整案結案",
                    RequiredFlowNodes = new[] { "請購", "PO", "合約", "估驗 1／2／N", "超額估驗阻擋", "完工估驗", "全部付款", "合約結案", "整案結案" },
                    MinStepCount = 9,
                    MaxStepCount = 20,
                    RequiresProject = true,
                    RequiresCompany = false,
                    IsEnabled = true
                },
                ["S19"] = new()
                {
                    Code = "S19",
                    Category = "公司／身分",
                    Name = "切換公司／身分後完整請採購",
                    Purpose = "先切換至另一個可用公司／身分，再建立請購並完成採購、PO 或合約、請款、付款與結案；沿途確認申請公司、部門、專案與後續採購文件皆沿用切換後的正確公司來源。",
                    Effect = "整條流程公司別一致，不會因登入主公司或角色切換帶錯公司；所有文件與歷程可追溯至正確公司／身分來源。",
                    Flow = "切換可用身分／公司 → 建立請購 → 採購 → PO／合約 → 請款／付款 → 結案",
                    RequiredFlowNodes = new[] { "切換可用身分／公司", "建立請購", "採購", "PO／合約", "請款／付款", "結案" },
                    MinStepCount = 6,
                    MaxStepCount = 15,
                    RequiresProject = true,
                    RequiresCompany = true,
                    IsEnabled = true
                },
                ["S20"] = new()
                {
                    Code = "S20",
                    Category = "綜合壓力",
                    Name = "多品項＋多廠商＋分批＋一般 PO＋下包合約完整混合",
                    Purpose = "建立一筆綜合專案請購，同時覆蓋多品項、多廠商、Qty 8+2 分批、多輪詢價、部分定案、一般 PO、轉下包合約、多次請款與多期估驗。每完成一個中間履約物件都要驗證不得提前結案。",
                    Effect = "所有數量、金額、狀態、付款資訊、StatusLog 與上下游關聯保持一致；只有最後一個有效履約物件完成後，合約、PO、採購案件與請購才進入完整終態。",
                    Flow = "多品項請購 → 多輪詢價／部分定案 → 分批／分商採購 → 多張一般 PO＋下包合約 → 多次請款＋多期估驗 → 各自付款 → 合約結案 → 最後整案結案",
                    RequiredFlowNodes = new[] { "多品項請購", "多輪詢價／部分定案", "分批／分商採購", "多張一般 PO＋下包合約", "多次請款＋多期估驗", "各自付款", "合約結案", "最後整案結案" },
                    MinStepCount = 8,
                    MaxStepCount = 24,
                    RequiresProject = true,
                    RequiresCompany = false,
                    IsEnabled = true
                }
            };

        public static bool TryGet(string? code, out ProcurementLabScenarioDefinition definition)
        {
            if (!string.IsNullOrWhiteSpace(code) && Items.TryGetValue(code.Trim(), out var found))
            {
                definition = found;
                return true;
            }
            definition = null!;
            return false;
        }
    }

    public class ProcurementLabGenerationResult
    {
        public string ScenarioCode { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string GeneratedAt { get; set; } = string.Empty;
        public string SystemVersion { get; set; } = string.Empty;
        public List<ProcurementLabBaselineItem> BaselineData { get; set; } = new();
        public List<ProcurementLabStep> Steps { get; set; } = new();
        public ProcurementLabUsage Usage { get; set; } = new();
    }

    public class ProcurementLabUsage
    {
        public string Provider { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public long InputTokens { get; set; }
        public long CachedInputTokens { get; set; }
        public long OutputTokens { get; set; }
        public long ReasoningTokens { get; set; }
        public long TotalTokens { get; set; }
        public decimal? EstimatedCostUsd { get; set; }
        public string PricingNote { get; set; } = string.Empty;
        public decimal? ExchangeRateUsdTwd { get; set; }
        public decimal? EstimatedCostTwd { get; set; }
        public long PrepareDurationMs { get; set; }
        public long ApiDurationMs { get; set; }
        public long ParseDurationMs { get; set; }
        public long TotalDurationMs { get; set; }
        public bool IsFromPool { get; set; }
        public long? LabId { get; set; }
        public string CreatedByName { get; set; } = string.Empty;
    }

    public class ProcurementLabBaselineItem
    {
        public int Order { get; set; }
        public string Label { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
    }

    public class ProcurementLabStep
    {
        public int StepNo { get; set; }
        public string Title { get; set; } = string.Empty;
        public string FlowNode { get; set; } = string.Empty;
        public string Operation { get; set; } = string.Empty;
        public List<string> OperationSteps { get; set; } = new();
        public List<ProcurementLabInputField> InputFields { get; set; } = new();
        public List<string> ExpectedResults { get; set; } = new();
        public List<string> DataChecks { get; set; } = new();
    }

    public class ProcurementLabInputField
    {
        public int Order { get; set; }
        public string Label { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
    }
}

namespace GTec.Procurix.Web.Models.Home
{
    public class ProcurementLabMasterOption
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
    }

    public class ProcurementLabProjectOption : ProcurementLabMasterOption
    {
        public string StageCode { get; set; } = string.Empty;
    }

    public class ProcurementLabCurrencyOption : ProcurementLabMasterOption
    {
        public int DecimalPlaces { get; set; }
        public bool IsBase { get; set; }
    }
}
