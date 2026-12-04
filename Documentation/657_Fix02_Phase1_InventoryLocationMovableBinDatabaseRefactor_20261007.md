# 657 Fix02 Phase 1 — Inventory Location / Movable Bin Database Refactor

日期：2026-10-07。VERSION 保持單一整數 `657`。本版不是 658。

## 基準與核對來源

唯一 Baseline：`657Fix01Test.Procurix_AIProviderAndAdminTestingAccess_From657_20261006_SQLFIX2(1).zip`。

Baseline 完整包 SHA-256：`0aa10eb48b54ace6a2909845ecc5813d5fa9f5a3ceaafbb72bc0d635b79b2643`。

結構以本 Baseline 的 Domain Model、Infrastructure EF Configuration、DbContext、既有編號 T-SQL 為依據，依使用者後續確認執行；不是依舊記憶推定。未連線查詢實際 DB 系統目錄。新增 SQL 執行時會再次以 sys.columns / sys.foreign_keys / sys.indexes 檢查相容性。

`results(20261007-105624).zip` 是每個資料表的無表頭資料匯出，**不含結構 DDL**。匯出中 `inv.Warehouse` 有一筆 `WH-DY／大園倉庫`；WarehouseLocation、InventoryBalance、InventoryTransaction、OpeningBalanceItem、Capture 與 Import 等其他 inv 資料檔皆為 0 bytes。這是該次匯出的資料狀態，不能替代 SQL 執行當下的資料檢查。

原有 NumberingSequence 的實際 Mapping 為 `com.NumberingSequence`，不是 cfg/md；欄位 DocType(20)、Prefix(20 nullable)、Year、CurrentNo、Padding、IsActive、CreatedAt、UpdatedAt，唯一鍵 DocType + Year。資料匯出有七筆文件編號設定，均沒有 Bin 規則。

## Before / After 與固定 Location

Before：Warehouse → Zone → Rack → Level → Bin。舊 Level Code 帶 `-000`，舊 Bin 是 WarehouseLocation。

After：Warehouse → Zone → Rack → Level；Bin 是獨立可移動的 WarehouseBin。Zone 的 ParentLocationId=NULL，Rack 的 parent=Zone，Level 的 parent=Rack，父子都在同一 Warehouse。Warehouse 是獨立主檔，不是 LocationType Root 節點。

`InventoryCodes.LocationTypes` 只保留 Zone、Rack、Level。正式 LocationCode 範例：`WH-DY-A-R03-L02`。CreateLocation 接受 Rack 分段 `03` 或 `R03`，新建時存 `03`，組碼加 R；Level 存 `L02`。既有合法的 R03 分段也能由新階層 Trigger 接受，不為顯示另加欄位。禁止新建 Bin Location；取消 Level 的 -000 與舊 Bin 的截尾組碼。

## WarehouseBin Schema

| 欄位 | SQL / 規則 |
|---|---|
| Id | int identity，PK |
| BinCode | nvarchar(80) NOT NULL；全表唯一，不以 IsActive 過濾 |
| BinName | nvarchar(150) NULL；純顯示，不參與餘額維度 |
| CurrentWarehouseLocationId | int NULL；FK→WarehouseLocation.Id，NoAction |
| Status | nvarchar(20) NOT NULL，預設 Unassigned |
| IsActive | bit NOT NULL，預設 1；Retired 為 0，其餘為 1 |
| CreatedAt / CreatedBy | datetime2(7) / nvarchar(450) NULL，沿用 inv Audit pattern |
| UpdatedAt / UpdatedBy | datetime2(7) NULL / nvarchar(450) NULL |
| RowVersion | rowversion NOT NULL，EF IsRowVersion |

沒有固定 WarehouseId。所屬 Warehouse 從 CurrentWarehouseLocation 推導，可跨 Warehouse 移動。允許空箱、尚未配置、同箱多 SKU、同 SKU 多箱。只新增必要單向 CurrentWarehouseLocation navigation，避免混入 Location Parent/Children。

