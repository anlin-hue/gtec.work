# 660 R09｜批次入庫－建立入庫批次頁面 UI 收斂

日期：2026/10/30（台灣）。VERSION 維持 660。

唯一 Baseline：`660_R08_Test.Procurix_OpeningValidationCookieFix_20261029.zip`。
SHA-256：`ffc348766c9632f40835c753470c34c79e0e130447cb6b9425df0ae9947cabb1`。
沿用本次由該 Full ZIP 建立的既有工作樹，未重建或覆蓋後續工作。

## 完成內容

沿用 `OpeningBalancesController.Edit` GET／POST、`OpeningBalances/Edit.cshtml`、`OpeningBatchEditModel` 及既有 `CreateBatchAsync`／`UpdateBatchAsync`。正式程式僅修改指定 8 個既有檔案；沒有新增 Controller／View／ViewModel／Service／測試專案。`Program.cs` 與 R08 原檔 bytes 完全相同。先前平行 Create Flow 的指定路徑均已移除。

新增頁面欄位依序為入庫來源、倉庫、批次編號、批次名稱、入庫日期、備註。來源資料沿用既有代碼；倉庫整欄開啟原 Drawer，唯讀文字顯示 Code / Name；來源與倉庫建立前可選擇。草稿建立後沿用原本倉庫固定、RowVersion 與明細限制。

保留正式 Breadcrumb 與 Page Title，新增頁不顯示重複副標；Tab 為「建立批次入庫」。Tools 由原 Layout 的 Sidebar Toggle 初始化邏輯提供，沒有 Save／Cancel。狀態改用原專案 Badge。表單底部只有儲存草稿與取消，取消在最右。

### 取號與名稱

- 編號由既有 Service 的建立方法在儲存交易內配置，格式 `RCV-{WarehouseShortCode}-yyyyMMdd-SSS`；例如 `RCV-DY-20261030-001`。
- ShortCode 沿用 WarehouseCode，移除開頭 `WH-`。日期使用後端台北當日；各前綴的序號由 001 至 999，超過即阻擋，不重複或溢位。
- 預覽是後端唯讀計算，不預占號碼；正式儲存會重新配置。因此多人操作時正式編號可能與預覽不同。
- 使用 SQL Server `sp_getapplock` Exclusive／Transaction lock，取得鎖後讀取流水並新增；沿用既有 BatchCode unique index 作為最終唯一限制。未修改 Schema 或執行建表 SQL。
- 入庫日期可透過原 Date Picker 修改；改入庫日期不改取號的後端當日日期。名稱使用所選入庫日期。
- 名稱預設「倉庫名稱－既有入庫來源名稱－yyyy/MM/dd」；第 2 批起附加「－02」等流水。使用者輸入後，以旗標保留自訂名稱，預覽回應與驗證失敗重繪皆不覆寫。
- 新頁面尚未選倉庫時，名稱先顯示來源與日期；選倉庫後補齊完整自動名稱。
- 新增頁 POST 忽略客戶端 Code；取號只在本頁明確啟用。其他既有呼叫端的新旗標預設 false，原 OB 編號與既有資料保持原樣。

### 基本資料／執行

初始基本資料 Active，執行可點。點執行先走原 Unobtrusive Form Validation，並納入 Picker 的隱藏 WarehouseId。失敗保留基本資料與 Inline Validation；後端亦重新檢查來源、倉庫、日期與表單欄位。

尚未建立 Draft 時，通過後提交同一個 Edit POST，呼叫同一個 CreateBatchAsync。只有儲存成功才重新導向同一 Edit（含已建 Draft ID）並啟用執行步驟，捲動至原表單底部執行區。這個步驟不會呼叫 Check／Prepare／Posting。已建 Draft 點執行不另建一筆。直接點「儲存草稿」則沿用原本成功後前往批次 Details 的行為。

## Changed Files Diff Review

下列為全部正式程式差異：

- `GTec.Application/Inventory/IInventoryFoundationService.cs`
- `GTec.Infrastructure/Services/Inventory/InventoryFoundationService.cs`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/OpeningBalancesController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Models/OpeningBalanceViewModels.cs`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Edit.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/_OpeningSidebar.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/_Toolbar.cshtml`
- `GTec.Procurix.Web/wwwroot/js/inventory/opening-balances.js`

其餘 3333 個 R08 檔案逐位元相同。既有 Controller 的 Item 至檔尾、Foundation Service 的 CreateItemAsync 至檔尾、OpeningItemEditModel 至檔尾亦逐字相同。因此 Posting、Ledger／Balance、Product／SKU、Excel Import、Asset、PWA、Schema、Seed 與 Domain Code 均保持原樣。共用 Breadcrumb、Layout、Drawer 本體沒有修改。

差異全文、32 項靜態檢查及 Build log 隨 ZIP 附於 `Documentation/Warehouse/R09/`。

## 套用順序

1. 停止目前執行中的網站。
2. 使用完整包，或將既有同步腳本的 ZIP 檔名改為 `660_R09_Test.Procurix_OpeningBatchCreateUI_20261030_ChangedFiles.zip` 後套用 ChangedFiles。兩包均保留根目錄 VERSION 與 GTec 專案目錄；ChangedFiles 不是 Baseline。
3. 在 Visual Studio 重新建置 Web 專案並啟動。
4. 開啟 `/Inventory/OpeningBalances/Edit` 操作建立頁面。
5. 本版沒有新增 SQL／Migration，無需重跑盤點修正或重新匯入資料。

本機操作核對：未選倉庫時點執行應留在基本資料並顯示錯誤；選倉庫後查看取號預覽；手改名稱再改日期應保留自訂文字；首次點執行成功後應已有唯一 Draft ID；再儲存沿用原 UpdateBatchAsync。

## 交付前自我驗收結果

| 項目 | 結果 | 證據／範圍 |
|---|---|---|
| 唯一 R08 Full ZIP 與最新工作樹 | PASS | Baseline SHA-256 已記錄，未重新解壓工作樹 |
| 收斂回既有 Edit／Model／Service | PASS | 8 個既有程式檔，0 新增正式程式檔；Program 原樣 |
| 14 項定案需求的實作與靜態對應 | PASS | 32 項 Static Verification，0 FAIL；詳見 JSON |
| Web／Razor Build | PASS | 最終 Build succeeded，0 Errors、76 Warnings |
| JavaScript 語法 | PASS | node --check 通過 |
| Changed Files Diff Review | PASS | 指定範圍及未變動區段逐字／逐位元比對 |
| Full／ChangedFiles 封裝 | PASS | CRC、內容一致、根 VERSION、路徑與範圍檢查通過 |
| DB Schema／Seed／Domain 修改 | N/A | 本版禁止修改，對應檔案原樣；無新增 SQL 或 Migration |
| 真實 SQL Server 併發執行 | N/A | 未連使用者資料庫；鎖定及唯一限制為程式／既有索引靜態審查，未宣稱資料庫實測 PASS |
| 真實站台瀏覽器操作 | N/A | 本輪依要求執行 Build／Static／Diff，未啟動連線至使用者 DB 的站台，未宣稱互動實測 PASS |
| 實際 Posting／部署 | N/A | 不在本次範圍，沒有執行 |

Build Warnings 屬既有資源重複、nullable／obsolete、NuGet audit 等；本版沒有更新套件或擴張修復範圍。上述 PASS 為明列的 Build、實作及靜態驗收範圍，沒有以先前已移除架構的測試結果充當本版證據。
