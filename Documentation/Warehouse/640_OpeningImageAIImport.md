# 640 — 期初盤點圖片／AI 辨識匯入

唯一 Baseline：639 編譯修正版（已修正 UploadAsync 的 CS0136）。沒有回退到 638。

## 操作

1. 開啟 Draft 期初盤點批次，選擇「圖片匯入」。手動新增與 Excel 匯入保留。
2. 「上傳圖片」一次可保存 1–10 張 JPG／JPEG／PNG，每張不超過 6 MB。桌面多選以每張獨立 HTTP Request 保存至既有 File Storage，避免整包大小超過代理限制。保存成功為待辨識，完全不呼叫 AI。不合法圖片不影響同次其他成功上傳的圖片。
3. 勾選 1–10 張圖片，選擇已設定的 Vision Provider／Model，執行「批次 AI 辨識」。每張獨立送出／保存結果；Loading 顯示階段與耗用時間，結果 Modal 顯示成功／失敗、Provider／Model、Tokens、耗時、費用。
4. 勾選已辨識圖片進入集中 Preview，每筆保留圖片 FK 與原始順序。逐頁（20 筆）核對原圖並修正 SKU、名稱、規格、倉庫、儲位、數量、單位、成本、Lot、Serial、備註。
5. 按「儲存修正並確認本頁」標記人工確認；不應匯入的候選明確勾選排除後儲存。所有未排除候選都須人工確認、通過既有驗證。不可只勾 Modal 就繞過逐列確認。
6. 「匯入 Opening Draft」Modal 再次確認。成本空白等 Warning 可勾選接受；Error 必須先修正或明確排除，系統不會默默捨棄候選。每張選取圖片至少保留一筆可匯入候選。
7. 同一交易建立所有選取圖片的 Draft 明細、保存候選至明細 FK，並將圖片標記已匯入。任一步失敗全部回滾。成功後回到批次顯示圖片／明細／Warning／排除筆數。
8. 後續人工調整盤點明細與正式入庫仍沿用 638。圖片匯入不寫 Ledger／Balance。

## 共用與狀態

- `OpeningExcelImportService.PreviewCandidatesAsync` 將結構化來源送入 639 原有 `EvaluateAsync`。Excel 檔案解析／Mapping／確認匯入流程不重寫。
- SKU／Product Code／其他識別碼／唯一精確品名援助、Location、基本單位、數量、nullable Cost、Lot／Serial 與 Valid／Warning／Error 沿用 639／Inventory Core；沒有模糊品名比對或新物料建立。
- 圖片來源 Lot 延續 639 寫入 `SourceDescription`，正式庫存 Lot 仍由 638 Posting 建立；沒有第二套 Tracking Model。
- 狀態：PendingUpload（預留待上傳）、PendingRecognition（待辨識）、Recognizing（辨識中）、Recognized（辨識完成）、NeedsReview（需確認）、Imported（已匯入）。640 不實作待上傳佇列／PWA。
- 失敗圖片保留原圖與可理解錯誤，進入 NeedsReview。若已有舊候選而重辨識失敗，保留舊候選，供核對後重試；錯誤未解除前禁止直接匯入舊候選。
- 有既有候選時，須明確勾選「重新辨識」才能取代既有候選與人工修正。已匯入圖片不可重跑，也不能再 Import。
- RowVersion、Serializable 交易、RecognitionToken／10 分鐘 Lease 防止重複提交或晚回應覆蓋較新結果。AI API 呼叫不持有 SQL 交易鎖。中斷 Lease 到期後可明確重試。
- 同一原圖重新上傳會建立新的來源圖片；本版不建立檔案內容 Hash 去重系統。圖片 ID 與每筆候選／明細 FK 是本版重複匯入保護範圍。
- 已匯入候選與已 Posted 批次唯讀，原圖仍可核對。圖片來源明細沿用既有「有來源不直接刪除」規則，Draft 盤點內容仍可編輯；圖片與候選 FK 皆 Restrict。取消批次保留來源。

## AI Infrastructure

沿用 `cfg.SystemSetting` 的 AIProvider 設定、原有 Model／BaseUrl／Timeout／費率／ApiKeySettingPath／ApiKeyEnvironmentVariable，以及 `AiUsageLogWriter` 寫入既有 `ai.AiUsageLog`。沒有 Inventory Provider 設定或另一套 AI Log。

