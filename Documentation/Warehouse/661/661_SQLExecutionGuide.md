# 661_01 Excel 資料收集資料庫支援

本版需要這一份新 SQL：`GTec.Infrastructure/Sql/661_01_ExcelCollection_CaptureSupport.sql`。
不指定資料庫名稱；由使用者在 SSMS 選定 Test 或正式 DB。沒有 EF Migration、Update-Database 或自動 Migration。

## 必要原因

既有 OpeningBalanceExcelImport 強制綁批次且資料有到期機制，不能作為無批次的永久原始來源。661 沿用 Capture Import／Session／Draft 與 FileMaster，不建立第二套 Entity／Staging Table。

既有 Capture 結構尚無完整 Excel 原始欄位／驗證結果保存位置，且 Session／Draft Source Check 不接受 Excel，所以補最小必要支援。

## 異動

- inv.CaptureImportBatch：新增 nullable DataJson nvarchar(max)、UpdatedAt datetime2(7)、UpdatedBy nvarchar(450)。
- inv.InventoryCaptureDraft：新增 nullable SourceDataJson nvarchar(max)。
- 兩個既有 Capture Session／Draft Source Check：只擴充 Excel，原有四種來源保留；其他 Constraint 不變。
- CaptureImportBatch：Excel-only SessionId filtered unique index，確保每個 Excel Session 一份 Import 紀錄。
- CaptureImportFile：FileHash 非唯一索引；相同 SHA-256 不阻擋重複上傳。
- 沿用現有 PK／FK，核對必要既有 Session／FileMaster FK；不新建業務表、不改 Product/SKU 或庫存 Schema。

既有來源 Constraint 必須符合已知原版或661版，才允許更新。欄位型別／索引／FK若不同則 THROW 並 Rollback；不要跳過 Guard、刪表或停用 Constraint。

## 執行順序

1. 停止網站。
2. SSMS 選取本次要更新的 DB，執行 `661_01_ExcelCollection_CaptureSupport.sql`。
3. 確認 CurrentDatabase 是你選的資料庫，Result 為 `661_01 schema verified`。
4. 套用661 Full或相對660 R14的ChangedFiles，重新建置 Web 並啟動。
5. 開啟 `/Inventory/OpeningExcelImport/Index`，下載範本，執行本機 UAT。

Test／Production 各自需要此功能時，分別選擇DB各執行一次。SQL可重跑；不需要為本版重跑舊盤點、期初開帳、660資料修正或舊637測試資料SQL。
若提示必要 Capture／FileMaster物件缺失，請保留完整訊息確認環境版本，不要自行以舊SQL覆蓋。

## 驗證界線

SQL外層、四段動態新增欄位DDL、兩段展開的Source Check DDL，已以Microsoft ScriptDom解析，7段皆0語法錯誤。未連線至使用者DB，未執行SQL。
實際套用、權限、Storage連線與站台操作待使用者本機驗證。
