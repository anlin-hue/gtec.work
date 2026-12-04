# 656 Office Capture Review Workbench

唯一 Baseline：655，日期：2026-10-05。單一 656 完整版；保留 653～655 的 Capture、PWA、Direct Receive、AI、Provider、Usage Log 與儲存核心。`VERSION` 僅一行 `656`，供既有 ChangedFiles 同步腳本直接比較。主題／Baseline／日期記載於本文件。

本次依指示沒有 Build、實際功能測試、T-SQL 執行或部署；未開始 657。僅完成原始碼靜態檢視、JS 語法、XML／Localization、標記括號、whitespace 與封裝內容比對，不能替代編譯或執行驗證。

## 1. 修改檔案清單

共 **35** 個檔案；以交付的 655 Git 節點 `9294489` 比較。ChangedFiles 保留下列 Repository 相對路徑。

- `Documentation/656_OfficeCaptureReviewWorkbench_From655_20261005.md`
- `GTec.Application/Inventory/Capture/CaptureAiContracts.cs`
- `GTec.Application/Inventory/Capture/CaptureContracts.cs`
- `GTec.Application/Inventory/Capture/CaptureOfficeContracts.cs`
- `GTec.Domain/Entities/CaptureOfficeEntities.cs`
- `GTec.Domain/Entities/InventoryCaptureLocationCard.cs`
- `GTec.Infrastructure/Persistence/ApplicationDbContext.cs`
- `GTec.Infrastructure/Persistence/Configurations/CaptureOfficeConfigurations.cs`
- `GTec.Infrastructure/Persistence/Configurations/InventoryCaptureConfigurations.cs`
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureDraftService.cs`
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureLocationCardService.cs`
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureOfficeAggregateService.cs`
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureStateService.cs`
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureValidationService.cs`
- `GTec.Infrastructure/Sql/656_OfficeCaptureReviewWorkbench_Production.sql`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/CaptureOfficeController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/PreviewController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Models/CaptureOfficeModels.cs`
- `GTec.Procurix.Web/Areas/Inventory/Models/WarehousePreviewModels.cs`
- `GTec.Procurix.Web/Areas/Inventory/Services/CaptureOfficeOperations.cs`
- `GTec.Procurix.Web/Areas/Inventory/Services/CaptureOfficeQuery.cs`
- `GTec.Procurix.Web/Areas/Inventory/Views/CaptureOffice/Detail.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/CaptureOffice/Index.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/CaptureOffice/_OfficeDrawer.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/CaptureOffice/_OfficeModals.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/CaptureOffice/_OfficeScript.cshtml`
- `GTec.Procurix.Web/Areas/Pwa/Controllers/CaptureController.cs`
- `GTec.Procurix.Web/Areas/Pwa/Services/CaptureAiService.cs`
- `GTec.Procurix.Web/Program.cs`
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.en-US.resx`
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.resx`
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.zh-TW.resx`
- `GTec.Procurix.Web/Views/Shared/_Sidebar.cshtml`
- `GTec.Procurix.Web/wwwroot/js/capture-office.js`
- `VERSION`

## 2. 新增 Route / Page

一般 Web Layout：`/Inventory/CaptureOffice` 工作台、`/Inventory/CaptureOffice/Detail/{id}` 完整整理明細。

同一 Controller 的 JSON API：`Rows`、`Dashboard`、`Permissions`、`Sessions`、`Draft/{id}`、`Thumbnail/{id}`、`Audit/{id}`、`Save/{id}`、`Bulk`、`Relate/{Split|Merge}`、`Session/{id}`、`Segments/{sessionId}`、`SegmentRows/{cardId}`、`Segment`、`AiRaw/{executionId}`、`Warehouses`、`UserState`、`Filter`、`Preference`。異動均為 POST＋Anti-forgery；既有 AI／Lookup／原圖 API 仍使用 `/Pwa/Capture/...`，不改為 PWA Layout。

## 3. Office Dashboard / KPI

11 個 KPI：待整理 Session、整理中 Session、已完成 Session、Draft 總數、待 AI、AI 失敗、待人工確認、已確認、缺必要欄位、可入庫、已轉正式入庫。只統計 PwaPhoto／PwaDirectReceive／既有 OfficePhotoUpload Capture Session，排除刪除 Session；預設以有效主責人的我的工作為範圍。Session 清單依最近更新排序、每頁 25 筆；不延伸為全倉儲 Dashboard。

## 4. KPI Drilldown

所有 KPI 可點擊，把對應 sessionStatus／draftStatus／aiStatus／missing／ready／converted 等條件帶入工作台 URL，保留 mine／sort／pageSize。待整理 Session 包含 Collecting 與 PendingReview；AI 失敗含 Failed／TimedOut／Interrupted。Session KPI 以案件計數，Draft 清單呈現該狀態案件內符合範圍的 Draft，因此空案件可能只有 Session 清單可見。

## 5. Workbench Data Table

Checkbox、已處理縮圖、Session／狀態、Draft 狀態、AI 狀態、Item／AI Suggested Item、Quantity／Unit、Location、Bin、主責人、Source、CapturedAt、UpdatedAt、三點操作。沿用 Inventory OpeningBalances 與 VendorDiscovery 的 KTUI Table／Card／scroll／sticky／row action menu 結構及共用樣式。表格內水平捲動，桌面首尾固定欄；個人化可顯示／隱藏／調整順序。縮圖只讀 ProcessedStoragePath，不回退讀取巨大原圖；原圖於明細點擊時才讀取。

## 6. Search / Filter

伺服器 IQueryable 篩選、DTO Projection、Count＋Skip／Take 分頁，沒有把所有 Draft 載入 JavaScript。搜尋 Session Name、Item Code／Name、Note、Location、Bin、主責人。提供 Session／Draft／AI 狀態、來源、主責人、日期起迄、Location、Bin、Ready、Validation Error、Missing、Excluded、Converted、Deleted。日期以台灣日期轉 UTC 區間。

Search／Filter／Sort／Page／PageSize 使用 QueryString 與 browser history 還原，Drawer 關閉保留條件，完整明細使用驗證過的本機 returnUrl 返回。頁數 10／25／50／100；排序最近更新、採集由舊到新、Item Code、Session。主列表不載入完整 AI History，只有目前頁面的最新建議摘要；Drawer 開啟後才載入明細。既有 Item Lookup 補上 Barcode 搜尋。

## 7. Saved Filter

`inv.CaptureSavedFilter`：Id、UserId、Name、FilterJson、IsDefault、CreatedAt、UpdatedAt、RowVersion。新增、套用、刪除自己的 Filter，可設為預設；沒有公開／共享。名稱為同使用者唯一，filtered unique index 保證最多一個預設。All 條件仍由伺服器依 ManageAll／Admin 再檢查。

欄位偏好沿用 **`pwa.UserUiPreference`**，Scope=`CaptureOffice`、PreferenceKey=`Columns`、ValueType=`Json`，儲存欄位順序／顯示與預設排序。不新增第二套 Preference Table 或通用 Query Designer。

## 8. Responsible Assignment

有效主責＝Draft.ResponsibleUserId ?? Session.ResponsibleUserId。Draft 可覆寫、清空後沿用 Session；Session 指派使用共用 Session Update，Draft 單筆／批次指派使用共用 Draft Update，寫既有 Capture Audit。一般使用者預設 Mine；ManageAll／Admin 可切 All。指派不是鎖定，其他具 Use／Review 等適用權限者可透過明細協助。

## 9. Drawer

KTUI 右側 Drawer，完整明細共用相同 Partial：原始照片／採集資訊、現場輸入快照／AI 建議／人工最終值對照、人工輸入、Validation、Location Card、AI History、Audit。Footer 儲存／確認／取消與三點低頻操作，不在每列堆放按鈕。

`CaptureOfficeSnapshot` 保存**首次辦公室修改或 Office AI 套用前**的欄位值。對舊 655 資料不虛構更早的原始手輸版本；655 已套用的值仍會成為辦公室整理前基準。人工最終值有獨立可編輯表單及確認 Checkbox。Converted／Reviewed／Deleted／Excluded／Completed／Archived 的編輯限制由共用 Core 再檢查。

## 10. Location Card Segment

位置卡保留 Photo／来源參考，增加 nullable EndSequence；空白表示到下一張位置卡 StartSequence 前，最後一張為開放結尾。可改 Start／End／SegmentOrder、選擇 Confirmed Location、指定 Bin、預覽涵蓋 Draft、以**伺服器每頁 100 筆**套用至該頁。位置卡原圖可點擊查看，不在清單載入原圖。

Location／Bin 有獨立區段 Picker 與套用確認。範圍重疊、順序衝突、Location／Bin 不合法會阻擋。先共用驗證 Location／Bin，再保存卡片與處理 Draft；卡片與各 Draft 分別使用共用短交易，部分 Draft 失敗不回滾已成功的其他 Draft，結果逐筆回報。已有 Location 的 Draft 保持不變、不 Silent Overwrite；可於單筆整理表單明確修改例外。範圍與覆蓋 Draft 依 OriginalCaptureOrder 判定。

## 11. Item / Location / Bin Review

Item／Unit／Location／Bin／User Picker 沿用 655 Lookup；Warehouse 使用既有 Warehouse 主檔伺服器 Lookup。支援 AI Candidate、既有品項搜尋、代碼／Barcode、手動選取。此頁不建立 Item Master；未配對保留 Draft 並顯示需建立主檔。

Warehouse 變更清空 Location／Bin；Location 變更帶入 Warehouse 並清空 Bin。Bin 必須為目前 Location 的有效階層後代；共用 Validation 判定錯誤。批次 Bin 選取先要求相同 Location，後端仍逐筆驗證。

## 12. Split / Merge

`inv.CaptureDraftRelation`：SourceDraftId、TargetDraftId、RelationType（Split／Merge）、OperationId、CreatedBy、CreatedAt。

Split 2～20 筆：生成獨立 Draft，保留採集人／時間／GPS／來源／位置參考與 Photo 關聯；Item／Quantity／Unit 不盲目複製，讓每筆獨立整理。原 Draft 標為 Excluded 並保留。

Merge 2～20 筆：必須同一 Session，指定其中一筆主要 Draft，保存所有來源關聯與原 Photo，Result Draft 引用合併來源 Photo；FileMaster 相同的參考只加一次。**不自動加總數量**，保留主要 Draft 人工值。原來源 Draft Excluded、不 Hard Delete；來源不能直接 Restore，避免重複入庫。Reviewed 必須先撤回；Converted、不可編輯案件及 Running AI 不允許操作。檔案本體不覆寫／不複製，來源檔案仍保留。

## 13. Bulk Toolbar

選取本頁資料後：指派人員、Warehouse／Location／Bin／Item／Unit／Specification／Note、Validation、Review、Revoke、Exclude、Restore、Soft Delete、Merge。一般操作最多 100 筆，Split／Merge 最多 20 筆。需要修改的操作顯示確認；排除／撤回／恢復／刪除／Split／Merge／Reopen 要求原因。

提供最多 5 筆**逐筆 AI**：瀏覽器依序呼叫 655 單筆 AIStart，每筆獨立 Execution／Loading／History／Usage Log／費用與耗時結果。沒有新的 Batch Job、Batch Prompt、Grouping 或跨 Draft AI。前端中止後不自行假設未執行；已送出的單筆工作仍依 655 處理規則保留紀錄。

## 14. Batch Validation

呼叫共用 CaptureValidationService 的 ReceiveReadiness 階段，不新增 Office Validation 引擎。逐筆分類 Success／Warning／Error／Info，顯示總數與結果，可點入失敗 Draft。缺主檔、無效數量／單位、位置／儲位、Deleted／Excluded／Converted／唯讀案件都有具體結果。GPS 不可用與未知成本維持共用 Warning。

## 15. Review / Revoke

Session 必須 Reviewing，Draft 可經 Draft／AiCompleted → PendingReview → Reviewed。確認前與狀態交易內都驗證必要入庫欄位、有效主檔、庫存品、Base Unit、合法 Location／Bin；不完整資料不能因批次確認被略過。

Reviewed 尚未 Converted 可由 Review 權限撤回 PendingReview，須原因與 Audit。Reviewed 人工值不能直接修改，先撤回再修改。AI 不為人工確認或入庫的必要條件。

## 16. Exclude / Restore

單筆／批次排除，要求原因，寫共用 Audit。Excluded 不進人工確認／Ready；恢復需 Restore 與原因，Reviewed 來源恢復成 PendingReview 重新確認。AiCompleted 排除先走既有 PendingReview 狀態轉換。Split／Merge Source 保留關聯但阻擋直接恢復；Converted 不得排除／恢復。

## 17. Soft Delete / Restore

沿用共用 Deleted／IsDeleted／DeletedFromStatusCode，不 Hard Delete Draft／照片。預設隱藏 Deleted，具有 Restore 權限可篩選、查看與復原。Converted 與唯讀案件由 Core 阻擋。

## 18. Ready for Receive 判斷

不是新 DB Status。Reviewed＋未刪除／未排除／未 Converted／無正式入庫 Link＋案件可編輯＋有效庫存品／Item／Base Unit／Unit＋Quantity>0＋有效 Warehouse／Location＋合法 Bin。明細採用共用 ReceiveReadiness；清單／KPI 以同等必要條件投影查詢，`inv.fnCaptureBinWithinLocation` 支援 Bin 祖先驗證，循環路徑返回 false。

656 只有準備狀態與篩選；沒有 Office Batch Receive API／正式按鈕／Receipt 寫入。654／655 PWA Direct Receive 保留。

## 19. Session Status / Completion

開始整理由 Collecting 經 PendingReview → Reviewing，已有 PendingReview 直接 Reviewing。Completed 僅呼叫原有 `ValidateCompletionAsync` 通過後進入，不另寫完成規則。

**既有完成驗證仍要求 Reviewed 未入庫資料不能完成 Session。** 因此整理到 Reviewed／Ready 的案件仍維持 Reviewing，需依既有入庫／排除等規則處理，656 不放寬成只要人工確認就完成。

Completed → Reviewing 要 Review＋Restore、原因與 Audit；Completed → Archived 需 Review＋ManageAll，Archived 唯讀。658 才做完整 Finalization。

## 20. Audit

沿用既有 AuditLog／CaptureAuditService。Session／Draft 指派、修改、位置卡、確認／撤回、排除／恢復、刪除、Split／Merge、狀態與 AI 套用紀錄保留 Before／After、原因、使用者、時間與 OperationId。Drawer 最近 20 筆摘要；完整明細 Audit 每頁 50 筆，可翻頁展開 Before／After。Audit 詳細資料採既有 Review 權限，Raw AI 採 AiLog。

## 21. Concurrency

Session／Draft／LocationCard／SavedFilter 沿用 RowVersion；409 提示重新載入、不自動 Merge，不建立持久 Checkout／Edit／Bulk Lock。Split／Merge 一個交易同時守護來源／目標及 Session，OperationId 與來源狀態防止重複資料。

欄位偏好因既有 UserUiPreference 無 RowVersion，使用 JSON SHA256 版本及 SQL conditional update 比較原值，衝突阻擋覆盖，不為個人化另改既有 Schema。預設 Filter 用唯一 filtered index 避免同時寫入兩個預設。AI 沿用655 ClientRequestId、Running unique index、既有併發與逾時復原保護。

## 22. Permission

沿用 Inventory.Capture.Use／ManageAll／Review／Restore／AiSingle／AiLog／Convert／Admin，不重複 Seed。工作台 Use，人工修改／指派／確認／撤回／Split／Merge 需 Review，復原需 Restore，全域範圍 ManageAll／Admin，AI AiSingle，AI 歷程與 Raw AiLog。Convert 不在 656 產生新正式入庫入口。後端再次驗證、POST Anti-forgery，User Filter／Preference 只能操作自己的資料。

## 23. Localization

InventoryResource、zh-TW、en-US 新增 185 個文字鍵：Office UI、KPI、篩選、欄位、操作、AI 階段與錯誤、位置卡、來源、結果。Razor 固定文字使用既有 648 Localizer；JS 使用序列化字典，文字／Response 用 textContent 或 escape，避免把 AI 原始回應當成 HTML。

UI 參照 `Documentation/GTec.Procurix_UI_Standard_v15_Baseline324.docx`、Inventory OpeningBalances Index、VendorDiscovery Index／Drawer／三點選單、PurchaseRequests DatePicker 與既有共用 Layout／GTecLoading。快捷鍵 ↑／↓／Enter、Ctrl+S、Esc；不攔截 Input／Textarea／Select／contenteditable 輸入。

## 24. DB 異動

| 物件 | 異動 |
|---|---|
| inv.CaptureSavedFilter | 新增個人 Filter；RowVersion、User FK、User／Name unique、預設 Filter filtered unique |
| inv.CaptureDraftRelation | 新增 Split／Merge Link；Source／Target FK、Relation 唯一、OperationId／Target Index、自關聯／RelationType CHECK |
| inv.CaptureOfficeSnapshot | 新增首次 Office 修改前欄位 JSON；Draft PK／FK、JSON CHECK |
| inv.InventoryCaptureLocationCard | 新增 EndSequence nullable int 與 End≥Start CHECK；不 Backfill |
| inv.fnCaptureBinWithinLocation | 新增／更新 scalar function，供 server-side readiness 篩選 |
| pwa.UserUiPreference | 沿用既有表與唯一索引；不改 Schema |

沒有 EF Migration Class／ModelSnapshot 異動。只新增需要的 metadata 與關聯索引，不重複既有 Capture Session／Draft／AI index。

## 25. 656 T-SQL

`GTec.Infrastructure/Sql/656_OfficeCaptureReviewWorkbench_Production.sql`。

有 655 前置表存在檢查、欄位型別／長度／nullable／identity 檢查、PK／FK／CHECK／一般與 filtered index 定義檢查、交易／XACT_ABORT／失敗回滾。CHECK 接受 SQL Server 的 IN／OR 等效格式，降低文字表示差異造成誤判。不存在才新增；存在而結構不同時停止，不自行 Drop／Recreate 或刪除正式資料。**本次未執行 SQL**；部署前由你依既有正式區程序處理。

## 26. 完整 ZIP

`656Test.Procurix_OfficeCaptureReviewWorkbench_From655_20261005.zip`。以已交付 655 完整 ZIP 為來源，覆蓋本版修改並加入新檔，未修改的 655 檔案逐一比對相同；不含本機 Git metadata。

## 27. ChangedFiles ZIP

`656Test.Procurix_OfficeCaptureReviewWorkbench_ChangedFiles_From655_20261005.zip`。Root 直接有單行 VERSION，以及實際修改的 GTec.Application／GTec.Domain／GTec.Infrastructure／GTec.Procurix.Web 專案相對路徑，另含本完成說明 Documentation。沒有外加一層資料夾或 Flatten；與完整 ZIP 對應檔案逐一比對。

## 28. 留給 657

完整 AI Batch／跨 Draft Grouping／Same Item Clustering、手寫表格 AI、PDF／多頁 AI、Office 多照片上傳完整流程、重複照片偵測 UI。656 逐筆 AI 入口不視為上述功能已完成。

## 29. 留給 658

正式 Office Batch Receive／批次 Conversion 與正式交易、完整 Source Traceability Page、Session Completion Final Workflow、Print／PDF Final Output。本版不做 Excel Export、出庫、盤點、調撥、採購收貨、其他 Warehouse Workflow。
