# 654 — PWA Photo Receiving

## Baseline 與交付規則

唯一 Baseline：最新修正後的 `653Test.Procurix_PwaCaptureOfficeReviewCoreFoundation_From652_20261005.zip`（VERSION 單行及 CHECK catalog 比對修正版）。Baseline ZIP SHA256：`6e00ea26bf7b8fdfd452f86f209b21962e355079fadeea85365500818632533f`。

本版是 653 → 654，沒有使用未完成 654 作為 Baseline。VERSION 僅含單行 `654`；發行摘要放在本文件。ChangedFiles 是相對此 653 的全部差異，保留 Repository 相對路徑，沒有刪除檔案。

依使用者最新補充，資料庫版本只使用編號 T-SQL。附檔要求 Migration、多行 VERSION 的段落不再適用。本版未新增、修改或執行任何 Migration／Snapshot；653 以前歷史檔案原樣保留，不能視為本版資料庫更新方式。

## 1. 修改檔案清單

完整清單位於本文件末尾及 `654_ChangedFiles.txt`。原有 652 文件模組、Tag 間距與 Razor 分頁修正保留。

## 2. PWA Routes

| Route | 用途 |
|---|---|
| GET /Pwa/Warehouse | 倉儲現場作業方塊頁；目前只提供拍照入庫 |
| GET /Pwa/Capture | Session 選擇；20 筆分頁、名稱搜尋、歷史入口 |
| POST /Pwa/Capture/Create | 自動／手動名稱建立 Session，可攜入明確選定的新位置 |
| GET /Pwa/Capture/Session/{id} | 同一個 Responsive Step Wizard／Draft 清單 |
| GET /Pwa/Capture/Context/{id} | Session 版本、位置／Bin、數量及權限 |
| POST /Pwa/Capture/Rename/{id} | 人工改名／使用者主動重新產生名称 |
| POST /Pwa/Capture/Defaults/{id} | 主位置、Bin、鎖定及輔助卡片 Segment |
| POST /Pwa/Capture/State/{id} | 653 Session State Service |
| POST /Pwa/Capture/NewDraft/{id} | 新無照片 Draft，仍走 653 Core |
| GET /Pwa/Capture/Draft/{id} | 單筆資料、版本、照片、正式 Link |
| GET /Pwa/Capture/Drafts/{id} | 狀態／Item／Note 篩選、時間或人工排序、分頁 |
| POST /Pwa/Capture/Save/{sessionId} | 單筆或輕量批次欄位套用，整筆交易／RowVersion |
| POST /Pwa/Capture/Sort/{id} | 僅更新 SortOrder 及 Audit |
| POST /Pwa/Capture/DraftState/{id} | 653 排除、刪除、恢復及待確認 |
| POST /Pwa/Capture/Upload/{id} | 原圖／獨立縮圖上傳；idempotent ClientUploadId |
| POST /Pwa/Capture/Photo/{draftId} | 指定主照片／移除未 Converted Draft 附件 |
| POST /Pwa/Capture/LocationCard/{id} | 653 Location Card Core；同 Photo 的重試回傳原卡片 |
| GET /Pwa/Capture/Lookup/{kind} | 既有 Item／Location／Bin／Unit／來源／使用者唯讀查詢 |
| POST /Pwa/Capture/Receive/{draftId} | 單筆正式入庫 |
| GET /Pwa/Capture/Receipt/{draftId} | 由 Capture Link 查詢的唯讀正式入庫明細 |
| GET /Pwa/Capture/Image/{photoId} | 受權限保護的原圖；preview=true 讀獨立縮圖 |

原 `/Pwa/OpeningCapture` 及 `Capture?sessionId=` 改 Redirect 至新流程。舊 `Capture?batchId=`、Context、Upload 與 Image API 保留給既有批次 Bookmark／尚未送完的舊佇列，避免 404。新入口不再要求先建立 Opening Batch。

## 3. Session 建立

SourceType=PwaPhoto；CreatedBy／CreatedAt 由 Core 產生；ResponsibleUser 預設目前登入者。自動名稱為本地化「現場採集｜台北時間 yyyy/MM/dd HH:mm｜使用者」，自動名稱 IsNameManuallyEdited=false；手動名稱為 true。主要位置與 Bin 不必填，主檔不存在也可採集。

