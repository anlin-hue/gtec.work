# 662 R04｜Product / SKU Naming Standard

日期：2026-11-04。VERSION：662；REVISION：R04（Root / GTec.Procurix.Web 一致）。沿用原 `/workspace/scratch/f2df3dceace1/661-work` 最新工作樹，其目錄名保留；實際版本為 662。開始時逐位元比對最新 StockLookupCodeHint 完整包，僅讀取 ZIP 核對，未解壓、回退或重建。既有交付紀錄最高為 662 R03，本次順延 R04。

## 實際路徑

- `GTec.Domain/Products/SkuNameFormatter.cs`：唯一純命名及人工名稱規則。正式品名＋依優先序排列的關鍵規格；分數英吋、等徑、多尺寸、材質／角度／溫度去重、工程代號、線纜 C／P／面積／長度、設備 Model／核心規格。通用結構處理管件、彎頭、三／四通、大小頭、接頭、接線盒、管束／吊架、閥件、焊材；線材／電纜及設備以品名＋Category／Type 分流。未知 Attribute 不直接輸出，DisplayOrder 保留於相同概念優先序內。
- `GTec.Infrastructure/Services/Products/ProductSkuNamingService.cs`：讀取 Product、Product-level／Sku-level Attribute、Attribute Unit／SortOrder／DataType、Category／Type／Brand。相同 Attribute 由 SKU 層覆蓋 Product 層；原始值完全不改動。SpecificationSummary 僅允許嚴格匹配的 HP／電壓設備規格，不把自由備註塞入名稱。檢查同 Product 下名稱重複，遇到重名要求補充穩定規格，不加 SkuCode。
- Product `Create` 預設 SKU → Formatter；`CreateSku`／`EditSku` → `ValidateSku` → NamingService；明確 Product 改名僅重設該產品 SKU 正式前綴，保留人工規格後段，驗證與重名檢查失敗即不儲存。
- 人工主檔清理 `MaterialReviewService.CleanupAsync` 也走同一命名驗證，防止旁路回寫不合規名稱；未改變來源判斷、入庫、Parser 或 Inventory Workflow。

## 人工值與既有資料保護

目前 Entity 沒有 Auto／Manual flag。本次僅在既有 ViewModel 增加 `RegenerateSkuName`（表單請求值，不落 DB），SKU 編輯表單提供「重新產生名稱（儲存時套用）」。非空人工值保留並驗證；留白或明確勾選時才自動產生。不新增 DB 欄位，不用名稱相等猜測持久化旗標。Product 的 Model／Attribute 改變後，既有人工作成的規格不會被暗中覆寫，需要到該 SKU 明確重產或人工確認。

新建 Product 時沒有 Attribute 可用就以正式 ProductName（設備另加有效 Model／核心規格）建立預設 SKU，不猜尺寸。後續新 SKU 若缺關鍵規格而重名，會回報錯誤並要求補充；不拿代碼充當規格。

僅使用隔離環境進行編譯及純 Formatter 核對，沒有啟動正式／測試站台、連線使用者 DB 或執行任何資料更新。未重新讀取、分析或修改使用者已修正的 261 筆資料。未新增 Seed、Startup、Job、Rebuild 或 Normalize 自動執行點；這些檔案及既有 DB Schema／Entity／SQL 都與開始時 hash 一致。既有 SKU 僅在日後使用者明確提交該筆編輯、重產或該 Product 改名時才會變動。

## Build 與驗證

最終 Web／Razor Build：**PASS，0 Errors，7 Warnings**。完整原始 Build log 隨附；警告包含既有套件、nullable 與重複資源警告，未為命名功能更動相依套件。初次環境套件快取缺失已還原；編譯記憶體限制已調整後重新通過，不帶入 SDK／套件快取到交付。

48 項純 Formatter 執行核對全 PASS，包含七組指定 Input／Expected 逐字比對、七種英吋、四種長度、各類型、空值、未知欄位、工程等級、人工有效值與禁止值。原始結果見 `662_R04_FormatterChecks.json`。靜態 23 項全 PASS，見 StaticVerification。

Changed Files Diff Review：六個命名程式檔與兩份 REVISION；沒有其他正式來源差異或刪檔。既有 ProductCode／SkuCode 產碼器、DB Entity／Configuration、價格與庫存服務、Location／Bin、Excel Parser、Stock Lookup Hint／查詢、Layout／Sidebar 全部未改。

SQL／Browser E2E：N/A，本次依指令做 Build＋Static Verification＋Diff Review，未建立額外測試架構或連接資料庫。不能將上述靜態／純 Formatter 核對解讀為已對使用者資料庫完成線上 UAT。

## 交付前自我驗收結果

| 項目 | 結果 | 證據 |
| --- | --- | --- |
| 最新 662 工作樹逐位元基準核對，未解壓 | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| VERSION 兩份均為 662 | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| 查到既有 R03 後使用 R04，兩份 REVISION 一致 | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| 無 Schema／Entity／EF Migration／T-SQL 修改 | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| 未接觸 DB、未重新分析或改寫 261 筆資料 | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| 新增 Product 預設 SKU 改走同一 Formatter | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| 新增／編輯 SKU 集中 ResolveAsync | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| 名稱首段使用正式 ProductName | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| 人工值保留，留白／明確勾選才自動產生 | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| Nullable 表單欄位允許留白，不受隱含 Required 阻擋 | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| 人工名稱亦通過正式詞彙、尺寸、禁止資料及長度檢查 | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| 同 Product 重名阻擋，不用 SkuCode 湊名 | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| Serializable＋既有 ProductSku 鎖涵蓋命名檢查及儲存 | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| 產品改名只替換該 Product SKU 前綴、保留人工規格；驗證失敗不儲存 | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| 原 Attribute 值不修改；SKU-level Attribute 優先 | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| 未知 Attribute allowlist 防護、日期／Boolean 不當工程規格 | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| Brand／庫存單位／包裝／位置／交易資料不輸出 | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| 12 類型均由通用結構及線纜／設備分支支援 | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| Seed／Startup／Job／Parser／自動同步檔案不變 | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| 查詢／SKU Code／價格／庫存數量／位置／Workflow 檔案不變 | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| 48 項純 Formatter 執行核對全 PASS | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| Web／Razor Build PASS，0 Errors | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| Changed Files Diff Review：6 個命名程式檔＋2 個 Revision 檔，無刪檔 | PASS | StaticVerification／Diff／FormatterChecks／Build log |
| SQL／Browser 實際 CRUD UAT | N/A | 非本次要求；未連線 DB、未啟動網站 |
| Full／ChangedFiles 封裝 | PASS | CRC、成員唯一、來源 bytes、Root VERSION、GTec 目錄及 Revision 核對 |

無未解決 FAIL。沒有 DB Script，部署本版不需另執行 SQL。
