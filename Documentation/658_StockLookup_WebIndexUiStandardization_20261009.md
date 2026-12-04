# 658 Stock Lookup Web Index UI Standardization

唯一 Baseline：本次上傳的 `658Test.Procurix_Baseline_20261009(1).zip`。
SHA-256：`9ea82461cc456886a49f8a5707fc51a95dd8cfedcb1f1685f25368cb5f6f6739`。
VERSION=658。本次只修改 `/Inventory/StockLookup` 的 Desktop 綜合查詢呈現。

## Desktop 結構

container-fixed → 標準 Page Header → kt-card / kt-card-grid。
DataTable Header 左側標題及說明，右側固定 w-72 Quick Search + Filter Icon。
KT Accordion 放 Warehouse／Zone／Storage／Sort／IncludeZero 及清除／套用；有效條件預設展開。
同一主外框內 Item／Layer／Bin 三個一致的 DataTable Section：Header → kt-card-table / gtec-datatable-scope → gtec-datatable-scroll → kt-table kt-table-border → tbody → kt-card-footer。

每區有獨立 Count 與 Pagination，Footer 各有同步的共用 PageSize 控制（20／50／100）。換某區頁碼只改 pageItem／pageLayer／pageBin 中對應值，其他頁碼與 Q／WarehouseId／ZoneId／Storage／IncludeZero／Sort／PageSize 保留。新 Quick Search／套用條件重設三區至第1頁。改 PageSize 保留頁碼；若該區頁碼超出有效末頁，僅該區重新讀取末頁。仍呼叫既有 Rows API，Page 僅是該API單次查詢參數，未將瀏覽器三組頁碼合併成單一值。

## 三區欄位

- Item：品名、規格、SKU代碼、依 InventoryStatus 分開的數量及SKU Base Unit、儲位數、Detail。
- Layer：LocationCode、名稱、依狀態的庫存摘要、品項數、類型、Detail。
- Bin：BinCode、BinName、Status、依狀態的庫存摘要、品項數、Detail。
- 各區既有 Warnings 於庫存摘要內顯示，Detail Link 導向原正式頁。
- StockCard 缺少 Warehouse／Zone／Rack／Level 分拆、Current Location、最後移動／異動、Bin數，故未硬補欄位，未額外查 Header、未做N+1。
- Quantity 不跨狀態／單位混合加總，仍顯示API原有Totals。

## 實際成熟 View 參考

1. `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Index.cshtml`：container-fixed、Page Header、kt-card-grid、gtec-datatable-card-header、Table外框／scroll／table-border、Footer、Pagination Class。
2. `GTec.Procurix.Web/Areas/AgentTools/Views/VendorDiscovery/Index.cshtml`：Page Header的標題／說明、Header右側w-72搜尋、原生KT Accordion、hasAdvancedFilter、有效條件展開、hidden條件、五頁範圍Pagination。
3. `GTec.Procurix.Web/Areas/Masters/Views/Vendors/Index.cshtml`：kt-card-heading／title／description、Filter Icon、kt-form-item／label／select、清除／套用按鈕。未複製Vendor專屬CSS。
4. No Records 精確沿用 OpeningBalances：`tr > td colspan`、`text-center py-10 text-secondary-foreground`、`SharedText["Common.Empty"]`。本頁依本次要求覆寫參考頁的零筆Footer隱藏規則，三區0筆仍保留表頭、Footer、Count和Pagination。
5. Inventory OpeningBalances 的 `_Toolbar` 包含批次入庫／開帳導覽，本頁未帶入其業務操作；Search Form 不加入返回按鈕。

## Error / Empty

每區正常0筆顯示Common.Empty，不隱藏Section，不顯示紅字。Resolve成功沿用Detail跳轉，Retired精確查詢亦保持原規則；不存在的精確箱碼／儲位碼只顯示標準Empty，不做模糊替代。API錯誤顯示danger訊息及Retry，保留Table結構。初始已存在完整Table DOM，再從既有API讀取資料，沒有新增Empty Card或Loading Card。

## Localization

