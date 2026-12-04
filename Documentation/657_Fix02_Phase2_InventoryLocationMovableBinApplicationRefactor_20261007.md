# 657 Fix02 — Inventory Location & Movable Bin Refactor

2026-10-07。Phase 1／Phase 2 僅為工作階段；正式版本始終為 657 Fix02，VERSION=657。未開始原 658 Formal Batch Receive。

## 對齊依據與 DB mismatch

依使用者最後補充，以專案既有 Entity Model 與 EF Configuration 核對結構，MVC ViewModel 核對輸入。最新 `results(20261007-124433)` 的實際資料已讀取；WH-DY 大園固定儲位與 INV_BIN 序列皆存在。資料匯出不是型別／FK metadata，但這不再作為停工條件。SQLFIX2＋Seed 僅保留已完成工作階段的來源參考。

本工作階段沒有新增欄位、Migration、Snapshot、DDL 或 SQL；沒有執行 SQL。沒有可證實的新 DB mismatch，不以缺少型別匯出虛構 Actual 值。

| 接點 | 原 657 Fix01 | 已定案 Model／EF 與本版程式 | 影響 |
|---|---|---|---|
| CurrentBinId／Draft/Import Bin FK | WarehouseLocation | WarehouseBin，nullable int，NoAction | 新查詢／驗證改讀独立箱子 |
| Balance／Transaction／Opening Bin | 沒有獨立 nullable Bin 維度 | 已定案 BinId 分開保存 | 散放與不同箱不合併 |
| Balance unique key | SKU＋Location＋Lot＋Status | Loose／Bin filtered unique index；Bin 非空時納入鍵 | Lot 仍必填 int，不新增其他維度 |
| Capture session fixed location | PrimaryWarehouseLocationId | 同名，指固定 Level | 沒有新增冗餘 CurrentWarehouseLocationId |
| Office DbFunction | 舊箱層級函式 | Query 使用 WarehouseBins predicate | 移除 mapping／呼叫，DB function 本身不更動 |

## 正式模型與編號

固定位置：Warehouse → Zone → Rack → Level。LocationCode 例 `WH-DY-A-R03-L02`，不接 -000 或箱號。
獨立箱子：`WarehouseBin.BinCode` 例 `BIN-0001`；全公司永久唯一，不隨 Warehouse 改變。箱子沒有 WarehouseId；倉庫從 CurrentWarehouseLocationId 指向的 Level 推導。
BinCode 由既有 NumberingSequence 的 INV_BIN／Year=0／BIN／Padding=4 在 Serializable＋UPDLOCK/HOLDLOCK 下取號，永不重用退役箱號。

Location 必填於正式入庫；Bin 可空（散放）。指定箱子時必須是 Active 且目前所在 Level 等於入庫 Level。缺少或停用、退役、現址不符有不同 validation code；mismatch 顯示箱號與目前 Level，不自动搬箱。

## 搬箱、退役與重新啟用

Move 的輸入為 Bin ID、目標 Level（空值表示解除配置）、Expected RowVersion、必填原因及 optional remark。目標必須為啟用 Level／Warehouse，來源不等於目標。單一 Serializable transaction 更新箱現址、所有該箱目前 Balance 位置與 audit fields，寫一筆 append-only Movement 及獨立 Audit。
Move 支援跨倉；BinId、箱號、庫存數量、Lot／Status 不變，歷史 InventoryTransaction 的 Location／Bin 完全不改。

有任何非零 Balance 不允許解除配置或退役，包括各種 InventoryStatus。空箱可 Unassigned；Balance.LocationId 本身不可 NULL，因此解除配置時零數量 Balance 保留最後固定 Level；下一次配置／移動會一起更新全箱所有 Balance。沒有刪 Balance、改歷史交易或調整數量。
Retire 不刪 record；重新啟用沿用原 BinId／BinCode，必填原因並寫 Audit：CurrentWarehouseLocationId 有值 → Active，NULL → Unassigned。Movement history 不因 Retire／Reactivate 修改。

## 搬移後原入庫沖銷限制

沖銷前比較 Original Transaction Location 與 Bin Current Location、非零 Current Balance Location。任一不符即在原入庫沖銷 transaction 中拒絕，整批 rollback，不修改 ledger、Balance 或箱現址。

正式訊息：**此箱已自原入庫儲位移動，無法直接沖銷原入庫交易。請先依正式移庫／庫存調整流程處理。**

