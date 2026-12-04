# 661 R02 Self Acceptance

VERSION：661；Revision：R02；日期：2026/10/30（台灣）。

沿用最新 661 工作樹，未重建、未重新解壓、未命名為 R01。

|項目|結果|證據／範圍|
|---|---|---|
|VERSION 661 / 沿用工作樹|PASS|現有 661-work；未解壓或重建|
|正式程式僅三個直接 UI 檔案|PASS|GTec.Procurix.Web/Areas/Inventory/Views/OpeningExcelImport/Index.cshtml；GTec.Procurix.Web/Areas/Inventory/Views/OpeningExcelImport/_CollectionSidebar.cshtml；GTec.Procurix.Web/wwwroot/js/inventory/opening-balances.js|
|Index Sidebar 兩項 / Details 四項原樣|PASS|僅 Index 分支調整|
|保留 Page Layout / Tab / Tools|PASS|Toolbar / Layout / Sidebar 共用行為原樣|
|簡短 Light Info Alert|PASS|Index 提醒文字及 KTUI class|
|Dropzone 標準與簡短內容|PASS|沿用既有 component；僅一處局部 spacing 變數|
|簡短 Help / 一組 Upload 一列|PASS|Label / 必填 / Help / Inline Validation 保留|
|File Summary 僅選檔後顯示|PASS|摘要包含檔名大小、替換與移除|
|Footer Upload / Cancel 最右與初始 disabled|PASS|保留既有 Footer 操作|
|Busy / 檔案驗證 / Inline 保留|PASS|無新 validation 業務規則；選檔/替換/移除/拖曳保留|
|Empty State compact / 單一 Action|PASS|無重複下載範本按鈕|
|Upload success 回 Index 清單 / 既有單次 Toast|PASS|Collect POST 原樣；Index 消費既有 TempData，無額外成功 Alert|
|移除第三 workflow / 不以本頁最新冒充本次結果|PASS|Session Details 結果區保持原樣|
|Table 10 欄 / sticky / scroll / badge|PASS|欄位、來源、欄寬原樣|
|Table QueryString / Paging / Search / PageSize 保留|PASS|原有 QueryString 多值處理及查詢邏輯原樣；統一 anchor|
|Operation 僅查看 Session|PASS|三點 KTUI Menu 及 KeenIcon 保留|
|Page 高度收斂 / 無新 CSS / 全域寬度未動|PASS|既有 spacing utility 與 dropzone 變數；未做瀏覽器視覺實測|
|既有 Batch CRUD JS prefix byte-equivalent|PASS|只調整 collection form handler|
|Details 下載 / Alert / Toast JS 原樣|PASS|共用下載與 Toast handler 完全一致|
|Backend / Parser / SQL / Template / Storage / Domain 未改|PASS|逐位元比對原 Full ZIP 全部檔案|
|無新增架構 / 測試 / 第三方 / Browser Automation|PASS|本輪只改三個既有檔案，未建立測試框架|
|JavaScript 語法|PASS|node --check，exit 0|
|Web / Razor Build|PASS|一次正式 Build，0 Errors、69 Warnings，詳見 log|
|Full / ChangedFiles 封裝|PASS|CRC、根 VERSION 661、GTec 專案路徑、內容一致與差異範圍比對|
|Test Site 實際互動與 1920×1080 視覺 UAT|N/A|本輪依指令只做靜態檢查、語法檢查及 Build；未執行瀏覽器驗證，待使用者 UAT|
|DB / Parser 執行驗證|N/A|本版禁止，程式及 SQL 逐位元相同，未執行|

PASS 僅涵蓋各列明列的靜態或 Build 證據，不代表實際瀏覽器／DB 操作測試。無 FAIL。

套用：停止網站，套用 Full 或 ChangedFiles（後者不可作 Baseline），重新建置並啟動。無新增 SQL、Migration 或資料匯入步驟。

UAT：未選檔 Upload disabled；選檔顯示檔名／大小／替換／移除；無效檔 Inline；上傳期間禁用重複操作；成功後回清單 anchor 並顯示一次 Toast；自行查看 Session；搜尋／分頁／Page Size 保留查詢並回清單。
