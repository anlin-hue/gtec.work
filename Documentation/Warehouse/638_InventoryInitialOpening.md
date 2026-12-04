# 638 第一版期初盤點入庫

唯一 Baseline：637。此版只新增人工期初盤點操作流程，沿用 637 Inventory Core。

## 使用入口與流程

入口：倉儲選單「期初盤點入庫」，網址 `/Inventory/OpeningBalances/Index`。
權限沿用 `Inventory.Foundation.Manage`，沒有新增第二套權限或庫存模型。

1. 建立批次：選擇啟用倉庫、輸入唯一批次編號、名稱、盤點日期、備註與 Initial / Supplemental 類型。
2. 新增明細：選擇啟用且管理庫存的 SKU、同倉庫的 Level / Bin；數量以 SKU 基本單位輸入。
3. 四種數量為 Available、PendingInspection、Damaged、Scrap；盤點總量是四者合計。成本未知可留空。
4. 執行批次檢查：列出各明細 Valid / Warning / Blocking；未知成本只產生 Warning。
5. 確認明細：全部非 Excluded 明細通過驗證後，批次成為 ReadyToPost。此步尚未建立正式庫存。
6. 開啟「正式入庫確認」Modal：顯示批次、倉庫、明細筆數及依單位分組的總數量；按「確認正式入庫」。
7. 成功結果顯示批次編號、Ledger / Balance 筆數、PostedBy / PostedAt。明細三點選單可追溯來源 Lot、流水及目前餘額。

批次清單提供關鍵字、倉庫、類型、狀態篩選與分頁；依既有 KTUI / Metronic 9 的 Table、三點選單、Drawer Picker、Confirm Modal 和共用 GTecLoading 實作。

## 草稿及歷史資料規則

- Draft / Reviewing 可新增、修改及刪除明細；修改已確認明細會退回 Draft / Blocking，須重新確認。
- ReadyToPost 必須先「撤回確認」才能繼續修改，撤回不異動正式庫存。
- 只能刪除沒有明細的 Draft 批次；有附件／AI 來源的明細不直接刪除，沿用既有 Restrict。
- Posted / Reversed 頁面唯讀；此版不提供直接刪除 Ledger、直接修正 Balance 或一般沖銷作業 UI。
- 倉庫建立後固定；有明細後不能變更批次編號／類型。漏盤用 Supplemental 補登。
- Lot 沿用 637：正式入庫時按每筆明細建立獨立來源 Lot，編號 `OB-{batchId}-{itemId}`。現場批號可記於來源說明，沒有新增第二套批號欄位。
- 序號品每筆總量必須為 1，序號不可在同批次或正式來源 Lot 中重複。
- 總量依單位分組，避免將不同單位的數量相加。

## 正式入庫及一致性

Controller 僅呼叫既有 `IInventoryFoundationService.PostAsync`，不寫 Ledger / Balance。
沿用 Serializable Transaction、批次 RowVersion、來源唯一索引與已 Posted 狀態拒絕重複入庫。
每個非零庫存狀態建立一筆 OpeningBalance Transaction 及對應 Balance；SKU + Location + Lot + Status 維度完整保留。
全部明細、來源 Lot、Ledger、Balance 與 PostedBy / PostedAt 在同一 Transaction 中提交，失敗回復。
操作失敗向使用者提供可理解訊息，完整 Technical Exception 只記入 ILogger。正式入庫已提交後，若結果摘要查詢失敗，不會錯誤宣稱已 Rollback。

## 資料庫與 637 保留範圍

DB Schema 變更：無。新增資料表／欄位／FK／Index：無。
EF Migration：N/A，未新增、修改或執行。
638 T-SQL 升級腳本：N/A，既有 636 / 637 Schema 已能支援本版。
不要為此版重跑舊建表或 Seed 腳本。

Domain、DbContext、EF Mapping、既有 T-SQL、637 Policy / Test Operation Service 及 appsettings 均與 637 相同。
`RequireInitialOpening` 沒有改成 true；無 Opening Batch 的 Receive / Issue 政策保持。
沒有加入 Excel、AI、PWA、掃碼、一般庫存作業中心、採購／專案銜接、移轉、Reservation 或成本計算。

## 編譯與測試

請先看 `638_ValidationResults.md`；逐項 PASS / FAIL、限制及原始 Log 隨包交付。

以 .NET 10 SDK 執行，每行為獨立指令，適用 PowerShell：

```powershell
dotnet build GTec.Procurix.Web/GTec.Procurix.Web.csproj -m:1 /nodeReuse:false /p:BuildInParallel=false /p:UseSharedCompilation=false
dotnet run --project Tests/Inventory638/Inventory638.Checks.csproj -m:1 /nodeReuse:false /p:BuildInParallel=false /p:UseSharedCompilation=false
dotnet run --project Tests/Inventory637/Inventory637.Checks.csproj -m:1 /nodeReuse:false /p:BuildInParallel=false /p:UseSharedCompilation=false
```

638 測試是 Test Only：每個案例使用獨立 SQLite `:memory:` 資料庫與最小測試 Mapping，結束後 Dispose 完整清除。G 在正式 Service 的 SaveChanges 中途注入失敗，使用實際 DB Transaction 驗證回復。測試不讀取 appsettings、不連正式 SQL Server、不新增 Production Seed，也不留下 fixtures。
637 原測試使用 InMemory；不可將它視為 SQL Server Transaction / Trigger / 並行測試。
這兩個測試程式皆不得部署至 Production 啟動流程。

## 測試環境尚待驗證

本環境沒有可用 SQL Server 測試連線／伺服器；SQL Server Trigger 執行及雙 Request 並行 Posting 尚未實測。
登入後瀏覽器端 KTUI 互動也未進行 E2E 驗證。Razor 頁面已編譯成功。
需在現有整合測試站依 A～H 執行驗收，並以兩個獨立 Session 同時送出同一 ReadyToPost 批次，確認僅一筆成功。
整合測試資料應使用專用測試倉庫／商品；由測試環境資料庫快照還原完成清理，不在 Production 建立驗收資料，也不直接刪改不可變 Ledger。

整個 Solution 包含 MAUI Android / iOS Mobile 專案；本 Linux 執行環境缺少 maui-android workload，Solution Build 為 FAIL（環境限制）。Web 與相關類別庫 Build PASS。本版未改 Mobile，也未移除它以繞過檢查。
