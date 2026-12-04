# 660 R12｜批次入庫 CRUD 收尾＋物料候選／主檔整理 Schema 修正

日期：2026/10/30（台灣）。VERSION維持660。
沿用最新R11工作樹，未重新解壓、重建或退回其他版本。
參照Full ZIP：`660_R11_Test.Procurix_OpeningBatchCrudUI_20261030.zip`。
SHA-256：`b3155010883aa8a41498343778f6f69da05aa0d85d119e3fa9d7963b01ee6111`。
提供的Schema Script SHA-256：`82d6895f3dbece20061c2d8eca2b8a629e2a1b2917c9f2f418f5d01779eafbb0`。

## 1. Server-side DataTable Return Anchor

Index的Previous／Next／頁碼統一由原頁面的PageUrl產生URL，保留原QueryString（含多值），只覆寫分頁鍵，帶`#opening-batch-list`。Search／Filter／PageSize 3個GET表單action帶同一fragment，並以hidden input保留原表單未呈現的Query鍵及多值。

原搜尋／篩選／分頁／排序邏輯不變。Search、Filter、PageSize原先重設第一頁的行為保留；Clear Filters仍清除條件，只加回清單fragment。

Details的Previous／Next／頁碼與PageSize帶`#inventory-detail-card`，保留原QueryString，與Sidebar「入庫明細」目標一致。沒有新增Search或Filter。

兩個section明確使用110px scroll-margin-top，與既有Sidebar offset一致，避免固定頁首遮住目標。只補必要anchor屬性，不改Details Layout或Table欄位。不使用scroll-position storage或額外捲動架構。

## 2. KTUI Light Alert

Details既有持續狀態換成載入中的官方KTUI組合：`kt-alert kt-alert-light`＋primary/success/warning/destructive。沒有新CSS。

每列為左語意KeenIcon、中間kt-alert-content/description、右kt-alert-close X。Info/Success/Warning可關閉，只做前端hidden，不POST、不修改DB或資料狀態；Blocking Destructive沒有Close，JS亦拒絕關閉Blocking。

一次性結果維持原Toast；欄位錯誤維持Inline。沒有新增重複ModelOnly Alert。Create/Edit欄位、Index欄位、Details分組、Delete流程、取號、NameCustomized均未重設。

## 3. Material Matching Schema

提供Schema確認缺少兩表：`prd.ProductSkuSourceAlias`、`inv.OpeningMaterialDecision`；目前LoadAsync明確讀取兩表。既有正式SQL沒有建立它們，因此補一份`660_04`，精確對應現有Entity/Configuration。

原ProductSku與OpeningBalanceBatch主表、PK均存在；其他9個直接依賴表及本次核對欄位存在。Matching Service與Domain Logic原檔完全不變，不用忽略缺表或回傳假空資料來掩蓋錯誤。

新SQL只建立兩表及必要PK/FK/6個非PK索引（含SourceHash unique）、2個Check、Model指定Default。可重跑；既有物件不一致就Rollback/THROW。未指定固定目標DB，沒有Migration或修改Product/SKU主檔。

SQL說明與執行順序見 `660_04_MaterialReview_SQL_ExecutionGuide.md`。

## Changed Files List／Diff Review

- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Details.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Index.cshtml`
- `GTec.Procurix.Web/wwwroot/js/inventory/opening-balances.js`
- `GTec.Infrastructure/Sql/660_04_MaterialReview_SourceAlias_Schema.sql`

正式異動為3個既有程式檔＋1份新編號SQL。其餘3352個R11 Baseline檔案逐位元相同。Controller、Foundation Service、Matching Service、Entity/Configuration、Program、Layout、Product/SKU Domain、Posting、Ledger/Balance、Excel Import、Asset、PWA、Warehouse/Location/Bin及其他模組DataTable均未修改。沒有新Test Project或平行架構。

Index與Details的整個Table欄位及資料列markup逐字保留；僅外圍section、GET URL／QueryString及持續提醒有差異。新增SQL與兩表的模型關係一一對應，沒有預建其他業務Schema。

## Build／Static Verification

最終Web／Razor Build：**0 Errors、76 Warnings，Build succeeded**。
JavaScript syntax check通過。Static Verification：**44 PASS、0 FAIL**。
SQL以Microsoft ScriptDom解析外層及2段動態DDL，**0語法錯誤**，未連SQL Server執行。

第一輪靜態驗收發現既有CSS未含scroll-mt-28，已僅針對兩表section補上110px offset並重新Build/驗收；沒有藉此擴張功能。

## 交付前自我驗收結果

| 項目 | 結果 | 證據／範圍 |
|---|---|---|
| 最新R11工作樹與修改範圍 | PASS | 3既有程式檔＋1必要SQL，其餘3352檔原樣 |
| Index Paging/Search/Filter/PageSize返回清單 | PASS | GET action/URL fragment及QueryString靜態核對 |
| Details Paging/PageSize返回入庫明細 | PASS | 與Sidebar共用inventory-detail-card |
| QueryString保留與原分頁規則 | PASS | 多值保留，僅覆寫必要分頁鍵；原重設第一頁保留 |
| KTUI Light、語意icon、可關閉提示 | PASS | 使用現有CSS/元件，關閉只hidden |
| Blocking Destructive不可關閉 | PASS | 無Close button，JS亦防護 |
| Toast/Inline/持續Alert不重複 | PASS | 原分工保留，未加入操作結果Alert |
| 缺表原因確認 | PASS | 提供Schema兩表皆缺，現有Entity/DbSet/LoadAsync存在 |
| 正式660_04 SQL方案及模型對應 | PASS | 22欄、PK/FK/索引/Check/Default核對，無固定目標DB |
| Matching Domain Logic不變 | PASS | 原檔bytes相同，無新平行架構 |
| Web/Razor Build | PASS | 0 Errors、76 Warnings |
| JS syntax及SQL syntax解析 | PASS | node --check及ScriptDom均通過 |
| Static Verification | PASS | 44 PASS、0 FAIL |
| Changed Files Diff Review | PASS | 正式4檔範圍與其餘檔案核對 |
| Full/ChangedFiles封裝 | PASS | CRC、內容一致、VERSION、目錄與範圍核對通過 |
| 實際Posting/部署 | N/A | 不在本次範圍，未執行 |

### 本機驗證結果（不列為PASS，不以N/A跳過）

- 目標DB套用660_04：**待本機執行**。
- 套用後MaterialReview工作台載入：**待本機驗證**。
- 真實站台Anchor/Close互動：**待本機驗證**。

上述待驗證狀態與可交付的程式／SQL靜態修正方案分開，不宣稱資料庫或工作台已實測成功。請先依SQL說明執行660_04，再重新開啟工作台。

Warnings為既有nullable/obsolete、資源與NuGet audit等，本版未更新套件或擴張其他模組修復。
