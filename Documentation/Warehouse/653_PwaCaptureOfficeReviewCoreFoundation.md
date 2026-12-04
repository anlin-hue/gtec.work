# 653 — PWA Capture / Office Review Core Foundation

## Baseline 與版本

唯一 Baseline 為最新 652 完整包 `652Test.Procurix_DocumentCenterModuleDashboardsAndScopedSearch_From651_20261004 (2).zip`；開始前逐檔比對，工作 Repository 3746 檔與此包一致。SHA256：`4db226768dcc39f7ef02cc760c12fd61ff408b8bb7d41c8c9284455e12083f3d`。
本版 VERSION = 653。VERSION 檔案僅含單行 `653`，供既有同步腳本比對；發行名稱、來源版本與功能說明保留在本文件。修正先前交付包 VERSION 多行內容造成版本判斷失敗的格式問題。保留既有 652 文件總覽、Scoped Search、Tag spacing 與 Razor 分頁修正。ChangedFiles 是相對此 652 的完整差異。

## SQL CHECK 比對修正

原 653 以原始 SQL 文字比對 sys.check_constraints.definition，未處理 SQL Server 對 IN／BETWEEN 的改寫，可能誤擋首次建立與重跑。23 個 CHECK 改由同一 SQL Server 在空白暫存表解析預期定義，再以 binary、完整長度比對 catalog 定義；保留啟用、trusted、非 replication 檢查。正式 CHECK 不刪除、不停用、不覆寫，真正不同仍停止。Schema 與 Production（含 Migration 嵌入來源）同步修正。未實際執行 SQL 或驗證資料庫結果。

## 1. 修改檔案清單

完整清單見本文件末尾及 `653_ChangedFiles.txt`。沒有刪除 Baseline 檔案。

## 2. 新增 DB Tables / Columns / Index / FK

新增五張 `inv` 表；不修改既有 Warehouse、Location、OpeningBalance、InventoryTransaction、Ledger／Balance 表的欄位或正式資料。
物料沿用 `prd.ProductSku`；單位沿用 `cmn.Unit`；Bin 是 `inv.WarehouseLocation.LocationType = Bin`，不另外建立 Bin 主檔。使用者沿用 AspNetUsers 的 string Id。
SessionCode 採 `CAP-yyyyMMdd-GUID`，以唯一索引保護，無需另一套流水號資料表。

### inv.InventoryCaptureSession

| 欄位 | SQL 型別 | Nullable |
| --- | --- | --- |
| Id | int IDENTITY / PK | 否 |
| SessionCode | nvarchar(80) | 否 |
| Name | nvarchar(200) | 否 |
| IsNameManuallyEdited | bit | 否 |
| StatusCode | nvarchar(20) | 否 |
| SourceType | nvarchar(30) | 否 |
| PrimaryLocationSourceType | nvarchar(20) | 否 |
| PrimaryWarehouseLocationId | int | 是 |
| PrimaryLocationCardId | int | 是 |
| PrimaryLocationNote | nvarchar(1000) | 是 |
| ResponsibleUserId | nvarchar(450) | 是 |
| LegacyOpeningBatchId | int | 是 |
| NextCaptureOrder | int | 否 |
| CreatedBy | nvarchar(450) | 是 |
| CreatedAt | datetime2 | 否 |
| UpdatedBy | nvarchar(450) | 是 |
| UpdatedAt | datetime2 | 是 |
| CompletedBy | nvarchar(450) | 是 |
| ArchivedBy | nvarchar(450) | 是 |
| ReopenedBy | nvarchar(450) | 是 |
| CompletedAt | datetime2 | 是 |
| ArchivedAt | datetime2 | 是 |
| ReopenedAt | datetime2 | 是 |
| ReopenReason | nvarchar(1000) | 是 |
| IsDeleted | bit | 否 |
| DeletedAt | datetime2 | 是 |
| DeletedBy | nvarchar(450) | 是 |
| RowVersion | rowversion | 否 |

索引：

