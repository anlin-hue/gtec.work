# 658 Warehouse Foundation Page Tabs and DataTable

日期：2026-10-09。VERSION=658。

## 基準與狀態

唯一延續基準為上一輪 **658 Stock Lookup Desktop Header Fix 完成後的最新 Work 工作樹**。直接修改現有成果，修改前保存逐檔對照副本，未重新套用較早 ZIP。完整包包含所有目前最新累積成果。

已完成程式與資源靜態巡檢及 ZIP 封裝確認。**未 Build、Run、Runtime Test、部署或執行 SQL**；C#／Razor 實際編譯及操作仍待使用者 Visual Studio 驗收。沒有發現其他阻擋本次交付的問題，不宣稱 Runtime 已驗證。

## 最終 UI / Route

| 頁面 | 原正式 Route | 最終結構 |
| --- | --- | --- |
| 倉庫管理 | /Inventory/Foundation/Index?mode=Warehouse | Header＋建立倉庫 → 共用 Page Tab → Keyword Search → 3 欄 KTUI Table → 共用 Footer |
| 儲位管理 | /Inventory/Foundation/Index?mode=Location | Header＋建立儲位 → 共用 Page Tab → Keyword Search → 6 欄 KTUI Table → 共用 Footer |
| 箱子管理 | /Inventory/WarehouseBins | Header＋建立箱子 → 共用 Page Tab → Keyword Search＋Filter Accordion → 6 欄 KTUI Table → 共用 Footer；原操作 Modal 保留 |

三頁不再呈現三張大型 Navigation Card，沒有重複 Table Title。Page Tab 顯示倉庫管理／儲位管理／箱子管理，原 WarehouseNavigation.EntryUrl 與 Selected 判斷保留，僅導向既有正式 Route，不新增 Action 或 Dashboard。

新共用 `_FoundationManagementTabs` 僅供本次三頁使用。原 `_FoundationManagementNavigation` 原樣保留給 Foundation/Create 與 Preview，避免本次擴張修改其他 Inventory 頁面。

## 實際 Template / View 參考

| 項目 | 實際來源 | 使用內容 |
| --- | --- | --- |
| Tabs Template 巡檢 | ThemeReference/metronic-9.5.0/demo1/account/home/settings-sidebar.html | kt-tabs／kt-tabs-line／Active 概念；該範例為同頁 Panel，本次跨 Route 導覽沿用下列成熟 Page Navigation |
| 跨 Route Page Tab | GTec.Procurix.Web/Areas/AgentTools/Views/Shared/_VendorDiscoveryPageTabs.cshtml；GTec.Procurix.Web/Views/StockLookup/_DesktopIndex.cshtml | gtec-page-navigation、border-b、border-primary Active、aria-current；未新增 Tab CSS |
| DataTable / Search / Sort Template | ThemeReference/metronic-9.5.0/demo1/account/members/team-members.html | kt-card-grid／kt-card-header、label.kt-input＋ki-magnifier＋input、kt-table／border、kt-table-col／label／sort |
| DataTable 成熟頁 | GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Index.cshtml；GTec.Procurix.Web/Views/StockLookup/_DesktopIndex.cshtml | gtec-datatable-card-header／scope／scroll、標準 Table Footer／PageSize／Count／Pagination |
| Filter / Accordion | GTec.Procurix.Web/Areas/AgentTools/Views/VendorDiscovery/Index.cshtml | kt-accordion／item／toggle／content／wrapper，箱子 Include Retired 使用此結構 |
| No Records | GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Index.cshtml | Common.Empty，text-center py-10 text-secondary-foreground，標準 Table Empty Row |
| Pagination | GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Index.cshtml | kt-card-footer、kt-select、kt-datatable-pagination／button，前後頁＋目前頁附近數字 |
| 排序方向 Icon | GTec.Procurix.Web/wwwroot/assets/vendors/keenicons/styles.bundle.css | 既有 ki-arrow-up／ki-arrow-down；表頭另提供 aria-sort ascending／descending／none |

沒有新增／修改 CSS、JS、第三方 UI Library 或 Framework。

## Warehouse Search

