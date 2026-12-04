# 658 Stock Lookup Web Page Tab Revision

日期：2026-10-09。VERSION：658。

## 延續基準與驗收狀態

直接延續上一輪目前已完成的 **658 Stock Lookup Web UI / Razor Fix 最新工作成果**（工作目錄 stock-ui-work）。修改前保存完整對照副本；沒有重新解壓舊 ZIP、重建前版成果或切回 658Test.Procurix_Baseline_20261009(1).zip。

本次只做程式碼與資源的靜態檢查，未 Build、Run、Runtime Test、部署或執行 SQL。程式仍待使用者 Visual Studio Build 驗收及操作驗收，不宣稱實際頁面已測試通過。

## 最終 UI 與查詢行為

- `/Inventory/StockLookup?tab=item|location|bin`；預設品項。
- Header「綜合查詢」＋既有說明；下方品項／儲位／儲存箱 Page Tab。
- 沿用既有 Desktop Partial；三個結果 Panel 只有 Active Panel 可見，初始化亦由 Razor 選定可見 Panel。只載入 Active Tab，未同時載入三套查詢。
- Table 上方移除重複類型 Title，僅保留 Search／Filter。每個結果 Panel 沿用標準 KTUI Table 欄位及 Footer。
- 品項：品名、規格、SKU、ProductCode、SKU/Product 料號候選；可不選候選，直接模糊搜尋。
- 儲位：只對正式 Level 的 LocationCode 做候選；部分代碼可查。候選 value 使用 int WarehouseLocationId。
- 選取 Item／Location 候選後，以正式 ID 篩選 Table，停留目前 Tab；僅操作欄「查看」進 Detail。輸入欄再次修改即清除舊選定 ID。
- 輸入 Bin 數字後做精確 BinCode 查詢，停留儲存箱 Tab；僅由「查看」進唯讀 Detail。
- 現有 Item 欄位：品名、規格、SKU 代碼、依狀態／BaseUnit 的庫存摘要、儲存位置數、操作。
- 現有 Location 欄位：LocationCode、名稱、既有庫存摘要欄、品項數、類型、操作。
- 現有 Bin 欄位：BinCode、BinName、Status、既有庫存摘要欄、品項數、操作；警告沿用 StockCard.Warnings。DTO 沒有 Current Location 等欄位，未新增或虛構。
- Layer／Bin 原 StockCard 不提供跨 SKU Qty Total，仍沿用原 DTO 與彙總限制，不添加跨單位合計。

## Autocomplete

參考 `Areas/ElectronicForms/Views/PaymentRequests/Create.cshtml` 中 epUnitAutocomplete 的 Suggestion List、160ms debounce、ArrowUp/ArrowDown/Enter/Escape、點選／外部關閉 Pattern；使用同樣 KTUI 樣式，不新增第三方 Library。此範例為頁面內實作，沒有直接可用的共用元件，因此 Desktop JS 用同模式局部實作。

本次加上：至少 2 字元、至多 10 筆、AsNoTracking、排序穩定、AbortController、舊回應防護、IME composition 防護、blur 關閉，以及 combobox/listbox 的 ARIA 屬性。候選只查主檔，不逐筆查 Balance，不讀附件或 AI 資料。

候選可包含零庫存對象；選定 Item／Location 後，正式 Table 仍遵守現有 IncludeZero 與倉庫等篩選，所以預設零庫存可能呈現標準 Empty Row，可使用原 IncludeZero 查看。

## Warehouse → Zone → Layer

使用現有 OptionsAsync 提供 Warehouse／Zone，Zone 依 WarehouseId 重建正式 option。未選 Warehouse 時 Zone disabled。

Warehouse 改變清除 Zone、Layer、選定 ID；Zone 改變清除 Layer、選定 ID。沒有完整上層選擇時 Layer disabled。Layers Endpoint 驗證 Zone 確屬該 Warehouse，再以 Level→Rack→Zone 關聯一次查詢；顯示 LocationCode＋Rack／Level 名稱，value 為 Level 的正式 int ID。請求可取消，舊回應不得覆蓋新選擇。

Layer 選取即執行查詢，仍留在儲位 Tab。Accordion 保留「清除條件」「套用搜尋」；既有 Storage／Sort／IncludeZero 繼續保留，未新增 Status 或 IncludeRetired。

## Bin Input 與正式規則

參考專案既有 kt-input／kt-input-addon（例如 Views/Home/Storage.cshtml）。固定 BIN-，數字部分用 text＋inputmode=numeric，避免 number input 接受負數、指數或浮點。beforeinput 阻擋非數字，paste 可安全拆除 BIN- 前綴，輸入驗證不會拋例外。

規則來源：`GTec.Infrastructure/Services/Inventory/WarehouseBinService.cs`，INV_BIN／Year=0／Prefix=BIN／Padding=4，產碼 ToString("D" + sequence.Padding)。此規則由使用者再次確認。

UI 沿用同規則以字串移除多餘前置零並 padStart(4)，避免 JavaScript Number 精度損失：5→BIN-0005、25→BIN-0025、125→BIN-0125、10000→BIN-10000。不取號、不寫 NumberingSequence。

一般 Bin 列表仍隱藏 Retired，零庫存預設隱藏；精確 BinCode 查詢則可顯示存在的 Bin，包含 Retired／空箱，沿用既有精確查詢與唯讀 Detail 的規則。Retired 仍有 Balance record 時顯示 RetiredStock 警告。既有 Layer Detail 顯示 Retired 異常箱規則沒有改動。

