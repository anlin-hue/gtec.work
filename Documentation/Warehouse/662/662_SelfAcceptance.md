# 662｜SKU Code 標準化與安全重編碼交付

沿用目前既有 661 R09 工作樹直接修改，未解壓 Baseline。根 VERSION 與實際 Web 專案 `GTec.Procurix.Web/VERSION` 均為 662。原工作目錄名保留，並非回退版本。

## 問題與修正

原本新增 Product 的第一個 SKU 直接採 ProductCode；編輯 Product 還會把預設 SKU 改回 ProductCode。另有手填 SKU 與主檔清理改碼入口。662 集中為 Domain `SkuCodeRules`，唯一格式 ProductCode + '-' + D5；第一個 SKU 同樣從 00001 開始，ProductCode 本身不重編。

現有 Product 的新增 SKU 由 `ProductSkuCodeGenerator` 呼叫共用規則，沿用既有 NumberingCommitLock，要求 Serializable transaction，取得 GTec.Numbering.ProductSku 的 transaction-owned applock；讀取全部 SKU（含停用）最大序號 + 1，鎖保留至 Insert / Commit。既有系統 SKU 只有停用／啟用入口，沒有正式 Hard Delete，故停用及中間缺號不回收序號。五碼用完明確停止。

SKU 欄位顯示為唯讀；Create POST 使用服務產碼，Edit POST 回讀保存值並忽略外來代碼。Product 建立後代碼保留，編輯頁停用重新取號且後端使用持久化 ProductCode；不再覆寫預設 SkuCode。MaterialReview 主檔清理不再改寫 SKU 代碼。SKU ViewModel 長度由 50 對齊既有 DB 的 80，容納最多 50 字 ProductCode + 6 字尾碼；未改 DB 欄位長度。

沒有重構 UI；僅既有輸入欄位的 readonly / disabled／提示文字，以及必要後端規則修改。

## 建立入口檢查

目前正式 C# 程式建立 ProductSku 僅有 ProductsController 的 Product.Create 與 CreateSku，兩處已套用共用規則。Excel / Image AI / Opening Balance / Capture / Receive / 批次入庫流程讀取並使用既有 ProductSkuId，不自動新增 SKU；對應服務未改動。既有 Tests 的測試 fixture 與 660 等歷史 SQL 保留為歷史版本，不作為 662 的新產碼入口；本版不重跑這些腳本。

## Migration / Collation / 資料保護

`GTec.Infrastructure/Sql/662_01_SkuCodeNormalization.sql` 使用獨立 Transaction、XACT_ABORT、與程式相同 numbering applock、資料表 transaction locks、兩階段 Temporary Code → Final Code。只 UPDATE prd.ProductSku.SkuCode；不改 ProductCode、SkuId、ProductId、Barcode、數量或任何庫存／入庫資料。Idempotency 同時用資料現況與中央 Audit marker 防護，合規 DB 不再次推移序號。

所有 Temporary Table 文字欄位採 COLLATE DATABASE_DEFAULT；前綴／五碼及精確文字差異核對明確使用 BIN2，與 C# Ordinal 規則一致。FK／冗餘文字／Barcode／QR／歷史來源處理詳見 MigrationVerification.md。SQL 用實際主鍵排序的完整列 JSON 比較，不只比較筆數；七張指定表與所有實際 SKU inbound FK 表均檢查，不同狀態 660 / 661 都包含在內。

中央既有 Audit 保存 Id / OldCode / NewCode 對照與前後計數，並作 Already Applied marker；不新建 Migration Table、業務 Table 或 EF Migration。

## Build / Static Verification / Diff Review

Web 與 Razor Build succeeded：0 Errors、156 個既有 Warnings。未為套件安全公告、nullable、obsolete API、重複資源等既有警告擴張修復；共用產碼元件沒有新增編譯警告。

