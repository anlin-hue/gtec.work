# 644 倉儲管理 UI／導航重整＋預覽頁面

日期：2026-10-02。唯一基準：使用者提供的可編譯 643 完整包。
基準 ZIP SHA-256：`12a58c5e736ab119d2c174978f2177db58b62d537d7d4a3e2b636eb9ee3765d1`。

## 路徑與範圍

- `/Inventory/Preview`、`/Inventory/Preview/Index`：倉儲主選單／總覽預覽。
- `/Inventory/Preview/Feature/{key}`：功能導覽預覽及既有功能入口。
- `excel`、`image`、`capture`、`pending-images`、`pending-review`：使用既有唯讀批次查詢選擇 Draft，最多每頁 20 筆，支援搜尋及分頁。
- 未完成作業的 Feature 僅說明規劃與提供同群組導覽，無新增庫存寫入操作。

Root Sidebar 只替換原有倉儲分支的內容，其他群組與入口保留。點擊倉儲管理進入總覽預覽，不全面替換 638～643 正式頁面。

## Sidebar 實作

沿用 `_Sidebar.cshtml` 現有 `data-sidebar-drilldown-module`，首個有效連結為 `/Inventory/Preview`。第二層由 `_WarehouseSidebar.cshtml` 呈現七個群組，依權限顯示入口。

群組使用既有 `data-kt-menu-item-toggle="accordion"`、`data-kt-menu-item-trigger="click"`、`here show`／`active`、加／減箭頭及 Metronic spacing。子選單不放 icon，群組使用既有 KeenIcons。

保留原始 Sidebar JS、原始 `_Layout.cshtml`、KTUI／Metronic bundle、`kt-sidebar-collapse` toggle、localStorage 狀態、mobile drawer 與「返回主選單」drill-down 行為。沒有新增 Sidebar Framework、收合 JS、CSS 或第三方 UI 套件。

新功能 Catalog 同時供 Sidebar／Dashboard／Feature 使用，避免多份入口配置；非倉儲頁不會誤標倉儲總覽為 active。既有 Product／MaterialReview／Opening／Foundation 路徑對應到合理分組。

## 功能歸類

| 群組 | 本版入口 |
| --- | --- |
| 倉儲總覽 | KPI／待處理／異常／近期動態配置預覽 |
| 入庫作業 | 一般入庫預留；批次入庫沿用 OpeningBalances；Excel／圖片／PWA／待辨識／待確認選 Draft 後進既有功能 |
| 用料／出庫 | 領料、退料、補料、調整、跨倉庫調撥、同倉庫儲位異動均為規劃預覽 |
| 盤點作業 | 建立批次、現場盤點、結果、差異、覆核、盤盈／盤虧均為一般盤點規劃預覽，不導向期初入庫冒充一般盤點 |
| 庫存查詢 | 查詢／台帳／追溯／專案庫存預留；來源追溯可開既有批次明細 |
| 物料管理 | 品項清單、642 候選／Matching／Alias／Cleanup 沿用既有頁面；舊料號專頁預留 |
| 基本資料 | 倉庫／儲位沿用既有建立入口，單位沿用 Masters；Tracking 設定預留，保留原分類／品牌／類型入口 |

Excel 點選批次後至 Details，使用原工具列「Excel 匯入」。圖片與待辨識／待確認至同一 OpeningImageImport 圖片頁，不新增跨批次圖片 Queue。PWA 直接進既有 Capture 並帶正確 batchId。

UI Preview 把期初歸為批次入庫的一種來源；正式 BatchType 仍是原 Initial／Supplemental，Opening Transaction／Validation／Posting 不改成一般入庫引擎。既有正式頁面的期初名稱在本版保留，後續再逐步替換。

來源分類下拉只供預覽，預選一般入庫，另呈現採購入庫／期初批次／一般補登／退料入庫／其他調整；不提交、不保存新 Domain Code。

## Dashboard 資料與權限

KPI 六項：庫存品項數、庫存總量、倉庫、儲位、本月入庫、本月出庫。數值「—」代表未接統計，不代表 0；數量欄位標示依單位分開統計。

