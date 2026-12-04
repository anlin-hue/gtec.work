# 636 大園倉庫期初開帳資料模型與核心基礎

基準：`635Test.Procurix_StandardBaseline_WithWarehouseLegacyDocs_20261001.zip`。VERSION：636。
依最新指示使用版本化 T-SQL；本版未新增 EF Migration，也未更動既有 Migration／快照。

## 套用

1. 解壓完整專案，或用既有 PowerShell 覆蓋 ChangedFiles（根目錄包含 VERSION）。
2. 在指定的 635 SQL Server 資料庫執行 `GTec.Infrastructure/Sql/20261001_170000_636_InventoryOpeningBalanceCore.sql`。
3. 執行 `GTec.Infrastructure/Sql/20261001_171000_636_InventoryOpeningBalanceCore_Verify.sql`；驗證資料會全部回滾，需既有啟用、非序號管理的庫存 SKU。
4. 開啟 `/Inventory/Foundation/Index`。SYSTEM_ADMINISTRATOR 可使用；一般角色需授予新增的 `Inventory.Foundation.Manage` 權限。
5. 倉庫 WH-DY 已由 SQL Seed 建立，不需再次新增。`/Inventory/Foundation/Diagnostics` 可取得已建立的倉庫／儲位／開帳批次 ID；此入口使用同一管理權限。

本版入口為基礎建立／測試入口，提供建立倉庫、儲位、開帳批次。ID 欄位保留於測試入口，用 Diagnostics 查詢；正式明細審核 UI 不在本版。
建立順序為 Zone（A，無父層）→ Rack（03，父層 Zone ID）→ Level（L02，父層 Rack ID）→ Bin（B05，父層 Level ID）。
Level 顯示 `WH-DY-A-03-L02-000`；它是真正的 Level 記錄，不建立 000 Bin。庫存可放於 Level 或 Bin。

## 沿用 635

沿用 prd.Product、prd.ProductSku、prd.ProductInternalProfile、prd.ProductCategory、prd.Brand（Entity 為 ProductBrand）、cmn.Unit、prd.ProductUnitConversion、prd.ProductSkuVendor 與 doc.FileMaster。
未新增第二套物料、單位換算或檔案主檔。新增 Entity 依既有 Product 主檔使用 int Id、CreatedAt／UpdatedAt 與 string CreatedBy／UpdatedBy（450）；沒有另外建立 BaseEntity。Audit User 值是既有 Identity 字串紀錄，未設為業務 FK。
數量均以既有 SKU 的 BaseUnitId 所指單位記錄；本版未提供 Excel／圖片 AI、PWA 拍照、單位輸入換算 UI。

## 核心行為

- 九張 inv 表，所有新 PK／FK 為 int；正式來源批次 InventoryLot 為非空餘額維度。
- CountedQuantity 為 persisted computed column，使用 decimal(18,4) 明確轉型，等於四種狀態數量總和。
- UnitCost 可空白；確認時設 Warning，不會阻擋成本未知的開帳。序號管理 SKU 每筆數量為 1 並需序號。
- IInventoryFoundationService 提供建立倉庫／儲位／開帳批次／暫存明細、確認明細、批次狀態轉換、正式開帳與沖銷。
- OpeningBalanceItem 是暫存來源。CreateItem 不建立正式庫存。Post 在 Serializable transaction 內建立來源 Lot、追加不可變流水及餘額，最後將明細／批次改為 Posted。
- Review 路徑為 Draft → Reviewing → ReadyToPost → Posted；ReadyToPost 可退回 Reviewing，未開帳批次可 Cancelled。
- 相同倉庫僅允許一個目前 Posted 的 Initial 批次（唯一 filtered index），後續補充使用 Supplemental。
- 每個開帳明細建立獨立來源 Lot，四種正數數量各形成一筆流水與餘額。唯一來源索引、RowVersion 與 Serializable 防止重複開帳。
- Reverse 追加反向流水並更新餘額，保留原始流水與 Posted 明細；原來源庫存不足時拒絕直接沖銷。
- InventoryBalance 無 OpeningBalanceBatch FK。InventoryTransaction 保留 Batch／Item ID 供追溯，另有 ReversalOfTransactionId。
- 既有正式主檔與附件／AI 證據均採 Restrict；本版保留證據、不提供刪除 API，避免對已開帳證據產生無條件 Cascade。此為指令允許 Cascade 範圍內的保守實作。
- Attachment 與 AI Analysis 僅新增資料結構，沒有 AI 呼叫或相關 UI。

## SQL 安全範圍