索引：BinCode 全表 unique；CurrentWarehouseLocationId；Status。Status 支援 Unassigned／Active／InTransit／Retired。Unassigned 的 CurrentLocation 必須 NULL；Active 必須非 NULL；InTransit 僅保留 code，未實作長時間搬移流程。

不 Hard Delete、不改箱號。DbContext 的既有庫存保護入口新增 WarehouseBin 刪除與 BinCode 修改阻擋、WarehouseBinMovement 修改／刪除阻擋。所有 Bin FK 均 NoAction。**這些生命週期保護針對正常 EF SaveChanges；直接 SQL 刪空箱或改碼不會被 EF guard 阻擋，管理作業仍必須遵守不刪箱、不改碼政策。** 本版沒有新增生命週期／庫存跨表 Trigger，沒有退役 API；有庫存禁止退役的完整 Validation 在 Phase 2。

## WarehouseBinMovement Schema 與移動規則

| 欄位 | SQL / 規則 |
|---|---|
| Id / BinId | int identity PK / int NOT NULL FK→WarehouseBin |
| FromWarehouseLocationId / ToWarehouseLocationId | int NULL，FK→WarehouseLocation，NoAction |
| MovedAt / MovedBy | datetime2(7) NOT NULL / nvarchar(450) NULL |
| Reason | nvarchar(1000) NOT NULL，CHECK 排除空白；沿用 inv 沖銷原因 1000 的長度 |
| Remark | nvarchar(1000) NULL |
| OperationId | nvarchar(64) NULL；沿用 CaptureDraftFormalReceiveLink correlation 慣例 |
| CreatedAt / CreatedBy | datetime2(7) NOT NULL，預設 UTC / nvarchar(450) NULL |

Append-only，沿用交易歷史只有 Created audit 的模式，不加 Updated 或 RowVersion。索引 BinId + MovedAt DESC、FromLocation、ToLocation。CHECK 確保 From/To 不相同，且不能兩者均 NULL；允許 NULL→Level 初次配置、Level→NULL 卸下、Level→另一 Level。

From/To 必須 Level、可同倉或跨倉，後續 MoveBin Service 在同一 Transaction 更新箱位置、Balance 當前位置、Movement 與 Audit。此版沒有實作 MoveBin，也不更新任何歷史 InventoryTransaction。

新 WarehouseBinService 只提供 CreateAsync 與 FindByCodeAsync。建立已配置箱時檢查啟用 Warehouse/Level，建立一筆 `Reason=Initial assignment` 的初始配置歷史；建立 Unassigned 箱時不寫 NULL→NULL movement。這是建立時的位置紀錄，沒有人工搬移 workflow，也没有 legacy migration history。

## BinCode / Numbering

復用 `com.NumberingSequence`：DocType=`INV_BIN`、Prefix=`BIN`、Year=0、Padding=4。Year=0 表示不按年度重新取號。輸出 BIN-0001、BIN-0002；超過 9999 繼續增長，不截斷、不重置。

SQL 只在沒有該規則、且新 Bin 表無資料時建立 CurrentNo=0 的初始設定；重跑不重設號碼。有既有箱但無規則、設定不相容、既有箱號超過序列時 THROW，要求人工核對，不自行猜下一號。取號由 Serializable Transaction + UPDLOCK/HOLDLOCK 保護既有 NumberingSequence，箱主檔及初次配置歷史與取號在同一 Transaction 提交；碰撞（包含退役箱）直接失敗，不跳號覆蓋。QR／Barcode 直接使用 BinCode，UI 延後。

## InventoryBalance 與 Unique Strategy

新增 nullable int BinId→WarehouseBin，NoAction。維度為 ProductSkuId + WarehouseLocationId(Level) + BinId(optional) + InventoryLotId + InventoryStatus。本 Baseline 的 InventoryLotId **必填 int**，沒有 nullable Lot，也沒有 Owner/Project/Batch 欄位作為 Balance 唯一維度；不擅自變更現有 Lot 或增加其他維度。

| 索引 | 欄位 | Filter |
|---|---|---|
| UX_InventoryBalance_Loose | ProductSkuId, WarehouseLocationId, InventoryLotId, InventoryStatus | BinId IS NULL |
| UX_InventoryBalance_Bin | ProductSkuId, WarehouseLocationId, BinId, InventoryLotId, InventoryStatus | BinId IS NOT NULL |

