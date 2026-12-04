# 642：重複物料候選、人工對照與基本資料清理

基準：交付的 641 完整專案。VERSION = 642。日期：2026-10-02。
本版沒有執行 Build、測試、SQL Server 升級或實際 AI API。下列驗證項目由使用者在 Visual Studio／測試資料庫執行。

## 套用與入口

1. 覆蓋完整包，或將 ChangesOnly 包相同相對路徑覆蓋到完整的 641 專案；異動包根目錄有 VERSION，沒有多包一層專案目錄。
2. 在已完成 641 Schema 的應用程式資料庫執行 `GTec.Infrastructure/Sql/20261002_111500_642_MaterialReview.sql`。
3. 執行 `GTec.Infrastructure/Sql/20261002_111600_642_CheckMaterialReview.sql` 查閱欄位、FK、Index、Check Constraint。
4. 主檔整理入口：`/Inventory/MaterialReview/Index`。Opening Batch 工具列也提供入口。
5. Excel Preview 每列、圖片 Preview 每列、Opening 明細三點選單提供物料判斷入口。圖片候選需先儲存修正，再進入比較頁。

## 比對與人工決定

- 比對使用 Unicode NFKC、前後空白、連續空白及不區分大小寫的比較鍵，不會在比對時改寫正式文字。
- 優先精確 SKU，再查既有 ProductCode、Barcode／ManufacturerPartNumber。ProductCode 若有多個 SKU，或其他識別碼不唯一，必須人工選擇。
- 名稱相符、名稱與規格高度相似、規格相符且名稱相近、名稱相近，構成規則式候選。名稱比較使用字元雙連字組 Dice 相似度，不使用外部 AI。
- 名稱完全相同加規格完全相同為高度疑似；只有名稱相同仍為可能重複。名稱 >= 0.90 且規格 >= 0.85、規格相同且名稱 >= 0.45 也列高度疑似。名稱 >= 0.70 提供可能候選。
- Unit／Brand／Model 顯示核對依據，型號或單位不同會提示。分數是規則評分，不是 AI 正確率或自動合併依據。
- Master 清單包含停用物料的候選，保留正規化 SKU 衝突的高風險提示；Import 只可使用啟用且為庫存品的目標。
- 比較頁顯示前 10 個候選；清單候選數為全部符合規則的數量。可另搜尋正式 SKU／品名／規格。
- 人工決定支援 UseExisting、KeepCurrent、SameMaterial、NotDuplicate；保留目前物料仍須有明確 SKU。SameMaterial 只是對照，不合併 Product／SKU，不搬移庫存。
- 精確 SKU 配到的來源若有品名／規格不一致，或另有高度疑似候選，Import 列需人工確認。無 SKU／只有名稱相似時不會自動指定物料。
- NotDuplicate 只排除目前來源與指定候選，並保留紀錄；來源或目標內容變更後需重新判斷。若排除原對應目標，必須另行指定或明確保留才能匯入。
- 每次保存會重新讀取來源與目標，核對畫面版本／目標快照。來源、Mapping／Revision、圖片狀態、Draft 狀態或主檔已改變時拒絕過期確認。

## Alias／處理紀錄

641 沒有可直接沿用的通用物料來源 Alias，因此新增最小來源對照。既有 Unit.Aliases 與 VendorProductCode 的用途不變。

- Alias 必須由具 `Product.Products.Edit` 權限的使用者勾選，且只在 UseExisting／SameMaterial、可編輯來源時建立。
- 至少有來源 SKU 或品名；只重用精確「SKU＋名稱＋規格＋Unit」四欄正規化組合，包含空欄。不是全域只按名稱模糊匹配。
- Brand／Model 是候選及確認快照欄位，不加入四欄 Alias 鍵，讓 Excel 與圖片可以共用相同來源對照。
- Alias 指定正式 SKU，不建立新 Item。Alias 與目前精確 SKU 指向不同主檔時仍需人工確認。
- 相同有效來源已指向另一 SKU 時拒絕直接覆寫；可先明確停用，再經新的人工確認重新指定。狀態調整有 RowVersion 與基本紀錄。
- 人工紀錄保留原始來源值、來源位置、原 SKU、目標 SKU、決定、確認人及 UTC 時間；Draft 的替換與判斷紀錄使用同一 Serializable 交易。
- Master 比較頁的確認只記錄／建立明確 Alias，不改其他主檔或既有 Draft。更改某筆 Draft 必須由該筆明細進入確認。
- Batch 已有處理紀錄後不允許直接刪除，應沿用取消批次以保留追溯。FK 全部 Restrict／NO ACTION。

## Draft 與 Posted 邊界

- Draft／PendingReview／Confirmed 明細，且 Batch = Draft，才可由本版指定另一 SKU。
- 新舊 SKU 的 BaseUnitId 必須相同；本版不做數量轉換。既有 Lot 若屬其他 SKU 拒絕替換。
- 替換前沿用 Inventory Foundation 的 Tracking／儲位／數量驗證；替換後由既有 UpdateItemAsync 標記 Draft／Blocking，要求重新檢查再 Posting。
- 保留目前 SKU 不會用新增明細的驗證方式誤判自身序號重複。
- 非 Draft／Posted 的 Opening 明細只能追加判斷紀錄，不替換 SKU、不建立 Alias、不清理欄位。
- 不改 Ledger／Balance，不調整歷史數量；已匯入或辨識中的圖片候選不可改寫，應進入其 Draft 明細或 Posted 追溯頁。

