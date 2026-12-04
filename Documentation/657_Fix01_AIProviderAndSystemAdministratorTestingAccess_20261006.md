# 657 Fix01 — AI Provider Foundation / SYSTEM_ADMINISTRATOR Testing Access

2026-10-06。唯一基準：657Test.Procurix_OfficeAiBatchGroupingHandwrittenImport_From656_20261006_SQLFIX。未採用未驗證 working tree。

## 1–4. AI 全入口稽核、原 Provider / Key 來源、影響

| 功能 | 原 Provider 來源 | 原 Key 來源 | 影響與本次結果 |
|---|---|---|---|
| 文件名稱翻譯 | cfg.SystemSetting AIProvider JSON | Env / IConfiguration | 空設定無可用 Provider；改共用 Resolver 與缺漏補種 |
| 工程名稱翻譯 | Controller 固定 DeepSeek | DeepSeek 設定 / Env | 與共用預設脫節；改共用翻譯服務，保留工程名稱 Prompt |
| 共用 Vision | cfg.SystemSetting | Env / IConfiguration | 空設定沒有選項；改 Resolver Vision + Structured 篩選 |
| Capture Single | cfg.SystemSetting | Provider key path / Env | 空設定無法執行；改 Resolver，保留獨立 Execution / Usage |
| Office AI Batch / Grouping | CaptureAiService | Capture client | 繼承 Capture 問題；經共用 Capture 修正，並行限制及逐筆 Execution 保留 |
| Handwritten Import | Capture structured execution | Capture client | 繼承 Capture 問題；經共用 Capture 修正，Preview / 人工確認保留 |
| Opening 圖片辨識 | 共用 Vision | 共用 Vision | 繼承 Vision 問題；共用修正及本地化不可用原因 |
| Vendor WebSearch / Analysis | DB JSON + 自有 fallback | Env / IConfiguration | fallback 與正式 Provider 不一致；改共用 WebSearch / Structured 檢查 |
| Vendor JSON Repair / Semantic Review | DeepSeek 模組設定 | 直接 DeepSeek Key | 未依共用啟用狀態；改 Resolver Key / availability，保留模組 Model / Prompt / 價格 |
| Vendor Tutorial AutoFill | DeepSeek 模組設定 | 直接 DeepSeek Key | 改共用可用性及 Key，教學工作流原環境限制保留 |
| Bid Agent | 固定 Provider + 模組 IConfiguration | Controller Key helper | 改 Resolver 可用性及 Key，保留模組 Model / Endpoint / Prompt / 價格 |
| Agent API Lab / Home Procurement Lab | 固定 Provider + 模組設定 | Controller Key helper | 改共用可用性及 Key；診斷頁缺 Key 仍可瀏覽 |
| AI Providers Admin | Controller lazy seed / DB JSON | Env / IConfiguration | 初始化綁管理頁；改共用 Resolver，移除舊預設重寫，測試沿用 Usage |
| Home AI API 手動診斷 | 使用者指定 Provider / Model | 使用者當次輸入 Key | 保留手動診斷用途，加入正式環境確認與既有 Audit |
| AI Usage Logs | 既有 ai.AiUsageLog | 不需要 Provider Key | 不受空 Provider 設定影響；不建立第二套 Usage |

## 5. Root Cause

Provider 初始化位於管理 Controller，其他 AI 入口無法保證已有設定；DB 空設定、各入口自行讀取 Key / fallback、舊預設重寫造成行為不一致。測試頁另外依 Development / Host 限制，正式環境最高角色仍被擋；ProjectModuleLab 原工程 Policy 並非最高管理角色限制。

## 6. DB 匯出證據與限制

results(10).zip 的資料匯出沒有 AIProvider 設定列（0），SYSTEM_ADMINISTRATOR 已存在且有 4 筆角色指派，196 筆 Permission、454 筆 RolePermission，AiUsageLog 0 筆。657 Capture 結構已有等效資料。本匯出不是完整 DDL；欄位 / Index 定義另外依 Entity Configuration、既有 SQL 靜態比對，未連線驗證實際 DB。

## 7. 共用 Resolver 設計

Application 定義 IAiProviderRuntimeResolver / AiProviderConfig；Infrastructure 實作 GetAll、GetEnabled、GetDefault、GetByCode、GetVisionProviders、GetStructuredProviders、GetWebSearchProviders、ResolveApiKey、IsApiKeyConfigured、GetAvailabilityStatus。GetEnabled 回傳 Enabled 且 Runtime 可用的 Provider；GetAll 保留不可用設定以供診斷。預設優先使用可用 IsDefault，否則依 Priority。能力檢查依旗標及既有 Vision Model 規則；未向供應商查驗 Model。

