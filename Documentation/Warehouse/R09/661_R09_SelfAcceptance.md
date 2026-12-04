# 661 R09｜Excel Collection Session Delete

VERSION：661；Revision：R09；日期：2026/11/03；Baseline：已完成的 661 R08。

## Root Cause / Design Summary

R08 尚無完整撤銷 Excel Collection 的入口與後端刪除操作。R09 新增單筆 Session Delete，資格由正式入庫關聯決定，與 Collecting / PendingReview / Reviewing / Completed / Archived 等狀態無關；有 Draft 仍可刪除。

原工作樹已遺失，經使用者同意後，以先前交付的 R08 Full 恢復。本機副本截斷，因此取回同一份已交付 R08；SHA-256 `09854331129dc1dd1666ea15edfd956353c9bceb2a47316e9edf5f7b94d4cd86`。未回退其他版本，未重建 SQL / Browser 環境。

新建專用 IExcelCollectionDeleteService / ExcelCollectionDeleteService，集中資格、快照版本、完整刪除與清理；原 Parser、Validation 與 Collection 寫入段逐位元保持一致。既有 Collection 讀取補上最小必要多檔支援：Details 以第一筆來源檔呈現，清單匯入 Id 去重，避免同批多檔 SingleOrDefault 失敗／重複列。Delete Preview 仍列出整個 Session 的全部檔名與實際筆數。

## Permission

新增 `Inventory.ExcelCollection.Delete`，ModuleCode=`INVENTORY`，名稱「Excel 資料收集－刪除 Session」。僅預設授予 `SYSTEM_ADMINISTRATOR`，不預設授予其他角色；沿用既有 Permission policy provider / DB 即時角色授權。

**部署前手動執行 `GTec.Infrastructure/Sql/661_02_ExcelCollection_DeletePermission.sql`。** 已查本版基準僅有 661_01，依實際序號接續 661_02；只寫既有 auth.Permission / auth.RolePermission，不建立資料表、不使用 Migration。腳本可重跑，保留管理員既有指派。

Controller 的 List / Details 用 AuthorizationService + 後端 Preview 決定入口。DeletePreview、DeleteSession、RetryDeleteCleanup 均有獨立 Policy；兩個 POST 都有 AntiForgery。原 Controller 的 Foundation.Manage 基礎權限仍保留。

## Delete Flow / UI

1. List 既有三點 Menu 加「刪除」；Details 在既有 data-gtec-page-tools 加「刪除 Session」。無權限或目前不可刪除時不輸出入口。
2. 開啟 Modal 時 GET DeletePreview，取回最新 CanDelete / Reason / SessionId / DraftCount / ImportBatchCount / ImportFileCount / OriginalFilenames / ReferencedFileCount / Version。Version 是完整暫存資料快照與引用狀態的 SHA-256；不在 Razor 計算業務資格。
3. Modal 直接沿用 OpeningBalances/Details.cshtml 的 opening-delete-batch-modal Pattern：KTUI Header / Body / Footer / Close / destructive button / static backdrop / KTModal lifecycle。顯示規定警告、實際數量、所有原始檔名；有外部引用時說明保留檔案。無 confirm()、無新 Dialog Framework。
4. Delete POST 重新讀取並驗證整個快照；已進入正式流程時回 409 與規定原文，資料有變更則回重新整理提示。Modal 保留並停用確認鍵。
5. 成功以既有 TempData ExcelCollectionToast 顯示「Session 已刪除。」；List 回清單並刷新，Details 回 List。成功回應沒有 TraceId。技術錯誤關閉 Modal，沿用 TechnicalError / gtecShowToast 與 TraceId；不回傳例外內容、SQL、Storage 路徑或堆疊。

## Delete relation / FK Review

