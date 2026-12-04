# 658 Warehouse Foundation UI Closure Fix

2026-10-09；VERSION=658。

## 延續基準及驗收狀態

直接修改上一輪已交付 Warehouse Foundation Page Tabs and DataTable 的最新 `stock-ui-work`。修改前保存逐檔副本；沒有解壓舊 ZIP、套用舊 ChangedFiles、重建上一輪內容或升 659。

已閱讀本次需求與兩張截圖並完成靜態巡檢。**未 Build、Run、Runtime Test、部署、執行 SQL 或測試**；實際 Razor／C# 編譯、Enter、Switch、Accordion、Light／Dark 呈現仍由使用者 Visual Studio 驗收。沒有發現其他阻擋本次交付的問題。

## 修正摘要

| 項目 | 最終結果 |
| --- | --- |
| 三頁 Tab spacing | `_FoundationManagementTabs` 移除 `mb-7.5`；只由兩個 Index 的相同 `grid gap-5 lg:gap-7.5` 控制距離 |
| Warehouse Header | 原標準 Icon＋Keyword Input，Enter 查詢；無 Search Button／Filter／Accordion |
| Location Header | 同一 Keyword Input＋KTUI Filter Icon；Accordion 只有 Warehouse／Location Type／Status |
| Bin Header | 左側 KTUI Include Retired Switch＋右側單一 BIN- Input Addon；無一般 Keyword UI／Search Button／Filter／Accordion |
| Footer | 三頁繼續使用 `_ManagementListFooter`，20／50／100、結果數、Pagination |
| 操作 | Breadcrumb、Tab Active、Header 右側 Create、Bin Edit／Move／Retire／Reactivate／History 保留 |

Header 的 `py-7 px-7` 是既有正式樣式；`Views/Shared/_Layout.cshtml` 的 gtec-datatable-card-header 已明訂 1.75rem 上下 padding，OpeningBalances／StockLookup 也使用同樣結構，因此保留。沒有新增 spacing CSS 或假 Input Group CSS。

## 實際 Template／成熟 View 參考

| 元件 | 實際路徑 | 沿用方式 |
| --- | --- | --- |
| Search／DataTable | ThemeReference/metronic-9.5.0/demo1/account/members/team-members.html | label.kt-input＋ki-magnifier＋input；kt-card-grid／kt-table／sort header |
| Input Addon | ThemeReference/metronic-9.5.0/demo1/store-client/shopping-cart.html；store-client/search-results-list.html（同一 demo1 下） | div.kt-input-group → span.kt-input-addon → input.kt-input；文字 BIN- 不使用 icon addon modifier；控制內沒有 gap／margin |
| Input Addon 已完成實作 | GTec.Procurix.Web/Views/StockLookup/_DesktopIndex.cshtml | 同樣的文字 Prefix＋數字 Text Input DOM；本次沒有修改 Stock Lookup |
| KTUI Switch | ThemeReference/metronic-9.5.0/demo1/account/home/settings-sidebar.html | input.kt-switch[type=checkbox]、label.kt-label；KTUI 正式 Switch，不新增自訂 Checkbox CSS |
| Tab Template／Route Pattern | ThemeReference/metronic-9.5.0/demo1/account/home/settings-sidebar.html；GTec.Procurix.Web/Areas/AgentTools/Views/Shared/_VendorDiscoveryPageTabs.cshtml | 保留目前跨 Route Page Tab，只去掉下方 Margin |
| Filter／Accordion | GTec.Procurix.Web/Areas/AgentTools/Views/VendorDiscovery/Index.cshtml；GTec.Procurix.Web/Areas/Admin/Views/ErrorLogs/Index.cshtml；GTec.Procurix.Web/Views/StockLookup/_DesktopIndex.cshtml | kt-accordion／item／toggle／content／wrapper；有效條件時 active＋展開 |
| Select／Form | GTec.Procurix.Web/Views/StockLookup/_DesktopIndex.cshtml | kt-form-label、kt-select、既有 grid 表單結構 |
| Header／Empty／Footer | GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Index.cshtml；GTec.Procurix.Web/Views/Shared/_Layout.cshtml | gtec-datatable-card-header、Common.Empty muted row、原共用 Footer |

沒有新增／修改 CSS、Icon Library 或 UI Framework。所有文字使用既有 Localization Keys／InventoryCodeDisplay，不新增硬編碼中文 UI。