## 基本清理

比較頁顯示每個 Before／After，經明確確認才套用：

- Master：SkuCode、SkuName、ProductName、SpecificationSummary、ModelNumber 的空白、NFKC 基本正規化；SkuCode 轉大寫。清理後檢查長度與其他 SKU 的正規化衝突。
- ProductName／SpecificationSummary／ModelNumber 為同 Product 共用欄位，畫面會提示對其下 SKU 顯示的影響。Unicode NFKC 也可能改變相容字元，請逐欄檢視差異。
- 圖片候選：SKU、品名、規格、單位；清理後取消 IsReviewed、圖片標記 NeedsReview，再由既有 Preview 確認。
- Draft：SerialNumber／SourceDescription 的基本空白正規化；沿用既有 UpdateItemAsync 及重新檢查機制。
- Excel 原檔保留不改寫，Matching 使用相同清理比較鍵；人工對照後回 Preview 再確認匯入。

不自動改寫品名含義、規格內容，不刪除正式物料，不合併主檔，不批次改歷史庫存。

## 共用 Import Pipeline

`OpeningExcelImportService.EvaluateAsync` 呼叫 `IMaterialMatchingService`，同一路徑同時處理 Excel 與 640 圖片候選。
641 PWA 只是既有圖片的採集來源，其後辦公室辨識結果自然走相同 Pipeline，沒有另外建立 PWA Matching。

人工結果重新套入 Preview／Confirm 的伺服器端驗證；數量、單位、Warehouse／Location、Lot／Serial、nullable Cost 仍走 639／638 既有規則。
人工確認／Alias 訊息會顯示為 Warning；使用者需沿用既有「包含 Warning」選項才能匯入這些列。Error 不匯入。
Excel 與圖片 Confirm 仍只建立 Opening Draft，不直接 Posting、建立 Ledger 或更新 Balance。

## Schema 與 T-SQL

| 表 | 用途 | PK／FK | Supporting Index |
| --- | --- | --- | --- |
| prd.ProductSkuSourceAlias | 精確來源人工對照 | Id int identity；ProductSkuId → prd.ProductSku.Id，NO ACTION | SourceHash unique；ProductSkuId |
| inv.OpeningMaterialDecision | 人工確認、排除、清理及 Alias 狀態紀錄 | Id int identity；OpeningBalanceBatchId → inv.OpeningBalanceBatch.Id；SourceSkuId／MatchedSkuId → prd.ProductSku.Id，均 NO ACTION | SourceKind＋SourceReference＋SourceHash；BatchId＋CreatedAt；SourceSkuId；MatchedSkuId |

兩張新表、兩個 PK、四個 FK、六個非 PK Index、兩個 Decision Check Constraint。Alias 有 RowVersion，Audit User 字串長度沿用 450。
既有 Product／SKU／Inventory 表沒有新增欄位。沒有新 EF Migration／Snapshot；只有 DbContext／EF Configuration 對應新表。

- Upgrade SQL：正式 Schema 升級用途，非 Test Seed；會建立表／約束／Index，不新增任何業務列。Transaction＋XACT_ABORT，錯誤 Rollback；成功 Commit。已完成 641 Schema 時可重跑，既有 642 定義不符時拒絕，不破壞性重建。Production 正式升級可使用，請依正常資料庫部署作業執行；本次尚未實際執行。
- Check SQL：只讀 Metadata，沒有新增列，不需要 Transaction／Rollback，可在 Production 查閱。
- 本版沒有新增 committed fixtures 或可直接改寫正式庫存的 Test Seed。

## Visual Studio／測試環境驗證清單（尚未執行）

1. Build Solution，確認介面／DI／Razor 編譯與 Main Entry。
2. 在測試資料庫升級、重跑 Upgrade SQL，再跑 Check SQL；欄位、FK、Index、RowVersion、Check 檢查結果應為 PASS。
3. 精確 SKU 與主檔一致可正常預覽；相同／近似名稱及規格顯示候選、評分及核對理由；同正規化 SKU 不自行取其中一筆。
4. 無 SKU 來源可人工搜尋／指定，不能只靠名稱自動指定。UseExisting／SameMaterial 後回 Excel／圖片 Preview，確認數量／單位／Tracking 仍被驗證。
5. 來源值、Mapping、目標主檔或 Draft 已修改時，舊畫面確認應拒絕。
6. NotDuplicate 後候選依該來源排除，沒有自動修改主檔；後續再次明確選擇可保存新決定。
7. Alias 建立、重用、停用、衝突拒絕及停用後重新指定；權限不足不可保存 Alias 或套用 Master 清理。
8. Draft 指定同單位 SKU 後變 Draft／Blocking；不同單位／Lot 所屬不同 SKU／不符 Tracking 應拒絕。Posting 前需重新檢查。
9. Posted 明細確認只追加紀錄，原 Detail／Ledger／Balance 不變；原 Posting／Reversal／重複 Posting 保護照舊。
10. Master／圖片／Draft 清理需先看差異；清理無效或版本衝突時整筆 Rollback，圖片需再次人工確認。
11. 641 拍照、離線 Queue、Retry Idempotency、回辦公室批次 AI／Preview／Import 行為保持。
12. 637 No-Opening Regression：沒有 Opening Batch，Receive 10／Issue 4，Balance = 6。

所有上述驗證均應在測試資料庫使用 Rollback 或完整 Cleanup，不留下 committed fixtures。沒有執行結果，不以 PASS 代替尚未驗證。
