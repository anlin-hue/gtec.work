# 658 R03 Numbering Audit Summary — Phase 1

基準：使用者本次上傳的 WarehouseFoundationListHeaderClosure 完整包（檔名含 (1)），已驗證 VERSION=658、3258 entries、ZIP CRC 完整。此報告為來源靜態巡檢，未執行 Build／Run／Runtime Test／SQL；不宣稱已完成併發執行驗證。

## 全專案盤點

| 模組 | Number Format | Preview | Sequence Storage | Allocation Timing | Transaction | Risk | 本次修改 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Documents | HR-REG／FIN-POL／PPT／FRM-category／GEN／SOP／SOPS + D3；Year=0 | 新只讀 Preview | com.NumberingSequence (DocType,Year)；最大正式號 | 正式 Create 重算 | Serializable＋UPDLOCK/HOLDLOCK；Sequence、主檔、初版同交易 | 歷史 CurrentNo 空號不回補；外部檔案補償可能失敗 | 是 |
| Product | CategoryCode-D5 | 原只讀計算共用 | ProductCode 最大值，無新增 Sequence | Auto Create 重算；Manual 唯一驗證 | Serializable＋Transaction app lock，Product／SKU／Profiles 一起保存 | 非本流程的手動 Edit／外部 DB 寫入仍受既有唯一保護 | 是 |
| Announcement | CategoryCode_D5 | 原只讀計算共用 | AnnouncementCode 最大值 | Auto Create 重算；Manual 保留 | Serializable＋Transaction app lock；主檔／附件關聯同交易 | 上傳準備檔案在號碼交易外，清理失敗保留 metadata；實體路徑可採準備階段候選碼，正式關聯以 Id 為準 | 是 |
| Asset (IT) | Company-Category-YYMonthCode-D3 | 只讀 max(正式最大,LastSequence)+1 | AssetNumberSequence (Company,Category,Year)＋Assets | Auto Create 重算；Manual 保留 | Serializable＋Asset 共用 Transaction app lock；Sequence＋Insert 一次 Save | 未填日期仍用當日編號、不補寫購買日期；上限999 | 是 |
| General Asset | 同既有 Company／Category／年月規則 | 同上 | 同上 | 同上 | 與 IT 共用同一鎖，避免兩入口競爭 | 上限999、手動號仍 Unique Validation | 是 |
| Bid Project | yyBxxx；B/D 共用最大流水 | 原 GetNextBidProjectNoAsync 只讀 | Projects 的 B/D 共用最大值 | 新 BIDDING Create 重算 | Serializable＋Transaction app lock；主檔／status／members 同交易 | 原 Agent workspace 正式化外層交易可能含外部檔案轉移，保持既有流程並列 Follow-up | 是 |
| Purchase Request | PR-accountingCode-yyyyMMdd-D3，全公司每日共用 | 無人工取號 Button | 當日正式 RequestNo 最大值 | Create／Clone 內計算 | PurchaseRequestService Serializable＋Insert＋Commit | 有 Serializable；並行壓力／死結重試尚待操作驗證 | 否，參考 |
| Warehouse Bin | BIN-D4；Year=0 | 無人工取號 Button | INV_BIN NumberingSequence | CreateAsync 內遞增 | Serializable＋UPDLOCK/HOLDLOCK、Bin／Movement／Audit 同交易 | 已符合基本 Closure | 否，參考 |
| Capture Formal Receive | Prefix-Padding（INV_RECEIVE） | 無人工取號 Button | NumberingSequence | Receive posting 同交易內 | 現有正式 Transaction＋sequence update lock | 已有完整 Posting 邊界 | 否，參考 |
| Vendor Discovery | AGV-yyMMdd-D3 | 無人工取號 Button | 正式 SearchNo 最大值 | CreateDraftAsync | Serializable＋Insert＋Commit | 日期使用既有 Now／UTC 混用，併發／跨日另驗證 | 否，參考 |
| Purchase Order | PO-yyMMdd-D3 | 無人工取號 Button | 日內 PONo 最大值 | ProcurementCasesController 轉單 | Serializable，分供應商建單同交易 | 仍需 Phase2 檢查全部入口是否一致；未 Runtime Verify | 否 |
| PAY | PAY-yyMMdd-D3 | 無人工取號 Button | DailyNumberingSequence；採購／電子請款共用 | NextAsync 自行提交，Caller 再 Insert | generator Serializable Commit；Entity Insert 在外 | **Potential Empty Number Risk**；新增失敗已消耗號碼 | 否，Phase2 |
| Receipt | RCV-yyMMdd-D3 | 無人工取號 Button | ReceiptNo Max+1 | 收貨時計算 | 所查 ReceivePurchaseOrder 路徑未見 Serializable／Update Lock 對號碼保護 | **Concurrency Risk**；Phase2 補原子交易與鎖 | 否，Phase2 |
| ISO Record | FormCode-FormName-Reference-yyyyMMdd-D3 | 無人工取號 Button | SourceDocument／Reference／Date 的 SequenceNo Max+1 | Normalize 時在 BeginTransaction 前計算 | 後續才開 default Transaction | **Concurrency Risk**；唯一檢查與計算都在交易前 | 否，Phase2 |
| Project Budget | Manual BudgetNo；Clone 使用既有版本尾碼 | 無人工取號 Button | BudgetVersion 最大值屬版本，不是本次 Entity Number Sequence | Manual Create／Clone 版本流程 | 未見 Number Allocate 專屬交易 | VersionNo／BudgetVersion 排除本次，不改人工 BudgetNo／業務版本 | 否 |