後續位置、拍照及 Draft 更新均不覆寫名稱。「重新產生名稱」只在使用者主動操作時改名並記 Audit。換位置建立新 Session 時只帶入使用者明確選定的 Formal Location／Note；不沿用上一 Session 的 Bin。

## 4. Step Wizard

沿用 PWA Layout、KTUI Card／Stepper／Input Group／Select／Switch／Drawer／Modal 及既有 Toast。固定精簡環境列顯示名稱、中文狀態、主位置、目前 Bin、未 Converted Draft 數及直接入庫數。

0 位置：Formal Location／Location Card／Note／跳過。
1 拍照：一般、連拍、相簿、無照片 Draft、掃碼。
2 現場補充：既有 Item、Quantity、Unit、Specification、Note、Location、Bin、主責人與照片。
3 AI：明確顯示後續版本啟用，沒有假 AI 呼叫。
4 確認：照片／品項／數量／位置／狀態，完成這筆、直接入庫、修改、複製及狀態操作。

完成這筆儲存後，Draft／AiCompleted 透過 State Service 轉 PendingReview，再回 Step 1。暫停只離開；完成並離開／標記待整理將 Collecting Session 轉 PendingReview；不把一般現場操作直接當 Completed。

同一 View 使用 sm grid、flex-wrap、scrollable Stepper、最大內容寬度與 vw 限制 Modal／Drawer，供手機／Tablet／Desktop；未啟動瀏覽器或實機驗證。

## 5. Location Card

沿用 653 Photo 與 Location Card Service。原圖 PhotoType=LocationCard、Session 關聯、SegmentOrder／StartSequence；Session.ActiveLocationCardId 保存目前 Segment，新 Draft.LocationCardId 由服務帶入。卡片是視覺參考，不建立正式 Location，也不做 Recognition。

已使用 Formal Location／Note 時，拍卡只更新輔助 Segment，不自動改主位置。使用卡片為主來源時，新卡是使用者明確拍攝的 Segment 切換；既有 Draft 關聯保留。

## 6. Location／Bin 掃描、選取及鎖定

讀取既有有效 WarehouseLocation 及其 Warehouse；Formal Location 選取不包含 Bin，Bin 由所選 Location 的有效後代樹篩選。Core Validation 再次驗證 Warehouse、Location、Bin ancestry，跨 Location Bin 阻擋。

CurrentBinId／IsLocationLocked 保存於 Session。新 Draft 沿用；單筆或批次覆寫只更新 Draft。換主位置顯示標準 KTUI Modal，提供建立新 Session、本筆例外、明確設為目前位置或取消。locked 不能被無聲覆寫，Service 需 ConfirmReplace。

## 7. Item Barcode

新增本地 vendored `@zxing/browser 0.1.5`（包含其 MIT 及 @zxing/library Apache-2.0 授權），使用 BrowserMultiFormatReader 及環境相機掃描 QR／Barcode，不依賴瀏覽器 BarcodeDetector，亦不在 runtime 下載 CDN。

解析現有 SKU Barcode／SkuCode 或 LocationCode；不接受任意 URL 或自由文字建立主檔。掃描需唯一有效匹配；未匹配可使用標準 Drawer 查詢／手動輸入。相機關閉／離頁釋放串流。顯示現有品項名稱、基本單位、規格、可用庫存；查詢亦提供最近入庫時間。HTTPS／相機權限及實機解碼尚未驗證。

Item 僅套用當前 Draft；沒有啟用同品項模式時不跨 Draft 沿用。

## 8. 連拍

每次選取／拍攝一张原圖呼叫 Photo Core，原子建立最小 Draft：Session、Photo、Actor／Time、nullable GPS、位置／Bin／卡片 Segment、OriginalCaptureOrder／SortOrder。成功後留在拍照 Step，不跳完整表單，顯示已拍數及最近 6 張縮圖。連拍在手機相機／檔案選擇器每張確認後繼續拍攝；不是相機快門自動計時 burst。

结束後進 Draft 清單。輕量批次選取（每次最多 100 筆）只套用勾選欄位：Note、Location、Bin、Item、Unit、Specification、主責人；每筆 Quantity 保留，整批皆以各筆 RowVersion 與 Session RowVersion 在單筆交易儲存。

