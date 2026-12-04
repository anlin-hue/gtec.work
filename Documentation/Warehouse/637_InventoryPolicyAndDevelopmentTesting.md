# 637：可切換開帳政策與獨立庫存測試入口

版本：637。日期：2026-10-01。唯一基準：`636Test.Procurix_DayuanWarehouseOpeningBalanceCore_From635_20261001.zip`。
基準 SHA-256：`96049b6ecf3b3c736b0556d874a944dad703ffebef0e5cc3d999c3d1b269f081`。

## 主要功能與範圍

636 沒有全域「未開帳即禁止所有庫存流程」的規則。檢查現有 Inventory Entity、EF Configuration、DbContext、既有 EF Migration / Snapshot、Service、Controller、View、DTO 及 636 核心 T-SQL 後，保留所有既有開帳審核、ReadyToPost、Posted、沖銷及不可變流水保護。

637 新增可重用的 `IInventoryOperationPolicy`，對非開帳庫存寫入評估「目前倉庫是否有 Posted Initial」及設定值。預設尚未開帳仍可操作並傳回 Warning；明確設定為 true 後，同樣的服務會禁止未開帳庫存寫入。Reversed Initial、Draft Initial 及 Supplemental 均不當作已完成 Initial。商品／倉庫／儲位等主檔建立與庫存查詢不受此 gate 限制。

另提供獨立測試入庫／出庫服務與 KTUI 頁面，讓整合測試可直接建立庫存，不需偽造 OpeningBalanceBatch / Item。這是測試庫存操作基礎入口；採購收貨、專案領料／退料的業務工作流程仍沿用既有版本，沒有在本版新增其完整過帳功能，也沒有 Excel AI、圖片 AI 或 PWA 拍照功能。

## 636 檢查與保留

- 完整 Domain、DbContext、EF Configuration、既有 EF Migration / Snapshot 均與 636 位元組一致。
- 九張 `inv` 表及所有既有 FK / Index / Unique / Check / Trigger 均保留。
- Product、ProductSku、ProductInternalProfile、ProductCategory、Brand、Unit、UnitConversion 等關係沿用 636，沒有新增替代物料主檔。
- Warehouse → Zone → Rack → Level → Bin 保持；Level 顯示尾碼 `000`，沒有虛擬 Bin。
- InventoryLot 持續區別來源批次／序號；Balance 唯一維度與不可變 Transaction 保持。
- 636 OpeningBalanceItem 是暫存來源；既有正式開帳與沖銷服務沒有改動。
- 主檔 FK、序號唯一性、四種庫存狀態、nullable cost、int PK/FK、Audit 命名與型別都保留。

## 設定與切換

| 設定 | 目前預設 | 作用 |
|---|---|---|
| `InventoryPolicy.RequireInitialOpening` | false | 未完成 Initial 仍允許非開帳庫存異動，回傳 Warning |
| `InventoryPolicy.EnableTestOperations` | 共用設定 false；Development true | 開放測試異動入口；Production 環境一律停用測試入口 |

設定來源沿用 ASP.NET Core Configuration；可用 appsettings、環境專用設定或環境變數覆寫。生效依部署的設定載入／重啟機制；應於切換後重新檢查 Diagnostics。例：

```json
"InventoryPolicy": {
  "RequireInitialOpening": false,
  "EnableTestOperations": true
}
```

在正式啟用開帳管控時設定 `InventoryPolicy__RequireInitialOpening=true`，保持 `InventoryPolicy__EnableTestOperations=false`。目前共用設定仍是 false，符合開發階段需求；不會因為 Environment 是 Production 自動改成強制開帳。

未來新增真正入庫／出庫、採購收貨或專案領退料服務時，需在其庫存寫入交易內呼叫 `EvaluateAsync(warehouseId)`、`EnsureAllowed()`，並把 Warning 傳回結果。637 的測試入庫與出庫已實際接入此 gate。此設定不是 SQL Server 全域限制，直接執行 SQL 不會呼叫 Application Policy。

## 測試入口

使用既有 `Inventory.Foundation.Manage` 權限；SystemAdministrator 沿用既有授權機制。沒有新建 Permission Seed。

- `/Inventory/Foundation/Create`：保留 636 倉庫／儲位／開帳批次建立；測試功能啟用時顯示連結。
- `/Inventory/Foundation/Test?operation=Receive`：測試入庫。
- `/Inventory/Foundation/Test?operation=Issue`：測試出庫。
- `/Inventory/Foundation/Diagnostics`：版本、政策、倉庫及 HasInitialOpening、儲位、開帳批次、庫存餘額與最近流水。