本版不重新設計 Reversal Model，不修改歷史交易、不自動搬回箱、不偷改 Balance Location。「搬移後沖銷」另案設計。

## 26 項修改範圍

| # | 範圍 | 最終行為 |
|---:|---|---|
| 1 | Domain entities | 承接已定案 Entity：WarehouseLocation 三種固定層級；WarehouseBin 獨立容器、WarehouseBinMovement 歷史；Balance／Transaction／Opening nullable Bin；不擴充欄位。 |
| 2 | EF mappings | 承接 Phase 1 WarehouseBin FK／NoAction／RowVersion／unique BinCode／nullable Bin Balance filtered index；移除舊 DbFunction mapping，沒有修改 DB function。 |
| 3 | DbContext | 保留 Bin 不可刪除／改碼、Movement 不可修改／刪除及既有 ledger 保護；不使用舊 BinWithinLocation mapping。 |
| 4 | Foundation Service | CreateLocation 到 Level；Opening Create／Edit／Confirm／Prepare／Post 分開 LocationId 與 BinId，使用共享 storage validation。 |
| 5 | WarehouseBin Service | Get／Search／FindByCode／Create／Edit／Move／Retire／Reactivate／History；Search 的 locationId 是 Get bins at Level，退役箱預設不列出。 |
| 6 | MoveBin Service | Serializable transaction＋Expected RowVersion，單次操作更新 Bin、該箱所有目前 Balance、Movement 與 Audit；跨倉由目標 Level 推導。 |
| 7 | Validation Service | 共用 ValidateLevelLocation／ValidateBin／ValidateBinAtLocation／ValidateStorageTarget；錯誤保留 code 與 localized arguments。 |
| 8 | Inventory Balance services | 維度 SKU＋Level＋nullable Bin＋必填 Lot＋Status；Move 修改全箱現況位置，數量不變，不合併散放／不同箱。 |
| 9 | Inventory Transaction services | Opening／Direct Receive 保存交易當時 Level／nullable Bin；搬箱不回寫 ledger；沖銷沿用來源維度。 |
| 10 | Opening Balance | ViewModel／Picker 分成必填 Level、選填 Bin；Item／Details／Trace／Excel Preview 顯示獨立箱號或散放；Trace 現況按來源 Lot＋SKU＋Bin 查詢，能看到移動後現況。 |
| 11 | Capture Session | 沿用實際 Entity 名稱 PrimaryWarehouseLocationId，未另建 CurrentWarehouseLocationId；CurrentBinId 是 WarehouseBin。設定與建立後續草稿會重新驗證。 |
| 12 | Capture Draft | 基本／Review／Receive validation 使用目前 Level 與 Bin 現址相等；不再以 ancestor 判斷。Photo-only NewDraft 既有入口也使用更新後共享驗證。 |
| 13 | PWA Lookup | Location 只回啟用 Level；一般 Bin 清單只回 selected Level 的 Active Bin，來源 WarehouseBins。 |
| 14 | PWA Scan | BinCode 全公司解析，回 Code／Name／CurrentLocation／Status；明確拒絕 Retired／Inactive／location mismatch，不自動搬箱。Location QR 維持 Level。 |
| 15 | PWA Direct Receive | 移除 d.BinId ?? d.WarehouseLocationId，CreateOpeningItemRequest 分別傳 Level 與 BinId，receipt 保存並顯示兩個欄位。 |
| 16 | Office Review | Readiness IQueryable 使用 WarehouseBins.CurrentWarehouseLocationId，比對 Active Bin；清單箱號取 WarehouseBins。 |
| 17 | Bulk Assign | Office Bulk Level 保留原 Bin，若不符由共享 validator 阻擋，要求人工清除／重選；Bulk Bin server-side 檢查選取明細為同一非空 Level。 |
| 18 | Location Segment | Location Card／segment 只接受 Level；Bin 為 apply 時另外的 optional 值。Card Entity 未有 Bin default 欄位，因此不新增 schema。 |
| 19 | Handwritten AI | Structured Result 增 nullable levelCode；Prompt 明確區分四層固定地址與 optional movable bin；ancestor 只比對 Zone/Rack/Level（Rack 同時接受 03／R03），箱號另查 WarehouseBin，Preview 顯示 mismatch。Raw Result 保留，舊 JSON 缺 LevelCode 讀為 null。 |
| 20 | Excel Import | 保留既有 Location mapping key（語意為 Level／LocationCode），另加 optional BinCode；bin alias 改對 BinCode，逐列驗現址，不自動搬箱。圖片 legacy candidate 加空 BinCode 欄位維持原有解析對齊。 |
| 21 | Warehouse Master UI | 固定 location options 明確只允許 InventoryCodes.LocationTypes；Warehouse Master 二層 catalog 增 Bin 管理入口，不增第三層 sidebar。 |
| 22 | Bin Management UI | 既有 KTUI／Metronic form/table/modal；清單、全公司箱號、Name、Location、Status、HasStock；Create/Edit/Move/Retire/Reactivate 與唯讀 History，沒有 Delete。 |
| 23 | Localization | neutral／zh-TW／en-US InventoryResource 新 lifecycle、mismatch、reversal 等 code；CaptureIssue 支援 arguments；服務持久化訊息用 IInventoryStorageMessages。 |
| 24 | Audit | Create/Edit/Move/Retire/Reactivate 用 IAuditLogService.AddPendingAsync 加入同一 transaction；Move／初始配置保存 OperationId，原因全長在 DataJson、Remark 依既有 500 長度截短。 |
| 25 | Legacy compatibility | 歷史 Location 仍能按 ID 查閱；不自動刪除／轉換舊資料；History／Transaction 位置不改；舊 JSON 缺 Level 不 crash；歷史 Migrations／SQL／文件逐項保留原因另表。 |
| 26 | Documentation | 修改前 affected files、修改後逐項保留參照、此主文件、CHANGELOG 與 ChangedFiles manifest。VERSION=657。 |