兩個 filtered unique indexes 分別約束散放與各箱，不依賴 EF 對 nullable unique index 的預設过滤。同層同 SKU 同 Lot 同狀態可以同時散放及分置多箱。現有不含 Bin 的 unique index 必須移除；SQL 依實際鍵欄位驗證後才 DROP INDEX，不猜名稱。如發現不同現有 unique 維度或 duplicate，THROW，不丟棄維度、不合併數量。保留其他 SKU/Lot/Location 查詢索引，新增 BinId 查詢索引。

## InventoryTransaction / Source Trace / Opening

InventoryTransaction 與 OpeningBalanceItem 各新增 nullable BinId FK。交易的 WarehouseLocationId 是交易當時 Level，BinId 是當時容器；日後 Bin 搬移不改歷史交易。交易既有 Remarks、OpeningBalanceBatchId、OpeningBalanceItemId、ReversalOfTransactionId 全保留；Capture Source Trace 仍透過原 CaptureDraftFormalReceiveLink，沒有刪改 SourceType／OperationId／來源關聯。

本 Baseline 交易沒有 LocationCode/LocationName snapshot 欄位。不新增大量 snapshot 欄位；歷史位置以交易自身 WarehouseLocationId／BinId 及 Audit context 解釋，不能用 Bin.CurrentWarehouseLocation 作為過去的位置。固定 Location 身分仍受既有 hierarchy trigger 保護。

既有 Foundation Posting 只補上必要 BinId persistence：Item→Transaction、Item→Balance；Reverse 查詢鍵與反向交易加入 source.BinId；測試庫存服務的既有出庫交易保留 Balance.BinId，Level 判斷不再承認 Bin Location。沒有新增 DirectReceive 流程、Opening 表單或 Bin 輸入 API。既有 Source trigger 補 BinId 的 null-safe 對應比對，保留原開帳／反向交易來源規則。

## Capture / Import FK 盤點與變更

| 表／欄位 | Before | After |
|---|---|---|
| InventoryCaptureSession.CurrentBinId | WarehouseLocation.Id | WarehouseBin.Id |
| InventoryCaptureDraft.BinId | 複合 (WarehouseId,BinId)→WarehouseLocation(WarehouseId,Id) | 單一 BinId→WarehouseBin.Id |
| CaptureImportPage.BinId | WarehouseLocation.Id | WarehouseBin.Id |
| CaptureImportRow.BinId | WarehouseLocation.Id | WarehouseBin.Id |
| InventoryBalance.BinId | 無 | nullable FK→WarehouseBin.Id |
| InventoryTransaction.BinId | 無 | nullable FK→WarehouseBin.Id |
| OpeningBalanceItem.BinId | 無 | nullable FK→WarehouseBin.Id |

實際 Session 固定位置欄位叫 **PrimaryWarehouseLocationId**，沒有 CurrentWarehouseLocationId，不為需求描述造第二個欄位。Draft 用 WarehouseLocationId；Page／Row 用 LocationId，均保留名稱。新 Bin FK 不再綁 WarehouseId，位置對應與跨倉條件由 Phase 2 Application Validation 管理。

ImportBatch/File 沒有 location/bin 拆欄位；Page/Row 已有 LocationId/BinId 並切換 FK。AiResultJson／AiExecution ResultJson／Office snapshot payload 是既有 raw JSON，保持原樣，不新增 Level 拆欄位、不重寫歷史 JSON、不改 Prompt。手寫 AI structured contract 缺 LevelCode 的更新列入 Phase 2。

## Existing Data 與 SQL Safety

使用者已確認：**遇到任何舊 LocationType=Bin，Phase 1 THROW 並完整 Rollback，不自動轉換、停用、刪除或封存。** 原始需求的舊 Bin 資料轉換策略由此後續確認取代；若未來出現舊 Bin，另行確認獨立移轉方案。這避免保留 Bin row 卻把 LocationType CHECK 改為三種的衝突。