FoundationController.Index 以 AsNoTracking 的 Warehouses Query 搜尋 WarehouseCode／WarehouseName。空白不篩選，Keyword Trim，最大 150 字。原 Policy Inventory.Foundation.Manage 不變。

標準 Search Input 僅有左側搜尋 Icon；GET Form 只有一個可輸入文字欄位，所以 Enter 使用原生表單送出，無 Search Button。搜尋重設 page=1，保留 mode、sort、descending、pageSize。

沒有新增 Warehouse／Status Filter，也沒有空 Filter Button。

## Location Search

FoundationController.Index 原 Location＋Warehouse＋Parent LEFT JOIN Query 補上 LocationCode／LocationName Keyword Predicate。沿用原資料欄位，不新增主檔欄位或篩選模型。

仍顯示代碼、名稱、倉庫代碼、層級、上層儲位與狀態。Enter 行為及有效 QueryString 保存同 Warehouse。沒有新增 Warehouse／Status／LevelType Advanced Filter，沒有修改 Warehouse→Zone→Rack→Level Domain Structure。

## 三頁 Server-side Sort

| 清單 | sort 白名單 | 資料庫排序值 |
| --- | --- | --- |
| Warehouse | Code、Name、Status | WarehouseCode、WarehouseName、IsActive |
| Location | Code、Name、Warehouse、LevelType、Status | LocationCode、LocationName、WarehouseCode、LocationType、IsActive |
| Bin | BinCode、BinName、Location、Status | BinCode、BinName、LEFT JOIN LocationCode、Status |

排序連結由共用 `_ManagementSortHeader` 建立，點目前欄位反轉 descending，新欄位先升冪，排序切換回第一頁。Header 顯示目前方向，aria-sort 標示狀態。非排序欄位維持普通表頭。

排序使用明確白名單 switch 的 EF OrderBy／OrderByDescending，追加 int Id tie-breaker；不接受動態 SQL 欄位字串。先排序再 Skip／Take，沒有 Client-only Sort。

Status／LevelType 按實際 Boolean／Code 排序；Warehouse 欄按顯示的 WarehouseCode，Location 按顯示的 LocationCode；沒有另做本地化字串排序或 Domain 狀態順位。

Keyword Search、Include Retired 套用、PageSize 切換與 Pagination 都保留 sort／descending。未知 Sort 回到 Code／BinCode。

## Bin Server-side Paging

新增 Application `WarehouseBinPage`（Items、TotalCount、Page、PageSize、Sort、Descending）及 IWarehouseBinService.SearchPageAsync，管理 Controller.Index 使用該方法。

資料庫 Query 沿用既有 BinCode／BinName Keyword 與 Include Retired 條件，LEFT JOIN CurrentWarehouseLocation 以取得 LocationCode；先 CountAsync 全部符合資料，再 OrderBy／ThenBy Id／Skip／Take 實際頁面，最後投影 WarehouseBinRow。

原 IsActive／Retired 可見規則、HasInventory 的 Quantity!=0 判斷與 RowVersion 資訊都保留。沒有先取 200 筆、ToList 後排序或前端分頁。原 SearchAsync Take(200) 仍供其他既有選箱／查箱流程，未更改；**本次管理清單不再使用它**。

原 Create／Edit／Move／Retire／Reactivate／History Action、Validation、Audit、Concurrency、Transaction、Bin Modal、data-id／data-version／name／location 欄位、AntiForgery 與 warehouse-bins.js 原樣保留。建立箱子按鈕移到 Page Header，仍使用同一 bin-create ID 與原 JS 操作。

## Footer / QueryString

共用 `_ManagementListFooter`：PageSize 20／50／100、TotalCount、顯示範圍、前後頁、數字頁碼，零筆也保留 Footer／PageSize／Count／Pagination。

三頁 QueryString：q、sort、descending、page、pageSize；Foundation 另帶 mode；Bin 另帶 retired。共用 WarehouseManagementListState.PageUrl 透過 QueryString.Create 編碼，特殊字元 Keyword 不會破壞連結。

搜尋／排序／Filter 套用回第一頁；換頁保留全部有效條件；變更 PageSize 保留目前 page，若超出新結果範圍由 Controller／Service Clamp 到最後有效頁。未知 PageSize 回 20，page 小於 1 或超出頁數均夾到有效範圍。