| 關聯 | 處理 |
| --- | --- |
| CaptureImportBatch.SessionId → Session | 收集所有批次，不限該路由批次 |
| CaptureImportFile.BatchId → Batch | 收集所有檔案，無單檔保留 |
| Draft.SessionId → Session | 包含既有軟刪除 Draft，全部 Hard Delete |
| CaptureDraftFormalReceiveLink.DraftId → Draft | 任何 Link 都禁止；Link 同時連正式 OpeningBalanceItem / InventoryTransaction，包含已沖銷仍不得刪除 |
| Session.LegacyOpeningBatchId → OpeningBalanceBatch | 有值／對應正式批次即禁止 |
| CaptureFormalReceiveService 明確寫入 `Remarks=Capture {SessionCode}` | 同樣禁止，不以 Status 推測 |
| InventoryBalance | 沒有 Session 直接 FK；正式 Receive 由上述 Link／Item／Transaction 鏈建立，阻擋來源鏈即保護餘額；絕不刪除 Balance 或 Transaction |
| Draft.ConvertedAt | 明確轉正式紀錄補充防線，不依 StatusCode 猜測 |
| ImportPage / ImportRow / Photo / LocationCard / AiExecution / GroupingOperation / GroupingMember / DraftRelation / OfficeSnapshot | 收集實際 Session / Draft / Import 相關暫存子資料，依 FK 順序刪除，先解除 nullable cycles |
| Session PrimaryLocationCard / ActiveLocationCard | 在同一 transaction 內清除，並同步重設 PrimaryLocationSourceType / Location 欄位，遵守既有 CHECK |
| log.StatusLog CAPTURE_SESSION / CAPTURE_DRAFT | 刪除本次 Session 與 Draft 的 Workflow History；中央 Audit 保留 |
| FileMaster inbound FK | 只查實際 sys.foreign_keys / sys.foreign_key_columns，包含複合 FK；排除本次要刪除的暫存引用，其他引用則保留檔案與 FileMaster |
| FileMaster 相同 Bucket/ObjectName、其他 Photo 明確 StoragePath | 保護實際明確共用路徑，不刪除仍使用的實體檔案 |
| 未知／跨 Session 暫存 FK | Fail closed，中止刪除，不部分刪除、也不擴散刪到其他 Session |

FK 查詢只針對上述 Capture aggregate 與 FileMaster 的 inbound 關聯，不掃描整個專案或猜測所有可能引用。FK 目錄識別字經方括號 quoting，刪除表名限定固定清單，SQL Id 只來自整數 DB 值；HTTP id 以參數傳入。

刪除交易使用 Serializable + UPDLOCK / HOLDLOCK，從最新快照檢查一路持有 Session / Draft / 引用範圍鎖至 Commit。既有 CaptureFormalReceiveService 亦先鎖同一 Session，互斥轉正式。Preview 交易只維持單次讀取期間，沒有因瀏覽而持續鎖定。

## Storage Compensation Flow

沿用 IFileStorageAppService；在既有 ICloudStorageService 增加 CopyAsync，Local 與 Google Cloud provider 各自實作。Delete service 不直接操作 Cloud Storage。

1. 建立 `_pending-delete/excel-collection/{GUID}` ticket，記錄來源 Bucket / ObjectName 與檔案 Id。
2. 原始檔先複製到可恢復區，以 SHA-256 核對來源與副本，確認一致才移除有效路徑。
3. 任何 staging 或 DB 操作失敗：Rollback；以 CancellationToken.None 逆序復原已處理檔案，核對還原 checksum，再清除副本。未通過備份核對的半成品不得覆蓋原檔。補償本身故障時保留 ticket / ErrorLog，回技術錯誤，不假稱復原完成。
4. DB 內依序刪除子資料、Draft、ImportFile、ImportBatch、Session、沒有外部引用的 FileMaster；Audit 成功紀錄與 Pending tickets 在同一 Transaction 提交。
5. Commit 成功即視為 Session Delete 成功。之後永久清除 quarantine；失敗保留 quarantine bytes 與中央 Audit Pending 資訊、寫 ErrorLog，仍回 Session 刪除成功，不重建 Session 或 FileMaster。
6. 正常 FileStorage Read / Download / Delete / List 排除暫存刪除路徑。新匯入仍以正常 GUID 路徑存檔；沒有恢復舊 hash 去重紀錄，故可重新匯入同份 Excel。
7. 若 Commit 回應遺失，先確認同一交易的 Audit 是否已持久化；已提交則不復原有效路徑。若 DB 不可達而無法確認，保留 quarantine 與診斷資訊，回技術錯誤，避免盲目復原造成已刪資料重新出現。這是故障保護，沒有引入跨 Storage framework。

## Audit / 待清理重試

中央 Audit Action=`Inventory.ExcelCollection.SessionDeleted`，包含 SessionId、刪除前 Status、Draft/Batch/FileCount、OriginalFilenames、FileMasterIds、DeletedFileMasterCount、DeletedStorageFileCount（有效來源路徑已移除數）、ReferencedFileCount、Result=Succeeded、CleanupState=Pending 與 Tickets。刪除人／時間使用既有 ActorUserId / OccurredAt。

Cleanup 另記 `Inventory.ExcelCollection.StorageCleanup`，Target 指向原刪除 Audit Id；內容包含 SessionDeleteResult=Succeeded、CleanupState=Succeeded/Pending、FinalizedFileCount（已確認清除數，允許不存在時冪等成功）、Pending tickets 與 TraceId。歷史刪除紀錄不改寫，依原 Audit 與後續 Cleanup 紀錄追蹤。