## Location Filter 實作及狀態

FoundationController.Index 新增 `warehouseId`、`locationType`、`status` Query 參數；僅 Location mode 使用。Warehouse mode 忽略這三項，不增加 Warehouse Filter。

- Warehouse Dropdown 的 Value 是正式 int Id，顯示 WarehouseCode / WarehouseName；只讀載入既有倉庫，包含停用倉庫，方便搭配停用儲位查詢。
- Location Type 白名單僅 Zone／Rack／Level；名稱沿用 InventoryDisplay 的 INV_LOCATION_TYPE，不提供 Bin。
- Status 為全部（空值）、Active、Inactive；按 WarehouseLocation.IsActive 篩選。
- Keyword、三項 Predicate 在 CountAsync、OrderBy、Skip／Take 前一起作用，沒有前端假 Filter。
- 無效 Type／Status 回到不篩選；WarehouseId 僅接受正值。無效／不存在的正 WarehouseId 不會擴大查詢結果。
- 套用條件 page=1；Keyword Enter 保留既有 Filter；套用 Filter 前同步目前輸入中的 Keyword。
- 有任何有效 Filter 時 Accordion 預設展開，否則收合。
- 清除條件透過原 Shared State 的 `PageUrl(1, clearLocationFilters: true)`，清除三項 Advanced Filter、回第一頁，保留 Keyword／Sort／Descending／PageSize，不建立第二套 URL Builder。

Shared State 新增 WarehouseId／LocationType／Status／HasLocationFilter。PageUrl 在 Location mode 編碼保存 q、warehouseId、locationType、status、sort、descending、page、pageSize、mode；Footer PageSize Form 和 Keyword Form 同步保存三項條件。排序連結繼續使用同一 PageUrl；換頁或 PageSize 不會遺失 Filter。

## Bin 行為及 Service

Desktop Header 只有 `label.kt-label > input.kt-switch` 和 `div.kt-input-group > span.kt-input-addon + input.kt-input`。Switch 在輸入左側，兩者之間是獨立 Control 的標準間隔；**BIN- Prefix 與 Input 內部沒有 gap**。

數字輸入用 text＋inputmode=numeric＋digits pattern，最小 JS 限制為 0–9；Enter 原生 GET 查詢，沒有 Search Button。Switch onchange 使用原生 requestSubmit，立即查詢、page=1，保留當前數字、Sort／Descending／PageSize。

新增 WarehouseBinService.NormalizeCodeNumberAsync：只讀正式 NumberingSequence INV_BIN／Year=0，確認 Prefix=BIN／Padding=4，沿用現有 CreateAsync 的 `Prefix + "-" + number.ToString("D" + Padding, InvariantCulture)` 正式規則。沒有讀取或更改 CurrentNo 來占號，也不修改 IsActive 或設定。

- 5 → BIN-0005；25 → BIN-0025；125 → BIN-0125；9999 → BIN-9999；10000 → BIN-10000。
- 長度超過四位不截斷；數字按非負 Int64 驗證（最多 19 字元）；不接受符號、小數、溢位值，錯誤回應沿用既有 Input Localization。
- 空數字回到一般清單；輸入框保存原數字，例如 5，不要求完整 BinCode。
- 新 UI 以 binNumber 傳入，Service 轉成 Keyword 後 SearchPageAsync 使用精確 BinCode Predicate，避免 BIN-0005 意外匹配 BIN-00050 或箱名。
- 原 q 的 BinCode／BinName 模糊搜尋仍保留後端相容性；原 picker SearchAsync／Take(200) 不變，管理清單仍用 SearchPageAsync 的真正資料庫分頁。
- Shared State／Footer 保存 binNumber、retired、q、Sort／Descending／PageSize／Page。排序、換頁、PageSize 持續精確搜尋。

Bin Create／Edit／Move／Retire／Reactivate／History Controller、Service 寫入操作、Audit、Modal 和原 warehouse-bins.js 均未修改。

## 相依修改

