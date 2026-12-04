# 655 — PWA Capture AI

Baseline：654 Fix01。VERSION 檔案只含單行 `655`，相容既有解壓縮同步腳本。

版本主題：PWA Capture AI；來源：From 654；日期：2026-10-05。

交付的是單一 655 完整版；未開始 656。未 Build、未執行 T-SQL、未實際測試、未部署。此版已完成原始碼實作與靜態檢查，尚未取得編譯或執行環境驗證。

## Baseline 確認

本次 workspace 起始只有使用者提供的兩個 654 ZIP，沒有既有 Repository 或 working tree。以完整 `654Test.Procurix_PwaPhotoReceiving_From653_20261005_Fix01.zip` 解開為起點，確認 VERSION 第一行為 654；建立本機 Git Baseline 僅用於差異追蹤與打包。沒有 Reset、Checkout、Restore 或回退 653。

已確認 653 Capture Session / Draft / Photo / Location Card / Validation / Audit 與 654 PWA 拍照、追加照片、補充資料、清單、批次手動整理、Direct Receive、Receipt、正式入庫關聯存在。上述 Infrastructure Capture 服務原檔保持不變。

## 1. 修改檔案

完整 Repository 相對路徑列於 `655_ChangedFiles_From654.md`。ChangedFiles ZIP 包含 VERSION 及 GTec.Application、GTec.Domain、GTec.Infrastructure、GTec.Procurix.Web 實際修改的路徑，沒有 Flatten。

## 2. AI Execution Model / Table

`GTec.Domain.Entities.InventoryCaptureAiExecution` 對應 `[inv].[InventoryCaptureAiExecution]`，PK 為 int Identity。

| 欄位群組 | 內容 |
|---|---|
| 身分／關聯 | Id、DraftId、ClientRequestId、RetryOfId、CreatedBy |
| Provider 快照 | Provider、Model |
| 執行 | Status、Stage、StartedAt、ExpiresAt、CompletedAt |
| 輸入快照 | DraftVersion、PhotoSnapshotJson（Photo Id／FileMaster Id／Hash／Size） |
| 結果 | ResultJson、RawResponse、ErrorCode |
| 用量 | InputTokens、OutputTokens、CachedInputTokens、UsageAvailable、CostUsd、DurationMs |
| HTTP | HttpStatusCode、ProviderRequestId |
| 保護 | RowVersion；ClientRequestId 唯一索引；Running Draft 過濾唯一索引 |

FK 連結既有 Capture Draft；RetryOfId 連結上一次執行。沒有新增 Provider、API Key 或 Usage Log 管理表。RawResponse 只保存 Provider 回應，不保存送出的圖片 Base64 或 API Key，PWA 回傳 DTO 不揭露 RawResponse。

## 3. AI Execution Status

`Running`、`Completed`、`Failed`、`TimedOut`、`Interrupted`。

AI 執行狀態獨立於 Draft 業務狀態。本版不靠更動 Draft 成 AiProcessing 來鎖住人工處理，因此人工流程仍可完成。已確認／已轉入庫／已排除／已刪除的資料不能套用 AI。

## 4. AI Structured Result

`CaptureAiResult` SchemaVersion=1：ItemName、ItemCode、Barcode、Quantity、Unit、UnitId、Specification、Note、Evidence、Confidence、Warnings、Items。

AI 只回傳描述欄位；UnitId 與 Items 由伺服器依既有主檔產生，忽略 AI 提供的 ID 或候選清單。數量不合理、超過精度限制時清除數量並加警告。文字長度符合既有 Draft 限制；JSON 無法解析或 Provider 回應未完整結束，執行判定失敗。頁面使用 textContent 顯示外部文字。

## 5. 多照片 AI 實作

單筆 Draft 的有效 `ItemPhoto` 一次送到同一個 AI Request，不拼貼、不分批、不自動拆成多筆物料。最多 8 張、原圖合計 20 MB，支援 JPEG／PNG／WebP；沿用 ICapturePhotoService 讀取既有儲存內容與權限。

提示詞將照片視為同物料不同視角，禁止把重複視角累加數量；不同物料或不可辨識時要求返回 null／警告。位置卡、手寫表格、PDF 不納入。執行保留照片清單快照；套用前若照片集合已改變，要求重跑。

## 6. Provider / Model 串接

沿用 `cfg.SystemSetting` 的 `AIProvider` 設定及既有 ApiKeySettingPath／ApiKeyEnvironmentVariable。Model、BaseUrl、TimeoutSeconds、費率都讀取管理設定，Capture 沒有寫死 Model。

