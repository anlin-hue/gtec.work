# 658 — Inventory Capture Formal Batch Receive Conversion

日期：2026-10-08。正式 VERSION=658。Baseline 是使用者確認 Build 正常的 657 Fix02 完整專案，加上 DI Registration Fix；不回到 Fix01、不清理 repository、不重做 Movable Bin、不執行 UAT。

## 1. Purpose / Baseline

完成 Office 的 Reviewed Draft → Preview → 正式批次 Receive → Transaction/Balance → Source Link → Converted → Session finalization。保留既有 PWA Direct Receive 入口；兩條 Capture 路徑使用同一 Foundation PostCoreAsync。Phase1/Phase2 不作為本版正式名稱。

來源：`657Fix02Phase2Test.Procurix_InventoryLocationMovableBinApplicationRefactor_From657Fix01_20261007(1).zip` 加 `657Fix02_DIRegistrationFix_ChangedFiles_20261008(1).zip`。已實際解出兩包、套用 DI 補丁後建立 baseline658，再建立 work658。Baseline 與 658 均有儲位驗證／訊息服務註冊；新增 FormalReceiveService／PDF generator 的註冊已靜態確認各一次且在 builder.Build 前。

## 2. Latest DB Truth / structure

唯一最新資料依據 `results(20261008-030254).zip`，不使用 10/07 匯出判斷 658。這包是逐表 TSV 資料，不含 sys.columns、FK、index、trigger definition；庫存 Session/Draft/Link/Batch/Item/Transaction/Balance 等表皆為空檔。這不是已驗證實際 constraint 允許 Receive 的證據。結構核對沿用使用者定案的 Entity Model＋EF Configuration；T-SQL 執行時再檢查必要現有欄位／constraint／trigger／index，遇未知形狀回復，不自動推演 Schema。

已有 Warehouse、WarehouseLocation、WarehouseBin、ReceiptSource CodeList、AuditLog、StatusLog、來源關聯、RowVersion、Converted/Completed/Reopened/Archived timestamps，可完成此版，不增加表或欄位。最新 NumberingSequence 只有文件與 INV_BIN，沒有 Receive 取號規則，所以提供 INV_RECEIVE seed。

## 3. Eligibility / validation

Office 必須具 Capture.Use＋Capture.Convert，Session=Reviewing，Draft=Reviewed；未刪除、未排除、未 Converted／無 Formal Link；正式值為 Draft 人工確認後的 ItemId、Quantity、UnitId、WarehouseId、WarehouseLocationId、BinId，不 Apply AI suggestion。庫存 SKU／主品項及 Unit／Warehouse 必須啟用，SKU 為 stock item，Quantity>0 且遵守原精度容量。Unit 沿用現有 SKU base-unit 限制，本版不新增單位換算。

Preview 選定正式 ReceiveDate 與有效 ReceiptSource；序號管理 SKU 數量必須1，Preview 輸入序號，驗證既有 Lot 與本批不得重複，非序號管理 SKU 不接受序號。Cost 仍可 NULL，有警告時須確認。Ready KPI 表示已 Reviewed 的核心正式欄位就緒；ReceiptSource／ReceiveDate／序號等本次入庫資訊在 Preview 補齊並驗證。不存在繞過 Preview 的 AI 入庫。

## 4. Formal Receive workflow / Office UI

沿用原工作台。多選按「正式入庫所選明細」，或 Ready Draft 按「正式入庫」。標準 KTUI Modal 展示 Session、每筆 Draft／SKU／品名／規格／Quantity／Unit／Warehouse／Level／Bin／採集来源、序號及驗證結果，所有不合格筆數保留並顯示原因。ReceiptSource 使用既有 localized CodeList lookup；日期使用既有日期元件。

數量依 UnitId／Unit 分組；不顯示跨單位總數。Preview 僅讀取，不取號、不建立正式批次、不寫庫存。確認警告與唯讀限制後才可按「確認正式入庫」。Posting 使用既有 GTecLoading，加 busy/disabled 防止重按；後端仍獨立防重。

## 5. Batch scope / atomic strategy

一批最多100筆，必須同一 Session＋同一 Warehouse。跨倉阻擋：「同一批正式入庫只能包含同一倉庫，請分批執行。」不自動分倉、不丟掉失敗筆。同一 Session 可分多次 Convert 到不同 Warehouse 的獨立正式批次。