原因分別回報 MissingConfig、InvalidConfig、UnknownProvider、Disabled、ModelMissing、InvalidBaseUrl、ApiKeyMissing、VisionUnsupported、StructuredUnsupported、WebSearchUnsupported；呼叫錯誤另外有 HttpError、Timeout、InvalidResponse。本地化沿用既有 resx，不輸出 API Key。

## 8. 缺漏 Seed 位置

AiProviderRuntimeResolver.EnsureDefaultsAsync（非 Controller）與 657Fix01 T-SQL。僅缺少 AIProvider.DEEPSEEK / OPENAI / GEMINI 時 INSERT，既有 JSON、Enabled、Default、Priority、Model、Price 均不重寫。交易、sp_getapplock 共用 GTec.AIProvider.DefaultSeed、UPDLOCK/HOLDLOCK 防止這兩個 Seed 路徑競爭，不要求既有 DB 有單欄唯一 SettingKey 索引。DeepSeek 預設 Priority 10，OpenAI 20，Gemini 30；API Key 只保留來源路徑 / Env 名称，絕不 Seed Key 值。

## 9–20. 各功能修正範圍

9 文件翻譯走可用預設 Provider，記錄既有 Token / Cost / Duration。
10 工程名稱翻譯改同一服務，保留工程 / 民國年 Prompt，回傳實際 Provider / Model / Usage。
11 Vision 依共用能力與可用性，保留既有 OpenAI / Gemini transport。
12 Capture 保留 Provider Client、AI Execution、Usage、Audit，執行前驗證。
13 Batch 每 Draft 獨立 Execution，既有並行控制未更動；Grouping 同一路徑。
14 Handwritten 每頁 Structured Execution、Retry 保留，沒有自動 Reviewed / 正式入庫。
15 Opening 沿用 Vision 並本地化錯誤。
16 Vendor 主 WebSearch / Analysis 改 Resolver，Repair / Semantic / Tutorial 也使用 Resolver Key。
17 Vendor 專屬 Model、Prompt、價格與 Google Search / GCIS 設定保留；不是重寫 Vendor 工作流程。
18 Bid Agent 模組行為保留，Provider 啟用狀態 / Key 由共用 Resolver 決定。
19 Agent API Lab 診斷頁缺 Key 可瀏覽，執行時明確回報；所有 Action 限最高角色。
20 Admin Provider 顯示 Runtime 狀態與 Key Source，缺列補種不覆蓋既有設定；Test 記錄既有 Usage，正式環境另需確認。

## 21–26. 四環境與設定來源

| 編號 / 環境 | Key 來源與啟動設定 | 測試權限 / 正式確認 | 相容性結論 |
|---|---|---|---|
| 21 Production Cloud Run | 保留 CloudRun-Production.ps1 三個 Secret Env 綁定 | SYSTEM_ADMINISTRATOR；危險 POST 明確確認及 Audit | 靜態路徑已調整；需有效 Secret / Model / DB，未實測 |
| 22 Test Cloud Run | 保留 CloudRun-Test.ps1 三個 Secret Env 綁定；既有 ASPNETCORE_ENVIRONMENT=Production | 同樣最高角色；已知 K_SERVICE=test-procurix-web 作測試環境提示分類 | 靜態相容；K_SERVICE 不授權使用者，未實測 |
| 23 Local Production-like | 無 K_SERVICE 時載入 optional appsettings.Local.json + UserSecrets，不依賴 Cloud Secret | 同樣最高角色；Production 操作確認及 Audit | 可依本機 Env / UserSecrets / secure local config；未實測 |
| 24 Local Development | 同上，保留 appsettings.Development.json | 同樣最高角色，不因 Development 自動放行 | 本機 Key 缺少顯示 Missing，不阻止診斷 GET；未實測 |

25 appsettings.json、appsettings.Development.json、兩支 CloudRun 部署脚本均與 Baseline 位元組一致。Program 僅追加本機安全設定載入，再套 Env / CLI；UserSecrets 在本機 Production-like 也可載入。Key 優先 Env（含自訂名稱 / canonical / double underscore / DEEPSEEK_SECRET），其次正常 IConfiguration；空字串不當成 Key。API Key 不加入追蹤設定、不輸出到頁面或 Log。模組非秘密參數保留。