同品項模式明確啟用才沿用 Item／Unit／Specification。複製上一筆不複製 Photo、CapturedAt、GPS、AI、正式 Link、Audit 或 Converted；快速重複入庫建立新 Draft 並清空 Quantity，每次入庫各有新的正式 Id。

## 9. Draft 清單與照片

手機 Card 清單預設不顯示 Deleted；提供所有 653 狀態、Item／Note 搜尋、新→舊／舊→新／人工排序及 50 筆分頁。人工排序在無搜尋／無狀態篩選時讀最多 500 筆，可拖曳或手機上／下移；排序服務要求整份可編輯清單及版本一致。超過 500 筆時不提供整份排序操作。

基本照片順序沿用 SortOrder；可追加、查看原圖、選主照片、移除未 Converted 附件。移除為 Photo.IsRemoved，保存 Actor／Time，不刪 Storage 原圖與稽核證據；同交易清除舊主照片後再指定下一張，避免既有 filtered unique index 衝突。

Draft 排除／軟刪除需原因，恢復需 Restore；Reviewed 排除／刪除需 Review。Converted 全部資料唯讀，不能編輯／刪除／排除／回退。

## 10–11. Direct Receive 與既有正式服務

`CapturePwaService.ReceiveAsync` 先檢查 Capture Use + DirectReceive，呼叫 653 `ICaptureValidationService` DirectReceive 階段，額外檢查有效 Receipt Source／Receive Date／既有序號規則。AI 不是必填；主檔不完整留 Draft。

依 653 規則只接受 Item 基本單位，不自行加入单位轉換。正式服務要求有效 stock-managed SKU 及 Level／Bin；序號管理品項須 Quantity=1 並填未使用序號。成本未知、GPS 未取得等 Warning 必須勾選確認。

沿用 `IInventoryFoundationService`：

CreateBatchAsync → CreateItemAsync → PrepareBatchAsync → PostAsync。

由既有 PostAsync 建立 InventoryLot／InventoryTransaction／InventoryBalance。僅把 PrepareBatchAsync／PostAsync 調整成可借用外層 Serializable 交易；沒有外層時仍保留自身交易，且拒絕借用低於 Serializable 的交易。

轉入庫服務在同一外層交易完成正式單筆批次／明細／Ledger／Balance、CaptureDraftFormalReceiveLink、Core State finalizer → Converted／ConvertedAt／By、Audit。正式批次只在這時產生，固定代碼 PWA-{DraftId}；Session 從未綁定預先 Opening Batch。任一步失敗整筆 rollback；Attempt／Failure Audit 在業務交易外記錄並保留同 OperationId，失敗 Audit 本身不可用時記 Logger。

已 Converted 的同 Draft 重試回傳原正式結果，防止回應遺失導致重複入庫。正式收貨日期沿用既有 batch service 的日精度，不虛構時間精度；入庫來源讀 646 現有有效 CodeList，預設 GENERAL，不新增來源或主檔。

成功後顯示正式編號／Item／Quantity／Location，可查看 PWA 唯讀正式明細或留在同 Session 拍下一筆；查看明細不另外授予 Office Foundation 權限。

## 12. Online Only／Upload Retry／Storage

新 `capture-mobile.js` 沒有 IndexedDB、Background Sync 或離線 Draft Queue。Service Worker 對 /Pwa/Capture 與 /Pwa/Warehouse 只走網路。沒有網路阻擋操作；選取的原始 File／Preview 只留當前頁面，失敗可重試／取消，沒有假成功 Draft。離開或 reload 會提示尚未送完照片，不宣稱照片可跨關頁保留。

同 ClientUploadId、原圖 hash、Actor、Session、PhotoType 繼續使用 653 idempotence。上傳、卡片及後續套用未完成時保留本次照片；成功回應後才清除 Preview。RowVersion 衝突需要使用者明確重新載入，不能靜默覆寫。

原圖 JPG／PNG 上限 20 MB，原始 bytes 走既有 IFileStorageAppService（Cloud Run Cloud Storage／既有 local provider）；640px JPEG 預覽為獨立 derivative，沿用既有 opening capture canvas 壓縮方法與相同 Storage service，存 ProcessedStoragePath，不覆蓋 OriginalStoragePath。縮圖無法產生時仍可保存原圖並以原圖顯示。