CaptureFormalReceiveService.ConvertAsync 擁有單一 Serializable transaction，依序 UPDLOCK/HOLDLOCK Session、按 ID 的 Draft、按 ID 的 Bin，重讀版本／重新驗證，從 NumberingSequence 取號，建立正式 Batch/Item，PrepareBatch，PostReceive，寫 Transaction/Balance／Formal Link、ConvertedAt/By、Audit／Workflow History，最後判斷 Completed。任一步失敗全部 Rollback，ChangeTracker Clear；失敗細節寫 ILogger，UI 返回 localized code、Draft ID／Field／原因，不傳原始 exception。無部分成功模式。

## 6. Duplicate protection / concurrency

三層：Application Unconverted guard、Serializable 鎖＋RowVersion、DB Draft 唯一 Formal Link 與 Receive 來源唯一索引。Preview 保存 Draft/Session/Bin RowVersion。Posting 不信任舊 Preview，箱子版本或現址改變一律失敗：「箱子位置已變更，請重新確認正式入庫資料。」不自動搬箱。

每個操作 Guid OperationId 存入既有 Link.OperationId。相同使用者／相同 Draft 集合／Session／ReceiptSource／ReceiveDate／序號的同 OperationId 重送，返回原正式批次結果，不再次入庫。識別碼用於不同內容會阻擋。不同 OperationId 再轉同 Draft 會被 AlreadyConverted 擋住。死鎖／版本衝突整批回復後可重試；未自動重跑業務 Posting。

## 7. Transaction posting / shared engine

InventoryCodes.TransactionTypes 增加 Receive。Office Conversion 與 PWA Direct Receive 呼叫 Foundation.PostReceiveAsync → PostCoreAsync(transactionType=Receive)。既有 Opening 呼叫 PostAsync → 同一 PostCoreAsync(transactionType=OpeningBalance)，原 OpeningBalance／Reversal／Adjustment 保留。不另建庫存寫入引擎。

Transaction 保存 SKU、Level、optional WarehouseBin、required InventoryLotId、InventoryStatus、Quantity、UnitCost(nullable)、OccurredAt、BatchId/ItemId、CreatedBy/At。Unit context 由 SKU base unit 與不可編輯 Converted Draft.UnitId 追溯；ReceiptSource 在既有 Batch.BatchType，SourceType 在 Formal Link/Draft。沒有新增冗餘欄位。新 Receive Lot 使用 RCV-batch-item／SourceType=Receive，來源採集種類由 Formal Link 保持原 stable code。

## 8. Balance / Location / Bin

與原 Opening 相同，每筆建立獨立來源 Lot，在 SKU＋Level＋Bin(optional)＋required Lot＋InventoryStatus 維度建立 Balance，因此不把不同箱或來源 Lot 合併。正式 Capture 本版只入 Available，成本未知不阻擋。Lot Required 維持原 Domain/DB，不改 nullable。

Location 最低固定層為 Level。Bin 是獨立 WarehouseBin：Active／IsActive 且 CurrentWarehouseLocationId 等於 Draft Level。散放 BinId=NULL。無 BinId ?? WarehouseLocationId、Bin-as-Location、舊 ancestry 判斷；不更動 657 搬箱架構。

## 9. Source trace / formal links / history

使用 CaptureDraftFormalReceiveLink：Draft → OpeningBalanceItem → Batch / InventoryTransaction，反向由正式 Item、Transaction ID 或 Draft ID 解析同一鏈。正式 Details 提供「來源資料」與 Transaction 編號入口；既有 OpeningBalances.Trace 也提供新的 Source Trace 入口。Converted Drawer 顯示正式入庫編號連結。

Photo：Transaction → Link/Item → Draft → Session → InventoryCapturePhoto。Handwritten：Draft → CaptureImportRow → Page → CaptureImportFile → FileMaster；提供頁面照片、原檔及列／頁編號。Office Upload／AI：保留 Draft.SourceType、AI Execution 的 Provider/Model、人／時間／狀態。Grouping Execution 由 Member → GroupingOperation 找回。Split/Merge 沿 CaptureDraftRelation 向前走訪來源 Draft，納入原照片、手寫列與 AI；循環由已訪問集合阻擋，超過100層明確提示，不默默截断。

不複製原始照片／Raw AI JSON 到 Transaction。原資料／關聯不存在時顯示來源缺失，不以錯誤假設存取 null。實體原檔已刪除不下載，失敗轉友善訊息；照片保持原 Capture 讀取權限／移除規則。AI raw/history 仍由原 Office AI History 接口及 AiLog 權限查看。

## 10. Converted protection

