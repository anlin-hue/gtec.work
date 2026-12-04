# 644 修改摘要

以 643 為唯一基準。Preview：`/Inventory/Preview`；Feature：`/Inventory/Preview/Feature/{key}`。

沿用原 Metronic 9 KTMenu、collapse、mobile drawer、模組 drill-down／返回主選單 JS；新增七群組 Warehouse Sidebar 與共用 UI Catalog。KPI／待處理／異常為明確 Placeholder，近期動態為示意表格。Excel／圖片／PWA 先選 Draft，再進原流程；物料／基本資料沿用既有入口。

無 Schema、Migration、SQL、新 JS／CSS 或第三方套件。643 正式 Inventory／Import／Matching／Posting／PWA 程式逐位元保留。依指示未 Build、未實際測試。

644 Razor Fix：修正 _ReceiveSources.cshtml 第一個 option 結束標籤與採購入庫起始標籤混接，改為六個完整 option 並分行排版。無 Schema 異動，未執行 Build／實際測試。

## 新增檔案

- `Documentation/Warehouse/644_ChangeSummary.md`
- `Documentation/Warehouse/644_ChangedFiles.txt`
- `Documentation/Warehouse/644_ChangedFiles_SHA256.tsv`
- `Documentation/Warehouse/644_WarehouseUIAndPreview.md`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/PreviewController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Models/WarehousePreviewModels.cs`
- `GTec.Procurix.Web/Areas/Inventory/Views/Preview/Feature.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/Preview/Index.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/Preview/_ReceiveSources.cshtml`
- `GTec.Procurix.Web/Views/Shared/_WarehouseSidebar.cshtml`

## 修改檔案

- `CHANGELOG.md`
- `GTec.Procurix.Web/Views/Shared/_Sidebar.cshtml`
- `VERSION`

驗證項目詳見 `644_WarehouseUIAndPreview.md`。重點：Root 返回／其他模組導航、Sidebar 收合／群組／高亮、桌面／手機版面、Draft 選擇及既有功能入口、權限。

覆蓋腳本選 `644Test.Procurix_ChangedFiles_From643_20261002.zip`；它與指定 ChangesOnly 包內容相同。完整專案包不應套用到 ChangedFiles 專用流程。

## 次選單縮排修正

644 Sidebar Fix：倉儲次選單移除 icon 後補足文字縮排，使用既有 Metronic bundle 的 ps-8，避免文字與左側導引線重疊。保留 KTMenu 與 Sidebar Script。未 Build／實際測試，無 Schema 異動。
