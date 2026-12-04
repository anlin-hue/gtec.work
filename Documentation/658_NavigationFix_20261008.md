# 658 Navigation Fix — Warehouse / Location / Bin Management Navigation Completion

正式版本維持 658。唯一基準為使用者已 Build 正常的 658 完整包 + 658 Razor Fix；本次重新取用最新上傳檔案，套用 Razor Fix 後與先前修正工作樹逐檔相同。未用 657 作為本次差異基準。

## 修改前入口盤點

| 功能 | 原入口 | 現況／缺口 |
| --- | --- | --- |
| 倉庫管理 | `/Inventory/Foundation/Create?mode=Warehouse` | Sidebar 與總覽有入口，但直接建立；沒有成熟管理清單。 |
| 儲位管理 | `/Inventory/Foundation/Create?mode=Location` | Sidebar 與總覽有入口，但直接建立；沒有成熟管理清單。 |
| 箱子管理 | `/Inventory/WarehouseBins` | 已有正式 Controller、View、Service、導覽 catalog 與 Active；缺少 Feature.bins 翻譯、Breadcrumb、說明及空資料提示。 |
| Foundation | `/Inventory/Foundation/Index` | 原本重新導向建立倉庫，沒有管理頁。 |
| 倉儲總覽 | `/Inventory/Preview` | 已有模組 landing，重用它，不新增 Dashboard。 |

開始前檢查 `_Sidebar.cshtml`、`_WarehouseSidebar.cshtml`、`WarehousePreviewModels.cs`、Preview／Foundation／WarehouseBins Controller 與 View、PermissionAuthorizationHandler、InventoryCodeDisplay、Inventory 資源及 Warehouse／WarehouseLocation Model。也搜尋 Warehouse、Foundation、WarehouseBins、Inventory.Foundation.Manage、各管理名稱、Module landing 與 Active 判斷。

## 正式入口與導覽

| 功能 | 正式入口 | 建立／操作 |
| --- | --- | --- |
| 倉庫管理 | `/Inventory/Foundation/Index?mode=Warehouse` | 唯讀清單 → 原 `Create?mode=Warehouse` 表單 |
| 儲位管理 | `/Inventory/Foundation/Index?mode=Location` | 唯讀清單 → 原 `Create?mode=Location` 表單 |
| 箱子管理 | `/Inventory/WarehouseBins` | 原有全部操作，未重寫 |

Foundation 原本沒有管理清單，故在同一 Controller 的 Index 補一個模式切換的唯讀清單 View；沒有新增 CRUD 或第二套 Bin 頁面。每頁 50 筆，排序固定，保留有效／停用資料及 Seed 顯示，沒有清理或異動資料。

Sidebar 仍由既有 drill-down、KTMenu 與 WarehouseNavigation catalog 產生。只替換 Warehouse／Location URL、補缺失 bins 翻譯與既有總覽文字本地化，沒有增加選單層級。`_Sidebar.cshtml` 結構沒有修改。

既有倉儲總覽、Foundation 管理／建立頁及 WarehouseBins 頁重用 `_FoundationManagementNavigation.cshtml` 三張 KTUI Card。圖示使用現有 Keenicons：ki-home-2、ki-geolocation、ki-package；未引入圖示套件。

Active 使用共同 WarehouseNavigation.Selected；Warehouse／Location 明確 mode 及未指定 mode 的 Index／Create 均對應正確功能，Bin 保留既有 bins 判斷。Sidebar 原 group here/show 與 entry active 仍有效；管理 Card 使用 active、border-primary 與 aria-current。

## 權限、Breadcrumb 與本地化

三個管理入口都使用既有 `Inventory.Foundation.Manage`。卡片 partial 額外呼叫既有 AuthorizationService，Sidebar 仍依既有 Allowed 過濾，Foundation／WarehouseBins Controller 的 Authorize 保留。SYSTEM_ADMINISTRATOR 沿用 PermissionAuthorizationHandler 的資料庫即時 bypass，沒有自行增加角色判斷或 Permission。

Foundation 管理頁、建立頁與 Bin 頁顯示「倉儲管理 / 基本資料 / 對應管理功能」路徑；建立 Batch 原有路徑仍連批次入庫。管理清單／建立頁提供返回路徑；Bin Title 與 H1 顯示箱子管理，補「管理可移動箱子、目前所在儲位與搬移歷程」。Bin 清单卡標題改 H2，避免重複 H1。

沿用 648 IStringLocalizer / InventoryResource：補 Feature.bins、三類管理描述、清單欄位、狀態、分頁、返回、Breadcrumb、空資料文字；英文統一 Warehouse Management、Location Management、Bin Management，Bin.Create 為 Create Bin。三份 resx 的新增鍵一致且沒有重複。

Bin 無資料時有明確 Empty State，既有「建立箱子」按鈕仍顯示，繼續綁定原 bin-create handler。BinCode、BinName、Current Location、Status、庫存提示、Edit／Move／Retire／Reactivate／History、原 Modal 與 JS 都保留；沒有改 Service、Entity、Movement 或操作 API。

## Location 舊 Bin 語意

巡檢 Inventory Views 與 Inventory Resources 沒有找到「Bin Location」「Level / Bin」「Level or Bin」「第五層」「建立 Bin」或 LocationType=Bin 的舊 UI 語意。現有 LocationType 選項仍由 CodeList 經 InventoryCodes.LocationTypes 限制為 Zone／Rack／Level；Bin 是獨立 WarehouseBin，不加入建立儲位流程。歷史文件／SQL／Migration 不在本次導覽修改範圍，全部保留原內容。

## 靜態確認與限制

已核對正式 URL、Controller route、入口權限、Active 分支、卡片與 Breadcrumb、資源 XML／鍵值、原 Bin 功能及差異範圍。沒有執行應用程式、Build、Run、任何測試、SQL 或部署；未操作 DB、Seed、Migration、Snapshot，也沒有開始 659。Build 與實際頁面驗收由使用者執行；本文不宣稱 runtime 驗證通過。

ChangedFiles 以本次 658 + Razor Fix 為差異基準，保留 Repository Relative Path；包含根目錄 VERSION=658。完整包包含相同修正。

## 修改檔案清單

- `CHANGELOG.md`
- `Documentation/658_NavigationFix_20261008.md`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/FoundationController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Models/InventoryFoundationListViewModel.cs`
- `GTec.Procurix.Web/Areas/Inventory/Models/WarehousePreviewModels.cs`
- `GTec.Procurix.Web/Areas/Inventory/Views/Foundation/Create.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/Foundation/Index.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/Preview/Index.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/Shared/_FoundationManagementNavigation.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/WarehouseBins/Index.cshtml`
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.en-US.resx`
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.resx`
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.zh-TW.resx`
- `GTec.Procurix.Web/Views/Shared/_WarehouseSidebar.cshtml`
- `VERSION`（封裝必要檔案，內容仍為 658）

## 分頁 Route 修正（2026-10-08）

使用者第二頁截圖顯示 `/Inventory/Foundation?mode=Location&page=2` 回傳 404。Foundation 原 Attribute Route 僅有 `/Inventory/Foundation/[action]`，現在為同一 Index action 增加 `/Inventory/Foundation` 根路徑 alias，保留 `/Inventory/Foundation/Index`。兩種入口沿用同一個 50 筆分頁查詢、mode/page 參數与 Controller 權限。補根路徑未指定 mode 的 Warehouse Active 判斷。沒有新增管理頁或調整 DB。僅核對原始碼，未 Build、Run 或執行測試。