Converted Draft 不可新增正式值／修改／Soft Delete／Exclude／再次 Convert／Apply AI。沿用各既有 Core mutation guard／Formal Link guard；新 UI 隱藏 Converted 的變更操作，欄位、Save／Review／AI Apply 均唯讀，保留來源、AI History、正式入庫與 Workflow History。Reopen 不解除 Converted 保護。

## 11. Completion / Reopen / Archive

每次 Conversion 或既有 Direct Receive 成功後，在同一交易呼叫 ICaptureStateService.TryCompleteAfterReceiveAsync，使用 ValidateCompletionAsync(automatic=true)。當所有 Draft Converted、Excluded 或合法 Soft Deleted，且 link/posted item/provenance 一致，才設定 CompletedAt/By、Audit 與流程紀錄。沒有 Pending／Reviewed未轉入庫／其他Active Draft才能完成。Auto completion 不要求 DirectReceive 使用者額外取得 Office Review 權限，但仍要求 Use＋Convert或DirectReceive。

人工「完成整理」沿用 Session 操作，必須 Review 權限＋Reviewing，使用同一 Completion Validation。有未處理有效 Draft 就阻擋並列出 Draft 原因；空 Session 可人工完成且保留警告。Completion 不分散到 Controller。Completed 不可新增／變更 Draft；Archived 不刪除，沿用 Completed→Archived 與 ManageAll 權限。

Completed→Reviewing Reopen 沿用獨立 Capture.Restore（不是一般 Review 權限）、必填 Reason、ReopenedAt/By、Audit。Converted 永遠唯讀；可處理未 Converted／新增工作。沿用五個 stable Session status，不另造 status。

## 12. Audit / workflow history

FormalConvert 每個 Draft、BatchPosted、Session Completed/Reopened/Archived 保留 shared AuditLog，交易內 Pending 後一起儲存。失敗 technical detail 用 ILogger。既有 shared log.StatusLog 保存獨立 workflow timeline，不只依靠 Audit：Draft/Session 狀態變化、Reviewed／Ready／Converted／Completed／Reopened／Archived、時間與 ChangedById、reason。CaptureAuditService 從實際 before/after status 排入 StatusLog；Reviewed（核心就緒）另記 Capture.Ready。Office Drawer 與 Source Trace 可查看 timeline，不回填過去版本不存在的歷史。

## 13. Print / PDF / permissions

正式 Details → Print / PDF。必要入庫單有編號、日期、ReceiptSource、Warehouse、SKU/品名、規格、Quantity/Unit、Level/Bin、Operator、Source Session、明細筆數；不跨 Unit 合計。A4 landscape，重複表頭，無大型報表功能。

PDF 用現有 QuestPDF，沿用原 PDF 設定／License／CJK 字體與全站 PdfPreviewActionFilter → PDF.js Viewer，沒有第二套 PDF library／新package。VendorDiscoveryPdfGenerator 僅將既有 init/font helper 的存取層級開放到同 assembly，原報表行為不改。Print 使用獨立列印 Razor 與標準 window.print，不混入工作台排版。

FormalReceiveController 全部要求既有 Inventory.Foundation.Manage（與既有正式入庫查看一致），Preview/Post 額外要求 Capture.Convert；Source Trace／原檔另外要求 Capture.Use。僅 Capture 權限不足以讀正式入庫或列印。System Administrator 走現有 authorization bypass，不新增重複 RolePermission。Reopen 用現有 Restore，Archive用ManageAll，不新增permission。

## 14. Reversal limitation

既有 ReverseAsync 已擴充讀 Receive 與 OpeningBalance 原交易，沿用同一 Reversal 規則與 moved-bin guard。不改歷史，不自動搬回，不偷改 Balance.Location。Bin current Level 或 nonzero Balance Level 不等於原 Transaction Level 時禁止：此箱已自原入庫儲位移動，無法直接沖銷原入庫交易。請先依正式移庫／庫存調整流程處理。沖銷後 Converted Draft 仍不可再次 Convert；不設計重開／重新入庫模型。

## 15. DB changes / manual T-SQL

交付 `GTec.Infrastructure/Sql/658_InventoryCaptureFormalReceiveConversion_Production.sql`，必須由使用者先行檢視並自行執行。本版程式不自動執行 SQL。

必要內容：CK_InventoryTransaction_Type 允許 Receive；新的 Receive Item+Status filtered unique index；DraftId unique Formal Link；擴充現有 Transaction source trigger與Batch terminal trigger的 OpeningBalance判斷為兩種入庫類型；INV_RECEIVE Year0／RCV／Padding6 seed（不 reset已有號碼）；Receive CodeList＋zhTW/enUS translation。不增表、欄位、permission、RolePermission；不改Lot可空、不改Bin結構。

