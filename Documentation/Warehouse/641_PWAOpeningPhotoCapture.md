# 641 · PWA 現場拍照盤點

Baseline：640（包含已交付的 Razor currentPage 修正）。版本維持既有 Inventory Core、Excel / Image Validation、AI Recognition、Draft Import、Posting / Reversal 與 No-Opening Policy。

## 使用流程

1. 先執行 `GTec.Infrastructure/Sql/20261002_093500_641_OpeningPhotoCapture.sql`，再更新 Web。
2. 以具 `Inventory.Foundation.Manage` 權限的帳號，使用 HTTPS 進入 `/Pwa/OpeningCapture`。亦可由 Opening Batch Draft 或圖片管理頁的「現場拍照」按鈕進入。
3. 選擇 Draft 批次，確認批次及倉庫。首次使用需連線一次，並等候「離線採集頁面已準備完成」。沿用 GTec Hub 既有 manifest / PWA 安裝方式。
4. 「拍照 · 繼續下一張」使用手機原生 Camera Capture；瀏覽器可能改以照片選擇器開啟。原始 Blob 先提交 IndexedDB，保存成功後即可繼續拍下一張，不等待上傳或 AI。
5. 有網路時自動上傳；失敗、逾時、斷網、登入失效都保留本機照片。「重新上傳待處理照片」可手動重試；若照片尚未成功寫入本機，此按鈕會先重試保存該照片。
6. 恢復網路、回到前景、重新開頁時，自動補傳該採集帳號的各批次待上傳照片。支援 Background Sync 的瀏覽器亦可背景補傳；不支援時需開啟／返回採集頁。瀏覽器與作業系統決定背景喚醒時機，不能保證完全關閉 App 後立即補傳。
7. 已準備的 PWA 首頁／批次清單／採集頁在斷網時，可由資料空白的離線頁殼選擇先前於本機準備的批次。初次從未連線的批次不能離線新增。
8. Server 新圖狀態為既有 `PendingRecognition`（待辨識）。回辦公室開啟原有 640 圖片管理頁，勾選 → 批次 AI → Preview／人工修正 → 639 Validation → Opening Draft Import。正式庫存仍走 638 Posting。

## 本機保存與照片狀態

- Blob、採集時間、Local Image ID、帳號、Batch / Warehouse ID、原始檔名／型別／大小，以及上傳狀態保存在 IndexedDB `gtec-opening-photo-capture-v1`；不使用 localStorage 保存 Binary。
- `imageStatus` 沿用 `OpeningImageStatus`：本機 `PendingUpload`，Server 成功後 `PendingRecognition`；不另建圖片狀態 Enum。`uploadState` 的 Pending / Uploading / Uploaded / Failed 只表示本機傳輸進度。
- 保存原始 Binary 後，必要時轉成最長邊 2400 像素的 JPEG，以相容 640 的 JPG／PNG／6 MB 限制。可直接傳送的 JPEG／PNG 保留原內容；同一張圖的準備後 Blob 固定保存供重試。
- 無法解碼的 HEIC／其他圖片保留原圖並提示錯誤，不丟棄；需要使用可解碼的手機瀏覽器或重新拍攝 JPG／PNG。
- 收到 Server Image ID、Client Upload ID 與狀態確認，並成功提交本機交易後，才釋放原圖及上傳 Blob。已上傳紀錄保留 Server Image ID；明確確認後才能清除這些本機完成紀錄。Server 原圖不會因此被刪除。
- 原始圖片的個別 IndexedDB Blob 會占用裝置配額；請勿清除網站資料／使用無痕模式採集。Persistent Storage 僅請求瀏覽器盡量保留，仍受裝置及瀏覽器政策限制。保存失敗會停止新增並提示，不能宣稱照片已保存。
- 帳號切換時不自動移送原帳號照片；每次補傳重新取得當下帳號及 CSRF Token，Server 再檢查 ownerId。離線資料保留在採集裝置，離線模式不是 Server 登入／權限驗證。
- 離線頁殼本身不包含個資、批次或 Token；Service Worker 不快取 Context API、上傳 API、受保護圖片或登入頁。CSRF Token 只存在當次連線記憶體。

## 重複上傳防護

- Local Image ID 為 32 字元 GUID，第一次保存後永遠沿用同一值作為 Client Upload ID。
- 同一 IndexedDB 列以原子 read/write transaction 與四分鐘 lease 防止多分頁及 Worker 競爭；支援 Web Locks 時另使用同源上傳鎖。逾時／頁面崩潰後 lease 可被重試取得。
- 原有 `inv.OpeningBalanceImage` 新增 `ClientUploadId nvarchar(32) NULL`、`CapturedAt datetime2 NULL`、`ContentSha256 nvarchar(64) NULL`。`ClientUploadId` 使用非空值唯一 filtered index。
- 圖片保存與 SortOrder 分配使用既有 Serializable transaction，SQL Server 再以 transaction-owned `sp_getapplock` 鎖定批次圖片上傳。沒有裸 SQL 庫存寫入。
- 同一 Client ID 重試先查既有圖片，核對採集帳號、批次、倉庫與準備後 Binary 的 SHA-256。相符時回傳同一 Image ID，不建立第二筆 FileMaster／Image，也不重置辨識狀態。
- 回應遺失後，即使原圖已辨識／匯入或批次已 Posted，相同照片仍可取得既有上傳回條；新照片仍必須符合有效倉庫及 Draft 批次規則。
- 必要的 SQL Schema 已提供正式 T-SQL Upgrade 與唯讀 Check Script；沒有 EF Migration、Test Seed 或 committed fixtures。

## 範圍與驗證狀態

未執行 Solution Build、Runtime、手機、SQL 或 AI API 測試（依使用者要求）。只完成 JavaScript 靜態語法、異動範圍與封裝內容檢查。實際功能待使用者於 Visual Studio／測試環境及手機驗證，請參閱 `641_VisualStudio_Mobile_Verification.md`。

不包含 Barcode／QR、即時 AI、手機辨識修正、Item Master 整理或庫存 App 重構。