## 分頁／URL／Empty

- `tab` 持續寫入 URL，重新整理與直接網址保留 Active Tab。
- `pageItem`、`pageLayer`、`pageBin` 獨立保存，切 Tab 保留頁碼；該 Tab 新搜尋只重設自己的頁碼。
- `PageSize` 共用 20／50／100，位於可見 Table Footer；改 PageSize 保留頁碼，超出正數結果的最後頁時只修正目前 Tab。
- `qItem/qLayer/qBin` 與 `selectedItem/selectedLayer/selectedBin` 保存各 Tab 已套用文字／選取；Warehouse、Zone 等既有篩選共用。
- 零筆沿用 OpeningBalances/Index.cshtml 的 `Common.Empty`、`text-center py-10 text-secondary-foreground` Row，保留表頭、Footer、Count、PageSize、Pagination；不使用紅字。
- API Error 用獨立 feedback／Retry。正常 Empty 不使用 stock-message。

## 實際參考

- Page Tab：`Areas/AgentTools/Views/Shared/_VendorDiscoveryPageTabs.cshtml` 的 gtec-page-navigation／border-b／active border-primary pattern。
- Table／Empty：`Areas/Inventory/Views/OpeningBalances/Index.cshtml`。
- Advanced Accordion：`Areas/AgentTools/Views/VendorDiscovery/Index.cshtml`。
- Autocomplete：`Areas/ElectronicForms/Views/PaymentRequests/Create.cshtml`。
- Input Addon：`Views/Home/Storage.cshtml`。

## Controller／Service 修改範圍

沒有新增重複 Controller 或新的頁面 Route。現有 Inventory StockLookupController 新增三個 GET 接口，皆沿用 `Inventory.StockLookup.Use` 與既有 SYSTEM_ADMINISTRATOR bypass：

1. `Suggestions`：Item／Layer 小量主檔候選。
2. `Layers`：Warehouse＋Zone 下正式 Level 選項。
3. `DesktopRows`：Desktop 列表及正式 ID 精確選取。

Base Controller 的 Index 精確代碼自動跳 Detail 改為僅 Mobile；Desktop 必須留在 Tab。

Application interface 補 `SearchSelectedAsync`。Service 將原 SearchAsync 主體抽到同一 SearchCoreAsync，原 SearchAsync 以 selectedId=null 呼叫，維持既有一般搜尋。Desktop 選定 ID 僅加 Id predicate；精確 Bin 沿用原精確查詢的 Retired／空箱可見例外。全部 Totals、單位、InventoryStatus、Warnings、Count 仍共用原 bulk query，沒有另一套庫存計算或 N+1。

## Localization／Partial

沿用 Stock.Item、Stock.DesktopLayer、Stock.Bin、Stock.AdvancedSearch 及原 Footer／Shared Common keys。新增五個 Key，三份既有資源（neutral、zh-TW、en-US）皆同步：

- Stock.ItemSearchHelp
- Stock.LocationSearchHelp
- Stock.SelectLayer
- Stock.BinNumber
- Stock.BinNumberInvalid

繼續使用上一輪 `_DesktopIndex.cshtml` 與 desktop 專用 JS；不新增三個完整 View，因既有 Table DOM 可共用迴圈與各類欄位定義，查詢工具可在同 Partial 清楚維護。避免複製 Layout／boot／Footer。上一輪 Razor resultKind 命名保留，未使用 @section 或 @page 當資料變數。

## 靜態確認與範圍

JS 使用 node --check 僅做語法解析；Resource XML 可解析且無重複 Key；逐檔對照修改前工作成果；未執行應用程式或測試。上一輪 Sidebar／Breadcrumb 檔案、PWA Controller／View／Footer、共用 stock-lookup.js 原樣保留。共用 Index 的非 Desktop 區塊保持原樣；本次只補 Desktop boot texts。

無 DB／SQL／Migration／Snapshot／Secrets 異動。VERSION=658。沒有另外發現阻擋本次交付的問題；Razor/C# 實際編譯與 UI 行為仍由使用者驗收。

## 修改檔案

1. GTec.Application/Inventory/Lookup/StockLookupContracts.cs
2. GTec.Infrastructure/Services/Inventory/StockLookupService.cs
3. GTec.Procurix.Web/Areas/Inventory/Controllers/StockLookupController.cs
4. GTec.Procurix.Web/Inventory/Lookup/StockLookupControllerBase.cs
5. GTec.Procurix.Web/Views/StockLookup/Index.cshtml
6. GTec.Procurix.Web/Views/StockLookup/_DesktopIndex.cshtml
7. GTec.Procurix.Web/wwwroot/js/inventory/stock-lookup-desktop.js
8. GTec.Procurix.Web/Resources/Inventory/InventoryResource.resx
9. GTec.Procurix.Web/Resources/Inventory/InventoryResource.zh-TW.resx
10. GTec.Procurix.Web/Resources/Inventory/InventoryResource.en-US.resx
11. CHANGELOG.md
12. Documentation/658_StockLookup_WebPageTabs_20261009.md

ChangedFiles ZIP 另帶未改動的 VERSION=658，保持 Repository-relative path。完整 ZIP 包含最新完整延續成果與上一輪導覽／Razor Fix；ChangedFiles ZIP 僅包含本次相對上一輪最新成果的修改。