26 上表是靜態設計與相容路徑矩陣，不代表四環境已實際啟動或 Provider API 已通過。Secret Manager 資源未修改，部署未執行。既有紙本 / 表單工作流 IsLocalOrDevelopment helper 保留，不作 Testing 授權。

## 27–31. 測試入口、權限與確認

27 Sidebar / TestPages 與伺服器一致依 authenticated SYSTEM_ADMINISTRATOR 顯示；Production 不因 Host 隱藏。
28 已逐一稽核 15 個 /test 路由（下表）；Home 其他測試別名、Storage / DB / Google Auth / KTUI 診斷也受最高角色保護。AgentApiLab 與 ProjectModuleLab Controller 全 Action 同角色；ProjectModuleLab 不再只依工程 Policy。
29 Production 最高角色可查看測試頁與缺 Key 診斷，實際執行仍驗證 Provider 可用性。非最高角色所有環境均不自動授權。
30 Production Testing 非 GET / HEAD 與 Admin Provider Test 需前端明確確認，伺服器驗證 X-GTec-Production-Confirmed=true 或 ProductionConfirmed=true；未確認回 409。使用既有 AuditLogService 記錄 ProductionTestingConfirmed，無敏感 request body / Key。原 AntiForgery 保留。
31 未新增或重複 Testing Permission / Role；既有 Provider 管理 Policy / AI Usage 權限保留。角色限制不是用 Host 或環境名稱代替。

| Method | Route | Action |
|---|---|---|
| GET | `/test` | TestPages |
| GET | `/test/system-complete` | ProcurementEndToEndTest |
| GET | `/test/system-complete/procurement` | ProcurementEndToEndTest |
| GET | `/test/system-complete/procurement/{scenarioCode}` | ProcurementEndToEndLab |
| POST | `/test/system-complete/procurement/{scenarioCode}/generate` | GenerateProcurementEndToEndLab |
| GET | `/test/system-complete/procurement/{scenarioCode}/pool` | ProcurementEndToEndLabPool |
| GET | `/test/system-complete/procurement/{scenarioCode}/pool/count` | GetProcurementEndToEndLabPoolCount |
| GET | `/test/system-complete/procurement/{scenarioCode}/pool/list` | GetProcurementEndToEndLabPoolList |
| POST | `/test/system-complete/procurement/{scenarioCode}/pool/{labId:long}/enabled` | SetProcurementEndToEndLabPoolEnabled |
| POST | `/test/system-complete/procurement/{scenarioCode}/pool/random` | RandomProcurementEndToEndLab |
| POST | `/test/system-complete/procurement/{scenarioCode}/pdf-preview` | PreviewProcurementEndToEndLabPdf |
| POST | `/test/ai-api` | AiApiTest |
| GET | `/test/group-permissions` | GroupPermissionMatrix |
| GET | `/test/project-member-access` | ProjectMemberAccessMatrix |
| GET | `/test/project-authorization` | ProjectAuthorizationDiagnostics |

## 32–33. DB 與 T-SQL

32 無 Schema DDL、EF Migration / ModelSnapshot、刪除正式資料或 Drop/Recreate。只有缺漏 Provider JSON Seed；既有設定保留。執行前 OBJECT_ID、COL_LENGTH、Id int identity 定義檢查；不要求或變更既有 SettingKey 索引。既有欄位不在同 Batch 動態新增，因此本 Fix01 不引入新增欄位編譯時解析問題。
33 檔名：GTec.Infrastructure/Sql/657Fix01_AIProviderAndTestingAccess_Production.sql。交易 TRY / CATCH / THROW 已靜態核對；未執行。這是 Fix01 Seed，不替代原 657 功能 Schema SQL。

## 34. 實際修改 / 新增檔案

下列清單相對於唯一 SQLFIX Baseline，保留 Repository 相對路徑。VERSION 沿用單行 657，仍强制放入 ChangedFiles ZIP Root。