## Breadcrumb / Localization / Permission

共用 `_Breadcrumbs` 只補三個本次 Index 的正式分支：

首頁 → 倉儲管理 → 基本資料 → 倉庫管理／儲位管理／箱子管理。

沿用 Stock.Home、Shared Menu.Inventory、Group.masters、Feature.warehouses／locations／bins。基本資料為文字，不建立不存在的 URL。頁面內原重複 breadcrumb nav 移除，說明統一放 Page Header。

既有文字 Keys 全部沿用，新增只有三個（neutral／zh-TW／en-US 同步）：

- Management.SearchHelp
- Management.BinSearchHelp
- Management.locations.PageDescription

Empty 使用 Shared Common.Empty；Footer 沿用 Stock.Show／PerPage／FooterCount／Previous／Next。Bin Include Retired、各種 Action 及所有欄位 label 沿用既有 Inventory Keys。

三頁 Controller Authorization 與共用 Tab 的 Foundation.Manage 判斷均保留，SYSTEM_ADMINISTRATOR 沿用既有 bypass，不新增 Permission 或 Seed。

## 靜態範圍確認

逐檔比對修改前最新 Work：Domain、Stock Lookup、PWA、全部 JS／CSS、原 Bin Modal、Bin 寫入邏輯、原 picker SearchAsync、SQL／Migration／Snapshot／Secrets、Foundation Create、Preview View、原卡片 Navigation 未改。

資源 XML 可解析、無重複 Key；檢查白名單排序、Count／OrderBy／Skip／Take 順序、表單狀態、Route／Active／Permission、HTML 節點結構及 Repository-relative ZIP 清單。沒有執行測試、Build 或應用程式。

## 修改檔案

1. GTec.Application/Inventory/IWarehouseBinService.cs
2. GTec.Infrastructure/Services/Inventory/WarehouseBinService.cs
3. GTec.Procurix.Web/Areas/Inventory/Controllers/FoundationController.cs
4. GTec.Procurix.Web/Areas/Inventory/Controllers/WarehouseBinsController.cs
5. GTec.Procurix.Web/Areas/Inventory/Models/InventoryFoundationListViewModel.cs
6. GTec.Procurix.Web/Areas/Inventory/Models/WarehouseManagementListState.cs（新增）
7. GTec.Procurix.Web/Areas/Inventory/Views/Foundation/Index.cshtml
8. GTec.Procurix.Web/Areas/Inventory/Views/WarehouseBins/Index.cshtml
9. GTec.Procurix.Web/Areas/Inventory/Views/Shared/_FoundationManagementTabs.cshtml（新增）
10. GTec.Procurix.Web/Areas/Inventory/Views/Shared/_ManagementSortHeader.cshtml（新增）
11. GTec.Procurix.Web/Areas/Inventory/Views/Shared/_ManagementListFooter.cshtml（新增）
12. GTec.Procurix.Web/Views/Shared/_Breadcrumbs.cshtml
13. GTec.Procurix.Web/Resources/Inventory/InventoryResource.resx
14. GTec.Procurix.Web/Resources/Inventory/InventoryResource.zh-TW.resx
15. GTec.Procurix.Web/Resources/Inventory/InventoryResource.en-US.resx
16. CHANGELOG.md
17. Documentation/658_WarehouseFoundationPageTabsAndDataTable_20261009.md（新增）

ChangedFiles 另包含未改動的 VERSION=658，只包含本次相對上一輪 Header Fix 最新成果的異動，不 Flatten。

## 交付

- 658Test.Procurix_WarehouseFoundationPageTabsAndDataTable_FromLatestWork_20261009.zip
- 658Test.Procurix_WarehouseFoundationPageTabsAndDataTable_ChangedFiles_FromLatestWork_20261009.zip

兩包移除 _ChangedFiles 後檔名完全一致。完整包保留完整原始碼、ThemeReference、vendor／media assets、Migration／Snapshot、Documentation、scripts、必要 TSQL；排除 .git／.vs／bin／obj／App_Data LocalStorage／Runtime Cache Log，不做 Repository Cleanup。

VERSION 維持 658。無 DB Schema 或 Seed 異動，不提供新 SQL。完成後停止，等待使用者 Visual Studio Build 與操作驗收。