新增三份Inventory資源中的獨立Key：
`Stock.ComprehensiveTitle`、`Stock.ComprehensiveDescription`、`Stock.Categories`、`Stock.DesktopSearchHelp`、`Stock.AdvancedSearch`、`Stock.StorageMethod`、`Stock.FooterCount`、`Stock.Show`、`Stock.PerPage`、`Stock.Type`、`Stock.Home`、`Stock.DesktopLayer`。
沿用Stock各既有欄位與狀態、Shared Common.Empty／View／Actions／ClearFilters／ApplyFilters、Menu.Inventory。既有所有資源值保持不變，Stock.Title未修改。

## Sidebar / Breadcrumb

`_WarehouseSidebar` 只將entry.Key=stock的顯示改為Stock.ComprehensiveTitle。既有Selected=stock、父query群組here show以及Permission過濾保持原樣，不建立第三層。
共用`_Breadcrumbs`新增Inventory + StockLookup + Index分支，顯示「首頁 > 倉儲管理 > 庫存查詢 > 綜合查詢」。僅此分支改Home顯示；其他Controller／Action原邏輯未改。Desktop Partial無手刻Breadcrumb，原View內重複導覽只留於原PWA／Detail分支。

## 修改範圍與靜態確認

- Controller：未修改。
- Service／DTO／Query Core：未修改。
- JS：新增stock-lookup-desktop.js，僅Desktop Search / InitialAction=Search載入；stock-lookup.js保持原包完全相同。
- PWA、Detail：原View body保持相同，沿用原腳本，掃碼／Continuous／Recent／Footer未修改。
- DB／SQL／Migration／Snapshot／Permission：未修改。
- Localization XML已解析確認無重複Key及既有值不變；Desktop JS已做語法靜態解析；全檔與原ZIP差異已盤點。
- 無發現Blocking Issue；未執行Build、Run、Runtime Test、部署或SQL，因此不宣稱已通過編譯或畫面驗收。交由使用者Visual Studio Build驗收。

## Razor Fix

使用者Visual Studio Build回報 _DesktopIndex 第110、127、128行 RZ2005／RZ1011。原因是屬性中的 @section 被視為Razor保留指令。僅將迴圈變數與引用改為resultKind，HTML section標籤與資料欄位、JS選取器保持相同。靜態確認已無 @section 變數引用；尚待使用者重新Build驗收。

## ChangedFiles

ZIP root有VERSION=658，程式檔保留GTec.Procurix.Web/與Repo-relative path，另含本次CHANGELOG及說明。不Flatten，不包含完整專案、舊Baseline、Git或編譯產物。此ZIP只覆蓋本次改動，不能當完整Baseline替換專案。

修改檔案清單：

- GTec.Procurix.Web/Views/StockLookup/Index.cshtml
- GTec.Procurix.Web/Views/StockLookup/_DesktopIndex.cshtml（新增）
- GTec.Procurix.Web/Views/Shared/_WarehouseSidebar.cshtml
- GTec.Procurix.Web/Views/Shared/_Breadcrumbs.cshtml
- GTec.Procurix.Web/Resources/Inventory/InventoryResource.resx
- GTec.Procurix.Web/Resources/Inventory/InventoryResource.zh-TW.resx
- GTec.Procurix.Web/Resources/Inventory/InventoryResource.en-US.resx
- GTec.Procurix.Web/wwwroot/js/inventory/stock-lookup-desktop.js（新增）
- CHANGELOG.md
- Documentation/658_StockLookup_WebIndexUiStandardization_20261009.md（新增）
- VERSION（內容仍658，依交付要求隨包附上）

完成後停止，其他庫存查詢頁與PWA未擴張修改。

## 補充交付

依使用者最新要求，同時提供完整專案ZIP與整合所有本次UI改動及Razor Fix的ChangedFiles ZIP。完整專案以本次Baseline原始所有檔案加上本次改動形成，沒有帶入其他舊工作樹；既有檔案未刪除。完整包保留Baseline根目錄結構（VERSION、GTec.*），Baseline未包含.git，故完整包亦不帶入.git。VERSION=658；兩包均尚待Visual Studio Build驗收。