核心腳本使用 XACT_ABORT、TRY/CATCH、transaction 與 sp_getapplock；表／Index／Seed 皆附存在性檢查，不覆寫既有值、不重複授權。
若既有 inv 欄位、關聯或索引不相容，腳本會中止並回滾，要求人工核對，不刪除重建。
新增 21 個 FK、24 個 EF／SQL index（不含 PK／alternate key 自動索引）及 8 個保護 Trigger。
Trigger 保護流水不可變、已開帳來源／證據不可異動、倉庫儲位階層與代碼、來源交易及沖銷維度。模型已關閉相關表的 SQL OUTPUT clause，以相容 Trigger。

## 驗證結果與限制

- Web、Domain、Application、Infrastructure 建置及 Razor 編譯：通過。
- EF SQL Server 模型建構、九張表註冊、int PK／FK、Restrict、四維唯一鍵、computed quantity、nullable cost：通過。
- 同步／非同步 SaveChanges 對既有流水 Update／Delete 的離線保護測試：通過。
- Microsoft ScriptDom 對版本化 SQL、動態 Trigger DDL、回滾驗證腳本的語法解析：通過。
- 原始完整 Solution 建置：未通過環境檢查，Mobile 需 MAUI Android／iOS workloads；本版未改動 Mobile。
- SQL Server 實際套用、重跑、開帳／沖銷整合：尚未驗證。此容器無法啟動本機 SQL Server（SQLPAL 啟動失敗）；未連接正式／測試環境資料庫。
- UI：Razor 編譯通過；未連上具備完整 635 資料的登入環境做瀏覽器互動驗證。

不能將 SQL 語法解析等同 SQL Server 執行成功。交付內附回滾驗證腳本，供 SQL Server 環境完成剩餘驗證。

## 新增表、FK 與 Index

### inv.InventoryBalance

| FK | 欄位 | 對應表 | 刪除行為 |
|---|---|---|---|
| FK_InventoryBalance_ProductSku_ProductSkuId | ProductSkuId | prd.ProductSku | Restrict |
| FK_InventoryBalance_WarehouseLocation_WarehouseLocationId | WarehouseLocationId | inv.WarehouseLocation | Restrict |
| FK_InventoryBalance_InventoryLot_ProductSkuId_InventoryLotId | ProductSkuId, InventoryLotId | inv.InventoryLot | Restrict |

| Index | 欄位 | Unique／Filter |
|---|---|---|
| IX_InventoryBalance_WarehouseLocationId | WarehouseLocationId | 一般 |
| IX_InventoryBalance_ProductSkuId_InventoryLotId | ProductSkuId, InventoryLotId | 一般 |
| IX_InventoryBalance_ProductSkuId_WarehouseLocationId_InventoryLotId_InventoryStatus | ProductSkuId, WarehouseLocationId, InventoryLotId, InventoryStatus | Unique |

### inv.InventoryLot

| FK | 欄位 | 對應表 | 刪除行為 |
|---|---|---|---|
| FK_InventoryLot_ProductSku_ProductSkuId | ProductSkuId | prd.ProductSku | Restrict |

| Index | 欄位 | Unique／Filter |
|---|---|---|
| IX_InventoryLot_LotCode | LotCode | Unique |
| IX_InventoryLot_ProductSkuId_SerialNumber | ProductSkuId, SerialNumber | Unique；`[SerialNumber] IS NOT NULL` |

### inv.InventoryTransaction

| FK | 欄位 | 對應表 | 刪除行為 |
|---|---|---|---|
| FK_InventoryTransaction_OpeningBalanceBatch_OpeningBalanceBatchId | OpeningBalanceBatchId | inv.OpeningBalanceBatch | Restrict |
| FK_InventoryTransaction_OpeningBalanceItem_OpeningBalanceItemId | OpeningBalanceItemId | inv.OpeningBalanceItem | Restrict |
| FK_InventoryTransaction_ProductSku_ProductSkuId | ProductSkuId | prd.ProductSku | Restrict |
| FK_InventoryTransaction_InventoryTransaction_ReversalOfTransactionId | ReversalOfTransactionId | inv.InventoryTransaction | Restrict |
| FK_InventoryTransaction_WarehouseLocation_WarehouseLocationId | WarehouseLocationId | inv.WarehouseLocation | Restrict |
| FK_InventoryTransaction_InventoryLot_ProductSkuId_InventoryLotId | ProductSkuId, InventoryLotId | inv.InventoryLot | Restrict |