## 實際來源

- GTec.Infrastructure/Services/Documents/InternalDocumentService.cs；GTec.Procurix.Web/Areas/Documents/Controllers/DocumentsController.cs
- GTec.Procurix.Web/Areas/Product/Controllers/ProductsController.cs
- GTec.Procurix.Web/Areas/Portal/Controllers/HomeAnnouncementsController.cs
- GTec.Infrastructure/Services/GeneralAssets/AssetService.cs、GeneralAssetService.cs
- GTec.Infrastructure/Services/Project/ProjectService.cs；GTec.Procurix.Web/Areas/Project/Controllers/ProjectsController.cs
- GTec.Infrastructure/Services/Procurement/PR/PurchaseRequestService.cs
- GTec.Infrastructure/Services/Inventory/WarehouseBinService.cs、Capture/CaptureFormalReceiveService.cs
- GTec.Infrastructure/Services/AgentTools/VendorDiscoveryService.cs
- GTec.Procurix.Web/Areas/Procurement/Controllers/ProcurementCasesController.cs（PO／Receipt／PAY）
- GTec.Procurix.Web/Infrastructure/Numbering/DailyDocumentNumberGenerator.cs；Areas/ElectronicForms/Controllers/PaymentRequestsController.cs（PAY）
- GTec.Infrastructure/Services/Iso/IsoRecordArchiveService.cs
- GTec.Infrastructure/Services/Project/ProjectBudgetService.cs

## 全 Solution 搜尋

搜尋 Source／Razor／專案 JS（不將 ThemeReference、vendor library 計為業務程式），涵蓋下列全部指定字串。出現次數不代表人工取號功能數；SortOrder、RoundNo、Execution、Version、附件序號等已依業務排除。

| Keyword | occurrences |
| --- | ---: |
| `GenerateNumber` | 14 |
| `GenerateCode` | 2 |
| `GetNext` | 19 |
| `NextAsync` | 12 |
| `NumberingSequence` | 70 |
| `DailyNumberingSequence` | 10 |
| `CurrentNo` | 37 |
| `LastSequence` | 12 |
| `SequenceNo` | 54 |
| `DocumentCode` | 308 |
| `ProductCode` | 100 |
| `AnnouncementCode` | 71 |
| `AssetNo` | 259 |
| `ProjectNo` | 664 |
| `MAX(` | 0 |
| `OrderByDescending` | 459 |
| `Serializable` | 69 |
| `UPDLOCK` | 11 |
| `HOLDLOCK` | 11 |

人工取號相關 Views：

- GTec.Procurix.Web/Areas/GeneralAssets/Views/Assets/Create.cshtml
- GTec.Procurix.Web/Areas/GeneralAssets/Views/Assets/_AssetFormPartial.cshtml
- GTec.Procurix.Web/Areas/GeneralAssets/Views/Assets/_AssetFormScriptsPartial.cshtml
- GTec.Procurix.Web/Areas/GeneralAssets/Views/GeneralAssets/Create.cshtml
- GTec.Procurix.Web/Areas/GeneralAssets/Views/GeneralAssets/_AssetFormPartial.cshtml
- GTec.Procurix.Web/Areas/GeneralAssets/Views/GeneralAssets/_AssetFormScriptsPartial.cshtml
- GTec.Procurix.Web/Areas/Portal/Views/HomeAnnouncements/_HomeAnnouncementFormPartial.cshtml
- GTec.Procurix.Web/Areas/Product/Views/Products/_Form.cshtml
- GTec.Procurix.Web/Areas/Project/Views/Projects/_ProjectFormPartial.cshtml

未發現需要另行修改的第六組人工取號模組；IT／General Asset 為同一組兩入口。Stock Lookup 的 BIN 數字 Input 是查詢，不是取號，未納入占號政策。

## Copy／Clone／Edit

- IT／General Asset 既有 Copy 清除 AssetNo；本次選 AutoNumber=true，Create 重新 Allocate。手動改碼可切回 Manual。
- Project 的 CloneProjectMembers 屬 Bid→Formal 轉換，原 B→D 同一流水及成員複製不變，不當作新的 Bid Create。
- Product／Announcement／Documents 未發現另立的 Entity Clone 人工取號入口；不新增 Clone。
- Edit／Update 不重新 Allocate；原手動編碼及 SOP Immutable Code 規則保留。

## Phase2 待辦（本次不改）

1. PAY 將 Daily Generator 占號與正式 Entity Insert 放入同一交易；涵蓋採購及電子請款 Caller。
2. Receipt 原子取號／正式收貨寫入、併發鎖及 Unique Retry 巡檢。
3. ISO Record 在正式 Archive Transaction 內重新 Allocate，避免交易前 Max+1。
4. PO／PR／Vendor Discovery 等已有交易路徑的壓力測試／死結策略與日期基準巡檢。
5. Bid Agent workspace 正式化外部檔案移轉的交易長度，另案規劃；本次不重做其 Workflow。

本次不重設 Sequence，不回補歷史空號，不調整 DB Schema、Seed、Migration 或 Snapshot。