- `IX_InventoryCaptureSession_SessionCode_0`：SessionCode；Unique。
- `IX_InventoryCaptureSession_StatusCode_UpdatedAt_1`：StatusCode,UpdatedAt。
- `IX_InventoryCaptureSession_ResponsibleUserId_StatusCode_2`：ResponsibleUserId,StatusCode。
- `IX_InventoryCaptureSession_CreatedAt_3`：CreatedAt。
- `IX_InventoryCaptureSession_LegacyOpeningBatchId_4`：LegacyOpeningBatchId；Unique；Filter `[LegacyOpeningBatchId] IS NOT NULL`。

FK（全部 NO ACTION，保留既有資料）：

- `PrimaryWarehouseLocationId` → `inv.WarehouseLocation(Id)`。
- `LegacyOpeningBatchId` → `inv.OpeningBalanceBatch(Id)`。
- `ResponsibleUserId` → `dbo.AspNetUsers(Id)`。
- `Id,PrimaryLocationCardId` → `inv.InventoryCaptureLocationCard(SessionId,Id)`。

### inv.InventoryCaptureDraft

| 欄位 | SQL 型別 | Nullable |
| --- | --- | --- |
| Id | int IDENTITY / PK | 否 |
| SessionId | int | 否 |
| StatusCode | nvarchar(20) | 否 |
| PreviousStatusCode | nvarchar(20) | 是 |
| DeletedFromStatusCode | nvarchar(20) | 是 |
| SortOrder | int | 否 |
| OriginalCaptureOrder | int | 否 |
| ResponsibleUserId | nvarchar(450) | 是 |
| ItemId | int | 是 |
| WarehouseId | int | 是 |
| WarehouseLocationId | int | 是 |
| BinId | int | 是 |
| Quantity | decimal(18,4) | 是 |
| UnitId | int | 是 |
| Specification | nvarchar(1000) | 是 |
| Note | nvarchar(2000) | 是 |
| CapturedBy | nvarchar(450) | 否 |
| CapturedAt | datetime2 | 否 |
| Latitude | decimal(10,7) | 是 |
| Longitude | decimal(10,7) | 是 |
| GpsAccuracy | decimal(12,3) | 是 |
| SourceType | nvarchar(30) | 否 |
| IsExcluded | bit | 否 |
| ExcludedReason | nvarchar(1000) | 是 |
| ExcludedBy | nvarchar(450) | 是 |
| ExcludedAt | datetime2 | 是 |
| IsDeleted | bit | 否 |
| DeletedAt | datetime2 | 是 |
| DeletedBy | nvarchar(450) | 是 |
| ConvertedAt | datetime2 | 是 |
| ConvertedBy | nvarchar(450) | 是 |
| CreatedBy | nvarchar(450) | 是 |
| CreatedAt | datetime2 | 否 |
| UpdatedBy | nvarchar(450) | 是 |
| UpdatedAt | datetime2 | 是 |
| RowVersion | rowversion | 否 |

索引：

- `IX_InventoryCaptureDraft_SessionId_OriginalCaptureOrder_0`：SessionId,OriginalCaptureOrder；Unique。
- `IX_InventoryCaptureDraft_SessionId_StatusCode_SortOrder_1`：SessionId,StatusCode,SortOrder。
- `IX_InventoryCaptureDraft_ResponsibleUserId_StatusCode_2`：ResponsibleUserId,StatusCode。
- `IX_InventoryCaptureDraft_ItemId_3`：ItemId。
- `IX_InventoryCaptureDraft_WarehouseLocationId_4`：WarehouseLocationId。
- `IX_InventoryCaptureDraft_CapturedAt_5`：CapturedAt。
- `IX_InventoryCaptureDraft_StatusCode_ConvertedAt_6`：StatusCode,ConvertedAt。
- Alternate Key：`SessionId,Id`。

FK（全部 NO ACTION，保留既有資料）：

- `SessionId` → `inv.InventoryCaptureSession(Id)`。
- `ResponsibleUserId` → `dbo.AspNetUsers(Id)`。
- `ItemId` → `prd.ProductSku(Id)`。
- `WarehouseId` → `inv.Warehouse(Id)`。
- `WarehouseId,WarehouseLocationId` → `inv.WarehouseLocation(WarehouseId,Id)`。
- `WarehouseId,BinId` → `inv.WarehouseLocation(WarehouseId,Id)`。
- `UnitId` → `cmn.Unit(Id)`。

