# 660 R07 — 修正、Service 靜態驗證與交付前自我驗收

R07 範圍是既有大園 INITIAL 草稿的增量修正。R06 所有既有正式程式、UI、SQL、Tests、VERSION 均與唯一 Baseline 逐檔位元比對一致；新增兩支 R07 SQL 與本版文件。未重寫 Service，不改 Cancellation、Schema、Migration、Reversal、其他倉庫或其他模組。

## 正式 Service 路徑與行為

| 驗證項目 | 既有證據 | 結果 |
|---|---|---|
| Batch Check | OpeningBalancesController.Action 的 Check → service.CheckBatchAsync | PASS－靜態 |
| Reviewing | Review → SetBatchStatusAsync(id,"Reviewing",userId) | PASS－靜態 |
| Prepare | Prepare → service.PrepareBatchAsync；僅 Draft／Reviewing；存在 PendingReview 時拒絕；Included 再 Validate 後 Confirmed、Batch=ReadyToPost | PASS－靜態 |
| Posting | Post → IInventoryFoundationService.PostAsync → PostCoreAsync(...,"OpeningBalance",...) | PASS－靜態 |
| Warning | ValidateAsync：成本 NULL → Warning「成本未知，仍可期初開帳。」 | PASS－靜態 |
| Excluded | CheckBatchAsync 跳過並回傳 Excluded；Prepare／Post 迴圈僅非排除／Confirmed；四筆不產生 Lot／交易／Balance | PASS－靜態 |
| SKU／基本單位 | SKU／Product active、InternalProfile.IsStockItem、BaseUnit active；序號管理限制保留 | PASS－靜態 |
| 儲位／Bin | ValidateLevelLocationAsync＋ValidateStorageTargetAsync；目前 WH-DY Level／Bin 狀態與位置由既有 Service 驗證 | PASS－靜態 |
| 來源 Lot | 每筆 Included：OB-{BatchId}-{ItemId}、SourceType=OpeningBalance、SourceReference=BatchCode | PASS－靜態 |
| Transaction | OpeningBalance，保留 BatchId／ItemId／SKU／Location／Bin／Lot／Status／Quantity／UnitCost | PASS－靜態 |
| Balance | 每個來源 Lot＋非零狀態建立 SKU／Location／Bin／Lot／Status 的既有維度；不跨 Lot 合併 | PASS－靜態 |
| 原子交易 | Serializable；SaveChanges 在同一交易；最後設 PostedAt／PostedBy，所有 Included 成 Posted | PASS－靜態 |
| 防重複 | Batch 必須 ReadyToPost；同倉庫已有 Posted INITIAL 拒絕；RowVersion／既有來源唯一索引未改 | PASS－靜態 |
| 無直接帳本 SQL | 660_03 不 INSERT／UPDATE／DELETE InventoryLot／InventoryTransaction／InventoryBalance；不 UPDATE Batch.Status | PASS－靜態＋AST |

正式碼位置：GTec.Infrastructure/Services/Inventory/InventoryFoundationService.cs、GTec.Procurix.Web/Areas/Inventory/Controllers/OpeningBalancesController.cs、Areas/Inventory/Views/OpeningBalances/Details.cshtml 與 _BatchActions.cshtml。

## SQL 安全條件與重跑

- 必須 DB_NAME()=TestProcurixDb；必須既有唯一 WH-DY／INITIAL／BatchCode。
- 以 201 筆既有 Id、完整原始 SourceDescription、Location、Bin、數量交叉核對，不重建 201 筆。
- Batch／來源項目尚未 Posted、未 Reversed、無本批正式交易與來源 Lot；首次執行僅接受未確認資料，避免覆蓋新 Workflow。
- 完整型別屬性集合＋基本單位＋Product 比對既有 SKU；相符多筆 THROW，不建重複 SKU。
- 修改 SKU 前拒絕影響其他批次或正式庫存；原始屬性若與匯出不符即停止。
- 公制屬性換算保留 AttributeValue Id；來源 136 如無相符 SKU 才依既有規則補建。外牙護口 Engineering Alias 保留。
- 項次 139～142 僅設既有 Excluded，資料與原數量保留。ValidationStatus 仍符合既有三值約束。
- 原始 SourceDescription 不動；AuditLog 記錄 Items／Products／SKUs／屬性值／屬性定義／Alias／分類屬性的前後 JSON。
- 成功重跑依稽核記錄核對修正後 Mapping／屬性／狀態與數量後 Skip，不覆寫新的確認結果。Posted／Reversed 永遠 THROW。
- 上述為靜態路徑與離線計畫驗證；未在 SQL Server 執行 660_03，實際提交／重跑測試待本機完成。

