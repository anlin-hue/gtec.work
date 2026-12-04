# 640 修改摘要

唯一 Baseline：639 編譯修正版。版本：640。主題：期初盤點圖片／AI 辨識匯入。

- 新增：圖片／候選 Entity、EF Mapping、Service／DTO、共用 Vision Adapter、辨識結果 Parser、Controller、圖片來源與 Preview View、批次辨識 JavaScript、T-SQL 與文件。
- 修改：DbContext／DI、639 匯入介面與 EvaluateAsync 的來源適配、批次操作工具列、既有來源刪除防護、Admin 共用 Provider DTO 位置、診斷版本、原 637／638 harness 模型相容性、VERSION。
- Schema：新增兩張 inv 表（Image／ImageCandidate），4 個 Restrict FK、5 個非 PK Index／Unique、Status／Confidence Check；不變更既有庫存與主檔表。T-SQL，沒有 EF Migration。
- Pipeline：完全共用 639 Matching／Validation，Core.CreateItemAsync 只建立 Draft。Image Import 一個交易包含明細、候選 FK 與 Imported 狀態。
- AI：既有 cfg.SystemSetting AIProvider／Secrets／Model／費率、AiUsageLogWriter → ai.AiUsageLog。共用 Infrastructure 新增 Vision Adapter；OpenAI Responses／Gemini generateContent。沒有 Inventory Provider 或新 AI Log。
- Storage：既有 IFileStorageAppService／FileStorageAppService、doc.FileMaster、ICloudStorageService（Local／GCS）。原圖 PRIVATE／FORMAL 保存。
- Scope：Upload 與 Recognition 分開；狀態保留 PendingUpload／PendingRecognition／Recognizing／Recognized／NeedsReview／Imported。沒有 PWA／Camera／Offline／Barcode、物料主檔建立、Posting／Ledger／Balance 重寫。
- Build／SQL／API／實際測試：未執行。僅靜態檢查與壓縮包內容核對，不宣稱編譯或 Runtime PASS。
- 精確新增與修改檔案：`640_ChangedFiles.txt`。Visual Studio 驗證項目：`640_VisualStudio_Verification.md`。

異動包相對 639 編譯修正版，根目錄含 VERSION，保留 GTec.* 目錄。ChangesOnly 另提供相同內容的 ChangedFiles 名稱，相容既有 PowerShell 腳本。

精確異動：新增 19 個檔案，修改 11 個檔案，沒有刪除檔案。