27 項 Static Gates 全部通過；以實際 Domain DLL 執行首筆／第二筆／第三筆／缺號／上界／舊裸碼拒絕等 10 個產碼核對，另以 SQL Server ScriptDom 解析最終 T-SQL，全部通過。驗證採 scratch 一次性工具，未新增測試專案／測試架構至正式工作樹。

Changed Files Diff Review：6 個既有檔修改、4 個檔新增（包含兩份版本檔），詳見 ChangedFilesList 與完整 diff。R09 功能、Stock Lookup、Collection、Parser、Validation、Posting、庫存服務、Layout／Sidebar／Table Template 均逐位元保留。

**本輪未連線使用者 DB，也未執行正式資料重編碼。** SQL 語法解析與程式規則驗證不能取代 SQL Server 實際套用；真實前後數值與 UAT 由套用腳本時產生，不把背景的 98 筆／629 當成本輪實測。

## 交付前自我驗收結果

| 項目 | 結果 | 證據／驗證層級 |
| --- | --- | --- |
| 最新工作樹延續 | PASS | 現存 R09 工作樹直接修改；無重新解壓 |
| ProductCode 保持 | PASS | Migration 無 Product UPDATE，完整快照保護；編輯不覆寫持久化代碼 |
| 第一個 SKU -00001 | PASS | 實際共用規則執行核對 |
| 第二個 SKU -00002 | PASS | 實際共用規則執行核對 |
| 第三個 SKU -00003 | PASS | 實際共用規則執行核對 |
| 00001 / 00003 下一筆 00004 | PASS | Max + 1，包含停用列；實際規則執行核對 |
| 並行取號 | PASS | Serializable、既有 transaction applock、保存後 Commit 靜態審查 |
| 移除 Legacy Rule／fallback | PASS | 正式建立、編輯、清理入口逐一檢查 |
| Existing 裸碼／00001／00002 → 00001／00002／00003 | PASS | SQL HasBare 群組分支，舊數字 + 1；靜態映射核對 |
| 避免 Unique Collision | PASS | 暫碼／新碼碰撞預檢與兩階段更新；SQL 語法解析 |
| 再執行 Already Applied | PASS | 合規群組不位移、Changed=0、Audit marker；靜態流程審查 |
| SkuId / FK 不變 | PASS | 僅 UPDATE SkuCode；完整非碼欄位與實際 FK 表快照驗證 |
| Lot / Transaction / Balance 不變 | PASS | 沒有寫入其資料表；執行時筆數／總量／完整列相等 guard |
| 660 / 661 關聯不失效 | PASS | 未按狀態排除；Opening / Inventory / 實際 FK 全資料快照 guard |
| Barcode / QR / SourceReference / History | PASS | 獨立識別值、來源證據與 Id 關聯分類完成，保留理由見附檔 |
| Stock Lookup 顯示／搜尋／排序／Details／匯出 | PASS | 當次主檔 join，既有檔案逐位元保留；Static Verification |
| NULL / Empty / Duplicate / Prefix / Sequence | PASS | SQL 前後檢查；違反即 Rollback / Throw |
| Collation | PASS | Temp 全文字欄位 DATABASE_DEFAULT；精確前綴解析 BIN2 |
| VERSION / Web VERSION | PASS | 根 VERSION 與 GTec.Procurix.Web/VERSION 均 662 |
| Build | PASS | Web／Razor 0 Errors，附 Build.log |
| Static Verification / Diff Review | PASS | 27 項 Gates、10 個實際規則核對、T-SQL parser；10 個正式異動檔 |
| Full / ChangedFiles 封裝 | PASS | CRC／無重複成員／檔案集合與來源 bytes 相同；根含 VERSION 與 GTec 目錄 |
| 正式 DB Migration 前後實測 | N/A | 本輪未連使用者 DB；實際結果由 662 SQL 執行時輸出 |
| Browser / SQL Server E2E | N/A | 本版依指令完成 Build／Static／Diff；未重建測試環境或新增測試架構 |

無未解決 Build／Static 驗收 FAIL；未開發其他倉儲功能。