XACT_ABORT＋BEGIN TRAN＋TRY/CATCH 全部回復。先檢查既有重複Link／Receive交易，不清理歷史；同名index形狀不符、序列冲突、未知trigger格式、缺必要表欄位／constraint即停止。觸發器使用目前DB原始definition局部擴充並保留其他規則，不用舊匯出覆蓋整段定義。歷史SQL與Migration/Snapshot完全不改。最新資料匯出沒有DDL，所以實際DB相容性須在使用者手動SQL時驗證；此交付沒有宣稱已執行成功。

## 16. Static inspection / validation limits

已核對新service constructor／DI註冊、interface實作、Domain欄位、resource keys與三語resx一致無重複、JavaScript syntax-only node --check。對 active C#/Razor/JS 搜尋 BinId ?? WarehouseLocationId、LocationType == Bin、LocationTypes.Bin、BinWithinLocation、Level or Bin 為零。Historical SQL、Migration／Snapshot、舊Documentation只做保留，不清理、不參與新正式流程。Receive與OpeningBalance兼容引用是歷史流水及沖銷／完成驗證需要，不會將新Capture寫成OpeningBalance。

没有 Build、Run、測試、部署或 SQL 執行。不能把 syntax-only／字串搜尋當成 Build 或 Runtime/UAT通過；交由使用者 Visual Studio Build 驗收與後續Run/Test。需要檢視實際constraint／trigger的部分由658SQL的前置條件確認。

## 17. Deferred items

不做 Voice／盤點／出庫／調撥／採購收貨／新AI Provider／Warehouse或Bin重構／Repository Cleanup／新通知／大型報表。跨Session／跨Warehouse同批、單位換算、新cost engine、搬移後沖銷、沖銷後Draft再次轉入庫、回填舊workflow history均不擴張。

## 18. Delivery / modified files

完整ZIP與ChangedFiles保留repository relative path；ChangedFiles含Root VERSION=658及實際異動。SQL另提供同內容單檔，完整修改報告為本文件。

| 修改檔案 |
|---|
| `CHANGELOG.md` |
| `GTec.Application/Inventory/Capture/CaptureContracts.cs` |
| `GTec.Application/Inventory/Capture/CaptureFormalReceiveContracts.cs` |
| `GTec.Application/Inventory/IInventoryFoundationService.cs` |
| `GTec.Domain/Inventory/InventoryCodes.cs` |
| `GTec.Infrastructure/Persistence/Configurations/InventoryCaptureConfigurations.cs` |
| `GTec.Infrastructure/Persistence/Configurations/InventoryCoreConfigurations.cs` |
| `GTec.Infrastructure/Services/Inventory/Capture/CaptureAuditService.cs` |
| `GTec.Infrastructure/Services/Inventory/Capture/CaptureFormalReceiveService.cs` |
| `GTec.Infrastructure/Services/Inventory/Capture/CapturePwaService.cs` |
| `GTec.Infrastructure/Services/Inventory/Capture/CaptureStateService.cs` |
| `GTec.Infrastructure/Services/Inventory/Capture/CaptureValidationService.cs` |
| `GTec.Infrastructure/Services/Inventory/InventoryFoundationService.cs` |
| `GTec.Infrastructure/Sql/658_InventoryCaptureFormalReceiveConversion_Production.sql` |
| `GTec.Procurix.Web/Areas/Inventory/Controllers/CaptureOfficeController.cs` |
| `GTec.Procurix.Web/Areas/Inventory/Controllers/FormalReceiveController.cs` |
| `GTec.Procurix.Web/Areas/Inventory/Models/FormalReceiveModels.cs` |
| `GTec.Procurix.Web/Areas/Inventory/Services/CaptureOfficeQuery.cs` |
| `GTec.Procurix.Web/Areas/Inventory/Views/CaptureOffice/Index.cshtml` |
| `GTec.Procurix.Web/Areas/Inventory/Views/CaptureOffice/_OfficeDrawer.cshtml` |
| `GTec.Procurix.Web/Areas/Inventory/Views/CaptureOffice/_OfficeModals.cshtml` |
| `GTec.Procurix.Web/Areas/Inventory/Views/CaptureOffice/_OfficeScript.cshtml` |
| `GTec.Procurix.Web/Areas/Inventory/Views/FormalReceive/Details.cshtml` |
| `GTec.Procurix.Web/Areas/Inventory/Views/FormalReceive/Print.cshtml` |
| `GTec.Procurix.Web/Areas/Inventory/Views/FormalReceive/SourceMissing.cshtml` |
| `GTec.Procurix.Web/Areas/Inventory/Views/FormalReceive/Trace.cshtml` |
| `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Trace.cshtml` |
| `GTec.Procurix.Web/Infrastructure/Pdf/InventoryReceivePdfGenerator.cs` |
| `GTec.Procurix.Web/Infrastructure/Pdf/VendorDiscoveryPdfGenerator.cs` |
| `GTec.Procurix.Web/Program.cs` |
| `GTec.Procurix.Web/Resources/Inventory/InventoryResource.en-US.resx` |
| `GTec.Procurix.Web/Resources/Inventory/InventoryResource.resx` |
| `GTec.Procurix.Web/Resources/Inventory/InventoryResource.zh-TW.resx` |
| `GTec.Procurix.Web/wwwroot/js/capture-office.js` |
| `GTec.Procurix.Web/wwwroot/js/inventory/receive-print.js` |
| `VERSION` |
| `Documentation/658_InventoryCaptureFormalReceiveConversion_20261008.md` |

