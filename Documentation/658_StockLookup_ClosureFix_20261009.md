# 658 Stock Lookup Closure Fix

From latest 658 Stock Lookup baseline。正式 VERSION=658，不是 659。

## Baseline 與驗收狀態

唯一來源：`658Test.Procurix_StockLookup_From658_20261009 (1).zip`，來源 SHA-256：`2f42ef33d63faf43a7b609c9fdeb97a4d9c5a9e28bd7c42d356a9be4cb0c9425`。已獨立下載並解壓至工作樹，未用較早 ZIP 疊加。

SQLFix02 已由使用者於 Test DB 執行成功。程式待 Visual Studio Build 驗收。此次 Work 未 Build、Run、Runtime Test、測試、部署、執行 SQL、Cleanup 或新增 Migration。

## Fix 1：Layer Retired Bin

位置：`GTec.Infrastructure/Services/Inventory/StockLookupService.cs`，`SearchAsync`。

過去 generic Retired filter 同時套用 Layer Bin Card，導致 Header 能警告，卻找不到箱子。現在僅 `kind=Bin && layerId.HasValue` 的 Layer Detail 路徑豁免 generic Retired filter；現址在 Layer 或 InventoryBalance 的 Level 在 Layer 即可列 Card。零量 Balance 仍可讓異常箱子被追溯；Warning 對本頁 Bin Id 做 raw Balance 存在查詢，不被 IncludeZero／摘要 filter 隱藏。Retired＋有 Balance 顯示既有本地化 `Stock.RetiredStock`，Status Badge 使用既有 Bin.Status.Retired；Card 使用既有 Web／PWA renderer 與唯讀 Bin Detail 連結。

| 情境 | 最終規則 |
|---|---|
| 一般 Bin list／模糊搜尋 | Retired 預設排除，包含零量也不取消此規則 |
| 精確 BinCode／QR | 存在即可開啟唯讀 Bin Detail，包括 Retired |
| Layer Detail | 現址在 Layer 或 Balance 在 Layer 的 Bin 可見，包括 Retired；有 Balance 的 Retired 顯示 Warning |

沒有 Bin 管理、Reactivate、Move、Retire、Adjustment 或庫存修復功能。既有零量隱藏、SKU／Level／nullable Bin／InventoryStatus 分組與 BaseUnit 語意不變。

## Fix 2：來源 Trace 權限

位置：`StockLookupControllerBase.Page`、`StockLookupPage`、`stock-lookup.js` 的 `traceLinks`。

實際查核：`OpeningBalancesController` class 的 `[Authorize(Policy="Inventory.Foundation.Manage")]` 保護 `Trace`；此 action 無 Capture.Use 額外要求。`FormalReceiveController` 同樣有 Foundation.Manage，`TraceModel` 內另以 `access.HasAsync(Actor, CapturePermissions.Use)` 檢查 Capture.Use；Original／Photo 也沿用此來源檢查與既有讀檔服務。

Page 現在產生 CanOpeningTrace 與 CanCaptureTrace；JS 根據交易摘要既有 CaptureSource（正式 CaptureDraftFormalReceiveLink 關聯）選擇現有 Route 與對應旗標。不是所有來源一律 Foundation AND Capture。

| 使用者既有權限（另具 StockLookup.Use） | Opening Trace Link | Capture／Formal Receive Trace Link |
|---|---|---|
| 無 Foundation／Capture | 不顯示 | 不顯示 |
| Foundation.Manage | 顯示 | 不顯示 |
| Capture.Use，無 Foundation | 不顯示 | 不顯示 |
| Foundation.Manage＋Capture.Use | 顯示 | 顯示 |

來源摘要仍可看；未授權 Detail 顯示既有來源權限提示。不改既有 Controller Authorization、Service 權限、附件或 AI Endpoint；不增加原始照片／檔案／AI／Provider／Model 資料。所有 Drill-down 最終仍由既有目標 Controller／Service 保護。SYSTEM_ADMINISTRATOR 使用既有 bypass。

## Fix 3：PWA Recent

位置：`Views/StockLookup/Index.cshtml` Recent Section 條件、`stock-lookup.js` Scanner 開關。