## Build 與檢查紀錄

| 檢查 | 實際結果 |
|---|---|
| .NET SDK | 10.0.100，本環境實際安裝使用 |
| Web＋Razor Build（含 Domain／Application／Infrastructure） | PASS：0 Errors，156 Warnings |
| 伺服器 Solution Filter（四個伺服器專案，原始 slnx 不變） | PASS：0 Errors，7 Warnings（增量 Build） |
| 完整 slnx／MAUI Android＋iOS | N/A－Linux 缺少 MAUI 平台 workloads；曾嘗試完整 Solution，NETSDK1147，無全平台成功宣稱 |
| SQL Server 160 ScriptDom 解析 | PASS：兩支 SQL 均 0 parse errors |
| SQL AST 寫入限制檢查 | PASS：無永久 CREATE／ALTER／DROP／TRUNCATE；正式帳本／Batch 狀態無 DML；驗證 SQL 無 DML |
| Offline source／修正計畫 | PASS：201 筆數量／儲位／箱號比對，預期 4 Excluded／197 Included，SKU 目標集合無重複歧義；不等同 SQL 已執行 |
| R06 後端取消檢查 | PASS：21 項既有 Endpoint／Authorization 單元檢查 |
| R06 前端取消檢查 | PASS：6 項既有非同步 production-function 檢查 |
| R06 Changed Files Diff | PASS：所有原檔逐位元一致；只有本版新增檔 |

Warnings 為原有 nullable／資源重複／套件相依與 NuGet audit 訊息，未藉此改套件或其他模組；完整警告保留在 Build 記錄。原始 slnx 的 MAUI 限制獨立列示，不將四個伺服器專案的成功冒充全平台 Solution 成功。

## 交付前自我驗收結果

| 要求 | 結果與證據／理由 |
|---|---|
| 唯一 Baseline、VERSION=660、Revision=R07 | PASS－R06 完整 (3) ZIP；原始 VERSION 及 Web 輸出 VERSION=660；本版檔名／文件 R07 |
| 無 Truncate、整批 Delete／Reimport、無新 Batch | PASS－SQL AST＋Diff Review |
| 06 Excel 與最後使用者 mm 決議 | PASS－逐筆離線比對與修正計畫 |
| 外牙護套／Alias／RSG／42mm／45mm／顏色／1.2吋／4吋／排除4筆 | PASS－SQL 明確定位與後置檢查；實際 DB 變更未執行 |
| Total=201／Excluded=4／Included=197／Included SKU 非 NULL | PASS－離線計畫＋SQL 斷言；實際執行結果 N/A－待本機 |
| PendingReview=0／Blocking=0 | PASS－離線修正計畫與 SQL 斷言；正式 Service 驗證結果 N/A－待本機 |
| Warning 不阻擋、Prepare 與 Post 走既有 Service | PASS－靜態檢查；未直接 SQL Confirmed／ReadyToPost／Posted |
| Lot 格式／交易維度／Balance／防重複／Serializable | PASS－既有實作完整保留與靜態驗證 |
| Batch 實際 Posted、Included 實際 Posted、Lot／Transaction／Balance 實際正確 | N/A－未連使用者 Test DB；提供本機操作與唯讀驗證，不作成功宣稱 |
| Duplicate／Orphan／Excluded ledger 實際為0 | N/A－需正式 Posting 後執行批次限定 SQL；已有查詢，未以離線計畫冒充結果 |
| Stock Lookup 正式數量／Alias／BIN-0064／42mm／排除主檔0 | N/A－待本機 Posting 與 Browser 驗收；R06 查詢只讀正式 Balance 的原碼未變 |
| R06 Cancellation 無回歸 | PASS－位元一致＋21 後端＋6 前端檢查；真實瀏覽器 N/A－localhost |
| InventoryLotId 非 nullable／Schema／Migration／其他模組 | PASS－所有原檔無改動；無新 Schema SQL／Migration |
| Web／Razor 0 Errors | PASS－實際 Build 156 Warnings／0 Errors |
| 全平台 Solution Build | N/A－MAUI Android／iOS 平台工作負載限制；四個伺服器專案 Solution Filter 已通過，需具備平台的本機續驗 |

沒有將未執行的資料庫或 Browser 驗收標為 PASS；本交付是可供本機執行與驗收的 R07 程式／SQL／報告，不是已完成正式入庫的資料庫。
