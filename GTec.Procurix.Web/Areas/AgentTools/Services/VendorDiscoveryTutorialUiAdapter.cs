using GTec.Procurix.Web.Infrastructure.Tutorial;

namespace GTec.Procurix.Web.Areas.AgentTools.Services;

/// <summary>
/// Vendor Discovery adapter for the shared Tutorial Framework UI.
/// Only module-specific target selectors, labels and progressive-disclosure behavior belong here.
/// Rendering, timing, overlay, z-index and Coachmark lifecycle are owned by the framework.
/// </summary>
public sealed class VendorDiscoveryTutorialUiAdapter
{
    private static readonly IReadOnlyDictionary<string, TutorialTargetDefinition> Targets
        = new Dictionary<string, TutorialTargetDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            ["S01-01"] = Target("確認供應商探索清單", "先確認案件清單與新增入口。", Candidate("[data-vendor-tutorial-list]")),
            ["S01-02"] = Target("按「新增搜尋」", "建立新的供應商探索案件。", Candidate("[data-vendor-tutorial-create]"), Candidate("a[href*='VendorDiscovery/Create']")),
            ["S01-03"] = Target("填寫基本資料", "完成需求名稱、層級與基本採購條件。", Candidate("#agv-basic")),
            ["S01-04"] = Target("儲存草稿", "儲存目前案件並確認搜尋編號。", Candidate("[data-vendor-tutorial-save]"), Candidate("#agv-execute button[type='submit']")),
            ["S02-01"] = Target("撰寫搜尋需求", "完成自然語言需求與使用情境。", Candidate("#agv-condition")),
            ["S02-02"] = Target("整理規格", "確認必要／一般／加分規格。", Candidate("#agv-specification")),
            ["S02-03"] = Target("補充 PDF 與條件", "需要時上傳 PDF 並補充條件。", Candidate("#agv-pdf")),
            ["S02-04"] = Target("執行前檢查", "確認需求、規格與 PDF 狀態；此階段不啟動 AI 搜尋。", Candidate("#agv-execute")),
            ["S03-01"] = SearchExecutionTarget("執行供應商探索", "依案件狀態開始搜尋或重新搜尋。"),
            ["S03-02"] = Target("查看背景執行", "開啟執行狀態並觀察背景工作。", Candidate("[data-vendor-discovery-agent-open]")),
            ["S03-03"] = Target("檢查完成資訊", "查看 Execution 狀態、耗時、Token 與費用。", Candidate("[data-vendor-discovery-agent-open]")),
            ["S03-04"] = SearchExecutionTarget("重新探索", "建立新的 Execution 並保留前次歷程。"),
            ["S04-01"] = Target("查看候選總覽", "從候選清單選擇一筆結果。", Candidate("[data-candidate-open]")),
            ["S04-02"] = Target("開啟候選明細", "查看候選公司的基本資料與調查內容。", Candidate("[data-candidate-open]"), Candidate("#candidate-basic")),
            ["S04-03"] = Target("檢查規格與評分", "查看分數、規格符合度與 Agent 原因。", Candidate("#candidate-score"), Candidate("#candidate-specifications")),
            ["S04-04"] = Target("查閱公開來源", "檢查 Evidence、URL 與公司登記資料。", Candidate("#candidate-evidence"), Candidate("#candidate-registry")),
            ["S05-01"] = Target("公司登記調閱", "調閱並確認公司登記 Snapshot。", Candidate("#candidate-registry")),
            ["S05-02"] = Target("進行人工決策", "依 Evidence 選擇人工決策並儲存。", Candidate("#candidate-decision")),
            ["S05-03"] = Target("比對既有供應商", "檢查是否已有 Vendor，避免重複建立。", Candidate("#candidate-actions")),
            ["S05-04"] = Target("轉入或連結供應商", "將候選連結既有 Vendor 或轉入主檔。", Candidate("#candidate-actions")),
            ["S06-01"] = Target("回到案件清單", "使用搜尋與篩選找回本次探索案件。", Candidate("[data-vendor-tutorial-list]")),
            ["S06-02"] = Target("查看 Execution 歷程", "比較不同 Execution 的結果與用量。", Candidate("[data-vendor-discovery-agent-open]")),
            ["S06-03"] = Target("輸出比較資料", "選取候選後使用 PDF 或 Excel 比較輸出。", Candidate("[data-vendor-comparison-candidate]"), Candidate("#vendor_comparison_pdf")),
            ["S06-04"] = Target("複製或重新探索", "依需求 Clone 案件或建立新的 Execution。", Candidate("form[action*='Clone']"), Candidate("[data-vendor-discovery-agent-start]", suppressUntilStepChange: true)),
            ["S06-05"] = Target("確認整體操作完成", "回到清單確認案件、決策與成本紀錄可追溯。", Candidate("[data-vendor-tutorial-list]"))
        };

    public TutorialFrameworkUiConfig Build() => new()
    {
        ModuleCode = "VENDOR_DISCOVERY",
        Area = "AgentTools",
        Controller = "VendorDiscoveryTutorial",
        Targets = Targets
    };

    private static TutorialTargetDefinition SearchExecutionTarget(string title, string text) => Target(title, text,
        Candidate("[data-vendor-discovery-agent-start]", text: "按下後會建立新的 Execution；系統會自動切換到下一階段提示。", suppressUntilStepChange: true),
        Candidate("[data-vendor-tutorial-research]", "選擇「重新搜尋」", "開啟重新搜尋 Drawer，確認原搜尋條件。", recheckAfterClickMs: 350),
        Candidate("[data-vendor-discovery-actions-toggle]", "開啟「供應商探索操作」", "先展開操作選單；展開後提示會自動移到「重新搜尋」。", recheckAfterClickMs: 180));

    private static TutorialTargetDefinition Target(string title, string text, params TutorialTargetCandidateDefinition[] candidates) => new()
    {
        Title = title,
        Text = text,
        Candidates = candidates
    };

    private static TutorialTargetCandidateDefinition Candidate(
        string selector,
        string? title = null,
        string? text = null,
        int recheckAfterClickMs = 0,
        bool suppressUntilStepChange = false) => new()
    {
        Selector = selector,
        Title = title,
        Text = text,
        RecheckAfterClickMs = recheckAfterClickMs,
        SuppressUntilStepChange = suppressUntilStepChange
    };
}