### inv.InventoryCapturePhoto

| 欄位 | SQL 型別 | Nullable |
| --- | --- | --- |
| Id | int IDENTITY / PK | 否 |
| SessionId | int | 是 |
| DraftId | int | 是 |
| FileMasterId | int | 否 |
| PhotoType | nvarchar(30) | 否 |
| OriginalStoragePath | nvarchar(1000) | 否 |
| ProcessedStoragePath | nvarchar(1000) | 是 |
| OriginalFilename | nvarchar(255) | 否 |
| ContentType | nvarchar(100) | 否 |
| FileSize | bigint | 否 |
| FileHash | nvarchar(64) | 是 |
| ClientUploadId | nvarchar(64) | 是 |
| CapturedAt | datetime2 | 是 |
| Latitude | decimal(10,7) | 是 |
| Longitude | decimal(10,7) | 是 |
| GpsAccuracy | decimal(12,3) | 是 |
| ExifJson | nvarchar(max) | 是 |
| SortOrder | int | 否 |
| IsPrimary | bit | 否 |
| CreatedBy | nvarchar(450) | 否 |
| CreatedAt | datetime2 | 否 |

索引：

- `IX_InventoryCapturePhoto_SessionId_SortOrder_0`：SessionId,SortOrder。
- `IX_InventoryCapturePhoto_DraftId_PhotoType_1`：DraftId,PhotoType。
- `IX_InventoryCapturePhoto_FileHash_2`：FileHash；Filter `[FileHash] IS NOT NULL`。
- `IX_InventoryCapturePhoto_ClientUploadId_3`：ClientUploadId；Unique；Filter `[ClientUploadId] IS NOT NULL`。
- `IX_InventoryCapturePhoto_DraftId_4`：DraftId；Unique；Filter `[IsPrimary] = 1 AND [DraftId] IS NOT NULL`。
- `IX_InventoryCapturePhoto_SessionId_5`：SessionId；Unique；Filter `[IsPrimary] = 1 AND [DraftId] IS NULL AND [SessionId] IS NOT NULL`。

FK（全部 NO ACTION，保留既有資料）：

- `SessionId` → `inv.InventoryCaptureSession(Id)`。
- `DraftId` → `inv.InventoryCaptureDraft(Id)`。
- `SessionId,DraftId` → `inv.InventoryCaptureDraft(SessionId,Id)`。
- `FileMasterId` → `doc.FileMaster(Id)`。

### inv.InventoryCaptureLocationCard

| 欄位 | SQL 型別 | Nullable |
| --- | --- | --- |
| Id | int IDENTITY / PK | 否 |
| SessionId | int | 否 |
| PhotoId | int | 否 |
| Note | nvarchar(1000) | 是 |
| StartSequence | int | 否 |
| SegmentOrder | int | 否 |
| SuggestedWarehouseLocationId | int | 是 |
| ConfirmedWarehouseLocationId | int | 是 |
| CreatedBy | nvarchar(450) | 是 |
| CreatedAt | datetime2 | 否 |
| UpdatedBy | nvarchar(450) | 是 |
| UpdatedAt | datetime2 | 是 |
| RowVersion | rowversion | 否 |

索引：

- `IX_InventoryCaptureLocationCard_SessionId_SegmentOrder_0`：SessionId,SegmentOrder；Unique。
- `IX_InventoryCaptureLocationCard_PhotoId_1`：PhotoId；Unique。
- `IX_InventoryCaptureLocationCard_SessionId_StartSequence_2`：SessionId,StartSequence。
- Alternate Key：`SessionId,Id`。

FK（全部 NO ACTION，保留既有資料）：

- `SessionId` → `inv.InventoryCaptureSession(Id)`。
- `PhotoId` → `inv.InventoryCapturePhoto(Id)`。
- `SuggestedWarehouseLocationId` → `inv.WarehouseLocation(Id)`。
- `ConfirmedWarehouseLocationId` → `inv.WarehouseLocation(Id)`。

### inv.CaptureDraftFormalReceiveLink