## 查詢／UI 限度

Bin 管理清單及 History 目前每次最多 200 筆，清單可依箱號／名稱搜尋、包含退役箱。既有其他 lookup 仍保留原本 Take／page 限制。沒有新增大型 dashboard。
新 Bin 管理使用 Inventory.Foundation.Manage，寫入有 anti-forgery；歷史只讀。移動 modal 顯示 From/To 確認及當前庫存一起搬移、歷史交易保留原位置的說明。
Office 更新 Level 時不再默默清除原 Bin；單筆／批次透過共享驗證阻擋不相容組合。PWA 明確選新工作層位時仍沿用原本清除 default Bin 的 UX，這是選擇散放，不會移動箱子。

## Legacy 搜尋与保留

修改前盤點：`657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md`，含 affected services/controllers/views 與逐檔原始行號。
修改後逐項保留說明：`657_Fix02_Phase2_LegacyBinReferences_After_20261007.md`，每項列檔案／行／原因／legacy compatibility／新流程影響。
現行 runtime C#／Razor／JS 已無 WarehouseLocation Bin 判斷、BinWithinLocation／fnCaptureBinWithinLocation 呼叫、Bin ID 作 Location ID 或 Bin ancestor 層匹配。正常 CurrentLocation lookup 与 nullable BinId 字段保留。
Migrations/Snapshot 與歷史 SQL 完全不修改。兩個 Phase 1 SQL 檔隨完整包保留來源，未另產生 SQL，也不需要本次再執行。舊版本文件與 Before 盤點的引用只記錄歷史，不代表新流程仍使用舊模型。

## 靜態驗證與未執行事項

已逐項搜尋建立／查詢 Balance、Transaction、Opening、Capture/Import 的 Location/Bin 接點；原 657 Fix01 的 AI Provider、Translation、Testing Access、Cloud Run secrets 無關邏輯未變。
四個異動 JavaScript 用 syntax-only parser 檢查，未執行 JS 應用程式。resx XML 與 key 重複／語系一致性檢查；Migration/Snapshot 與 baseline bytes 比對保持不變。ZIP 內容與 CRC 及 ChangedFiles relative paths 已檢查。
依明確限制，**沒有 Build、Run、實際測試、部署、SQL 執行**；所以不宣稱編譯／執行測試通過。既有 637/638 fixture 僅修正舊 Bin Location 資料與構造依賴，沒有增加新測試、沒有執行。

## 後續另案

658 Formal Batch Receive Conversion／Source Trace／Session Finalization／Print-PDF 保留原規劃。本版沒有開始它們，也沒有新增 long-running InTransit、搬移後 reversal、新語音／盤點流程或倉庫地址／經緯度等未定案欄位。

## Changed files

以下與原始 657 Fix01 SQLFIX2 baseline 比對，包含為可直接覆蓋 Fix01 而承接的已定案 Phase 1 Entity／Mapping 來源。所有路徑保留 repository relative path。