在既有 AI Provider 管理頁新增 `SupportsVision` 選項，與 `SupportsStructuredOutput` 一起作為多照片執行資格。舊設定預設尚未啟用 SupportsVision；管理者須先確認所選 Model 支援影像，再啟用，不猜測模型能力。

OPENAI 使用 Responses；GEMINI 使用 generateContent；DEEPSEEK 使用現有 OpenAI-compatible chat/completions 路徑，只有管理者明確啟用影像／結構化支援才可選用。若實際模型不支援，保留 HTTP 失敗與歷程，不切換到另一個模型。

641 的既有單張 `IAiVisionExecutionService` 與 rows 合約保持原樣；655 的多照片 Capture transport 使用同一套 Provider 設定與 Usage Writer，沒有第二套設定、金鑰或用量管理。

## 7. Usage Log 關聯

沿用 `[ai].[AiUsageLog]` 及 `AiUsageLogWriter`：FeatureCode=`Inventory.Capture.AI`、ActionName=`CaptureAI`、EntityType=`InventoryCaptureAiExecution`、EntityId=Execution Id。

開始執行先建立同一筆共享 Log（ErrorMessage=AiRunning、用量尚未取得）；結束時更新該紀錄，不新增重複用量。開始記錄與 Execution／開始 Audit 同交易；結束 Log 更新、Execution 結果與完成 Audit 同交易。若共享 Log 表缺少，Admission 失敗，不發送 AI Request。中斷後的 Usage Log 歸屬原執行者，不改成讀取歷程的使用者。

## 8. Token / Cost / Duration

| API | Input／Output／Cached |
|---|---|
| OPENAI | usage.input_tokens／output_tokens／input_tokens_details.cached_tokens |
| GEMINI | usageMetadata.promptTokenCount／candidatesTokenCount + thoughtsTokenCount／cachedContentTokenCount |
| DEEPSEEK compatible | usage.prompt_tokens／completion_tokens／prompt_cache_hit_tokens 或 prompt_tokens_details.cached_tokens |

USD 估算＝（非快取 Input × Input 費率＋快取 Input × Cached 費率＋Output × Output 費率）÷ 1,000,000；使用本次讀取的既有 Provider 費率。這是依管理費率計算的估算，不是帳單實扣額。缺少用量或必要費率時 CostUsd=null、UI 顯示未取得；不得聲稱免費。API 沒有回傳 Token 時，Shared Log 數字欄位因既有 Schema 使用 0，Execution.UsageAvailable=false 與 UI／警告明確區分「未知」。本版顯示 USD，沒有自行推算匯率或 TWD。

CostUsd 保留 8 位小數；共享 Usage Log 沿用既有 6 位小數精度。DurationMs 使用 UTC 起訖時間，包含照片準備、HTTP、解析與物料比對；解析失敗仍記錄已取得的 Token／費用。

## 9. 標準 AI Loading Modal

PWA 掛入既有 `GTecLoading` 的相同全站樣式與 `gtec-loading.js`；每次執行／重跑使用 show、update、hide，顯示實際經過秒數。

階段：Preparing（準備照片）→ Analyzing（呼叫 AI）→ Structuring（解析結果）→ Matching（比對物料）→ Finished。頁面每 2 秒查詢執行階段，每秒更新已耗用時間。成功／失敗都顯示用量、USD、耗時與可取得的 HTTP 狀態。

## 10. AI History UI

654 PWA Session 的第 3 步由占位提示改成 AI 操作卡。保留下一步按鈕，無 AI 仍可繼續確認／入庫。

歷程沿用 KTUI Card／Table／水平捲動／分頁按鈕，每頁 20 筆，顯示日期、Provider／Model、狀態、Input／Output／Cached Token、USD、秒數；可選擇任一歷次結果查看候選、警告、照片快照數與判讀依據。沒有覆蓋或刪除前一次執行。

## 11. AI Suggestion 套用

可單欄位套用 ItemId、Quantity、UnitId、Specification、Note，或全部套用。伺服器只填空白欄位，全部套用也逐欄跳過非空白資料。候選物料須由使用者選擇；沒有選擇時全部套用不會自行決定 ItemId。

每次套用檢查目前 Draft RowVersion、Session 狀態、正式入庫關聯與照片快照，沿用 Basic Validation。套用後更新 Draft／Session 及共享 Audit。沒有提供覆蓋人工欄位的 AI API，也沒有呼叫 Receive／正式入庫服務。

## 12. AI Item Matching