| Index | 欄位 | Unique／Filter |
|---|---|---|
| IX_InventoryTransaction_OpeningBalanceBatchId | OpeningBalanceBatchId | 一般 |
| IX_InventoryTransaction_ReversalOfTransactionId | ReversalOfTransactionId | Unique；`[ReversalOfTransactionId] IS NOT NULL` |
| IX_InventoryTransaction_WarehouseLocationId | WarehouseLocationId | 一般 |
| IX_InventoryTransaction_OpeningBalanceItemId_InventoryStatus | OpeningBalanceItemId, InventoryStatus | Unique；`[TransactionType] = N'OpeningBalance' AND [OpeningBalanceItemId] IS NOT NULL` |
| IX_InventoryTransaction_ProductSkuId_InventoryLotId | ProductSkuId, InventoryLotId | 一般 |
| IX_InventoryTransaction_ProductSkuId_WarehouseLocationId_InventoryLotId_OccurredAt | ProductSkuId, WarehouseLocationId, InventoryLotId, OccurredAt | 一般 |

### inv.OpeningBalanceAiAnalysis

| FK | 欄位 | 對應表 | 刪除行為 |
|---|---|---|---|
| FK_OpeningBalanceAiAnalysis_OpeningBalanceItem_OpeningBalanceItemId | OpeningBalanceItemId | inv.OpeningBalanceItem | Restrict |
| FK_OpeningBalanceAiAnalysis_OpeningBalanceAttachment_OpeningBalanceItemId_OpeningBalanceAttachmentId | OpeningBalanceItemId, OpeningBalanceAttachmentId | inv.OpeningBalanceAttachment | Restrict |

| Index | 欄位 | Unique／Filter |
|---|---|---|
| IX_OpeningBalanceAiAnalysis_OpeningBalanceItemId_OpeningBalanceAttachmentId | OpeningBalanceItemId, OpeningBalanceAttachmentId | 一般 |

### inv.OpeningBalanceAttachment

| FK | 欄位 | 對應表 | 刪除行為 |
|---|---|---|---|
| FK_OpeningBalanceAttachment_FileMaster_FileMasterId | FileMasterId | doc.FileMaster | Restrict |
| FK_OpeningBalanceAttachment_OpeningBalanceItem_OpeningBalanceItemId | OpeningBalanceItemId | inv.OpeningBalanceItem | Restrict |

| Index | 欄位 | Unique／Filter |
|---|---|---|
| IX_OpeningBalanceAttachment_FileMasterId | FileMasterId | 一般 |
| IX_OpeningBalanceAttachment_OpeningBalanceItemId_FileMasterId | OpeningBalanceItemId, FileMasterId | Unique |

### inv.OpeningBalanceBatch

| FK | 欄位 | 對應表 | 刪除行為 |
|---|---|---|---|
| FK_OpeningBalanceBatch_Warehouse_WarehouseId | WarehouseId | inv.Warehouse | Restrict |

| Index | 欄位 | Unique／Filter |
|---|---|---|
| IX_OpeningBalanceBatch_BatchCode | BatchCode | Unique |
| IX_OpeningBalanceBatch_WarehouseId | WarehouseId | Unique；`[BatchType] = N'Initial' AND [Status] = N'Posted'` |
| IX_OpeningBalanceBatch_WarehouseId_Status_OpeningDate | WarehouseId, Status, OpeningDate | 一般 |

### inv.OpeningBalanceItem

| FK | 欄位 | 對應表 | 刪除行為 |
|---|---|---|---|
| FK_OpeningBalanceItem_ProductSku_ProductSkuId | ProductSkuId | prd.ProductSku | Restrict |
| FK_OpeningBalanceItem_InventoryLot_ProductSkuId_InventoryLotId | ProductSkuId, InventoryLotId | inv.InventoryLot | Restrict |
| FK_OpeningBalanceItem_OpeningBalanceBatch_WarehouseId_OpeningBalanceBatchId | WarehouseId, OpeningBalanceBatchId | inv.OpeningBalanceBatch | Restrict |
| FK_OpeningBalanceItem_WarehouseLocation_WarehouseId_WarehouseLocationId | WarehouseId, WarehouseLocationId | inv.WarehouseLocation | Restrict |

| Index | 欄位 | Unique／Filter |
|---|---|---|
| IX_OpeningBalanceItem_OpeningBalanceBatchId_Status | OpeningBalanceBatchId, Status | 一般 |
| IX_OpeningBalanceItem_ProductSkuId_InventoryLotId | ProductSkuId, InventoryLotId | 一般 |
| IX_OpeningBalanceItem_WarehouseId_OpeningBalanceBatchId | WarehouseId, OpeningBalanceBatchId | 一般 |
| IX_OpeningBalanceItem_WarehouseId_WarehouseLocationId | WarehouseId, WarehouseLocationId | 一般 |