| 欄位 | SQL 型別 | Nullable |
| --- | --- | --- |
| Id | int IDENTITY / PK | 否 |
| DraftId | int | 否 |
| OpeningBalanceItemId | int | 否 |
| InventoryTransactionId | int | 是 |
| SourceType | nvarchar(30) | 否 |
| Quantity | decimal(18,4) | 否 |
| OperationId | nvarchar(64) | 否 |
| CreatedBy | nvarchar(450) | 否 |
| CreatedAt | datetime2 | 否 |

索引：

- `IX_CaptureDraftFormalReceiveLink_DraftId_OpeningBalanceItemId_0`：DraftId,OpeningBalanceItemId；Unique。
- `IX_CaptureDraftFormalReceiveLink_OpeningBalanceItemId_1`：OpeningBalanceItemId；Unique。
- `IX_CaptureDraftFormalReceiveLink_InventoryTransactionId_2`：InventoryTransactionId；Unique；Filter `[InventoryTransactionId] IS NOT NULL`。
- `IX_CaptureDraftFormalReceiveLink_OperationId_3`：OperationId。

FK（全部 NO ACTION，保留既有資料）：

- `DraftId` → `inv.InventoryCaptureDraft(Id)`。
- `OpeningBalanceItemId` → `inv.OpeningBalanceItem(Id)`。
- `InventoryTransactionId` → `inv.InventoryTransaction(Id)`。

Photo 的 SessionId、DraftId 都是 nullable，CHECK 要求至少一種歸屬；Core 上傳會填入實際 SessionId，若為 Draft 照片也填入 DraftId。單欄 Draft FK 與 Session/Draft 複合 FK 同時保護「僅 Draft 歸屬」及「兩者都有值時需同 Session」。
Location Card Photo 必須是同 Session 的 LocationCard 類型且不屬於 Draft，由 Core Service 驗證。主要位置卡以 Session Id / Card Id 複合 FK 保護。原始照片沿用 FileMaster 和 IFileStorageAppService，ProcessedStoragePath 只預留欄位；未新增壓縮／AI 處理流程。
FormalReceiveLink 是 Draft → 多筆既有 OpeningBalanceItem 的關聯，InventoryTransactionId 可選；既有同一入庫明細的多種庫存狀態 Transaction 仍可由 OpeningBalanceItemId 追溯，不建立另一套 Receipt / Ledger。
RowVersion：Session、Draft、LocationCard。照片為不可覆寫的上傳紀錄；正式 Link 本版不提供寫入轉換流程。

## 3. Migration

`20261005010000_PwaCaptureOfficeReviewCoreFoundation653`。
沿用 646／650 的 embedded scoped SQL Pattern，Up 執行同一份 Production SQL（單一交易）；Down 明確拒絕自動刪除採集資料。
附 frozen Designer target model 與本版 scoped Snapshot metadata。

652 的歷史 Snapshot 未涵蓋完整執行模型。本版保留 unrelated metadata，只補 Capture 及其 FK 所需 principal metadata；歷史缺漏的外部主檔在這段 Snapshot 中排除 DDL diff。本版沒有重建整庫 Snapshot，也沒有解決既有 EF pending-model 差異。正式區請使用本版 scoped Production T-SQL；不要以此 Snapshot 自動推導全資料庫 Migration，亦不要重播全部歷史 Migration。後續如需 EF tooling 管理整庫，需另行允許編譯並整理完整模型 Snapshot。這是既有架構限制，未宣稱 EF database update 已驗證可直接執行。

## 4. 正式區 T-SQL

- `GTec.Infrastructure/Sql/653_CaptureCore_Production.sql`：正式執行入口，Schema + Codes + Permissions 在單一交易執行。
- `GTec.Infrastructure/Sql/653_CaptureCore_Schema.sql`：獨立 Schema 部分。
- `GTec.Infrastructure/Sql/653_CaptureCore_Seed.sql`：獨立 Code / Permission Seed。

