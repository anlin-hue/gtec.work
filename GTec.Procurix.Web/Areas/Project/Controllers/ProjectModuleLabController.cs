using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Procurix.Web.Areas.Project.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Project.Controllers
{
    [Area("Project")]
    [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
    [Route("Project/[controller]/[action]")]
    public class ProjectModuleLabController : Controller
    {
        private readonly IProjectService _projectService;

        public ProjectModuleLabController(IProjectService projectService)
        {
            _projectService = projectService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(int? projectId, CancellationToken cancellationToken)
        {
            ProjectDto? project = null;

            if (projectId.HasValue && projectId.Value > 0)
            {
                project = await _projectService.GetByIdAsync(projectId.Value, cancellationToken);
                if (project == null)
                {
                    TempData["ProjectError"] = "找不到指定的專案資料。";
                    return RedirectToAction("Index", "Projects", new { area = "Project" });
                }
            }

            var model = new ProjectModuleLabIndexViewModel
            {
                ProjectId = project?.Id,
                Project = project,
                AvailableProjects = await _projectService.GetActiveListAsync(cancellationToken),
                Scenarios = BuildScenarios(),
                Modules = BuildModules(),
                Notices = BuildNotices()
            };

            ViewData["ActiveTab"] = "PROJECT_MODULE_LAB";
            ViewBag.ProjectDetail = project;
            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Scenario(string scenarioCode, int? projectId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(scenarioCode))
            {
                return RedirectToAction(nameof(Index), new { projectId });
            }

            var scenario = BuildScenarios().FirstOrDefault(x => string.Equals(x.Code, scenarioCode, StringComparison.OrdinalIgnoreCase));
            if (scenario == null)
            {
                TempData["ProjectError"] = "找不到指定的測試情境。";
                return RedirectToAction(nameof(Index), new { projectId });
            }

            ProjectDto? project = null;
            if (projectId.HasValue && projectId.Value > 0)
            {
                project = await _projectService.GetByIdAsync(projectId.Value, cancellationToken);
                if (project == null)
                {
                    TempData["ProjectError"] = "找不到指定的專案資料。";
                    return RedirectToAction("Index", "Projects", new { area = "Project" });
                }
            }

            var model = BuildScenarioDetail(scenario, project);
            model.ProjectId = project?.Id;
            model.Project = project;

            ViewData["ActiveTab"] = "PROJECT_MODULE_LAB";
            ViewBag.ProjectDetail = project;
            return View(model);
        }

        private static IReadOnlyList<ProjectModuleLabScenarioViewModel> BuildScenarios()
        {
            return new List<ProjectModuleLabScenarioViewModel>
            {
                new()
                {
                    Code = "FORMAL_PROJECT_FULL_FLOW",
                    Title = "正式專案完整流程",
                    Subtitle = "主檔、成員、進度、合約、預算、財務與報表",
                    Description = "驗證正式專案從基礎資料到財務摘要、報表匯出的完整閉環。",
                    BadgeText = "正式專案",
                    BadgeClass = "kt-badge kt-badge-sm gtec-icon-badge kt-badge-success kt-badge-outline",
                    IconClass = "ki-filled ki-abstract-26",
                    SortOrder = 10
                },
                new()
                {
                    Code = "BID_PROJECT_FLOW",
                    Title = "備標專案流程",
                    Subtitle = "Agent、成本分析、報價授權、投標、開標、得標／結案與轉正式",
                    Description = "驗證完整備標 SOP：新增備標 → Agent → 工程投標成本分析 → 報價授權 → 核准 → 標記投標 → 開標結果 → 得標轉正式或未得標結案。",
                    BadgeText = "備標情境",
                    BadgeClass = "kt-badge kt-badge-sm gtec-icon-badge kt-badge-primary kt-badge-outline",
                    IconClass = "ki-filled ki-flag",
                    SortOrder = 20
                },
                new()
                {
                    Code = "DOCUMENT_ARCHIVE_FLOW",
                    Title = "專案文件與 ISO 紀錄",
                    Subtitle = "專案文件、ISO 專案紀錄、合約附件",
                    Description = "驗證一般專案文件與 ISO 紀錄文件的資料來源分離，並確認下載與歸檔入口。",
                    BadgeText = "文件留存",
                    BadgeClass = "kt-badge kt-badge-sm gtec-icon-badge kt-badge-info kt-badge-outline",
                    IconClass = "ki-filled ki-document",
                    SortOrder = 30
                },
                new()
                {
                    Code = "PHOTO_UPLOAD_FLOW",
                    Title = "專案照片批次上傳",
                    Subtitle = "拖拉多檔、格式限制、Metadata 與封面",
                    Description = "驗證照片批次上傳、檔案格式限制、EXIF Metadata 寫入與後續單張編輯。",
                    BadgeText = "照片",
                    BadgeClass = "kt-badge kt-badge-sm gtec-icon-badge kt-badge-warning kt-badge-outline",
                    IconClass = "ki-filled ki-picture",
                    SortOrder = 40
                },
                new()
                {
                    Code = "BUDGET_WORKFLOW",
                    Title = "專案預算流程",
                    Subtitle = "草稿、送審、核准、鎖定、目前版本、複製新版",
                    Description = "驗證預算版本流程、鎖定限制與財務摘要採用正式目前版本。",
                    BadgeText = "預算",
                    BadgeClass = "kt-badge kt-badge-sm gtec-icon-badge kt-badge-destructive kt-badge-outline",
                    IconClass = "ki-filled ki-dollar",
                    SortOrder = 50
                },
                new()
                {
                    Code = "REPORT_EXPORT_FLOW",
                    Title = "報表匯出流程",
                    Subtitle = "專案清單、合約、財務、預算、文件、照片",
                    Description = "驗證 ProjectReports V1 的 6 種 Excel 匯出可下載、可開啟且資料範圍正確。",
                    BadgeText = "報表",
                    BadgeClass = "kt-badge kt-badge-sm gtec-icon-badge kt-badge-secondary kt-badge-outline",
                    IconClass = "ki-filled ki-exit-up",
                    SortOrder = 60
                }
            }
            .OrderBy(x => x.SortOrder)
            .ToList();
        }

        private static IReadOnlyList<ProjectModuleLabModuleViewModel> BuildModules()
        {
            return new List<ProjectModuleLabModuleViewModel>
            {
                new() { GroupName = "系統完整測試", ModuleName = "Agent / API Lab", Scope = "DeepSeek / OpenAI、Chat / Responses、Web Search、JSON Output、Parser Fixture、Raw Response", EntryController = "AgentApiLab", EntryAction = "Index", RequiresProjectId = false, ExpectedResult = "可比較相同 Prompt 在不同 API 模式的速度、Token、輸出與 Parser 結果。" },
                new() { GroupName = "專案總覽", ModuleName = "專案主檔", Scope = "CRUD、Details、案件階段、備標欄位", EntryController = "Projects", EntryAction = "Details", ExpectedResult = "可進入專案明細並顯示正確階段與基本資料。" },
                new() { GroupName = "專案總覽", ModuleName = "專案成員", Scope = "成員清單、Employee Lookup、角色、主要成員", EntryController = "ProjectMembers", ExpectedResult = "可新增、編輯與刪除專案成員。" },
                new() { GroupName = "專案總覽", ModuleName = "專案進度", Scope = "進度項目、範本套用、完成率、異動紀錄", EntryController = "ProjectProgresses", ExpectedResult = "進度可維護，異動可追蹤。" },
                new() { GroupName = "合約管理", ModuleName = "合約清單", Scope = "上包、下包、合約變更、附件入口", EntryController = "ProjectContracts", RequiresFormalProject = true, ExpectedResult = "正式專案可維護合約，備標案不可直接進入。" },
                new() { GroupName = "合約管理", ModuleName = "上包請款 / 下包估驗", Scope = "由合約明細進入請款與估驗", EntryController = "ProjectContracts", RequiresFormalProject = true, ExpectedResult = "請款與估驗金額可彙總至財務摘要。" },
                new() { GroupName = "專案文件", ModuleName = "文件清冊", Scope = "專案文件上傳、下載、刪除", EntryController = "ProjectDocuments", ExpectedResult = "一般專案文件存入 doc.FileMaster 與 Cloud Storage。" },
                new() { GroupName = "專案文件", ModuleName = "ISO 紀錄文件", Scope = "專案端只顯示該專案 ISO 歸檔紀錄", EntryController = "ProjectDocuments", ExpectedResult = "ISO 端仍看全部紀錄，專案端只看 ProjectId 對應紀錄。" },
                new() { GroupName = "專案文件", ModuleName = "專案照片", Scope = "批次上傳、Metadata、封面、編輯", EntryController = "ProjectPhotos", ExpectedResult = "照片可批次上傳並可單張後續編輯。" },
                new() { GroupName = "財務查詢", ModuleName = "財務摘要", Scope = "合約、請款、估驗、預算正式版本", EntryController = "ProjectFinances", EntryAction = "Details", RequiresFormalProject = true, ExpectedResult = "只採用已核准或已鎖定且為目前版本的預算。" },
                new() { GroupName = "財務查詢", ModuleName = "專案預算", Scope = "預算版本、明細、流程、鎖定、複製新版", EntryController = "ProjectBudgets", RequiresFormalProject = true, ExpectedResult = "預算可完成送審、核准、鎖定與設定目前版本。" },
                new() { GroupName = "報表匯出", ModuleName = "專案報表", Scope = "6 種 Excel 匯出", EntryController = "ProjectReports", ExpectedResult = "Excel 可下載、可開啟，備標空資料不報錯。" }
            };
        }

        private static IReadOnlyList<ProjectModuleLabNoticeViewModel> BuildNotices()
        {
            return new List<ProjectModuleLabNoticeViewModel>
            {
                new()
                {
                    Title = "人工測試導覽",
                    Description = "本 Lab 初版不是自動測試，不寫入測試結果資料表；用途是提供測試環境的分模組驗收步驟與入口。",
                    BadgeText = "V1",
                    IconClass = "ki-filled ki-information-2"
                },
                new()
                {
                    Title = "備標成本不進專案財務",
                    Description = "備標費用由會計系統 Overhead 處理；本系統只保留備標資料、文件、照片、ISO 紀錄與報表入口。",
                    BadgeText = "備標",
                    IconClass = "ki-filled ki-flag"
                },
                new()
                {
                    Title = "正式預算基準",
                    Description = "財務摘要只採用 IsCurrent = true 且狀態為已核准或已鎖定的預算版本。",
                    BadgeText = "預算",
                    IconClass = "ki-filled ki-dollar"
                }
            };
        }

        private static ProjectModuleLabScenarioDetailViewModel BuildScenarioDetail(ProjectModuleLabScenarioViewModel scenario, ProjectDto? project)
        {
            var projectId = project?.Id;
            var detail = new ProjectModuleLabScenarioDetailViewModel
            {
                Scenario = scenario,
                EntryLinks = BuildEntryLinks(scenario.Code),
                Steps = BuildSteps(scenario.Code),
                TestDataNotes = BuildTestDataNotes(scenario.Code),
                AcceptanceCriteria = BuildAcceptanceCriteria(scenario.Code)
            };

            return detail;
        }

        private static IReadOnlyList<ProjectModuleLabLinkViewModel> BuildEntryLinks(string scenarioCode)
        {
            return scenarioCode.ToUpperInvariant() switch
            {
                "FORMAL_PROJECT_FULL_FLOW" => new List<ProjectModuleLabLinkViewModel>
                {
                    new() { Text = "專案明細", Controller = "Projects", Action = "Details", RouteName = "id", IconClass = "ki-filled ki-profile-circle" },
                    new() { Text = "專案成員", Controller = "ProjectMembers", IconClass = "ki-filled ki-users" },
                    new() { Text = "專案進度", Controller = "ProjectProgresses", IconClass = "ki-filled ki-chart-line-up" },
                    new() { Text = "合約清單", Controller = "ProjectContracts", IconClass = "ki-filled ki-document" },
                    new() { Text = "財務摘要", Controller = "ProjectFinances", Action = "Details", IconClass = "ki-filled ki-dollar" },
                    new() { Text = "專案報表", Controller = "ProjectReports", IconClass = "ki-filled ki-exit-up" }
                },
                "BID_PROJECT_FLOW" => new List<ProjectModuleLabLinkViewModel>
                {
                    new() { Text = "備標專案明細", Controller = "Projects", Action = "Details", RouteName = "id", IconClass = "ki-filled ki-profile-circle" },
                    new() { Text = "工程投標成本分析表", Controller = "ProjectWorkflowForms", Action = "BidCostAnalyses", RouteName = "projectId", IconClass = "ki-filled ki-chart-line-star" },
                    new() { Text = "報價授權單", Controller = "ProjectWorkflowForms", Action = "QuotationAuthorizations", RouteName = "projectId", IconClass = "ki-filled ki-document" },
                    new() { Text = "流程表單", Controller = "ProjectWorkflowForms", Action = "Index", RouteName = "projectId", IconClass = "ki-filled ki-route" },
                    new() { Text = "專案文件", Controller = "ProjectDocuments", IconClass = "ki-filled ki-folder" },
                    new() { Text = "專案照片", Controller = "ProjectPhotos", IconClass = "ki-filled ki-picture" }
                },
                "DOCUMENT_ARCHIVE_FLOW" => new List<ProjectModuleLabLinkViewModel>
                {
                    new() { Text = "文件清冊", Controller = "ProjectDocuments", IconClass = "ki-filled ki-document" },
                    new() { Text = "ISO 紀錄文件", Controller = "ProjectDocuments", IconClass = "ki-filled ki-archive" },
                    new() { Text = "合約清單", Controller = "ProjectContracts", IconClass = "ki-filled ki-document" }
                },
                "PHOTO_UPLOAD_FLOW" => new List<ProjectModuleLabLinkViewModel>
                {
                    new() { Text = "專案照片", Controller = "ProjectPhotos", IconClass = "ki-filled ki-picture" },
                    new() { Text = "新增照片", Controller = "ProjectPhotos", Action = "Create", IconClass = "ki-filled ki-plus" }
                },
                "BUDGET_WORKFLOW" => new List<ProjectModuleLabLinkViewModel>
                {
                    new() { Text = "專案預算", Controller = "ProjectBudgets", IconClass = "ki-filled ki-chart-pie-3" },
                    new() { Text = "財務摘要", Controller = "ProjectFinances", Action = "Details", IconClass = "ki-filled ki-dollar" }
                },
                "REPORT_EXPORT_FLOW" => new List<ProjectModuleLabLinkViewModel>
                {
                    new() { Text = "專案報表", Controller = "ProjectReports", IconClass = "ki-filled ki-exit-up" },
                    new() { Text = "專案清單", Controller = "Projects", RequiresProjectId = false, IconClass = "ki-filled ki-abstract-14" }
                },
                _ => new List<ProjectModuleLabLinkViewModel>()
            };
        }

        private static IReadOnlyList<ProjectModuleLabStepViewModel> BuildSteps(string scenarioCode)
        {
            var steps = new List<ProjectModuleLabStepViewModel>();

            void Add(string action, string expectedResult, string? remark = null)
            {
                steps.Add(new ProjectModuleLabStepViewModel
                {
                    StepNo = steps.Count + 1,
                    Action = action,
                    ExpectedResult = expectedResult,
                    Remark = remark
                });
            }

            switch (scenarioCode.ToUpperInvariant())
            {
                case "FORMAL_PROJECT_FULL_FLOW":
                    Add("建立或選擇正式專案。", "ProjectStage 應為已簽約、執行中或已結案。", "備標階段不測合約與財務。");
                    Add("進入專案成員新增專案經理、工程師或助理。", "列表顯示員工姓名與角色。");
                    Add("進入專案進度建立進度項目或套用範本。", "完成率、狀態與異動紀錄可查。");
                    Add("建立上包與下包合約，並新增合約變更。", "合約最終金額可正確反映變更。");
                    Add("新增上包請款與下包估驗。", "請款 / 估驗金額可反映在財務摘要。");
                    Add("建立正式目前版本預算。", "預算需已核准或已鎖定且 IsCurrent = true。");
                    Add("進入財務摘要。", "可看到合約、預算、差異與成本執行率。");
                    Add("進入報表匯出。", "Excel 可下載並開啟。");
                    break;

                case "BID_PROJECT_FLOW":
                    Add("建立或選擇備標專案。", "ProjectKindCode = BID，初始階段為 BIDDING；備標清單仍可看到後續 SUBMITTED / AWARDED / LOST 案件。");
                    Add("使用備標 Agent 分析招標文件。", "可擷取標案主檔與工程項目摘要；工程項目摘要不超過 500 字；選擇產生成本分析時建立成本草稿。");
                    Add("檢查工程投標成本分析表 V01。", "成本明細可看到 AI 研究類型、品牌／型號／規格、公開市場參考價、多來源、替代方案與人工確認狀態。");
                    Add("針對單一成本項目執行重新查價／重新選型。", "只重跑指定項目；AI 使用紀錄新增一筆；其他成本項目不被改寫。");
                    Add("人工確認成本項目並儲存。", "狀態可設為已確認／已修改／不採用／待正式詢價；Adaptive metadata 仍透過既有 Notes 保存，不新增 DTO/DB 欄位。");
                    Add("建立／檢查報價授權單。", "報價授權單可建立版本；目前版本、歷史版本與投標採用版本可辨識。");
                    Add("完成報價授權單紙本核准。", "正式／Cloud Run 核准需上傳簽核 PDF；Local/Development 可依既有測試規則略過。核准後版本鎖定。");
                    Add("標記已投標。", "ProjectStage 由 BIDDING 進入 SUBMITTED；投標採用的報價授權版本被固定，不因後續新版覆蓋。");
                    Add("建立開標報告或備標結案通知書。", "同一備標案只能走一種最終文件分支；未投標案件不可建立開標結果。");
                    Add("測試得標分支。", "開標報告結果為 AWARDED 後 ProjectStage = AWARDED，保留備標資料並可建立後續專案授權／轉正式入口。");
                    Add("測試轉正式專案。", "正式專案使用新的正式專案編號；備標與正式案保留關聯，原備標資料與文件不被覆蓋。");
                    Add("另測未得標／流標／廢標／不投標分支。", "ProjectStage 進入對應結案狀態；備標資料、成本分析、文件、照片與歷史表單仍可查。");
                    break;

                case "DOCUMENT_ARCHIVE_FLOW":
                    Add("進入專案文件清冊。", "可看到一般專案文件。");
                    Add("新增一般專案文件並上傳檔案。", "建立 ProjectDocument 與 FileMaster 紀錄。");
                    Add("切換 ISO 紀錄文件頁籤。", "只顯示目前 ProjectId 對應 ISO 紀錄。");
                    Add("點選 ISO 紀錄歸檔。", "導向 ISO 原本歸檔功能並帶入 ProjectId / ReturnUrl。");
                    Add("測試下載。", "一般專案文件與 ISO 紀錄文件下載正常。");
                    break;

                case "PHOTO_UPLOAD_FLOW":
                    Add("進入專案照片新增頁。", "可看到拖拉多檔上傳區。");
                    Add("拖拉多張 JPG / PNG / WebP / HEIC。", "前後端均驗證格式與大小。");
                    Add("未填標題直接上傳。", "每張照片 Title 使用原始檔名去副檔名。");
                    Add("檢查照片清冊。", "顯示縮圖、群組、分類、拍攝日期與封面標籤。");
                    Add("進入單張照片編輯。", "可編輯 Title、GroupName、TakenAt、Location、Metadata 與排序。");
                    break;

                case "BUDGET_WORKFLOW":
                    Add("建立預算版本。", "預設為草稿。");
                    Add("新增六細項預算明細。", "分類小計、總成本、毛利與毛利率正確。");
                    Add("執行送審。", "狀態改為已送審。");
                    Add("執行核准。", "狀態改為已核准。");
                    Add("設定為目前版本。", "同專案其他預算 IsCurrent = false。");
                    Add("執行鎖定。", "鎖定後不可編輯主檔或明細。");
                    Add("進入財務摘要。", "採用正式目前版本預算。");
                    Add("複製新版。", "建立草稿新版並複製原明細。");
                    break;

                case "REPORT_EXPORT_FLOW":
                    Add("進入專案報表。", "可看到 6 張報表卡片。");
                    Add("匯出專案清單。", "Excel 可下載並開啟。");
                    Add("匯出合約清單。", "正式專案有資料，備標案空資料不報錯。");
                    Add("匯出財務摘要。", "正式專案顯示財務，備標案不應發生例外。");
                    Add("匯出預算明細。", "正式目前版本預算可正確列出。");
                    Add("匯出文件與照片清冊。", "中文、日期、金額與空值顯示正常。");
                    break;
            }

            return steps;
        }

        private static IReadOnlyList<string> BuildTestDataNotes(string scenarioCode)
        {
            return scenarioCode.ToUpperInvariant() switch
            {
                "FORMAL_PROJECT_FULL_FLOW" => new List<string> { "至少一筆正式專案，例如 ProjectStage = EXECUTING。", "至少一筆 Vendor 與 Employee 可供 Lookup 使用。", "至少一筆上包合約與一筆下包合約。" },
                "BID_PROJECT_FLOW" => new List<string>
                {
                    "建議準備至少兩筆獨立備標測試資料：一筆走得標轉正式、一筆走未得標／流標／廢標結案，Scenario 不共用。",
                    "得標分支至少要有：BidNo、招標／發包單位、投標截止日、工程項目摘要、成本分析 V01、報價授權單與核准影本。",
                    "成本分析至少準備一個可做 PRODUCT 選型項目與一個非產品行情項目，以驗證 Adaptive Sourcing 的彈性。",
                    "標案編號 BidNo 使用實際招標／邀標案號，不要求等於 ProjectNo。",
                    "備標階段不建立正式採購詢價；正式 RFQ／供應商詢價留在請採購模組。"
                },
                "DOCUMENT_ARCHIVE_FLOW" => new List<string> { "準備一份 PDF / DOCX 作為一般專案文件。", "ISO 紀錄文件需從 ISO 歸檔功能建立並帶入 ProjectId。" },
                "PHOTO_UPLOAD_FLOW" => new List<string> { "準備 JPG / PNG / WebP / HEIC 測試檔。", "可準備含 EXIF 的手機原圖測試 TakenAt 與 GPS。" },
                "BUDGET_WORKFLOW" => new List<string> { "使用正式專案測試，不使用備標案。", "每個分類至少新增一筆預算明細。", "確認鎖定後不可編輯。" },
                "REPORT_EXPORT_FLOW" => new List<string> { "同時使用正式專案與備標案測試。", "測試空資料報表不可出錯。", "Excel 需能在 Windows Excel 開啟。" },
                _ => new List<string>()
            };
        }

        private static IReadOnlyList<string> BuildAcceptanceCriteria(string scenarioCode)
        {
            return scenarioCode.ToUpperInvariant() switch
            {
                "FORMAL_PROJECT_FULL_FLOW" => new List<string> { "ProjectId 能在所有子模組正確傳遞。", "財務摘要金額與合約、請款、估驗、預算資料一致。", "Page Navigator 顯示與專案階段一致。" },
                "BID_PROJECT_FLOW" => new List<string>
                {
                    "備標專案清單必須以 ProjectKindCode = BID 收斂，不可因階段改成 SUBMITTED / AWARDED / LOST 就從備標清單消失。",
                    "工程投標成本分析表的 AI 市場研究、人工確認、多來源、替代方案與單項重跑都能保存；不新增 ProjectWorkflowCostItemEditDto 或 DB 欄位。",
                    "工程投標成本分析為選用表單，不作為投標 Gate；報價授權核准與投標採用版本的 Gate/鎖定規則必須正常。",
                    "已核准版本的列印／下載使用該版本簽核 PDF，不重新產生目前資料。",
                    "標記已投標後才能進入開標／備標最終文件流程，同案不可同時建立互斥的最終文件。",
                    "得標分支可進入專案授權／轉正式；轉正式不得覆蓋原備標案，兩案關聯可追溯。",
                    "未得標／流標／廢標／不投標分支可結案，且歷史成本、文件、照片、報價授權與最終表單仍可查。",
                    "備標階段不開正式採購詢價、合約、預算與正式財務流程；正式詢價留在請採購模組。"
                },
                "DOCUMENT_ARCHIVE_FLOW" => new List<string> { "一般文件不混入 ISO 文件資料表。", "ISO 專案紀錄由 ISO 功能建立，專案端只篩選顯示。", "下載與 ReturnUrl 正常。" },
                "PHOTO_UPLOAD_FLOW" => new List<string> { "批次上傳能建立多筆 ProjectPhoto。", "格式與容量限制有效。", "後續編輯可調整每張照片資料。" },
                "BUDGET_WORKFLOW" => new List<string> { "鎖定後不可直接修改。", "財務摘要只採用正式目前版本預算。", "複製新版不影響舊版狀態。" },
                "REPORT_EXPORT_FLOW" => new List<string> { "6 種報表皆可下載。", "備標案空資料匯出不例外。", "中文、日期、金額格式可讀。" },
                _ => new List<string>()
            };
        }
    }
}
