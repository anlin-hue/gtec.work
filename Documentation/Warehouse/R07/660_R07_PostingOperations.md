# 660 R07 — 使用者本機執行順序

適用既有批次 OB-DY-660-20261027，TestProcurixDb。R07 尚未替你執行任何 DB 寫入或 Posting。

1. 將完整包套用到 Test.Procurix（或依 ChangedFiles 套用），保留自己的連線設定；確認執行的是 TestProcurixDb。兩支 SQL 均含 DB_NAME() 守門，非 TestProcurixDb 會 THROW。
2. 使用現有 Test DB 備份機制保留執行前還原點。不要執行歷史 660_01／660_02，也不要執行附件的整庫 CREATE DATABASE Schema Script。
3. 在 SSMS 選取 TestProcurixDb，單獨執行 `GTec.Infrastructure/Sql/660_03_WarehouseOpening_DataCorrection.sql`。整支包含 Serializable 交易、XACT_ABORT、唯一來源與數量守門。任何 THROW 會回復本次交易；不要刪除守門來硬跑。
4. 檢查修正輸出：201 Total、4 Excluded、197 Included；197 Draft／Warning、4 Excluded／Valid，PendingReview=0、Blocking=0。這時 Warning 代表「尚待正式批次檢查」，不是已執行 Service。正式 Lot／交易／Balance 仍不應新增。
5. 需要確認重跑時，可在 Check／Prepare 前再跑 660_03。成功修正留有 AuditLog，重跑會核對修正結果後顯示 Already corrected，無第二次資料改寫。已 ReadyToPost 且本修正稽核存在也只核對；已 Posted／Reversed 一律 THROW。若資料被人工修改，停止而非覆蓋。
6. Build Web 並啟動 localhost，以具 Inventory.Foundation.Manage 權限的本人帳號登入。進入 `/Inventory/OpeningBalances`，開啟 OB-DY-660-20261027；舊批次名稱含「04版」屬歷程，依批次代碼辨識。明細共 201 筆，分頁可切 100 筆。
7. 在「批次入庫操作」選單按「執行批次檢查」：走 CheckBatchAsync。確認 Blocking=0、PendingReview=0；197 筆 Included 應為 Warning（UnitCost=NULL），四筆 Excluded 不參與驗證與過帳。成本未知不用補價。
8. 按「開始審核」：Draft → Reviewing。已有 Reviewing 時跳過此按鈕。個別明細的「逐筆確認」仍可用，但本批全部業務決議已定案且 PendingReview=0，不需要為了 Prepare 重複手動確認 197 次。
9. Reviewing 下按「確認明細，待正式入庫」：既有 PrepareBatchAsync 會逐筆 Validate、將 Included 設 Confirmed、Batch 設 ReadyToPost。不可用 SQL 代替。
10. 此刻正式庫存仍為 0。按「正式入庫確認」開啟確認 Modal，核對批次、WH-DY、Included=197 與按單位的數量摘要。確認畫面及實際連線仍是 Test DB 後，按「確認正式入庫」；由既有 PostAsync 執行。
11. 等待結果並重新開啟批次。只有 Batch=Posted、PostedAt／PostedBy 有值且 Included=197 Posted、Excluded=4，才表示完成。網路中斷時先重查狀態，不要直接再按一次；既有 Service 保留防重複保護。
12. 執行 `GTec.Infrastructure/Sql/660_R07_DayuanOpening_PostingVerification_ReadOnly_20261029.sql`。所有結果限定本批：Total=201、Included=197、Excluded=4、PendingReview=0、Blocking=0、PostedIncluded=197、OpeningTransactions=197、SourceLots=197、SourceBalances=197、DuplicateTransactions=0、OrphanLots=0、ExcludedTransactions/Lots/Balances=0。逐筆 TransactionCheck／LotCheck／ImmediatePostCheck 應為 OK，R07 Acceptance 為 PASS。
13. Stock Lookup 重新載入後，以 Enter 搜尋正式數量：BIN-0064 應有 PVC 管接頭／4吋／2 與 PVC 45°彎頭／4吋／11；外牙護套／1-1/4吋／16／BIN-0026；外牙護口 Alias 指向同 Product；RSG 90°彎頭／1-1/4吋／2／BIN-0040 及 1吋／57／BIN-0041；萬向吊架下部／42mm／30／BIN-0045；上部／45mm／100／BIN-0043 及 130／BIN-0044。不鏽鋼接電箱如能找到主檔，正式庫存仍為 0，不應出現排除的盤點數量。

Posting 後驗證採「立即過帳」口徑；後續領料／移庫／調整可能改變現存 Balance，需另查後續流水，不可直接改 Balance 迎合原開帳數字。

## 可執行的本機 Build

在專案根目錄使用既有 .NET 10 SDK：

```powershell
dotnet build .\GTec.Procurix.Web\GTec.Procurix.Web.csproj -p:RazorCompileOnBuild=true -m:1 -p:BuildInParallel=false
```

完整 GTec.Procurix.slnx 包含 Android／iOS MAUI；全平台 Solution Build 需具備對應 SDK／workloads／平台。本次 Linux 環境完成 Web＋Razor＋四個伺服器專案的 Solution Filter Build，未完成 MAUI 全平台 Build，未修改 Solution 以掩蓋限制。