使用 Production 入口即可，不需要再執行兩個分段檔。分段檔供分階段管理需求；若採分段方式，先 Schema 再 Seed。SQL Server 2019+；SQL 擁有自己的交易，不可包在另一個交易內。Script 只新增缺少的物件／Seed，檢查 652 主檔存在、欄位型別、nullable、nvarchar 長度、Index columns／Unique／Filter、FK columns／可信任與啟用狀態，以及 CHECK 定義。遇到不相容同名物件立即 THROW 並回滾，不接受半套同名 Schema。
没有執行任何 SQL；正式區仍需由使用者安排備份、停止寫入及執行升級。Script 不刪正式資料、不重建 Transaction、不自動寫入 EF History，也不更改既有角色權限矩陣。
CodeList 新增 5 組：INV_CAPTURE_SESSION_STATUS、INV_CAPTURE_DRAFT_STATUS、INV_CAPTURE_SOURCE、INV_CAPTURE_LOCATION_SOURCE、INV_CAPTURE_PHOTO_TYPE；CodeListTranslation 補 zh-TW / en-US 缺少項目。

## 5. Permission Codes

沿用既有 Inventory.* namespace 與 DB-backed PermissionAuthorizationHandler；沒有建立第二套授權系統。

- `Inventory.Capture.Use`
- `Inventory.Capture.ManageAll`
- `Inventory.Capture.DirectReceive`
- `Inventory.Capture.AiSingle`
- `Inventory.Capture.AiBatch`
- `Inventory.Capture.AiLog`
- `Inventory.Capture.Review`
- `Inventory.Capture.Convert`
- `Inventory.Capture.Restore`
- `Inventory.Capture.Admin`

Seed 不自動授權普通角色；須在既有角色矩陣配置。SYSTEM_ADMINISTRATOR 沿用既有最高權限判斷；Capture.Admin 只在 Capture Core 範圍覆蓋其餘 Capture 權限。
Use 可在共同採集資料池讀取、建立及修改允許編輯的資料，不以 CreatedBy 限定，也不新增硬鎖。Review 用於確認／撤回及進入 Reviewing／完成；Restore 用於恢復草稿／重新開啟；重新開啟還需 Review。ManageAll 用於封存。DirectReceive / Convert 驗證各自權限，AI 狀態要求 AiSingle 或 AiBatch；AiLog 等顯示／操作留後续。
Core 的 userId 必須與目前登入 principal 一致；不能由前端傳入任意帳號或權限旗標。後續背景執行應建立可信任的 Access Adapter，不直接重用沒有 HttpContext 的 Web Adapter。

## 6. State Machine 摘要

Session：Collecting → PendingReview → Reviewing → Completed → Archived。
Completed → Reviewing 需 Review + Restore 及非空 ReopenReason；Archived 沒有恢復路徑。
Completed / Archived 拒絕一般修改與新增 Draft / Photo / LocationCard。既有已提交照片的同識別碼重試可回傳原 receipt，不改寫資料。

Draft：Draft → AiProcessing → AiCompleted → PendingReview → Reviewed。
無 AI 路徑：Draft → PendingReview。AI 狀態基礎不會呼叫 Provider。
Draft / PendingReview / Reviewed → Excluded，必填原因；Reviewed 排除仍需 Review。
尚未 Converted 的資料可 Soft Delete，需操作原因；Reviewed 刪除需 Review。Excluded 也可 Soft Delete，保留 prior status metadata。
Excluded / Deleted 恢復需 Restore + 原因；原 Draft 回 Draft，其餘回 PendingReview，原 Reviewed 不直接恢復 Reviewed。
Reviewed → PendingReview 需 Review + 原因，寫 ReviewRevoked Audit。
Converted 永遠唯讀，不可刪除、排除、恢復、回退。集中式狀態圖已定義 Reviewed → Converted，但公用 ChangeDraft 不允許設定 Converted；未來 Conversion 須在同交易建立正式入庫／Link 與 status，本版沒有假轉換。

Completion Result 支援 Error / Warning / Info；檢查未處理、PendingReview、Reviewed 未轉入庫、Excluded 缺原因、旗標不一致、Converted metadata／Link／qty／source／正式物料儲位及 Transaction 參照不一致。空 Session 回 Warning。後續可擴充 AI / Conversion failure 檢查。
Draft Validation 分為 Basic、Review、DirectReceive、FormalReceive；Completion 為另一方法。Basic 可只有照片；Review 要有證據（照片／物料／說明），未填齐入庫資料回 Warning；正式入庫要 SKU、正數、單位、倉庫／儲位、Bin 關聯、狀態、重複保護與 Permission。現有正式庫存數量使用 SKU base unit，不默默換算其他單位。