頁面仍使用現有 Layout、KTUI / Metronic 9 的 kt-card、kt-form、kt-alert、kt-btn，不引入另一套 UI。

測試入庫必須指定啟用的 stock-managed SKU、啟用倉庫的 Level 或 Bin、四種合法 InventoryStatus、正數及最多四位小數數量。成本可留空。序號品每筆數量為 1 並填寫唯一序號。每次入庫建立來源 `DevelopmentTest`、代碼 `TEST-637-...` 的獨立 Lot，建立一筆正值 Adjustment 與對應 Balance，不填 OpeningBalanceBatchId / ItemId。

測試出庫選擇測試 Lot 的 Available Balance，數量不得超過餘額；非測試 Lot、待驗／損壞／報廢狀態不允許由此入口出庫。新增負值 Adjustment 並扣除 Balance；不修改或刪除先前流水。所有操作使用 Serializable transaction，沿用 rowversion 與既有資料庫約束。

此網頁操作會 Commit 測試資料並留存，不會自動 Rollback。每筆流水 Remarks 標記 `TEST ONLY:`，每筆 Lot SourceType 為 `DevelopmentTest`。環境與旗標只控制是否能用入口；操作人員仍須指向獨立測試 DB。還原／清理請使用測試資料庫快照；不要以 UPDATE / DELETE 修改流水。

商品／SKU 與儲位選單、測試餘額選單最多 200 筆；Diagnostics 各資料集為有限筆數的驗證入口，並非完整庫存報表。

## DB Schema / Migration / SQL

| 項目 | 636 → 637 |
|---|---|
| Table / Column | 無新增、無修改、無刪除 |
| FK / Index / Unique / Check / Trigger | 無變更；保留 636 |
| EF Migration / Snapshot | 無新 Migration；既有檔案不修改、不執行 |
| Production Seed | 無變更；WH-DY 沿用 636 |
| 部署 637 必須執行的 T-SQL | 無；已安裝 636 結構即可 |
| 新增測試 SQL | `GTec.Infrastructure/Sql/20261001_193000_637_InventoryDevelopment_TestOnly.sql` |

既有 EF snapshot 仍依 636 現況保留；本次沒有 schema 改動，不因 snapshot 與歷史 T-SQL 的差異產生新的全庫 Migration。請勿執行 `dotnet ef database update` 作為 637 部署步驟。

### 新增 SQL 標示

| 問題 | 答案 |
|---|---|
| Test Only？ | 是，僅供獨立開發／測試資料庫 |
| 是否新增資料？ | 是，獨立 ProductType / Category / Product / SKU / InternalProfile / Warehouse / Zone / Rack / Level / Bin / Lot / Balance / 兩筆 Adjustment；必要時另新增 Unit |
| Transaction / Rollback？ | 一個 Transaction，預設 Rollback；錯誤時 Rollback |
| 能否保存供網頁測試？ | 可；同時設定 `@PersistTestData=1` 與 `@ConfirmNonProductionDatabase=1`，才會 Commit |
| 是否可在 Production 執行？ | 不可；不屬於正式部署 SQL |
| 是否會修改現有主檔？ | 不會更新／刪除既有商品、採購、專案主檔 |
| 是否修改 schema 或關閉約束？ | 不會 |

預設測試庫存為入庫 10、出庫 4，最後 Ledger / Balance 都為 6，倉庫沒有任何 OpeningBalanceBatch，成本為 NULL。預設執行後沒有保留測試資料；Identity 可能留下流水號間隙。保存模式會輸出 ProductSkuId、WarehouseId、BinId、InventoryLotId、InventoryBalanceId，供頁面測試。

## 套用與測試方式

