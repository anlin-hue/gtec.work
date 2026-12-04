# 641 使用者驗證清單（Work 未執行）

Baseline 640 CompileFix。以下項目都待使用者驗證；不代表 PASS。

## 安裝／編譯

- 在測試 SQL Server 執行 `20261002_093500_641_OpeningPhotoCapture.sql`。正式 Schema 變更，會新增三個 nullable 欄位及唯一 filtered index，使用 Transaction / XACT_ABORT / Rollback；不建立資料列或測試主檔。可供 Production 經正常部署程序執行。
- 執行 `20261002_093600_641_CheckOpeningPhotoCapture.sql`：純唯讀、無新增資料、不需要交易，可在 Production 查詢 Metadata。確認三個欄位與 Unique Index 皆 PASS。
- 在 Visual Studio Build 全部 Solution；確認 VERSION 641、舊 Razor `@page` 錯誤沒有回復。
- 透過 HTTPS（手機不能使用桌機 localhost）進入 `/Pwa/OpeningCapture`。檢查權限、批次搜尋／分頁與 Draft／有效倉庫篩選。
- 更新已安裝 PWA 的 Service Worker，確認離線頁面已準備完成。既有通知／PWA 導覽在線上仍可使用。

## 手機與佇列

1. 在線上連拍 3 張，確認保存後可直接拍下一張，不等待 Upload，更不呼叫 AI。Server 原有圖片清單出現 3 張待辨識圖片；沒有 Opening Detail、Ledger 或 Balance 異動。
2. 先開啟批次及等候 Offline Ready，再開飛航模式拍攝 3 張。確認本機顯示待上傳、可查看照片，IndexedDB 保存 Blob。關閉／重開採集頁與 PWA 離線入口仍可找到同批次。
3. 恢復網路：頁面前景自動補傳，Server 狀態待辨識；支援 Background Sync 的裝置另驗證關閉頁面後瀏覽器可背景補傳。不支援時回到採集頁應補傳。
4. 模擬 Server 上傳失敗、Request 逾時／斷網後 Retry。確認失敗仍有原圖／固定 Client ID，不留下「保存成功但照片不見」的狀況。手動重試可用。
5. 模擬 Server 已 Commit，但 Upload Response 遺失後再重試；同 ClientUploadId 只有 1 筆 Image 與 1 個 FileMaster，同 Image ID，不重設已辨識／已匯入狀態。
6. 多分頁或前景／背景同時重試同一照片，確認只有一筆 Server Record。上傳中重載後 lease 到期可補傳，不永久卡住 Uploading。
7. 登入逾時、401／403、切換帳號：照片保留，不跨帳號補傳；切回原帳號可重試。
8. Capture 後讓 Batch 改為 Posted、Warehouse 改動／停用：新照片上傳 Reject 且保留本機；相符的既有上傳回條仍可安全重取。
9. 原生 Camera Capture 於 Android／iOS 的實際行為；大於 6 MB 照片轉 JPEG 後可送，無法解碼格式仍保留原圖並顯示錯誤。
10. 模擬 IndexedDB 空間不足／保存失敗：不能顯示已保存、不清空當前 File 選擇，釋放空間後可重試。勿在有待上傳照片時清除整個網站資料。
11. 清除已上傳本機紀錄的確認 Modal：只清除本帳號／本批次完成紀錄；待上傳／失敗照片與 Server 原圖保留。
12. 第一次從未連線的批次離線進入要明確拒絕，不能猜測 Warehouse／Batch 或套用其他帳號資料。

## 辦公室與 Regression

- 同批次保留手動新增、Excel 匯入、圖片匯入與 640 批次 AI 操作。
- 待辨識照片 → 手動批次 AI → Preview 修正 → Validation → Draft Import，依舊保留來源圖片與重複 Import 防護。
- 採集／Upload 的操作不得產生 AI Usage；不得直接寫 Opening Detail、Ledger、Balance。
- 638 正式 Posting／多儲位／nullable cost／重複 Posting 防護仍正常。
- 637 無 Opening Batch Receive 10、Issue 4，Balance = 6 仍正常。
- 使用測試環境驗證；開發／驗證資料需 Transaction Rollback 或完整 Cleanup，不留下 committed fixtures。

本版沒有 Test Only SQL fixtures，也沒有 EF Migration。Work 未執行 Build、上述實際驗證、SQL 升級或 AI API。