即使 Location 沒有 Bin，任何原 Bin FK 欄位仍有值、或無可信新 FK 卻已有值，也 THROW，避免舊 Location Id 與新 Bin Id 數值碰撞。SQL 找實際 FK 名稱，核對 target/key/delete behavior 後更換，不寫死 DROP 舊名稱。遇到未盤點的 Bin-as-Location FK 停止。

合法舊 Rack/Level 代碼可原 ID 正規化為 Rxx/Lxx、取消 -000。先建立 OldCode/NewCode map、核對 parent/warehouse/segment、格式與唯一性；遇到未知格式／碰撞／非 Level 正式庫存來源則 THROW，不猜。只更新 WarehouseLocation.Code 與 audit，不更新交易資料、不改其 FK。既有 hierarchy trigger 只在同一結構交易內暫停，更新後改寫並重新啟用；失敗整筆 Rollback。SQL 成功返回 code mapping，供操作人保存。

XACT_ABORT ON + TRY/CATCH + BEGIN TRAN + schema application lock；庫存／歷史 FK 不 cascade。沒有 DROP TABLE、TRUNCATE、DELETE 庫存或重新 Seed 全部正式資料。新增欄位後引用它的 SQL 用獨立 dynamic batch，避免 SQL Server 同批新欄位編譯的 207 問題。多次執行會驗證新表欄位、PK、indexes、FK 與序列；不同結構明確停止，不忽略。

只更新三個**既有** Trigger：TR_WarehouseLocation_Hierarchy（固定四層／新代碼）、TR_OpeningBalanceItem_ProtectPosted（只允許 Level）、TR_InventoryTransaction_Source（加入 Bin 維度）。原 InventoryTransaction immutable / Posted protections 保留。不新增 Audit／CurrentLocation／有庫存禁退役的跨表 Trigger 或 UDF CHECK。

## T-SQL 與大園 Seed

先套用結構（人工執行，本次未執行）：

`GTec.Infrastructure/Sql/657Fix02Phase1_InventoryLocationMovableBin_Production.sql`

再選擇套用獨立儲位 Seed：

`GTec.Infrastructure/Sql/657Fix02Phase1_DayuanWarehouseLocations_Seed.sql`

| 區 | Rack 群組 | Levels | Level 數 |
|---|---|---|---:|
| A | R01～R06 | 各 L01～L05 | 30 |
| B | R01～R06 | 各 L01～L05 | 30 |
| C | R01～R02 | 各 L01～L05 | 10 |
| D | R01（名稱「地面」） | L01（名稱「地面存放區」） | 1 |

D 區使用者確認代碼 `WH-DY-D-R01-L01`。R01 是地面群組，不宣稱為實體架。共 4 Zone + 15 Rack groups（14 實體架 + 1 地面群組）+ 71 Level = **90 Location rows**。

Seed 只在現有啟用 WH-DY 下補缺少的節點；既有正確節點不覆寫名稱／audit。不建 Warehouse、不建 Bin／Lot／Batch／Balance／Transaction；遇到同碼占用、同分段重複、inactive 節點、父層不合則完整 Rollback，不覆寫不重新啟用。重跑不重複建資料。只對欲建立的 90 節點計數，不限制倉庫日後新增其他儲位。

## Phase 2 Deferred 清單與本版界線

- PWA Bin UI、Lookup、Scan、Location lock、預設箱與 Bin 顯示。
- Office Review Bin UI、query、segment/bulk assignment、Office operations。
- Handwritten AI Prompt、LevelCode contract、Preview、確認 Location/Bin。
- Opening UI、Excel Import UI／Bin mapping、Voice、Barcode UI。
- MoveBin 的單一 Transaction（CurrentLocation＋Current Balance＋Movement＋Audit），跨倉檢查、併發控制與錯誤回復。
- Retired 有庫存禁止、所有存貨 Bin/Level 一致性、完整 Validation Service。
- DirectReceive Application flow 的 Bin 語意与正式 Batch/單筆轉入庫整合。

**此版是 DB/Domain foundation，不代表上述既有操作介面已可使用 movable Bin。** 部分舊 PWA／Office query 仍用 WarehouseLocations 取箱或檢查 parent，刻意遵照本次不改 UI／流程的限制留待 Phase 2；不能宣称端到端 Bin 功能完成。具體位置见本版 BinReferenceInventory 附錄。