## 7. Opening Batch 解耦

保留 `/Pwa/OpeningCapture` 入口和既有拍照／IndexedDB 佇列。只加入最小「建立採集作業」入口及既有採集殼的 Session 適配，不開發完整 PWA Wizard、連拍新 UI 或 Office Workbench。
`Capture?sessionId=...`、`Context?sessionId=...`、Upload(sessionId) 使用共用 Capture Core，無需 Opening Batch／Warehouse／Location。ItemPhoto 上傳在同交易建立照片-only Draft 及 Photo / FileMaster 關聯。
新照片可透過 `/Pwa/OpeningCapture/Image?photoId=...` 讀取，重新檢查 Capture 權限。
無網路時仍沿用已準備的 Session 及本機佇列；建立全新 Session 本版仍需在線上。未新增離線 Session 建立同步協定，此項不屬於本版 Core 範圍。

## 8. Backward Compatibility / Concurrency / Audit

舊 `Capture?batchId=...` / Context(batchId) / Upload(batchId, warehouseId) 仍由 Inventory.Foundation.Manage 及原 IOpeningImageImportService 處理；OpeningBalanceImage、候選、Office 圖片管理與 637～648 的正式入庫、沖銷、Ledger / Balance Service 未被修改。
新 Session 使用 `sessionId` 欄位及 `owner:session:Id` metadata key；舊 batchId / metadata key 及 IndexedDB DB/version 保留。Foreground／Background Sync 都辨識兩種 scope，不把舊未上傳照片轉成新資料。
Service Worker 僅更新採集殼與腳本版本；仍只 cache 無資料的 offline shell，不 cache identity、CSRF token 或原圖。沒有清除 IndexedDB。
Session.LegacyOpeningBatchId 是 optional compatibility link，並不構成新採集前置條件。沒有批次轉 Session 自動 migration / 重新解釋舊照片的 backfill；舊資料和路徑完整保留。

所有 Core 變更使用短生命週期 DB transaction；Session / Draft / Card RowVersion mismatch 回 CaptureConcurrencyException，不 Silent Overwrite。每次子資料變更同步 touch Session，讓 completion / reopen 與子資料變更共享 CAS guard；上傳配置 OriginalCaptureOrder 由 Session counter + unique index 保護。這是 optimistic concurrency，不設永久使用者鎖。Storage 上傳沿用現有交易與失敗補償 pattern；失敗時不提交 Draft／Photo／Audit。
上傳 ClientUploadId unique，重試需核對同 Session、帳號、hash、photo type 與指定 Draft。已確認相同上傳回原 receipt，沒有重設狀態。未成功回覆時本機 binary 保留。
Audit 沿用 IAuditLogService.AddPendingAsync，與業務交易一起提交；Actor / UTC timestamp / EntityType / Id / ActionCode / BeforeJson / AfterJson / Reason / OperationId 保留。完整 reason 存入 DataJson，不受舊 Remark 500 字元限制。Split / Merge / AI / Conversion / Failure / Retry Action Code 只預留，不提供假操作。

## 9–10. ZIP

- `653Test.Procurix_PwaCaptureOfficeReviewCoreFoundation_From652_20261005.zip`
- `653Test.Procurix_PwaCaptureOfficeReviewCoreFoundation_ChangedFiles_From652_20261005.zip`

ZIP Root 保留 VERSION、GTec.* 與其他實際異動的 Repository 相對路徑，沒有 flatten、沒有 Patch 套用工具。

## 11. 留給 654～658

完整 PWA Step Wizard / 連拍新介面 / Location & Bin & Barcode Scanner、新離線 Session 協定、壓縮衍生圖新流程、AI Execution / Recognition / Grouping / Item Matching / Loading / Cost / Log UI、Office Workbench / KPI / Saved Filter / Drawer、手寫表格 / PDF AI、正式入庫 Preview / Conversion Workflow、Print / PDF / Excel Export，均未實作。
沒有開發出庫、盤點、調撥、採購收貨、全倉儲 Dashboard。沒有開始 654。

## Localization / 未執行驗證