比對既有啟用 ProductSku／Product：條碼精確→代碼精確→名稱包含，最多 20 個候選，保留條碼／代碼／名稱匹配原因。Unit 以既有啟用單位的代碼／名稱唯一符合才產生 UnitId。

不建立新物料、不相信 AI 指定的主檔 ID、不自動選定多候選。無匹配時保留既有物料搜尋人工選擇；正式入庫繼續由 654 驗證基準單位與完整欄位。

## 13. Permission

沿用 DB-backed CaptureAccessService 與 653 既有權限：Use＋AiSingle 執行／重跑／套用／本人 Request Status，Use＋AiLog 檢視歷程；Capture.Admin 沿用原本授權涵蓋規則。

所有變更 API 都要求登入與 AntiForgery；AI DTO 不接受正式入庫狀態、金額或其他 Warehouse 操作。Provider 設定沿用原本管理頁權限。沒有改既有使用者／角色授權。AI 歷程讀取失敗不阻擋既有人工 Draft 載入流程。

## 14. Audit

沿用 ICaptureAuditService／共享 AuditLog：Capture.AiStarted、Capture.Retry、Capture.AiExecuted、Capture.AiSuggestionApplied。

記錄 Execution、Draft、Request Operation Id、RetryOfId、Provider／Model、照片快照、結果狀態、用量可得性、費用、耗時；套用紀錄包含 Before／After 與實際套用欄位。

## 15. Concurrency / Duplicate Protection

ClientRequestId 全域唯一，同請求重送回傳原 Execution，不再次呼叫 API；Draft 的 Running 過濾唯一索引與 Admission UPDLOCK／HOLDLOCK 保護不同執行個體同時啟動。

套用使用 RowVersion＋Session 短交易鎖及正式轉入庫檢查。AI 網路呼叫不持有長 SQL 交易或修改人工資料。HTTP 使用既有 Provider timeout（5～300 秒），整體執行上限 6 分鐘；瀏覽器斷線不立即放棄已開始的計費處理。

Running Lease 為 10 分鐘；後續開始／查詢狀態／讀取歷程時回收過期執行為 Interrupted，保留結果／用量與 Audit。這是按需回收，不新增背景排程；Host 被終止且 API 用量尚未取得時仍顯示未知，不能重建 Provider 未回傳的帳單。

## 16. 655 正式區 T-SQL

`GTec.Infrastructure/Sql/655_CaptureAI_Production.sql`。

只新增 inv.InventoryCaptureAiExecution、PK／FK、狀態／Token／JSON 檢查及必要索引。檢查既有 654 Draft 與共享 Usage Log；有存在與欄位型別檢查，重跑不重複建立；異常 Schema 直接 THROW，不刪正式資料或強制重建既有表。使用獨立交易、XACT_ABORT 與版本 applock。

未新增 EF Migration、未改 Migration Snapshot／既有 Migration；未執行 SQL。舊 Provider JSON 的 SupportsVision 由既有管理頁保存，不以 T-SQL 自動宣告模型支援影像。

## 17–18. ZIP

- `655Test.Procurix_PwaCaptureAI_From654_20261005.zip`
- `655Test.Procurix_PwaCaptureAI_ChangedFiles_From654_20261005.zip`

完整包保留 654 原有 Repository 相對路徑與檔案；不附本次建立的 .git 內部資料。異動包只放實際新增／修改檔案、VERSION、差異清單及本說明，不包含 653／654 原檔回退版本。

## 19. 留給 656～658

本版未實作 Office Workbench／KPI／Saved Filters、Batch AI／Grouping、Handwritten Form／PDF AI、Office 多照片上傳、Duplicate Photo Detection UI、Formal Batch Receive／Office Batch Conversion、Full Traceability UI、Print／PDF、Excel Export 或其他出庫／盤點／調撥／採購收貨流程。後續版本分配仍依已定案規格與使用者新指令處理，本次不自行開始或重新分版。

## 靜態檢查範圍

檢查 Repository 差異／VERSION、JavaScript 語法、三份 Localization XML 格式與重複鍵、ZIP 相對路徑與檔案一致性，確認既有 Migration／Snapshot 及 654 Infrastructure Capture 服務未修改。沒有執行應用程式、呼叫真實 AI API、測試 UI、Build、T-SQL 或部署；因此不宣稱編譯或執行測試通過。

## 655 封裝相容性修正

原交付 VERSION 的四行內容會被既有解壓縮複製腳本整份讀取，導致與 ZIP 檔名的 655 比對失敗。本次只改 VERSION 為單行 655 並更新說明文件，程式功能、T-SQL 及 Repository 相對路徑維持不變；不修改使用者同步腳本。