CapturedAt／CreatedBy／GPS 隨照片保存；GPS 權限拒絕不阻擋。使用現有 MetadataExtractor 套件擷取有上限的 EXIF tags，無 EXIF／無法解析仍可上傳；未推測缺乏 timezone 的 EXIF 時間。HEIC／HEIF 原圖不受支援，UI 明確說明需先轉成 JPG／PNG。

653 舊資料及已存在的離線佇列維持原 API 相容；654 不建立新離線工作流，也不清除 IndexedDB。

## 13–14. 權限、Audit 與 Concurrency

實際使用 Inventory.Capture.Use／DirectReceive／Restore／Review；沿用 Admin shortcut。Session 依 653 共用作業模型可由有 Use 權限者協作，沒有新建「本人／全部」Dashboard 或新增 owner lock。ManageAll 保留 653 管理／封存邊界，不變更授權矩陣及既有角色。

所有寫入在服務層驗證權限，Controller POST 具 AntiForgery，資料／原圖 Route 不快取。沒有 Controller 寫 Ledger、Balance、Status 或手動 Audit Table。

沿用共用 AuditLog，記錄 Session create/update/name/primary/default Bin/card、Draft create/update/Item/Location/Bin/responsible、Photo add/remove/primary、Sort、State、DirectReceive attempt/success/failure。完整 reason 留 DataJson；Remark 超長時只截短摘要。

Session／Draft 編輯帶 Base64 RowVersion；Photo 操作借父 Draft／Session RowVersion。其他使用者更新或 Converted 後舊畫面不能覆寫，HTTP 409 顯示重新載入。沒有硬占用 Session，也不新增永續鎖。

## 15. 編號 T-SQL（沒有 Migration）

`GTec.Infrastructure/Sql/654_PwaPhotoReceiving_Production.sql`：先確認修正版 653 已成功套用，再單獨執行 654。

| Table | 新欄位 |
|---|---|
| inv.InventoryCaptureSession | CurrentBinId int NULL、ActiveLocationCardId int NULL、IsLocationLocked bit NOT NULL DEFAULT 0 |
| inv.InventoryCaptureDraft | LocationCardId int NULL |
| inv.InventoryCapturePhoto | IsRemoved bit NOT NULL DEFAULT 0、RemovedAt datetime2 NULL、RemovedBy nvarchar(450) NULL |

新增 3 個非 unique 索引：Session.CurrentBinId、Session.(Id,ActiveLocationCardId)、Draft.(SessionId,LocationCardId)。
新增 3 個 NoAction FK：CurrentBinId → WarehouseLocation；Session active card／Draft card 以 SessionId + CardId composite FK 驗證同 Session。

僅首次新增 ActiveLocationCardId 時回填 653 已知的 PrimaryLocationCardId；不猜既有 Draft 的歷史 Segment。其他新欄位為 NULL／0；無新 Seed／Receipt Source／Permission，無資料刪除、整庫 Snapshot 或 __EFMigrationsHistory 寫入。

SQL 有交易、upgrade applock、prerequisite 與欄位／default／index／FK 定義檢查；可重跑的設計尚未經 SQL 執行驗證。不可因本說明宣稱已套用正式資料庫。

## 16–17. ZIP

- 654Test.Procurix_PwaPhotoReceiving_From653_20261005.zip
- 654Test.Procurix_PwaPhotoReceiving_ChangedFiles_From653_20261005.zip

兩包 Root 為 VERSION 與原 Repository 相對路徑，沒有 flatten；ChangedFiles 包含所有實際 654 差異。

## 18. 留給 655

AI Single／Batch execution、Recognition、Grouping、Item Match、建議套用、費用／Token／紀錄及完整執行 UI。本版只有明確未啟用區域。

## 19. 留給 656–658

Office Web Workbench／KPI／Saved Filter／Drawer、Office 多照片整理與 Duplicate Detection、手寫表格／PDF AI、Office Batch Formal Conversion／Trace full UI、Print／PDF／Excel Export。未開始後續版本。

## 未執行驗證與實作限制

