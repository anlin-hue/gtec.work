# 660_04｜物料候選／主檔整理 Schema 修正與本機執行順序

## 確認結果

提供的2026/10/30 Schema Script不含 `prd.ProductSkuSourceAlias`、`inv.OpeningMaterialDecision`。R11的MaterialMatchingService.LoadAsync已查詢兩表，Entity/DbSet/Configuration存在，卻沒有對應正式編號SQL，因此是程式與Schema交付不同步。

已核對其他9個直接依賴表及本次必要讀取欄位存在。此結論來自你提供的Schema快照，並非連線查詢目前DB。

## 正式 SQL

`GTec.Infrastructure/Sql/660_04_MaterialReview_SourceAlias_Schema.sql`

只建立下列持久性物件，沒有改既有Product/ProductSku主檔：

- `prd.ProductSkuSourceAlias`：10欄，int IDENTITY主鍵、SourceHash唯一索引、ProductSkuId FK及索引、RowVersion與Audit欄位；CreatedAt的SQL Default依現有InventoryConfiguration.Audit設定SYSUTCDATETIME。
- `inv.OpeningMaterialDecision`：12欄，int IDENTITY主鍵、Batch/SourceSku/MatchedSku 3個FK、4個索引、SourceKind及Decision 2個Check Constraint。

IsActive的true是既有Entity初始化值，Model沒有SQL Default，因此未額外建立DF_IsActive。Decision.CreatedAt也沒有Model SQL Default，不擅自新增。FK均為No Action，對應原Restrict規則。

SQL使用Transaction、XACT_ABORT、schema application lock；物件已存在時核對欄位型別、長度、NULL、Scale、IDENTITY、PK、索引順序／唯一性／啟用、FK、Check與Default。結構不符會THROW並Rollback，不靜默覆寫或補欄。可在相同正確結構上重跑。

Check Constraint驗證使用一次性#temp表，讓同一SQL Server解析預期Check，再與現有定義比較，避免IN被系統展開成OR後誤判；該#temp表用完即刪除，不是新增業務Schema。

SQL沒有USE、固定Test/Production DB、CREATE DATABASE、Migration或業務資料寫入；tempdb僅用於#temp檢查的系統metadata。

## 執行順序

1. 停止網站，套用本版Full或ChangedFiles。
2. 在SSMS連到你要修正的環境，從資料庫下拉選單自行選擇目標DB。
3. 開啟並執行 `660_04_MaterialReview_SourceAlias_Schema.sql`。上傳的完整Schema Script僅供比對，不用重跑該份建庫／建表腳本。
4. 確認沒有SQL錯誤，輸出CurrentDatabase為你選擇的DB，Result為`660_04 schema verified`。
5. 輸出的ColumnCount應為：ProductSkuSourceAlias＝10，OpeningMaterialDecision＝12。
6. Visual Studio建置並啟動Web，重新進入「物料候選／主檔整理」。
7. 若Test與Production都需修正，分別選DB後各自執行；腳本不會替你切換環境。

如果Existing Object Guard回報不一致，保留完整錯誤與現況Schema再核對，不移除Guard或自行DROP既有物件。

## 驗證界線

- SQL／Entity／Configuration靜態對應：PASS。
- Microsoft ScriptDom語法解析（外層及2段動態DDL）：PASS，0語法錯誤；不是SQL Server實際執行。
- 目標DB實際套用：**待本機執行**。
- 修正後工作台實際載入：**待本機驗證**，未宣稱PASS，也不以N/A當成完成。

我們沒有連使用者DB、執行這份SQL、Migration或Posting。若本機仍出現其他Invalid Object，請提供實際錯誤；不預建未使用的未來Schema。