1. 確認目前檔案與 DB 是 636；備份後將 636 → 637 ChangedFiles 根目錄覆蓋至 Solution 根目錄。保留 GTec.* 路徑，根目錄 VERSION 為 637。完整 ZIP 可作獨立專案。
2. 不需新的 DB 升級 SQL。若 636 核心 T-SQL 尚未安裝，先按 636 原交付說明安裝；不要每次 Build 都重跑。
3. 檢查實際設定與 connection string 指向獨立測試 DB，使用 Development 環境且測試入口 enabled；以具權限帳號登入。
4. 在測試 DB 完整執行新 SQL 預設模式。應出現 `PASS - ALL TEST ROWS ROLLED BACK`。這個檢查只驗證資料庫約束與無開帳的 SQL 庫存異動，不代表已測 Application Policy。
5. 要操作網頁但沒有 Product / SKU 資料時，在獨立測試 DB 明確切換兩個保存選項並完整重跑；它會保留獨立測試商品、儲位與 Qty 6 的 Available 庫存。
6. 測試頁入庫 10、出庫 4；查 Diagnostics 確認 Warning、兩筆 Adjustment、餘額 6、Lot 的來源標記、沒有假的開帳來源。
7. 嘗試多扣、錯誤 SKU、非 Level/Bin、重複序號、非 Available 出庫；應拒絕且無新流水。關閉 EnableTestOperations 時頁面回應 404，服務也拒絕；Production 環境即使 flag=true 仍拒絕測試入口。
8. 將 RequireInitialOpening 切為 true；無 Posted Initial 的倉庫入出庫應被政策拒絕。切回 false，操作恢復且傳回 Warning。若倉庫完成合法 Initial Posted，政策允許；原有開帳確認與過帳程序不變。
9. 執行獨立檢查工具：`dotnet run --project Tests/Inventory637/Inventory637.Checks.csproj`。此工具不用 SQL Server，也不修改真實資料；限制詳見該目錄 README。
10. 用已配置 MAUI / Android / iOS 開發環境建置整個原 Solution；Web 可單獨建置 `dotnet build GTec.Procurix.Web/GTec.Procurix.Web.csproj`。

## 驗證結果與限制

- Web + Domain + Application + Infrastructure + Razor：建置成功，0 compile error。詳細計數見 `637_ValidationResults.txt`。
- 40 項自動檢查通過：政策 truth table、Warning、實際測試服務允許／阻擋、Initial / Reversed / Supplemental 辨識、Production／旗標停用、流水與餘額、成本留空、四種狀態、負庫存、序號，以及既有不可變流水 guard。
- EF SQL Server provider model 可建構，9 張 inv 表、int PK、Restrict FK 檢查通過；Domain / Persistence / 既有 Migration / 636 Opening service 與基準一致。
- ScriptDom 170 的新 T-SQL 語法檢查通過。
- 整個 Solution 已嘗試建置；Mobile 的 NETSDK1147 缺少 maui-android workload，未完成。Linux 環境也沒有 iOS 建置工具。未修改無關 Mobile 專案以迴避此限制。
- 未連線 SQL Server 實際執行，因此不宣稱真實 DB 的 Trigger、FK、Transaction / Rollback、鎖定／並行、SQL 重跑或實際網頁登入操作測試成功。InMemory 忽略 transaction warning 並僅在測試 DbContext 使用 rowversion placeholders；它不能替代上述 DB 驗證。

## 修改檔案（8）

- `CHANGELOG.md`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/FoundationController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Views/Foundation/Create.cshtml`
- `GTec.Procurix.Web/Program.cs`
- `GTec.Procurix.Web/appsettings.Development.json`
- `GTec.Procurix.Web/appsettings.example.json`
- `GTec.Procurix.Web/appsettings.json`
- `VERSION`

## 新增檔案（14）

- `CHANGELOG/637_InventoryPolicyAndDevelopmentTesting_20261001.md`
- `Documentation/Warehouse/637_ChangedFiles.txt`
- `Documentation/Warehouse/637_InventoryPolicyAndDevelopmentTesting.md`
- `Documentation/Warehouse/637_ValidationResults.txt`
- `GTec.Application/Inventory/IInventoryOperationPolicy.cs`
- `GTec.Application/Inventory/IInventoryTestOperationService.cs`
- `GTec.Infrastructure/Services/Inventory/InventoryOperationPolicy.cs`
- `GTec.Infrastructure/Services/Inventory/InventoryTestOperationService.cs`
- `GTec.Infrastructure/Sql/20261001_193000_637_InventoryDevelopment_TestOnly.sql`
- `GTec.Procurix.Web/Areas/Inventory/Models/InventoryTestOperationViewModel.cs`
- `GTec.Procurix.Web/Areas/Inventory/Views/Foundation/Test.cshtml`
- `Tests/Inventory637/Inventory637.Checks.csproj`
- `Tests/Inventory637/Program.cs`
- `Tests/Inventory637/README.md`

沒有刪除任何 636 檔案。