| 畫面 | 完整 Recent Section |
|---|---|
| Stock Lookup Home | 顯示 |
| 獨立 Recent action | 顯示 |
| Layer／Bin／Item Detail | 不呈現 |
| Scan action | 不呈現 |
| Home／Recent 內開啟相機 | 暫時隱藏，關閉或相機開啟失敗後恢復 |

底部仍為既有唯一 `_PwaBottomNavigation.cshtml`，查詢／掃描／最近 action 與 Active／離開模組恢復原 Footer 全部未修改。最近記錄寫入、使用者鍵值分隔、Card 樣式、20 筆上限與 scanner 單次／連續模式保留。

## Fix 4：文件與既有 SQL 最終版同步

`Documentation/658_StockLookup_20261009.md` 與 `CHANGELOG.md` 已記錄 SQLFix02 於 Test DB 成功、程式待 Visual Studio Build，以及本次三項閉環修改與來源包。

指定 Baseline 實際內含 SQL 還是 `SortOrder=65890`，與使用者已執行成功的 SQLFix02 不一致。本次只在既有 `GTec.Infrastructure/Sql/658_StockLookup_Permission_Supplemental_20261009.sql` 同步為已定案 `6580` 並標示 SQLFix02 final；保留原檔名及其他執行邏輯。此原檔就是本包 SQLFix02 最終版，沒有另建 SQLFix02.sql，也沒有新的 DB 修正或待執行 SQL。已成功的 Test DB 不需因本 Closure 重跑。

DB 異動：無。本次未執行任何 SQL，也不新增 Permission／Seed／Schema／Migration／Snapshot 修正。正式 DB 等其他環境是否已執行，未擅自宣稱。

## 靜態確認

- `/Inventory/StockLookup`、`/Pwa/StockLookup` 與 Layer／Bin／Item、Rows／Resolve／Label routes 保留，兩個 Controller 仍共用 Query Core。
- Normalize 20／50／100、Count＋Skip／Take、Filter、Sorting、IncludeZero、Status／BaseUnit 分組均保留。
- Web QR／單張 Label View 與 JS 未修改。
- PWA 垂直 Card、Item／Layer／Bin 淡底色、Badge／Icon、整卡連結、Lazy Loading、相機 Reader、單次／連續掃描保留；沒有新 Footer／Card CSS。
- Source Query DTO 未新增敏感欄位，唯讀 Service 無 SaveChanges 或寫入 API。
- 除 SearchAsync 外，Header／Resolve／Lines／Transactions／Movements 等 Query 方法與 baseline 逐字一致。
- 差異限下列九個檔案；其餘所有 baseline 檔案 byte-identical，包括 Secret／appsettings、Domain／Persistence／Migration、交易／Balance、Bin 管理與 Capture／Opening workflows。
- JS 僅做 `node --check` 語法巡檢，未執行頁面或 Runtime Test。此結論不代表 Visual Studio Build、EF 查詢轉譯、相機或實際 UI 已驗收。

其他 Blocking Issue：此次限定範圍的靜態巡檢未發現其他阻擋項；發現的舊 SQL 數值包裝落差已在上節列明並同步。仍待使用者 Build 驗收。

## 修改檔案清單

- `CHANGELOG.md`
- `Documentation/658_StockLookup_20261009.md`
- `Documentation/658_StockLookup_ClosureFix_20261009.md`
- `GTec.Infrastructure/Services/Inventory/StockLookupService.cs`
- `GTec.Infrastructure/Sql/658_StockLookup_Permission_Supplemental_20261009.sql`
- `GTec.Procurix.Web/Inventory/Lookup/StockLookupControllerBase.cs`
- `GTec.Procurix.Web/Inventory/Lookup/StockLookupPage.cs`
- `GTec.Procurix.Web/Views/StockLookup/Index.cshtml`
- `GTec.Procurix.Web/wwwroot/js/inventory/stock-lookup.js`

ChangedFiles 另含 root `VERSION=658`（VERSION 未變更），保持 repo-relative path 與 GTec.* 目錄。完整包保留所有 baseline 檔案，未 Cleanup。