待處理／異常也使用「—」。近期動態使用專案 Data Table／三點選單，五類示意列清楚標示非正式資料；沒有假冒真實日期、單號或庫存。

Preview 需要登入，並沿用既有 Inventory.Foundation.Manage 或 Product 管理／查看權限進入倉儲；Feature 再依各既有 Policy 檢查。單位權限沿用 Masters.Units.View；原正式頁面仍自行授權。沒有新 Permission／Seed。

僅 Product 權限的使用者仍可進倉儲總覽／物料入口，Inventory 操作入口不顯示，也不能用 Feature URL 繞過權限。批次查詢失敗只顯示可理解訊息，詳細例外寫 Log。

## DB 與驗證

無 Schema／Entity／DbContext／Mapping／Migration／SQL 變更。沒有新正式 Workflow、統計服務、Ledger／Balance／Matching／AI／PWA Queue 改寫。

依指示未 Build、未啟動網站、未操作瀏覽器、未實際測試。只核對相關程式及交付內容，未宣稱 Sidebar 實際互動已測試通過。

## 瀏覽器驗證項目（NOT RUN）

1. Visual Studio 編譯後，Root「倉儲管理」進 `/Inventory/Preview`；其他模組仍進原入口。
2. 桌面 Sidebar 收合／展開、群組加／減摺疊、重新載入狀態、當前群組自動展開與子頁高亮；返回主選單仍是既有三線／返回列。
3. 從倉儲返回主選單再進專案／文件／內控；不應被倉儲總覽 active 影響。
4. 手機 Sidebar drawer、頁面 Card／KPI 排版、Table 橫向捲動、三點選單及 sticky 操作欄。
5. 七群組入口齊全；未完成作業顯示規劃預覽，無假保存／入出庫按鈕。
6. KPI、待處理、異常 Placeholder 清楚；近期動態示意列與來源分類預設「一般入庫」可預覽。
7. Excel／圖片／PWA Feature：Draft 搜尋／分頁，選擇批次送正確 batchId；沒有 Draft 時 Empty State 可返回原清單建立。
8. 圖片／待辨識／待確認皆進既有圖片頁，正式 AI、Preview、Matching／Validation／Import 邏輯維持；Posted 不出現在新 Draft Picker。
9. 物料候選、Matching、Alias、Cleanup、Product、Unit、Warehouse／Location 建立的既有入口正確；只有可用權限的入口顯示。
10. 分別以 Inventory、Product-only、無倉儲權限使用者確認 Sidebar 與直接 Feature URL 的授權；跨模組頁仍使用原 Sidebar。
11. 643 Opening／Posting、No-Opening 測試政策、PWA capture／offline upload 功能回歸由使用者執行；本版核心檔案與 643 逐位元保留。

## 封裝

完整包與指定 ChangesOnly 都相對本檔記錄的 643 基準產生。異動包根目錄 VERSION=644，保留 GTec.* 目錄，無刪除／搬移既有檔案。

另保留既有 PowerShell 覆蓋腳本辨識用的 `644Test.Procurix_ChangedFiles_From643_20261002.zip`；與指定 ChangesOnly 的內容／SHA-256 相同。腳本請選 ChangedFiles，不選完整專案 ZIP。

檔案清單與 before／after hash 見 `644_ChangedFiles.txt`、`644_ChangedFiles_SHA256.tsv`。ZIP CRC 與 643＋異動＝完整 644 的核對是封裝檢查，不是 Build／UI runtime 測試。

## Razor 修正

644 Razor Fix：修正 _ReceiveSources.cshtml 第一個 option 結束標籤與採購入庫起始標籤混接，改為六個完整 option 並分行排版。無 Schema 異動，未執行 Build／實際測試。

## 次選單縮排修正

644 Sidebar Fix：倉儲次選單移除 icon 後補足文字縮排，使用既有 Metronic bundle 的 ps-8，避免文字與左側導引線重疊。保留 KTMenu 與 Sidebar Script。未 Build／實際測試，無 Schema 異動。
