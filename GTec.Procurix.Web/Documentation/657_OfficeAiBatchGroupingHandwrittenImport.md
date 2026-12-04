# 657 — Office AI Batch / Grouping / Handwritten Import

Baseline：本次提供的 656Test.Procurix_OfficeCaptureReviewWorkbench_From655_20261005(1).zip，VERSION 656。
版本日期：2026-10-06。未使用任何先前 657 半成品。

## 1. 修改檔案清單

共 32 個專案相對路徑，含 VERSION 與本報告。ChangedFiles 保留路徑，不 Flatten。

- `GTec.Application/Inventory/Capture/CaptureAiContracts.cs`
- `GTec.Application/Inventory/Capture/CaptureContracts.cs`
- `GTec.Application/Inventory/Capture/CaptureImportContracts.cs`
- `GTec.Domain/Entities/CaptureImportEntities.cs`
- `GTec.Domain/Entities/InventoryCaptureAiExecution.cs`
- `GTec.Domain/Inventory/CaptureCodes.cs`
- `GTec.Infrastructure/Persistence/ApplicationDbContext.cs`
- `GTec.Infrastructure/Persistence/Configurations/CaptureImportConfigurations.cs`
- `GTec.Infrastructure/Persistence/Configurations/InventoryCaptureAiExecutionConfiguration.cs`
- `GTec.Infrastructure/Persistence/Configurations/InventoryCaptureConfigurations.cs`
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureImportDraftService.cs`
- `GTec.Infrastructure/Services/Inventory/Capture/CapturePhotoService.cs`
- `GTec.Infrastructure/Sql/657_OfficeAiBatchAndHandwrittenImport_Production.sql`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/CaptureIntakeController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/CaptureOfficeController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Services/CaptureHandwrittenService.cs`
- `GTec.Procurix.Web/Areas/Inventory/Services/CaptureOfficeAiBatchService.cs`
- `GTec.Procurix.Web/Areas/Inventory/Services/CaptureOfficeQuery.cs`
- `GTec.Procurix.Web/Areas/Inventory/Views/CaptureIntake/Index.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/CaptureOffice/Index.cshtml`
- `GTec.Procurix.Web/Areas/Pwa/Services/CaptureAiProviderClient.cs`
- `GTec.Procurix.Web/Areas/Pwa/Services/CaptureAiService.cs`
- `GTec.Procurix.Web/Areas/Pwa/Services/CaptureAiStructuredService.cs`
- `GTec.Procurix.Web/Documentation/657_OfficeAiBatchGroupingHandwrittenImport.md`
- `GTec.Procurix.Web/Program.cs`
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.en-US.resx`
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.resx`
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.zh-TW.resx`
- `GTec.Procurix.Web/appsettings.json`
- `GTec.Procurix.Web/wwwroot/js/capture-intake.js`
- `GTec.Procurix.Web/wwwroot/js/capture-office.js`
- `VERSION`

## 2–7. Office 上傳、AI Batch、分群與群組視圖

| 項目 | 657 實作 |
|---|---|
| Multi-photo Upload | 獨立「照片批次上傳」入口；多選 JPG／PNG、預設一圖一 Draft；勾選可把本次所選照片放入同一 Draft；可選既有 Session，或建立 Office Upload Session；可指定主責人、儲位與備註。新建 Draft.SourceType 固定 OfficePhotoUpload。 |
| Duplicate Detection | SHA-256 FileHash 為主；同 Session 的 FileSize＋OriginalFilename 為次要提示；顯示既有 CapturedAt／EXIF metadata；警告可取消、建立新 Draft，或附加到既有 Draft，不強制阻擋。 |
| AI Batch | Workbench 多選後呼叫 655 CaptureAiService.Start；每筆獨立 Execution／Usage／History；OperationId 隨 admission 儲存；各併發作業使用獨立 DI scope／DbContext。 |
| AI Batch Concurrency | InventoryCapture:AiBatch.MaxConcurrency 預設 3，Service 限制 2–5；MaxDrafts 預設 100。Controller 不設定併發數。 |
| AI Batch Summary | Total、Success、Failed、Skipped、AlreadyRunning、NoPhoto、TotalTokens、TotalCost、TotalDuration 與逐筆結果。Token／Cost 從既有 ai.AiUsageLog 統計；無可用 Usage 或任何費用未知時顯示未提供。Skipped 包含 AlreadyRunning／NoPhoto。 |
| AI Grouping | Purpose=Grouping 的既有 AI Execution；提供 SameItem／MultiAngle／SimilarSpecification／Unknown 建議，保存 Operation／Member、原 Draft version、Confidence、Reason、Provider／Model、共用 UsageLog 關聯與 CreatedAt。沒有自動 Merge／Assign／Delete／Converted。 |
| AI Group View | 獨立「AI 建議群組」視圖；群組名稱、型別、Draft Count、Suggested Item、Confidence、縮圖、Location、Provider／Model／UsageLogId／時間與處理結果。可選群組內 Draft 合併、批次指定 Item／Location／Bin、保持分開或移出群組。Merge／Edit 仍呼叫 656 Relate／Bulk Service；真實變更需人工勾選確認。 |

## 8–18. 手寫匯入與人工確認

| 項目 | 657 實作 |
|---|---|
| Handwritten Import | 獨立「手寫表格 AI 入庫」入口，與照片上傳分開。先保留原始文件，再辨識／預覽／儲位確認／逐列確認／建立 Draft。 |
| Image / PDF Multi-page | JPG／PNG、單頁／多頁 PDF、多文件。沿用既有 PDF.js 6.2.108 的瀏覽器頁面轉圖能力，保留原始 PDF；同一文件逐頁渲染與上傳、每頁獨立 AI Parse，不新增大型伺服器 Engine。 |
| Import Batch | CaptureImportBatch，含 SourceType／Status、FileCount／PageCount／DraftCount、UploadedBy／At、AiStartedAt／CompletedAt、ReviewedBy／At、SessionId、ErrorCode／ErrorMessage 與 RowVersion。 |
| Import File / Page / Row | CaptureImportFile 保留 Original File／Hash／Size／PageCount；Page 保留頁码、頁面影像、最新 Execution、AI Result、Location／Session；Row 保留列序、AI 原始建議、人工欄位、確認人／時間與 DraftId。原始 AI Execution 每次保留，不覆蓋。 |
| Structured Result | 強型別 HandwrittenPageResult／HandwrittenRowResult；WarehouseCode、ZoneCode、RackCode、BinCode、LocationConfidence、Rows 與 RowNo／ItemName／Quantity／Confidence／Notes 全部 nullable。 |
| Location Recognition | AI Prompt 分層輸出 Warehouse／Zone／Rack／Bin；不確定回 null，不自建 Master。依正式儲位階層 SegmentCode 找候選，人工選取。無符合候選顯示「找不到既有儲位」。 |
| Item / Quantity Recognition | 僅要求 ItemName／Quantity，保留原列順序；不猜 ItemCode／Quantity，不要求 Specification／Unit／Note。無效或不確定數量保持 null，所有結果必須人工確認。 |
| Import Preview | 頁碼按鈕、原始文件／頁面影像、AI 結果、Location 候選、可編輯逐列表格、低信心提示、Pages／Rows／Drafts／Token／Cost／Duration。不同頁面位置顯示建議分 Session 警告。 |
| Human Row Review | 可修改品名／數量、搜尋 Item Candidates、補 Unit、整頁確認 Location、列別例外 Location／Bin、儲存人工修改、Confirm Row、Confirm All。高信心也不會自動確認。 |
| Item Matching | 從原 655 matching 程式抽出 CaptureAiService.MatchItems，照片辨識與手寫列共用；人工選候選，不自動建立 Item。 |
| Location Matching / 共用 | 每頁 Location 確認後套用该頁所有列產生的 Draft；可合併原 Session 或為該頁建立獨立 Session；單列可另指定 Location／Bin。共用 Session 的第一個已確認 Location 設為主要儲位，不強制覆蓋其他頁的選擇。 |
| Draft Creation | CaptureImportDraftService 使用 Core NewDraft／Validation／Audit，在短交易中建立 Draft、來源 Row 關聯與原頁影像參照；重複建立受 RowVersion／唯一 Draft link 保護。只有人工 Confirm 後執行；未配齊欄位保留 Draft，完整有效資料沿用 656 人工 Review 流程後成為 Reviewed／Ready for Receive。沒有正式入庫。 |
| AI Retry / History | 原始檔保留；每次 Retry 新 Execution，含 RetryOfId、原始回應、結果、Provider／Model、Token／Cost／Duration；過期執行標記 Interrupted，沿用原 Usage 完成路徑；歷程每頁 20 筆。已確認列不得被 Retry 覆蓋。 |
| Loading Modal | 沿用 GTecLoading；文件準備、讀取頁面、呼叫 AI／儲位與明細辨識、結構化及人工確認後建立草稿的流程文字；顯示耗時，AI 請求以既有 Execution Stage 輪詢，完成後顯示統計。 |

Import.Status 與 Draft.Status 分開。Import Reviewed 表示該批各頁辨識完成、所有列已人工確認並建立來源 Draft；個別 Draft 仍必須通過既有 ReceiveReadiness 檢查才是 Ready。

## 19–23. Permission / Audit / Concurrency / DB

- **Permission**：沿用 Inventory.Capture.Use／Review／AiSingle／AiBatch／AiLog／ManageAll；新增 Inventory.Capture.HandwrittenImport，依既有命名規則提供 Permission Seed，不自動授權角色。
- **Audit**：共用 ICaptureAuditService／IAuditLogService；涵蓋 OfficePhotosUploaded、DuplicateWarning、AiBatchStarted／Completed、AiGroupingStarted／Completed、GroupAccepted／Rejected、HandwrittenFileUploaded、HandwrittenAiStarted／Completed、ImportLocationConfirmed、ImportRowEdited／Confirmed、ImportDraftCreated、ImportRetry，另保留既有 Core 變更 Audit。
- **Concurrency**：新 Batch／File／Page／Row／Grouping Operation／Member 都使用 SQL rowversion；人工變更傳入預期版本；Draft 操作沿用 Core optimistic concurrency。頁面處理 admission 使用既有跨執行個體 SQL lock／Running 唯一索引；已確認列不可被辨識或原始人工表覆寫。
- **DB 異動**：新增六個匯入／群組資料表；擴充 InventoryCaptureAiExecution 的 Purpose、OperationId、ImportPageId，DraftId 改為 nullable 以共用同一套 Execution／Usage；原 Item execution 與資料保留。新增同 Session Hash 索引與匯入 execution history 索引。沒有第二套 Provider／Usage／Audit；沒有 EF Migration／ModelSnapshot 變更。
- **T-SQL**：GTec.Infrastructure/Sql/657_OfficeAiBatchAndHandwrittenImport_Production.sql。含 prerequisite、OBJECT_ID／COL_LENGTH／sys.columns、FK／Constraint／Index 定義檢查、Permission Seed、交易與 Rollback。不刪正式資料，不 Drop／Recreate 正式主表。只調整既有 RunningDraft 索引，以排除沒有 DraftId 的 structured execution。

## 24–25. 交付

- 完整 ZIP：657Test.Procurix_OfficeAiBatchGroupingHandwrittenImport_From656_20261006.zip
- ChangedFiles ZIP：657Test.Procurix_OfficeAiBatchGroupingHandwrittenImport_ChangedFiles_From656_20261006.zip
- ChangedFiles Root 有 VERSION，所有 GTec.* 異動保留 Repository 相對路徑。

## 26. 留給 658

Formal Batch Receive Conversion、Batch Ledger Posting、Final Formal Receive Transaction、完整來源追溯頁、Final Session Completion、Print／PDF Final Output、Excel Export、Outbound、Stock Count、Transfer、Purchase Receiving、Full Warehouse Dashboard 均未實作。

## 檢查範圍與實作邊界

僅靜態檢查：新增 JavaScript 語法、Resource XML／重複鍵、來源呼叫／nullable DraftId 參照、程式 delimiter、SQL 文字結構及封裝檔案相對路徑。**沒有 Build、沒有執行 SQL、沒有呼叫真實 AI／實際測試、沒有部署。編譯與執行結果尚未驗證。**

照片每檔 20 MB、手寫原始文件每檔 30 MB；PDF 每檔最多 40 頁、匯入批次最多 100 頁、單頁最多 500 列；Grouping 每次 2–20 Draft，AI 圖片總量沿用 Provider Client 的 20 MB 上限。照片逐檔處理；PDF 一次只渲染一頁；主列表使用縮圖且不載入完整 History。PDF 頁面由瀏覽器處理，使用專案既有 PDF.js CDN。
