# 660 R05 — 大園期初盤點 Review／ReadyToPost／Posting 修正

日期2026-10-27。VERSION=660，Revision=R05。唯一Baseline為已交付660 R04；開工前3301個工作樹檔案與R04完整ZIP逐位元一致。沒有使用舊658／659／R03重新建樹。

## 結論

程式修正及Static Verification已完成，.NET 10 Web／相依專案／Razor Build成功，0 Error；有83 Warning，包含既有nullable／obsolete／NuGet套件稽核警告（NU1902／NU1903，沿用Baseline）。本版不更新套件或擴大Cleanup，實際編譯輸出附Build log。

**目前資料仍不能直接Posting。** 最新DB快照201筆，189 Draft、12 PendingReview、196 Warning、5 Blocking；五筆136、139、140、141、142全部缺真實尺寸／型式所對應的正式SKU。既有流程沒有可操作的Excluded Service，不能擅自排除或先入帳196筆。依本版允許的等待現場分支保留Draft／Reviewing，未聲稱資料已ReadyToPost、已Posted或正式庫存已產生。

五筆與十二筆的逐列ItemId、Excel Row、SKU、Location、Bin、數量、Status、ValidationMessage及原因見`660_R05_PrePostingAudit_20261027.md`。資料只讀自`results(20261027-083530).zip`，未連線使用者DB。

## 實際修正

1. Prepare原先會將技術驗證通過的PendingReview直接改Confirmed。新增共用Service阻擋，列出尚待人工確認的ItemId；不替代現場判斷。一般Draft仍沿用原驗證後確認的規則，Capture一般正式入庫不另造流程。
2. 開放既有ConfirmItemAsync在Draft或Reviewing執行；Controller加批次歸屬檢查後呼叫它。補上原KTUI三點選單的「逐筆確認」入口與防偽POST表單。
3. 補既有SetBatchStatusAsync的「開始審核」入口；UI在Reviewing才提供Prepare，ReadyToPost才提供原正式入庫Modal。共用Prepare仍保留既有Draft入口供其他既有呼叫者，沒有重寫Formal Receive。
4. Check不會確認PendingReview，並保留待現場確認訊息與成本Warning。已Confirmed的明細若當前主檔驗證失敗，先退PendingReview再存Blocking；若Batch原ReadyToPost則退Reviewing。避免Confirmed不能存Blocking的Check Constraint衝突，也避免UI顯示過期通過狀態。
5. Opening Detail／SKU Picker／選取後Spec資訊改為優先顯示正式SkuName，再fallback Product.SpecificationSummary；避免Review時只看Product層共用規格而無法辨別SKU。
6. PostCore增加不可缺操作人員的檢查，保證成功Posting能留下PostedBy。其餘Lot／Transaction／Balance writer與R04逐位元相同。
7. 依本版零庫存顯示定案，Desktop清單無正式庫存時顯示0及既有NoStock Resource。加入只讀DTO HasStock，防止Layer／Bin原本刻意空的Totals陣列被誤判為零庫存；有正式庫存顯示材料種類數，Detail沿用分SKU／狀態／BaseUnit數量。沒有擴充Stock Lookup搜尋或改R04條件。
8. 增加OpeningBalances根路徑Alias，保留既有/Index路徑，兩者到同一清單與相同Foundation權限；未新建頁面。

沿用OpeningBalances成熟View的KTUI menu／kt-menu-link／kt-modal／form屬性，未新增CSS或UI框架，未改Sidebar／Breadcrumb／Page Tab／Stock Lookup Search Header。Opening頁原有中文文字模式保持，Stock NoStock沿用既有Resource與boot key，沒有新的庫存狀態碼。

## Service Call 與狀態路徑

| UI | Controller Action command | 正式Service／保護 |
| --- | --- | --- |
| 執行批次檢查 | Check | CheckBatchAsync，所有非Excluded明細驗證；不確認PendingReview |
| 開始審核 | Review | SetBatchStatusAsync(Draft→Reviewing) |
| 逐筆確認 | ConfirmItem | 核對Item屬本Batch，再ConfirmItemAsync，重新Validate |
| 確認明細，待正式入庫 | Prepare | PrepareBatchAsync；PendingReview必須先人工處理，無有效明細或Blocking拒絕 |
| 正式入庫確認Modal | Post | IInventoryFoundationService.PostAsync→既有PostCoreAsync(transactionType=OpeningBalance) |
| 撤回確認 | Reopen | ReopenBatchAsync；既有Confirmed→PendingReview、Batch→Draft |

Controller保持Inventory.Foundation.Manage、POST AntiForgery與既有business error處理，不直接寫Lot／Transaction／Balance或直接改Status。

## Posting Static Verification