- `Documentation/657_Fix01_AIProviderAndSystemAdministratorTestingAccess_20261006.md`
- `GTec.Application/AI/AiProviderConfig.cs`
- `GTec.Application/AI/IAiProviderRuntimeResolver.cs`
- `GTec.Infrastructure/Services/AI/AiApiKeyResolution.cs`
- `GTec.Infrastructure/Services/AI/AiProviderDefaults.cs`
- `GTec.Infrastructure/Services/AI/AiProviderRuntimeResolver.cs`
- `GTec.Infrastructure/Services/AgentTools/VendorSearchProviderFramework.cs`
- `GTec.Infrastructure/Sql/657Fix01_AIProviderAndTestingAccess_Production.sql`
- `GTec.Procurix.Web/Areas/Admin/Controllers/AiProvidersController.cs`
- `GTec.Procurix.Web/Areas/Admin/Models/AiProviderViewModels.cs`
- `GTec.Procurix.Web/Areas/Admin/Views/AiProviders/Index.cshtml`
- `GTec.Procurix.Web/Areas/AgentTools/Services/VendorDiscoveryTutorialAutoFillService.cs`
- `GTec.Procurix.Web/Areas/AgentTools/Services/VendorDiscoveryWorker.cs`
- `GTec.Procurix.Web/Areas/Documents/Controllers/TranslationController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Services/OpeningImageAiRecognizer.cs`
- `GTec.Procurix.Web/Areas/Project/Controllers/AgentApiLabController.cs`
- `GTec.Procurix.Web/Areas/Project/Controllers/BidAgentController.cs`
- `GTec.Procurix.Web/Areas/Project/Controllers/ProjectModuleLabController.cs`
- `GTec.Procurix.Web/Areas/Project/Controllers/ProjectsController.cs`
- `GTec.Procurix.Web/Areas/Pwa/Services/CaptureAiProviderClient.cs`
- `GTec.Procurix.Web/Areas/Pwa/Services/CaptureAiService.cs`
- `GTec.Procurix.Web/Areas/Pwa/Services/CaptureAiStructuredService.cs`
- `GTec.Procurix.Web/Controllers/HomeController.cs`
- `GTec.Procurix.Web/Infrastructure/AiProviderConfig.cs`
- `GTec.Procurix.Web/Infrastructure/AiRuntimeExceptionFilter.cs`
- `GTec.Procurix.Web/Infrastructure/AiVisionExecutionService.cs`
- `GTec.Procurix.Web/Infrastructure/DocumentNameTranslationService.cs`
- `GTec.Procurix.Web/Infrastructure/ProductionTestingGuardFilter.cs`
- `GTec.Procurix.Web/Infrastructure/SystemCompleteTestEnvironment.cs`
- `GTec.Procurix.Web/Program.cs`
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.en-US.resx`
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.resx`
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.zh-TW.resx`
- `GTec.Procurix.Web/Resources/SharedResource.en-US.resx`
- `GTec.Procurix.Web/Resources/SharedResource.resx`
- `GTec.Procurix.Web/Resources/SharedResource.zh-TW.resx`
- `GTec.Procurix.Web/Views/Home/TestPages.cshtml`
- `GTec.Procurix.Web/Views/Shared/_Layout.cshtml`
- `GTec.Procurix.Web/Views/Shared/_ProductionTestingNotice.cshtml`
- `GTec.Procurix.Web/Views/Shared/_Sidebar.cshtml`
- `GTec.Procurix.Web/wwwroot/js/production-testing-confirmation.js`

## 35–37. 交付與未執行項目

35 完整 ZIP：657Fix01Test.Procurix_AIProviderAndAdminTestingAccess_From657_20261006_SQLFIX2.zip。
36 ChangedFiles ZIP：657Fix01Test.Procurix_AIProviderAndAdminTestingAccess_ChangedFiles_From657_20261006_SQLFIX2.zip。Root 為 VERSION、實際異動 GTec.* 與 Documentation，不 Flatten。
37 僅靜態檢查差異、C# 字串 / 括號平衡、JS 語法、resx XML / Key 唯一性、15 個路由角色 / AntiForgery、VERSION 與 ZIP 路徑。沒有 Build、C# 編譯、SQL 執行、Runtime / API 測試、部署或開始 658。靜態檢查不能保證編譯與實際環境成功。


## SQLFIX2（2026-10-06）

修正訊息 51657：舊腳本將「啟用且無 Filter 的 SettingKey 單欄唯一索引」當成硬性前置條件，與實際 DB 不符。缺漏補種已由共用交易級 sp_getapplock 與 UPDLOCK/HOLDLOCK 序列化，因此移除這項不必要的索引要求。不新增、重建或刪除索引，不修改既有設定；其餘 Seed 與交易處理維持。未執行 SQL。

此修正版交付 ZIP 加上 _SQLFIX2，避免與舊檔混淆。VERSION 仍為單行 657。