管理員可在已登入且具 Delete 權限的同源頁面，用現有 AntiForgery token POST `/Inventory/OpeningExcelImport/RetryDeleteCleanup`，欄位 `auditId` 為 SessionDeleted Audit Id。回應 `cleanupSucceeded` 表示是否全部清完。只處理原 Audit 保存的 quarantine tickets；不接受任意使用者 Storage Path，不建立 DB 資料。重試技術錯誤沿用標準 TechnicalError。

## Build / Verification

Web / Razor Build succeeded，0 Errors、81 Warnings；既有 nullable / obsolete API / 重複 Resource / 套件安全公告等未擴張修復。完整 Build 含 Infrastructure 層，警告數不可直接與 R08 增量 Build 比較。新服務沒有新增 EF1002 插值 SQL 警告。

完成 20 項 Static Gates 與逐檔 Diff Review。8 項 Storage 執行檢查全部通過：verified staging、Rollback byte-for-byte restore、部分 copy failure、source delete failure、cleanup failure、idempotent cleanup retry、禁止正常讀 quarantine，以及實際 Local provider copy。測試碼與執行資料只在 scratch，未混入交付包。JS node --check 通過。

**本輪未執行 SQL Server／Browser／Excel E2E，也未對任何使用者 DB 執行權限 Script。** DB 關聯、交易與權限／Audit 的驗收是程式／FK 靜態檢查，不宣稱已完成實際 DB Delete UAT。實際權限矩陣、DB Hard Delete 與 Modal 操作由使用者本機 UAT。

## Changed Files / 交付

17 個正式檔，詳見 ChangedFilesList 與 unified diff。Shared Layout、Sidebar、DataTable 原始結構及原有 JS 保持 R08；沒有下一階段 Excel 功能。完整包與 ChangedFiles 根目錄都包含 VERSION=661，無 SQL Server runtime、測試 DB、SDK、bin/obj、暫存測試碼或資料。ZIP CRC、重複成員、來源 byte 比對與檔案集合均驗收。

## 交付前自我驗收結果

以下 PASS 是指定的實作／靜態審查完成；實際動態範圍另列，避免以 Static 取代 UAT。

| 項目 | 結果 | 證據 |
| --- | --- | --- |
| Delete Permission | PASS | 獨立 Policy、前後端檢查、661_02 僅預設系統管理員 |
| Session List Delete entry | PASS | 既有三點 Menu；後端資格集合控制 |
| Details Page Tab Tools Delete | PASS | 既有 data-gtec-page-tools，未建立新 Pattern |
| KTUI Standard Modal | PASS | 參考既有 opening-delete-batch-modal |
| Delete Preview | PASS | 最新資格／數量／檔名／引用數／快照版本 |
| Delete POST second validation | PASS | 最新快照、正式關聯、版本比對 |
| 正式流程關聯防刪 | PASS | FormalReceiveLink、Legacy Batch、明確 provenance；非 Status whitelist |
| Draft Hard Delete | PASS | 包含所有 Draft，無新增 Soft Delete |
| ImportFile Hard Delete | PASS | 全部 Session files |
| ImportBatch Hard Delete | PASS | 全部 Session batches |
| Session Hard Delete | PASS | root row DELETE |
| Multiple Batch / File 全刪 | PASS | 以 SessionId 收集，不只路由批次／單一檔案 |
| FileMaster external protection | PASS | 實際 inbound FK 與明確路徑；保留所有外部引用檔案 |
| Storage compensation | PASS | checksum、逆序 restore；故障注入＋Local 執行測試 |
| DB Transaction | PASS | Serializable、鎖定至 Commit、Commit acknowledgement 保護 |
| Audit Log | PASS | 同交易 SessionDeleted、後續 Cleanup 分開紀錄 |
| Success Toast / Redirect | PASS | 規定文案、List reload／Details redirect，成功無 TraceId |
| Technical Error + TraceId | PASS | 既有 TechnicalError / ErrorLog；業務 409 保留 Modal |
| Build | PASS | 0 Errors，附完整 Build.log |
| Changed Files Diff Review | PASS | 17 檔；Parser / Validation / R08 Layout 等保留 |
| VERSION / ZIP | PASS | 661；Full 與 ChangedFiles 完整性／根結構驗收 |
| 20 項 Static Gates | PASS | StaticVerification.json |
| 8 項 Storage 執行測試 | PASS | StorageChecks.log |
| SQL Server / Browser / Excel E2E | N/A | 使用者明確不要求重建／完整 E2E；本機 UAT 待執行 |
| 目標 DB 執行 661_02 | N/A | 不連使用者 DB；交付最小 Script 供部署時手動執行 |

無未解決 Build／Static／Storage 檢查 FAIL。R09 完成後停止。