依指令未執行 Build、C#／Razor 編譯、單元／整合測試、瀏覽器／iPhone／Android／Tablet 測試、相機／掃碼／Storage／SQL／Migration／Seed／正式入庫／併發執行、部署。

已完成限定靜態检查：本版修改 C# syntax tree 解析、JavaScript syntax、Resource XML／重複鍵／引用、Wizard ID 對應、交易 owner 與正式服務呼叫邊界閱讀、Migration metadata 保留及逐檔 Baseline／ZIP bytes／VERSION 差異比對。這些不等於編譯或執行測試；EF translation、SQL rerun、Camera／GPS、Storage compensation、授權、交易 triggers／concurrency 仍需實際驗證。

手機每次連拍需經原生相機選擇器確認；HEIC 不自動轉碼；單位僅既有基本單位；Receive Date 沿用日精度；輕量批次最多 100、整份人工排序最多 500。這些限制均在服務或 UI 行為中明確處理。

## 完整修改檔案清單

- `Documentation/Warehouse/654_ChangedFiles.txt`（新增）
- `Documentation/Warehouse/654_PwaPhotoReceiving.md`（新增）
- `Documentation/Warehouse/654_UnexecutedVerification.md`（新增）
- `GTec.Application/Inventory/Capture/CaptureContracts.cs`（修改）
- `GTec.Application/Inventory/Capture/CapturePwaContracts.cs`（新增）
- `GTec.Domain/Entities/InventoryCaptureDraft.cs`（修改）
- `GTec.Domain/Entities/InventoryCapturePhoto.cs`（修改）
- `GTec.Domain/Entities/InventoryCaptureSession.cs`（修改）
- `GTec.Domain/Inventory/CaptureCodes.cs`（修改）
- `GTec.Infrastructure/Persistence/Configurations/InventoryCaptureConfigurations.cs`（修改）
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureAuditService.cs`（修改）
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureDraftService.cs`（修改）
- `GTec.Infrastructure/Services/Inventory/Capture/CapturePhotoService.cs`（修改）
- `GTec.Infrastructure/Services/Inventory/Capture/CapturePwaService.cs`（新增）
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureServiceSupport.cs`（修改）
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureSessionService.cs`（修改）
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureStateService.cs`（修改）
- `GTec.Infrastructure/Services/Inventory/Capture/CaptureValidationService.cs`（修改）
- `GTec.Infrastructure/Services/Inventory/InventoryFoundationService.cs`（修改）
- `GTec.Infrastructure/Sql/654_PwaPhotoReceiving_Production.sql`（新增）
- `GTec.Procurix.Web/Areas/Pwa/Controllers/CaptureController.cs`（新增）
- `GTec.Procurix.Web/Areas/Pwa/Controllers/OpeningCaptureController.cs`（修改）
- `GTec.Procurix.Web/Areas/Pwa/Views/Capture/Index.cshtml`（新增）
- `GTec.Procurix.Web/Areas/Pwa/Views/Capture/Receipt.cshtml`（新增）
- `GTec.Procurix.Web/Areas/Pwa/Views/Capture/Session.cshtml`（新增）
- `GTec.Procurix.Web/Areas/Pwa/Views/Capture/Warehouse.cshtml`（新增）
- `GTec.Procurix.Web/Areas/Pwa/Views/Home/Index.cshtml`（修改）
- `GTec.Procurix.Web/Areas/Pwa/Views/Shared/_PwaSidebar.cshtml`（修改）
- `GTec.Procurix.Web/Program.cs`（修改）
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.en-US.resx`（修改）
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.resx`（修改）
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.zh-TW.resx`（修改）
- `GTec.Procurix.Web/wwwroot/assets/vendors/zxing-browser/LICENSE`（新增）
- `GTec.Procurix.Web/wwwroot/assets/vendors/zxing-browser/ZXING_LIBRARY_LICENSE`（新增）
- `GTec.Procurix.Web/wwwroot/assets/vendors/zxing-browser/zxing-browser-0.1.5.min.js`（新增）
- `GTec.Procurix.Web/wwwroot/pwa/js/capture-mobile.js`（新增）
- `GTec.Procurix.Web/wwwroot/service-worker.js`（修改）
- `VERSION`（修改）
