# 641 修改摘要

- 唯一 Baseline：640，包含 currentPage Razor 編譯修正。VERSION 更新為 641。
- 新增 PWA Draft 批次清單／現場 Camera Capture 頁、IndexedDB Blob 佇列、原圖先保存、連線補傳及手動 Retry。
- 沿用 GTec Hub 現有 manifest / Service Worker / KTUI / Metronic 9；補充資料空白的離線頁殼與支援瀏覽器的 Background Sync。不新增 UI Library／NuGet 套件。
- Server 新增三個 nullable Capture 欄位與一個 ClientUploadId 唯一 filtered index，直接補於原有 inv.OpeningBalanceImage；沒有新表、PK/FK 變更或 EF Migration。
- 重試使用固定 Local Image ID + 準備後 Blob SHA-256 + 原有 Database Transaction + SQL Server application lock。回應遺失或多分頁重試回傳原 Image ID，不建立重複圖片。
- 圖片保存沿用 IFileStorageAppService；Upload 只保存圖片，進入原有 PendingRecognition，不呼叫 AI、不建立 Draft Detail、不改 Ledger／Balance。
- 640 Recognition／Preview／人工修正／639 Validation／Draft Import、638 Posting／Reversal、637 No-Opening Policy 保留。只調整圖片 Upload 接收 Capture Metadata；其他上述服務／方法未變更。
- Build、實際 SQL／手機／Runtime／AI 測試：未執行（依使用者要求）。JavaScript 靜態語法及壓縮包內容檢查已完成，不代表 Runtime PASS。

所有新增與修改檔案請見 `641_ChangedFiles.txt`。驗證方式請見 `641_VisualStudio_Mobile_Verification.md`；使用限制與儲存／補傳細節請見 `641_PWAOpeningPhotoCapture.md`。

## SQL 順序

1. `20261002_093500_641_OpeningPhotoCapture.sql`：正式 Schema 升級，Transaction / Rollback，不新增測試資料列；於更新 Web 前執行。
2. `20261002_093600_641_CheckOpeningPhotoCapture.sql`：唯讀 Metadata 檢查，無測試資料；可在 Production 查詢。

## 交付內容

- 完整包：641Test.Procurix_PWAOpeningPhotoCapture_From640_20261002.zip
- 異動包：641Test.Procurix_PWAOpeningPhotoCapture_ChangesOnly_From640_20261002.zip
- 腳本相容命名：641Test.Procurix_PWAOpeningPhotoCapture_ChangedFiles_From640_20261002.zip（與 ChangesOnly 內容完全相同）

異動包只含相對 640 的新增／修改檔案，根目錄含 VERSION 並保留 GTec.* 專案路徑；沒有刪除檔案。