- `CHANGELOG.md`
- `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md`
- `Documentation/657_Fix02_Phase1_InventoryLocationMovableBinDatabaseRefactor_20261007.md`
- `Documentation/657_Fix02_Phase2_InventoryLocationMovableBinApplicationRefactor_20261007.md`
- `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md`
- `Documentation/657_Fix02_Phase2_LegacyBinReferences_After_20261007.md`
- `GTec.Application/Inventory/Capture/CaptureContracts.cs`
- `GTec.Application/Inventory/Capture/CaptureImportContracts.cs`
- `GTec.Application/Inventory/Capture/CapturePwaContracts.cs`
- `GTec.Application/Inventory/IInventoryFoundationService.cs`
- `GTec.Application/Inventory/IInventoryLocationValidationService.cs`
- `GTec.Application/Inventory/IInventoryOpeningQueryService.cs`
- `GTec.Application/Inventory/IInventoryStorageMessages.cs`
- `GTec.Application/Inventory/IOpeningExcelImportService.cs`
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
- `GTec.Infrastructure/Persistence/Configurations/CaptureOfficeConfigurations.cs`
- `GTec.Infrastructure/Persistence/Configurations/InventoryCaptureConfigurations.cs`
- `GTec.Infrastructure/Persistence/Configurations/InventoryCoreConfigurations.cs`
- `GTec.Infrastructure/Persistence/Configurations/WarehouseBinConfigurations.cs`
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureImportDraftService.cs`
- `GTec.Infrastructure/Services/Inventory/Capture/CapturePwaService.cs`
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureServiceSupport.cs`
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureSessionService.cs`
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureValidationService.cs`
- `GTec.Infrastructure/Services/Inventory/InventoryFoundationService.cs`
- `GTec.Infrastructure/Services/Inventory/InventoryLocationValidationService.cs`
- `GTec.Infrastructure/Services/Inventory/InventoryOpeningQueryService.cs`
- `GTec.Infrastructure/Services/Inventory/InventoryTestOperationService.cs`
- `GTec.Infrastructure/Services/Inventory/OpeningExcelImportService.cs`
- `GTec.Infrastructure/Services/Inventory/WarehouseBinService.cs`
- `GTec.Infrastructure/Sql/657Fix02Phase1_DayuanWarehouseLocations_Seed.sql`
- `GTec.Infrastructure/Sql/657Fix02Phase1_InventoryLocationMovableBin_Production.sql`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/CaptureIntakeController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/CaptureOfficeController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/FoundationController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/OpeningBalancesController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/WarehouseBinsController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Models/OpeningBalanceViewModels.cs`
- `GTec.Procurix.Web/Areas/Inventory/Models/WarehousePreviewModels.cs`
- `GTec.Procurix.Web/Areas/Inventory/Services/CaptureHandwrittenService.cs`
- `GTec.Procurix.Web/Areas/Inventory/Services/CaptureOfficeOperations.cs`
- `GTec.Procurix.Web/Areas/Inventory/Services/CaptureOfficeQuery.cs`
- `GTec.Procurix.Web/Areas/Inventory/Views/Foundation/Create.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/Foundation/Test.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Details.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Item.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Trace.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningExcelImport/Preview.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/WarehouseBins/Index.cshtml`
- `GTec.Procurix.Web/Areas/Pwa/Controllers/CaptureController.cs`
- `GTec.Procurix.Web/Areas/Pwa/Services/CaptureAiStructuredService.cs`
- `GTec.Procurix.Web/Areas/Pwa/Views/Capture/Receipt.cshtml`
- `GTec.Procurix.Web/Areas/Pwa/Views/Capture/Session.cshtml`
- `GTec.Procurix.Web/Inventory/InventoryStorageMessages.cs`
- `GTec.Procurix.Web/Program.cs`
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.en-US.resx`
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.resx`
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.zh-TW.resx`
- `GTec.Procurix.Web/wwwroot/js/capture-intake.js`
- `GTec.Procurix.Web/wwwroot/js/capture-office.js`
- `GTec.Procurix.Web/wwwroot/js/inventory/warehouse-bins.js`
- `GTec.Procurix.Web/wwwroot/pwa/js/capture-mobile.js`
- `Tests/Inventory637/Program.cs`
- `Tests/Inventory638/Program.cs`