## 19. Final scan evidence / legacy references

Active C#/Razor/JS 的 Bin-as-Location 模式共0處。Historical SQL/Migration/Documentation 保留 103 處文字命中，以下依檔案列出位置與用途，不用這些字串建立658儲位邏輯。原SQL保留版本來源／Migration-Snapshot只作舊歷史參照、658及657文件中的命中是禁用模式說明／舊清單證據。沒有新流程調用這些舊函式或Bin Location layer。

| 檔案 | 位置 | 為何保留／新流程影響 |
|---|---|---|
| `Documentation/656_OfficeCaptureReviewWorkbench_From655_20261005.md` | 133, 173 | Documentation 禁用模式／舊來源盤點；僅說明，無執行影響。 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 7, 159, 176, 181, 194, 211, 242, 250, 267, 269, 290, 291, 323 | Documentation 禁用模式／舊來源盤點；僅說明，無執行影響。 |
| `Documentation/657_Fix02_Phase2_InventoryLocationMovableBinApplicationRefactor_20261007.md` | 49, 61, 84 | Documentation 禁用模式／舊來源盤點；僅說明，無執行影響。 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 20, 21, 31, 64, 110, 111, 119, 156, 161, 165, 168, 172, 183, 185, 189, 191, 200, 201, 211, 484, 497, 498, 562, 575, 580, 602, 653, 741, 742, 887, 893, 913, 915, 932, 933, 999 | Documentation 禁用模式／舊來源盤點；僅說明，無執行影響。 |
| `Documentation/657_Fix02_Phase2_LegacyBinReferences_After_20261007.md` | 3, 5, 162, 163, 171, 172, 174, 177, 180, 182, 183, 184, 185, 207, 208, 210, 216, 218, 219, 222, 223, 225, 228, 231, 233, 234, 235, 236, 261, 262, 263, 264, 266, 267, 270, 272, 273, 280, 281, 283, 285, 372, 379, 380 | Documentation 禁用模式／舊來源盤點；僅說明，無執行影響。 |
| `Documentation/658_InventoryCaptureFormalReceiveConversion_20261008.md` | 51, 99 | Documentation 禁用模式／舊來源盤點；僅說明，無執行影響。 |
| `GTec.Infrastructure/Sql/20261001_170000_636_InventoryOpeningBalanceCore.sql` | 719 | Historical SQL，既有版本腳本；未由658呼叫或執行。 |
| `GTec.Infrastructure/Sql/656_OfficeCaptureReviewWorkbench_Production.sql` | 101, 102 | Historical SQL，既有版本腳本；未由658呼叫或執行。 |

最終異動37檔（含本報告），ChangedFiles Root VERSION=658。封裝每個 entry 已比對工作樹內容與CRC；完整包保留Baseline的目錄結構、未做cleanup。

## 20. 658 Razor correction (2026-10-08)

Fixed a missing `>` in the `</th>` closing tag in FormalReceive/Details.cshtml that caused RZ1006 and cascading Razor/generated C# errors. Reformatted the view to make Razor block and HTML boundaries explicit. No changes to schema, SQL, migrations, runtime behavior or formal version. Checked source tag nesting, brace counts and malformed closing tags across Inventory views only; no Build, Run or SQL execution. Visual Studio Build remains user acceptance.
