# 639 期初盤點 Excel 智慧匯入（唯一 Baseline：638）

本版完成人工 Excel 欄位辨識與 Mapping；不使用 AI，不重寫正式入庫。
Build、SQL 執行、實際測試：依使用者指示，均未執行；不可將本文件視為驗收 PASS。

## 安裝

1. 保留目前 638 資料庫，先執行 `GTec.Infrastructure/Sql/20261001_213300_639_OpeningBalanceExcelImport.sql`。
2. SQL 只新增一張匯入 Session 表、FK、Index，不寫入商品、Opening Detail、Ledger、Balance 或測試資料。T-SQL 包含 Transaction / Rollback，可重跑；它是正式 Schema 升級檔，不是 Test Seed。
3. 覆蓋 639 程式，使用 Visual Studio 編譯／驗證。
4. 沒有 EF Migration；不要對本版執行新增 Migration / Update-Database。

## 操作

入口沿用 `/Inventory/OpeningBalances/Index`、`Inventory.Foundation.Manage`。

- 開啟 Draft 批次，按「Excel 匯入」，選擇 `.xlsx` 上傳。
- 選定單一 Worksheet 與 Header Row，再按「套用 Worksheet / 標題列」。系統以簡單標題別名規則預選，不合併多個 Worksheet。
- 每個 Excel 原始欄位可指定一個目標；每個目標最多一個來源欄位。至少 Mapping SKU／品名、儲位、數量。
- 按「解析並預覽」。預覽顯示原始列號、SKU、品名、規格、倉庫、儲位、數量、單位、成本、來源 Lot、Serial、Remark 與 Valid / Warning / Error 訊息；每頁 50 列。
- 按「確認匯入 Draft」。預設只匯入 Valid；Error 永遠跳過。
- 成本空白是 Warning。若確認可接受，請明確勾選「包含 Warning 列」。不勾選時 Warning 不匯入，並非因成本未知禁止後續正式入庫。
- 完成回到批次，顯示總列、成功、Warning、Error、跳過數量。匯入列都是 Draft / Blocking，之後仍走 638 檢查、人工確認與「確認正式入庫」。

## 對應規則

- SKU 精確代碼優先；其次 ProductCode（需唯一 SKU）、Barcode／ManufacturerPartNumber（需唯一）。最後才以唯一品名協助對應並標為 Warning。識別碼／品名歧義都是 Error，絕不建立物料。
- Excel 倉庫省略或空白時使用 Batch Warehouse；有值須精確對應該倉庫代碼／名稱。
- 儲位先用完整 LocationCode；其次同倉庫唯一 LocationName／SegmentCode。只接受啟用的 Level / Bin；不跨倉庫、不建立虛擬 000 Bin。
- 數量匯入 AvailableQuantity；其他三種庫存狀態先為 0，需時可在 Draft 人工調整。
- 單位省略時使用 SKU 基本單位；有值須對應該基本單位的代碼／名稱／符號。本版不做 Unit Conversion。
- 數量／成本沿用 638 ValidateAsync 的大於零數量、非負成本、四位小數與欄位容量規則。非空成本解析失敗是 Error。
- 數值儲存格以原始數值解析，文字型數字用小數點，逗號只接受完整千分位分組；避免將 `1,5` 誤當 `15`。SKU 字串則保留 Excel 格式（例如顯示前置零）。
- 公式只讀已儲存快取值，不重新計算。沒有快取值／Excel 錯誤值會標示 Error，請在 Excel 計算並儲存或貼上為值。
- Serial 驗證呼叫 638 核心，另將所選 Worksheet 所有重複 SKU／Serial 列標示 Error。
- Lot 沿用 638：正式 Lot 由 Posting 自動建立；Excel Lot 是現場標籤，保存於 SourceDescription，不建立第二套 Tracking 規則。
- SourceDescription 記錄 Session ID、原始檔名、Worksheet、原始列、匯入時間及來源名稱／規格／Lot／備註。超過 1000 字截短並標 Warning。ImportedBy 沿用明細 CreatedBy 與 Session CreatedBy／UpdatedBy。

## Session 與交易

`inv.OpeningBalanceExcelImport` 是小型暫存 Session，沒有大型 History UI 或永久檔案 Hash。
同一次 Session 以隨機 SessionKey 綁定建立者、批次、Mapping Revision。
確認時重新驗證目前主檔，拒絕過期、非本人、非 Draft、Mapping 已變更及已完成 Session。
Serializable + RowVersion 保障同次 Session 只提交一次；Draft 明細和 Session Completed 同一 Transaction 提交，失敗全部回復。
重新上傳會取得新的 Session，允許使用者明確再次匯入同檔案；不作跨 Session 的永久內容去重。

原始 Excel 不保存成實體檔案；解析資料暫存 DataJson。Session 有效期 2 小時，成功後清除 DataJson / MappingJson；後續上傳也會清除已過期 payload，保留小型來源／匯入結果 metadata。
有 Excel Session 的空批次不能直接刪除，請使用「取消批次」保留追溯；FK 使用 Restrict。

## 範圍與限制

- 沿用 ClosedXML 0.105.1，沒有新增套件。支援 `.xlsx`；`.xls` 請先另存為 `.xlsx`。
- 上傳最多 10 MB，ZIP 解壓內容最多 64 MB／5000 項，最多 30 Worksheets；每張最多 100 欄、2000 資料列及 50 列標題區；活頁簿最多 10000 非空列。
- Preview 與 Confirm 會逐列呼叫既有驗證；大批資料可拆檔，沒有新增大型 Matching Engine。
- Posting 方法、Ledger / Balance Domain、637 No-Opening Policy / Test Operation Service、appsettings、Purchase / Project 均保持原樣。
- Excel Import 不建立 Ledger、不更新 Balance、不直接 Posting、不新增 Product / SKU。
- 未做圖片 AI、OCR、PWA、掃碼、一般庫存入出庫匯入、Inventory 重構。

## Schema

新增表：`inv.OpeningBalanceExcelImport`（int Identity PK）。
新增 FK：OpeningBalanceBatchId → inv.OpeningBalanceBatch.Id，DeleteBehavior.Restrict / SQL NO ACTION。
新增 Index：SessionKey 唯一；OpeningBalanceBatchId + CreatedAt；ExpiresAt。
RowVersion 為 SQL Server rowversion；Audit 欄位沿用既有命名與 string User ID。
既有表沒有新增／刪除／改型別欄位；FK、Index、Constraint 不取消。
EF Migration：無；正式 T-SQL 如上。