現有通用圖片 Adapter 不存在（既有圖片 HTTP 呼叫位於業務 Controller）；本版在共用 Web Infrastructure 新增 `AiVisionExecutionService`，重用原 `AiProviderConfig` JSON 類別。Admin 設定頁僅將原私有 DTO 移到共用 Infrastructure，設定格式與既有功能不變。

- OpenAI：Responses Adapter，base64 input_image，JSON 候選回應。只接受已核對支援圖片的模型 ID（GPT-4o／4.1、GPT-5／5.1／5.2／5.4／5.5／5.6、GPT-6-astra，含程式列出的 mini/nano/sol/terra/luna 與日期 snapshot）。未知／文字專用模型拒絕。
- Gemini：generateContent Adapter，inlineData，application/json 回應。只接受支援本介面的 Gemini 2.5／3.x Flash／Pro 模型 ID。
- DeepSeek 目前現有文字模型不列入 Vision 選項，不會硬送圖片。其他 Adapter 暫不列入。
- 使用既有 AI Provider 管理先完成啟用／Model／金鑰設定；沒有新增或擅自替換使用者的 Provider 設定、金鑰或預設模型。
- Tokens 由 Provider 回應取得；USD 依既有 Provider 費率估算，TWD 僅在現有匯率設定存在時估算。費率缺失顯示未設定，不能當成零。失敗呼叫資訊保存在既有 AI 使用紀錄／Log。
- 每張最多 200 候選，同次最多 2000；AI 不確定值保持空白／NeedsReview，資料一定經人工確認。Confidence 是來源資訊，不能視為正確率保證。

實作參考官方接口：https://developers.openai.com/api/docs/guides/images-vision 、https://ai.google.dev/gemini-api/docs/generate-content/image-understanding 、https://ai.google.dev/gemini-api/docs/structured-output 。

## File Storage

沿用 `IFileStorageAppService`／`FileStorageAppService` → 已註冊的 `ICloudStorageService`（Local／Google Cloud Storage）與 `doc.FileMaster`。ModuleCode=INVENTORY、ReferenceType=OPENING_BALANCE_IMAGE、FileCategory=photos；Private、FORMAL，不當成可自動清除的 AI 暫存檔。圖片原始檔名、上傳者與時間使用 FileMaster／Inventory Audit 既有型別；不另建 Storage。

每張保存使用 DB 交易；若圖片來源關聯失敗，回滾並嘗試移除孤立 Storage 物件，失敗寫 Log。圖片讀取 Route 驗證 Inventory Manage 權限及 Batch 關係，回傳 private/no-store。沒有公共圖片 URL。

## DB / 部署

先執行 `GTec.Infrastructure/Sql/20261002_083300_640_OpeningImageAIImport.sql`，再啟動 640。

- 新表 `inv.OpeningBalanceImage`、`inv.OpeningBalanceImageCandidate`；所有 PK/FK int，RowVersion。
- 4 個 FK：Image → OpeningBalanceBatch、FileMaster；Candidate → Image、OpeningBalanceItem。全部 NO ACTION／Restrict。
- Image：FileMasterId Unique、BatchId + SortOrder Unique、Status + RecognitionExpiresAt Index。
- Candidate：ImageId + SourceSequence Unique、OpeningBalanceItemId 非空 Unique。
- Status／Confidence Check Constraint。不修改既有 Product／Purchase／Project、Opening／Ledger／Balance 資料結構。
- 沒有 EF Migration、沒有新增 NuGet 套件、沒有 Production Seed／測試 fixtures。
- 正式建表 SQL 只寫 Schema，交易中執行，失敗 Rollback，可在確認備份與目標 DB 後用於正式環境。
- `20261002_083400_640_CheckOpeningImageSchema.sql` 是純讀取結構診斷，可在 Production 執行；不新增資料，不需 Transaction。

依使用者指示沒有 Build、Runtime Test、AI API 呼叫或 SQL 實際執行。驗證由 Visual Studio／測試環境進行；不得將靜態檢查與封裝核對宣稱為 Build／測試 PASS。