| 類型 | 是否修改 | 範圍 |
| --- | --- | --- |
| Controller | 是 | Foundation.Index 三項 Filter；WarehouseBins.Index 數字轉碼並傳精確搜尋 |
| ViewModel／Shared State | 是 | 倉庫下拉資料、Location Filter、BinNumber、共用 PageUrl 清除／保存條件 |
| Application Interface／Service | 是 | 只讀 Bin Normalize 方法；SearchPageAsync 增加預設 false 的 exactBinCode 參數，原相容查詢不變 |
| JS | 是 | 新增 warehouse-foundation-search.js，僅數字限制及 Filter 套用時 Keyword 同步；不處理 Bin 格式化 |
| CSS／Localization Resource | 否 | 沿用現有 Template Class 與文字 Keys |
| Domain／DB／SQL／Migration／Snapshot | 否 | 完全不變 |

## 30 項靜態確認

1. 延續目前最新 Work 工作樹。
2. 未退回舊 Baseline。
3. Tab 不再附帶 Bottom Margin。
4. 三頁只保留同一外層標準 Gap。
5. Warehouse 只有 Search。
6. Warehouse 無空 Filter。
7. Location 保留 Search。
8. Location 有正式 Filter Accordion。
9. Filter 僅 Warehouse／LocationType／Status。
10. 三項 Predicate 由 Server-side Query 執行。
11. 分頁／排序／PageSize 保存 Filter。
12. Bin 無 Filter Button。
13. Bin 無 Accordion。
14. Include Retired 使用 input.kt-switch。
15. Switch 在 BIN Input 左側。
16. Bin 使用正式 kt-input-group／kt-input-addon。
17. Prefix 和 Input 內部無 gap／margin。
18. Bin 無 Search Button。
19. Enter 走原生 GET Form；尚待使用者操作驗收。
20. D-format 由 Service 讀取正式 Prefix／Padding，Razor／JS 不做格式化。
21. Bin Count／Skip／Take 真正分頁保留。
22. Server-side Sort 與方向標示保留。
23. 三頁 No Records 使用 SharedText[Common.Empty]。
24. 共用 Footer 保留。
25. Breadcrumb 原樣保留。
26. Tab Active 原樣保留。
27. Create Action 繼續在 Page Header 右側。
28. 無第二套 Framework 或第三方套件。
29. 已巡檢上述實際 Template／成熟 View。
30. VERSION=658。

以上是來源檢查，未執行 Build、Run 或測試。

## 修改檔案清單

1. GTec.Application/Inventory/IWarehouseBinService.cs
2. GTec.Infrastructure/Services/Inventory/WarehouseBinService.cs
3. GTec.Procurix.Web/Areas/Inventory/Controllers/FoundationController.cs
4. GTec.Procurix.Web/Areas/Inventory/Controllers/WarehouseBinsController.cs
5. GTec.Procurix.Web/Areas/Inventory/Models/InventoryFoundationListViewModel.cs
6. GTec.Procurix.Web/Areas/Inventory/Models/WarehouseManagementListState.cs
7. GTec.Procurix.Web/Areas/Inventory/Views/Foundation/Index.cshtml
8. GTec.Procurix.Web/Areas/Inventory/Views/Shared/_FoundationKeywordSearch.cshtml（新增）
9. GTec.Procurix.Web/Areas/Inventory/Views/Shared/_FoundationManagementTabs.cshtml
10. GTec.Procurix.Web/Areas/Inventory/Views/Shared/_ManagementListFooter.cshtml
11. GTec.Procurix.Web/Areas/Inventory/Views/WarehouseBins/Index.cshtml
12. GTec.Procurix.Web/wwwroot/js/inventory/warehouse-foundation-search.js（新增）
13. CHANGELOG.md
14. Documentation/658_WarehouseFoundationUiClosureFix_20261009.md（新增）

ChangedFiles 另帶未變動的 VERSION=658；保留 Repo-relative Path，ZIP root 為 VERSION／GTec.*／CHANGELOG／Documentation，沒有 Flatten。

## 交付

- 658Test.Procurix_WarehouseFoundationUiClosureFix_FromLatestWork_20261009.zip
- 658Test.Procurix_WarehouseFoundationUiClosureFix_ChangedFiles_FromLatestWork_20261009.zip

兩包主名稱完全相同，只差 _ChangedFiles。完整包保留完整累積最新程式、ThemeReference、vendors／media、既有 TSQL、Migration／Snapshot 等必要內容；不包含 git／vs／bin／obj 或 runtime 快取，未做 Repository Cleanup。

無 Schema／Seed 異動，沒有新 SQL。完成後停止，等待 Visual Studio Build／操作驗收。
