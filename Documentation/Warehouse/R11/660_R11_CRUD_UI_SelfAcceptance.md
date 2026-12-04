# 660 R11｜批次入庫 CRUD UI 第一階段標準化

日期：2026/10/30（台灣）。VERSION維持660。
延續目前最新R10工作樹，未重新解壓、建立工作樹或退回舊版。直接參照完整包：`660_R10_Test.Procurix_OpeningBatchUIRefinement_20261030.zip`。
SHA-256：`a658fbbb2a81b0c36f9636b3ecbfd26f813dc05b560034323b4aa6bd1dd3078a`。

## 完成範圍

本版維持既有OpeningBalancesController、Edit.cshtml、OpeningBatchEditModel、Foundation Service及批次業務流程。無新Controller／Service／ViewModel／View架構，無新Test Project、套件或Service Registration。

### Create／Edit

倉庫與批次編號採KTUI `kt-input-group`，readonly `kt-input`直接銜接原 `kt-btn-outline` addon button，沒有外層kt-input padding、額外gap或特殊margin補丁。新增頁Warehouse focus／click開啟原Drawer，Clear阻止預設事件與冒泡，清除ID／顯示文字／預覽，自動名稱重算；人工名稱保留。

編輯頁使用相同View、Sidebar、Tab、Tools及Footer。倉庫建立後固定，Clear停用；已取號批次維持readonly且停用預覽，不放寬UpdateBatchAsync。新增顯示「儲存草稿」，編輯顯示「儲存」，取消在最右。Tab分別為「建立批次入庫」「編輯批次入庫」，Tools僅原Sidebar Toggle與最右回清單。

來源onchange沿用NameCustomized旗標，自動名稱立即更新；人工名稱不覆寫。預覽仍用原API，不占流水；正式取號鎖、unique index及原Service完全未修改。Sidebar僅Active／scroll，不驗證提交、不POST或建立Draft。

### Index

正式10欄依序為：Batch No.、Batch名稱、入庫來源、狀態、明細筆數、建立人、建立時間、入庫人、入庫完成時間、操作。倉庫／入庫日期／數量依單位已從表格移除，原搜尋條件與分頁保留。

所有TH nowrap，Batch No. nowrap＋sticky left＋Details link；名稱獨立欄可換行；來源／狀態拆欄且狀態用既有Badge。操作sticky right，保留三點Menu；使用既有text-xs。明確col寬與表格min-width搭配水平scroller，沒有壓縮欄寬塞入viewport。

工具列保留新增批次按鈕，右側回倉儲總覽，不顯示多餘回清單icon。Index沒有新增Sidebar。

### 人員與時間

Index及Details沿用既有UserProfile.DisplayNameOverride、Employee.DisplayName及既有Employee ID對應；不回退Login／Email。系統建立顯示「系統」，明確期初系統建立顯示「系統開帳」。若既有資料找不到姓名，顯示「未設定姓名」，不虛構姓名或曝光帳號；未入庫的入庫人顯示「-」。

建立時間、入庫完成時間統一 `yyyy/MM/dd HH:mm`，以台北時區顯示UTC儲存時間。

### Details

統一Page Title、Tab、Tools、Sidebar、Card與spacing風格。Sidebar保持230px標準寬，五段導覽：批次資訊、入庫資訊、建立／完成資訊、備註、入庫明細。

每個欄位一列readonly input；備註改multiline readonly textarea。包含Batch No.／名稱／狀態、倉庫／來源／日期／明細筆數、人員與建立／完成時間。移除原總數量欄與確認Modal的混合總數量標示，不加總不同單位。

明細表維持原業務欄位與計算：TH nowrap、SKU sticky left、操作sticky right、水平scroller、明確最小寬度與欄寬、text-xs。品名／規格／備註可換行，Code／SKU／Qty／Unit等結構欄nowrap。Cost未知行為保持；三點Menu各項加既有keenicons。

圖片來源採KTUI Primary。原批次操作與權限／狀態條件保留，操作按鈕放在內容區，不塞進Page Tab Tools。Details工具列順序為原Toggle、下載明細、最右回清單；僅在模組JS調整既有工具DOM順序，保留Layout產生的按鈕與事件。

R10沒有批次明細下載端點，因此直接在既有Controller補最小唯讀Download action，使用既有ClosedXML套件與query.DetailAsync，分頁讀取全部明細輸出xlsx。不另建匯出Service／Model／架構，不新增套件、不寫DB，不修改Excel Import。

### Delete

沿用既有Confirmation Modal及Action command，未改DeleteBatchAsync／DeleteItemAsync、可刪狀態、權限或硬刪／軟刪規則。確認區顯示批次編號、名稱、狀態、來源與建立資訊。刪除按鈕用原kt-btn-destructive，取消置右。

Index空白Draft三點Menu提供Danger刪除入口，先進Details並開啟原確認Modal；不直接POST。Details原刪除入口與確認流程保留。