- SKU：ProductSku存在且Active，Product Active且IsStockItem，SKU BaseUnit存在且Active。
- Level：既有InventoryLocationValidationService驗證有效、Active、LocationType=Level、屬批次Warehouse且Warehouse Active。
- Bin：有Bin時必須Active／IsActive、CurrentWarehouseLocationId等於Item Level。Retired／Unassigned／搬離箱子不可Posting。
- Qty：非負、精度與容量限制，四種狀態總量>0；序號管理規則保留。
- 成本：UnitCost NULL只設Warning，不丟出缺成本錯誤，Confirm／Ready／Post都可通過Warning。
- Draft Lot=NULL合法。Post每筆建立`OB-{BatchId}-{ItemId}`來源Lot，先儲存Lot Id及Item來源，再新增正數狀態Transaction與同維度Balance；不是假造現場批號。
- 現有Balance writer是**每個全新來源Lot新增Balance**，不是跨既有Lot做Upsert。此作法符合目前Lot維度；本版不重寫成另一套Upsert。
- 每個非零狀態用原InventoryCodes：Available／PendingInspection／Damaged／Scrap。TransactionType=OpeningBalance並保留BatchId、ItemId、Lot、SKU、Level、Bin、Status、Quantity、UnitCost。
- 所有SaveChanges在同一Serializable交易內，最後才Posted Batch；任一步失敗，交易owner不Commit而由Dispose回復。若借用外部交易，仍要求Serializable且由原caller提交，Controller此路徑沒有外部交易。
- 防重複：ReadyToPost gate、Confirmed／Excluded gate、同倉INITIAL已Posted gate、RowVersion、來源Lot唯一性及OpeningBalanceItemId＋InventoryStatus唯一索引保留；併發可能有deadlock／concurrency拒絕，失敗交易回復，不會部分消耗Lot後沒有交易。
- Ready後到Post仍重新Validate，不只相信舊ValidationStatus。不能直接用Controller或Data SQL繞過。
- Posted Item／Transaction不可變、原Reversal語意、InventoryLotId必填與全部庫存維度未改。

本節為源碼與既有Schema Constraint／Index核對，不假裝在使用者SQL Server測過交易、鎖定或Rollback。

## DB／SQL

沒有Schema／Data SQL、Migration、Snapshot或Domain變更。新增的`GTec.Infrastructure/Sql/660_R05_DayuanOpening_PostingVerification_ReadOnly_20261027.sql`是使用者明確要求的**唯讀驗證Query**，不是660_03 Schema，也不UPDATE狀態、不執行Posting。

該Query限定OB-DY-660-20261027：Header及稽核、201筆來源、每筆來源Lot、非零狀態Transaction與Balance全維度比較、重複來源／孤立Lot、按SKU／Level／Bin／Status／Unit庫存、指定Stock Lookup驗收目標。以Microsoft SQL Server ScriptDom做語法解析成功，未連DB／未執行SQL。

## 交付前自我驗收結果

| 項目 | 結果 | 證據與限制 |
| --- | --- | --- |
| R04唯一Baseline、VERSION660／R05 | PASS | 起始全檔位元比對、最終Diff Review |
| 5 Blocking逐筆定位 | PASS | 136／139～142，SKU NULL，真實尺寸未定；全在原12筆內 |
| 不猜規格、不假SKU、不自動排除 | PASS | 未改資料；Unsupported Excluded維持等待分支 |
| 12 PendingReview／196 Warning | PASS | 分列技術可驗證與現場待確認，不批次強制確認；成本NULL Warning保留 |
| SKU／Unit／Level／Bin／Qty／DraftLot | PASS | 201筆Snapshot核對；5筆SKU及單位待補列明，沒有當作驗證通過 |
| Review／Ready走既有Service | PASS | Confirm／Prepare路徑、Pending保護、UI入口逐項核對 |
| Post走既有PostAsync | PASS | Writer除actor前置檢查外與R04同位元 |
| Lot／Transaction／Balance維度 | PASS | OB來源Lot、OpeningBalance狀態分列、Save順序及唯一索引核對 |
| Serializable／防重複 | PASS | 原交易owner與RowVersion／unique source保護保留 |
| 原R04 Stock Lookup不回歸 | PASS | Query除只讀HasStock投影外同位元；48個前端state案例、192個visibility gate與4個Empty案例通過 |
| 零庫存0／NoStock與非零辨識 | PASS | 正式JS stockSummary的7個fixture通過，不混單位／狀態 |
| Web／Razor Compile | PASS | .NET SDK10.0.100，實際Build成功、83 Warning、0 Error |
| 唯讀驗證Query語法 | PASS | SQL Server ScriptDom Parse；無SQL執行 |
| 正式Review／Ready狀態轉換實測 | N/A | 由使用者本機操作；目前五筆缺現場資料，按允許規則保留未入帳 |
| Browser Posting／Posting後實際數量 | N/A | 由使用者本機Test DB執行，Work未連線或Posting |
| DB／Schema／Domain／舊SQL／Capture／Reversal／Sidebar | PASS | Diff確認未修改；唯一新SQL為只讀驗證 |
| Full／ChangedFiles ZIP | PASS | 打包時CRC、Repo相對路徑、VERSION及同檔一致性檢查 |

未發現尚未處理的本版程式靜態Blocking Issue。資料上的5筆Blocking與7筆人工事項仍存在，必須先取得現場資訊；本報告的PASS不代表這些資料已完成Review，也不代表已可Posting。

## 附件

- PrePostingAudit.md／json：最新DB快照逐筆清單與201筆核對。
- PostingOperations.md：本機操作順序、等待與驗收步驟。
- ServiceStaticVerification.json：24項實際源碼／Diff／Build核對。
- Build.log／SqlSyntaxCheck.log：實際Compile與唯讀Query語法解析輸出。
- ChangedFiles.md：精確異動路徑。

不需要執行任何Schema或Seed更新。完成後由使用者本機Review／Posting驗收，未部署、未啟動網站、不繼續下一版。