### inv.Warehouse

| FK | 欄位 | 對應表 | 刪除行為 |
|---|---|---|---|
| 無 | — | — | — |

| Index | 欄位 | Unique／Filter |
|---|---|---|
| IX_Warehouse_WarehouseCode | WarehouseCode | Unique |

### inv.WarehouseLocation

| FK | 欄位 | 對應表 | 刪除行為 |
|---|---|---|---|
| FK_WarehouseLocation_Warehouse_WarehouseId | WarehouseId | inv.Warehouse | Restrict |
| FK_WarehouseLocation_WarehouseLocation_WarehouseId_ParentLocationId | WarehouseId, ParentLocationId | inv.WarehouseLocation | Restrict |

| Index | 欄位 | Unique／Filter |
|---|---|---|
| IX_WarehouseLocation_LocationCode | LocationCode | Unique |
| IX_WarehouseLocation_WarehouseId_ParentLocationId_SegmentCode | WarehouseId, ParentLocationId, SegmentCode | Unique |


## PK／Alternate Key 的自動索引

九張表各有 `PK_<TableName>`，欄位皆為 `Id`。另有四個 Alternate Key：

| Constraint | 欄位 |
|---|---|
| AK_InventoryLot_ProductSkuId_Id | ProductSkuId, Id |
| AK_WarehouseLocation_WarehouseId_Id | WarehouseId, Id |
| AK_OpeningBalanceBatch_WarehouseId_Id | WarehouseId, Id |
| AK_OpeningBalanceAttachment_OpeningBalanceItemId_Id | OpeningBalanceItemId, Id |

上述 13 個索引加上 24 個一般／唯一 Index，共 37 個預期索引。

## 實際新增／修改檔案

| 類型 | 檔案 |
|---|---|
| 修改 | `CHANGELOG.md` |
| 新增 | `CHANGELOG/636_InventoryOpeningBalanceCore_20261001.md` |
| 新增 | `Documentation/Warehouse/636_InventoryOpeningBalanceCore.md` |
| 新增 | `GTec.Application/Inventory/IInventoryFoundationService.cs` |
| 新增 | `GTec.Domain/Entities/InventoryBalance.cs` |
| 新增 | `GTec.Domain/Entities/InventoryLot.cs` |
| 新增 | `GTec.Domain/Entities/InventoryTransaction.cs` |
| 新增 | `GTec.Domain/Entities/OpeningBalanceAiAnalysis.cs` |
| 新增 | `GTec.Domain/Entities/OpeningBalanceAttachment.cs` |
| 新增 | `GTec.Domain/Entities/OpeningBalanceBatch.cs` |
| 新增 | `GTec.Domain/Entities/OpeningBalanceItem.cs` |
| 新增 | `GTec.Domain/Entities/Warehouse.cs` |
| 新增 | `GTec.Domain/Entities/WarehouseLocation.cs` |
| 新增 | `GTec.Domain/Inventory/InventoryCodes.cs` |
| 修改 | `GTec.Infrastructure/Persistence/ApplicationDbContext.cs` |
| 新增 | `GTec.Infrastructure/Persistence/Configurations/InventoryCoreConfigurations.cs` |
| 新增 | `GTec.Infrastructure/Services/Inventory/InventoryFoundationService.cs` |
| 新增 | `GTec.Infrastructure/Sql/20261001_170000_636_InventoryOpeningBalanceCore.sql` |
| 新增 | `GTec.Infrastructure/Sql/20261001_171000_636_InventoryOpeningBalanceCore_Verify.sql` |
| 新增 | `GTec.Procurix.Web/Areas/Inventory/Controllers/FoundationController.cs` |
| 新增 | `GTec.Procurix.Web/Areas/Inventory/Models/InventoryFoundationViewModel.cs` |
| 新增 | `GTec.Procurix.Web/Areas/Inventory/Views/Foundation/Create.cshtml` |
| 新增 | `GTec.Procurix.Web/Areas/Inventory/Views/Foundation/_FoundationPageSidebar.cshtml` |
| 新增 | `GTec.Procurix.Web/Areas/Inventory/Views/_ViewImports.cshtml` |
| 修改 | `GTec.Procurix.Web/Program.cs` |
| 修改 | `GTec.Procurix.Web/Views/Shared/_Sidebar.cshtml` |
| 修改 | `VERSION` |

本清單共 27 個檔案。ChangedFiles 使用相同根目錄結構，包含根目錄 VERSION；無檔案刪除。
