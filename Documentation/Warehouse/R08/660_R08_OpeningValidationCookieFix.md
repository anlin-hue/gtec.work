# 660 R08 — 批次檢查 HTTP 431 修正與自我驗收

唯一 Baseline：最新 660_R07_Test.Procurix_DayuanOpeningDataCorrection_20261029.zip（包含使用目前 SSMS 資料庫的 SQL 及 Root VERSION 打包修正）。VERSION=660，Revision=R08。

## 問題與修正

執行 CheckBatchAsync 後，Controller 將完整 OpeningValidationReport 序列化至 TempData["OpeningValidation"]。目前使用 CookieTempDataProvider；201 筆結果會產生大量加密／分段 Cookie，重新導向 Details 時可能因 Header 過大被拒絕，HTTP 431 發生在 MVC 前，頁面無法消耗並移除舊 TempData。

R08 移除整批報告的 Cookie 傳遞。Check 仍呼叫既有 Service、保留短訊息與 PendingReview 人工確認提醒，再 RedirectToAction(Details)。Details 僅清除舊 OpeningValidation key，不清其他 TempData。它不會因讀頁面而重新 Check 或 Posting。

明細 Query 從現有 OpeningBalanceItem 以 BatchId 分組，讀取全批 Total／Excluded／Blocking／Warning／PendingReview 數量。Blocking／Warning／PendingReview 排除 Excluded；Included=Total-Excluded。查詢結果與目前頁碼無關，不因阻擋項目在第8頁就顯示0。Razor 不再還原 TempData JSON；摘要沿用 kt-alert，個別 ValidationMessage 仍由原本分頁明細從資料庫讀取並以 Razor 編碼呈現。

全批摘要為目前資料庫已儲存的狀態，不是假造新的驗證結果。原有 201 總明細／4 Excluded／197 Included 規則保持不變。

## 驗證

- Web／Razor Build：.NET SDK 10.0.100，0 Errors／163 Warnings。Warnings 為既有 nullable／obsolete／資源／NuGet audit 訊息，完整記錄隨包附上；未為警告修改其他模組或套件。
- 本次 17 項 regression checks：使用真正 Controller、InventoryOpeningQueryService、CookieTempDataProvider、Ephemeral DataProtection，搭配獨立 EF InMemory 測試資料。沒有連線使用者 DB、沒有 SQL Server／真實 HTTP Host／Browser／正式 Posting。
- 201 筆測試報告：197 Warning＋4 Excluded。舊方式回應 Set-Cookie 總大小49,683 bytes；R08僅375 bytes。這是測試量測，不宣稱是使用者原始請求的實測長度。
- 5,000 筆且每則訊息1,000字：修正版 Cookie 仍375 bytes，證明與明細數量及訊息長度無關。
- 跨頁 Blocking／PendingReview、排除列不計Blocking、跨批隔離、空批次、找不到批次、細節原因分頁、短訊息、Legacy key清除與其他TempData保留均通過。
- R06：21項後端Endpoint／授權測試、6項前端取消測試通過。
- 實際使用者 localhost／SQL Server Browser驗收：N/A－須本機套用後執行。完整 Solution 含 MAUI Android／iOS，平台工作負載限制沿用R07，本版完成Web及Razor，未宣稱全平台Solution Build。

## 交付前自我驗收結果

| 要求 | 結果 |
|---|---|
| 唯一R07 Baseline／VERSION660／R08 | PASS－完整ZIP比對及VERSION檢查 |
| 不把201筆或完整報告存入TempData | PASS－Controller／Razor Diff＋Cookie regression |
| 明細原因從DB分頁讀取 | PASS－Query regression；每頁20筆／允許既有10/20/50/100 |
| 全批Blocking／Warning／PendingReview統計 | PASS－跨頁／跨批／Excluded regression |
| Check仍走CheckBatchAsync | PASS－Controller測試驗證呼叫；沒有Prepare／Post呼叫 |
| 不改SQL／Schema／庫存數量／Excluded／Posting／Reversal | PASS－所有相關檔案與R07逐位元相同 |
| R06Cancellation保留 | PASS－相關原檔相同且既有27項檢查通過 |
| Web／Razor 0 Errors | PASS－實際Build，163 Warnings |
| 已過大Cookie自動復原 | N/A－HTTP431在MVC前被拒絕，程式無法接到請求；需一次性清Cookie或InPrivate，不假稱能自動修復 |
| 真實localhost Check／審核／Posting | N/A－由使用者本機執行，未連使用者DB |
| ChangedFiles Root VERSION＋專案目錄 | PASS－ZIP包含VERSION660及GTec專案路徑，無Web實體VERSION |
| 完整包／異動包相對路徑與檔案內容一致 | PASS－ZIP解壓與CRC／SHA-256核對 |

沒有執行SQL、重新匯入、過帳或部署。R07的660_03若已成功執行，不需要因本次HTTP431修正而重跑。