沒有 EF Migration、Migration Snapshot 修改、Build、Run、SQL 執行、實際測試或部署。僅檔案內容與差異的靜態核對。

## 完整巡檢回報索引（25 項）

1. 最新 DB Inventory Schema：以指定 Model＋Configuration＋原 T-SQL 為準；資料匯出只有資料，SQL 執行時自查 metadata。
2. 現有 LocationType：原 Zone/Rack/Level/Bin，無 Root 型別。
3. Bin-as-Location：四個原 Bin FK，Foundation CodeGenerator、PWA/Office/Import 的 legacy query，參照附錄。
4. 正式 Bin rows：提供匯出 WarehouseLocation 為空；實際執行仍查 Bin 並 THROW。
5. Tables：兩個新表＋三個新增 BinId 表＋四個切 FK 表＋WarehouseLocation＋NumberingSequence＋CodeList。
6. FK：七個 Bin references；三個 Movement FK＋Bin.CurrentLocation，共十一個新/替換 FK，全部 NoAction。
7. Index：全表 BinCode unique、current location/status、movement history/from/to、BinId lookup、Balance 兩個 unique。
8. WarehouseBin Schema：見主檔表。
9. WarehouseBinMovement Schema：見歷史表。
10. Balance：nullable BinId，維度及 filtered unique 策略。
11. Transaction：nullable BinId，歷史 Level/箱不隨移動改寫。
12. Opening Item：nullable BinId；既有主資料／Posted 保護不刪。
13. Session：CurrentBinId FK 換 WarehouseBin；PrimaryWarehouseLocationId 保留。
14. Draft：移除 warehouse-bound Bin FK，改單一 Bin FK。
15. Import：Page/Row FK 更新；raw JSON 不擴欄、不改 Prompt。
16. LocationCode：Rxx/Lxx、無 -000，安全 map 與碰撞檢查。
17. InventoryCodes：三 LocationTypes、新 BinStatuses／INV_BIN constants。
18. EF Configuration：Core/Capture/Import 配置加 Bin；新增 WarehouseBinConfigurations。
19. DbContext：WarehouseBins/WarehouseBinMovements DbSet、生命週期/append-only guard。
20. Numbering：com.NumberingSequence / INV_BIN / Year0 / BIN / Padding4。
21. Existing data：經使用者修訂為舊 Bin 遇即停止；舊固定 location 可安全正規化。
22. SQL safety：Transaction/XACT_ABORT/TRY-CATCH/THROW/metadata 檢查、無正式資料刪除。
23. T-SQL：結構＋獨立 Dayuan Seed，均 657Fix02Phase1 編號，不猜 658。
24. 修改清單：見下一節與 ChangedFiles ZIP，Root 含 VERSION。
25. Deferred：見 Phase 2 清單，包含未變更的 UI/scan/prompt 等。

## 修改／新增檔案清單

- `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md`
- `Documentation/657_Fix02_Phase1_InventoryLocationMovableBinDatabaseRefactor_20261007.md`
- `GTec.Application/Inventory/IWarehouseBinService.cs`
- `GTec.Domain/Entities/CaptureImportEntities.cs`
- `GTec.Domain/Entities/InventoryBalance.cs`
- `GTec.Domain/Entities/InventoryCaptureDraft.cs`
- `GTec.Domain/Entities/InventoryCaptureSession.cs`
- `GTec.Domain/Entities/InventoryTransaction.cs`
- `GTec.Domain/Entities/OpeningBalanceItem.cs`
- `GTec.Domain/Entities/WarehouseBin.cs`
- `GTec.Domain/Entities/WarehouseBinMovement.cs`
- `GTec.Domain/Entities/WarehouseLocation.cs`
- `GTec.Domain/Inventory/InventoryCodes.cs`
- `GTec.Infrastructure/Persistence/ApplicationDbContext.cs`
- `GTec.Infrastructure/Persistence/Configurations/CaptureImportConfigurations.cs`
- `GTec.Infrastructure/Persistence/Configurations/InventoryCaptureConfigurations.cs`
- `GTec.Infrastructure/Persistence/Configurations/InventoryCoreConfigurations.cs`
- `GTec.Infrastructure/Persistence/Configurations/WarehouseBinConfigurations.cs`
- `GTec.Infrastructure/Services/Inventory/InventoryFoundationService.cs`
- `GTec.Infrastructure/Services/Inventory/InventoryTestOperationService.cs`
- `GTec.Infrastructure/Services/Inventory/WarehouseBinService.cs`
- `GTec.Infrastructure/Sql/657Fix02Phase1_DayuanWarehouseLocations_Seed.sql`
- `GTec.Infrastructure/Sql/657Fix02Phase1_InventoryLocationMovableBin_Production.sql`
- `GTec.Procurix.Web/Program.cs`
- `VERSION`