新增 95 個 InventoryResource keys，default／zh-TW／en-US 齊備，涵蓋 Status / Source / PhotoType / PrimaryLocation / Permission / Validation / 新增最小 PWA 入口；Service 只回 code，不寫死中文 UI 訊息。
僅完成相關原始碼／metadata 檢查、XML resource 重複 key 檢查、JavaScript 語法解析與 ZIP/差異封裝檢查。
**未執行 Build、C#／Razor 編譯、單元或整合測試、PWA／瀏覽器操作、SQL、EF Migration、Storage／AI API、部署。**
因此不宣稱編譯、DB 重跑安全性、權限矩陣、離線佇列、Concurrency 或實際入庫行為已經由執行驗證通過。

## 完整修改檔案清單

- `Documentation/Warehouse/653_ChangedFiles.txt`（新增）
- `Documentation/Warehouse/653_PwaCaptureOfficeReviewCoreFoundation.md`（新增）
- `Documentation/Warehouse/653_UnexecutedVerification.md`（新增）
- `GTec.Application/Inventory/Capture/CaptureContracts.cs`（新增）
- `GTec.Domain/Entities/CaptureDraftFormalReceiveLink.cs`（新增）
- `GTec.Domain/Entities/InventoryCaptureDraft.cs`（新增）
- `GTec.Domain/Entities/InventoryCaptureLocationCard.cs`（新增）
- `GTec.Domain/Entities/InventoryCapturePhoto.cs`（新增）
- `GTec.Domain/Entities/InventoryCaptureSession.cs`（新增）
- `GTec.Domain/Inventory/CaptureCodes.cs`（新增）
- `GTec.Infrastructure/GTec.Infrastructure.csproj`（修改）
- `GTec.Infrastructure/Migrations/20261005010000_PwaCaptureOfficeReviewCoreFoundation653.Designer.cs`（新增）
- `GTec.Infrastructure/Migrations/20261005010000_PwaCaptureOfficeReviewCoreFoundation653.cs`（新增）
- `GTec.Infrastructure/Migrations/ApplicationDbContextModelSnapshot.cs`（修改）
- `GTec.Infrastructure/Persistence/ApplicationDbContext.cs`（修改）
- `GTec.Infrastructure/Persistence/Configurations/InventoryCaptureConfigurations.cs`（新增）
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureAuditService.cs`（新增）
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureDraftService.cs`（新增）
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureLocationCardService.cs`（新增）
- `GTec.Infrastructure/Services/Inventory/Capture/CapturePhotoService.cs`（新增）
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureServiceSupport.cs`（新增）
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureSessionService.cs`（新增）
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureStateService.cs`（新增）
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureValidationService.cs`（新增）
- `GTec.Infrastructure/Sql/653_CaptureCore_Production.sql`（新增）
- `GTec.Infrastructure/Sql/653_CaptureCore_Schema.sql`（新增）
- `GTec.Infrastructure/Sql/653_CaptureCore_Seed.sql`（新增）
- `GTec.Procurix.Web/Areas/Pwa/Controllers/OpeningCaptureController.cs`（修改）
- `GTec.Procurix.Web/Areas/Pwa/Services/CaptureAccessService.cs`（新增）
- `GTec.Procurix.Web/Areas/Pwa/Views/OpeningCapture/Capture.cshtml`（修改）
- `GTec.Procurix.Web/Areas/Pwa/Views/OpeningCapture/Index.cshtml`（修改）
- `GTec.Procurix.Web/Areas/Pwa/Views/Shared/_PwaSidebar.cshtml`（修改）
- `GTec.Procurix.Web/Program.cs`（修改）
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.en-US.resx`（修改）
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.resx`（修改）
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.zh-TW.resx`（修改）
- `GTec.Procurix.Web/wwwroot/pwa/js/opening-photo-capture-sync.js`（修改）
- `GTec.Procurix.Web/wwwroot/pwa/js/opening-photo-capture.js`（修改）
- `GTec.Procurix.Web/wwwroot/pwa/opening-capture/offline.html`（修改）
- `GTec.Procurix.Web/wwwroot/service-worker.js`（修改）
- `VERSION`（修改）