### 訊息

一次性成功／失敗沿用Layout既有Toast（OpeningSuccess／OpeningError），移除Toolbar重複永久Alert。表單操作例外移至Toast並移除ModelOnly重複錯誤；欄位驗證保留Inline。預覽失敗只Toast。

持續狀態獨立：未入庫藍色Info、完成入庫綠色Success並顯示完成時間、持續警告黃色、Blocking紅色。這些是資料狀態，不是重複操作結果。

## Changed Files List／Diff Review

- `GTec.Infrastructure/Services/Inventory/InventoryOpeningQueryService.cs`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/OpeningBalancesController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Models/OpeningPresentation.cs`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Details.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Edit.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Index.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/_BatchActions.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/_OpeningSidebar.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/_Toolbar.cshtml`
- `GTec.Procurix.Web/Views/Shared/_Breadcrumbs.cshtml`
- `GTec.Procurix.Web/wwwroot/js/inventory/opening-balances.js`

共11個既有程式檔有差異；其餘3339個R10 Baseline檔案逐位元相同。Program、DB／SQL／Seed／Domain、Foundation Service（含取號、Update／Delete／Posting）、Ledger／Balance、Product／SKU、Asset、Excel Import、AI Capture、PWA及共用Layout／Drawer均保持原檔。

共用_Breadcrumbs只補OpeningBalances模組中文mapping，HTML結構與其他模組分支保持原樣。Controller原Action command（含Post及Delete）逐字相同。InventoryOpeningQueryService僅補人員呈現查詢，未改數量計算或庫存行為。

原表格使用的任意min-width class不在既有styles.css中；本版改成表格實際min-width及col寬度，不新增CSS樣式檔或修改共用Layout。

## Build Result／驗收範圍

所有CRUD修改完成後統一Web／Razor Build：**0 Errors、156 Warnings，Build succeeded**。
外部及Details inline JavaScript均通過node --check。
Static Verification：**57 PASS、0 FAIL**，覆蓋所有本輪指定分類；完整逐項證據見JSON。Diff全文已審查。

上述為編譯、語法、實作及靜態驗收，不冒稱真實站台／SQL Server／下載資料實測。

## 套用順序

1. 停止網站。
2. 套用本版Full ZIP，或使用既有同步腳本套用 `660_R11_Test.Procurix_OpeningBatchCrudUI_ChangedFiles_20261030.zip`。ChangedFiles根有VERSION及GTec專案目錄，不作Baseline。
3. Visual Studio建置Web並重新啟動，進入批次入庫清單確認Create／Edit／Details／Delete Modal。
4. 本版無SQL或Migration，無須重跑資料修正、重新匯入或Posting。

## 交付前自我驗收結果

| 項目 | 結果 | 證據／範圍 |
|---|---|---|
| 延續最新R10、無重建架構或Test Project | PASS | 現有工作樹；11個既有程式檔 |
| Create/Edit Input Addon、預覽、名稱保留、純導覽 | PASS | 既有KTUI CSS與API、靜態逐項核對 |
| Create/Edit共用Flow與Footer | PASS | 同一Edit/Model/Service；未改Domain限制 |
| Index中文Breadcrumb與10欄標準DataTable | PASS | 欄序、nowrap/sticky/link/scroll/小字級及工具核對 |
| 人員與時間正規化 | PASS | Profile/Employee姓名，無帳號Email回退；統一格式 |
| Details同版型、五段Sidebar、readonly分組、備註 | PASS | 對應區段均存在、無總數量 |
| Details明細欄寬／Dropdown icon／圖片Primary | PASS | 原業務欄位與計算保留，樣式靜態核對 |
| Details下載明細與工具順序 | PASS | 既有Controller/套件/查詢唯讀支援，無新架構 |
| Delete原Modal／Danger／確認／Cancel最右 | PASS | 原Domain與Action逐字／逐位元不變 |
| Toast與持續狀態訊息分工 | PASS | 移除重複Toolbar Alert，欄位Inline保留 |
| Web／Razor Build | PASS | 0 Errors、156 Warnings |
| JavaScript syntax check | PASS | 外部與inline均通過 |
| Static Verification | PASS | 57 PASS，0 FAIL |
| Changed Files Diff Review | PASS | 11檔差異及其餘3339檔原樣核對 |
| Full／ChangedFiles封裝 | PASS | CRC／內容／VERSION／範圍／路徑檢查通過 |
| DB Schema／Seed／Domain／Migration異動 | N/A | 本版禁止修改，相關檔案原樣，無新增SQL |
| 真實站台／SQL Server／下載資料實測 | N/A | 本輪指定Build／Syntax／Static／Diff；未連使用者DB，未宣稱實測PASS |
| 實際Posting／部署 | N/A | 不在本次範圍，未執行 |

Warnings屬既有nullable／obsolete、資源重複及NuGet audit等；本版沒有更新套件或擴張修復其他模組。