## 靜態核對記錄

- 兩份新增 SQL 的字串引號與括號檢查完成；這不是 SQL Server 編譯／執行驗證。
- 所有既有 Views、JavaScript、Migrations、Snapshot 的檔案 bytes 與 Baseline 相同。
- EF 的七個 Bin FK 已接 WarehouseBin，新表欄位／索引／CHECK／FK 與 T-SQL 逐項比對。
- VERSION=657；ChangedFiles 保留 Repository relative paths，強制包含 VERSION。
- 不執行 Build、dotnet、SQL Server、Run、實際功能測試或部署。

## SQLFIX1 — 2026-10-07 欄位前置檢查修正

使用者回報原結構 SQL 第 188 行 `Incompatible shape: inv.InventoryCaptureSession.CurrentBinId.`。原檢查無法區分欄位缺少或定義不符，且只檢查不補建。654 的原始腳本定義 CurrentBinId 為 int NULL，Domain Model／EF 也相同；本修正以指定 Model 為準補齊必要 nullable Bin 欄位。沒有取得 live DB metadata，因此不宣稱已證實缺欄是唯一原因。

- Session.CurrentBinId、Draft.BinId、ImportPage.BinId、ImportRow.BinId 若缺少，於原結構 Transaction 內 ADD int NULL；既有 rows 新欄位皆 NULL，沒有猜測既有箱號。
- 若已存在但不是非 computed 的 int NULL，輸出實際欄位 metadata 並 THROW/Rollback；不忽略檢查、不強制變更型態／nullable、不刪資料。
- 補欄仍使用獨立 dynamic batch，後續 FK／index 一併由原結構 SQL 建立。舊 Bin Location 及舊 Bin FK 有值仍保留遇到即 THROW 的政策。
- SQLFIX1 未修改 C#、EF Model、VERSION 或 Seed，沒有 Build、執行 SQL、功能測試或部署。原錯誤會由腳本 CATCH 整筆 Rollback，應使用修正後結構 SQL 從頭重跑；成功後才執行獨立 Seed。

## SQLFIX2 — 2026-10-07 同連線重跑／切換資料庫修正

使用者回報 Test 成功後正式資料庫遇到 SQL Server 2714，第 249 行 `#LocationCodes` 已存在。原腳本建立的 local temporary table 屬於 session scope，成功 COMMIT 後沒有清除，同一連線切換資料庫仍會保留。此為腳本重跑缺漏，不是舊 Bin 安全檢查被放寬。

代碼映射改用 `DECLARE @LocationCodes TABLE(...)`，所有 INSERT/JOIN/SELECT 均使用本批次 Table Variable，執行批次結束即不再可見。即使先前 SQLFIX1 的 #LocationCodes 尚留在 session，SQLFIX2 不引用它，也不需要 DROP 任何表。

保留 SQLFIX1 補缺欄、錯誤形狀停止、舊 Bin 遇即 THROW、完整 Transaction/Rollback 與所有 FK/index/來源保護。C#、EF、VERSION、Seed 均未修改。修正 SQL 靜態字串／括號與 ZIP 內容已核對；未 Build、未執行 SQL、未做功能測試或部署。應使用 SQLFIX2 從頭執行結構 SQL，成功後再執行獨立 Seed。
