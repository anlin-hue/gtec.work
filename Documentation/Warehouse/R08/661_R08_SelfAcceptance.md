# 661 R08｜交付前自我驗收結果

日期：2026/10/30（台灣）；VERSION：661；Revision：R08；Baseline：661 R07。

## 參考的成熟 Template

| 現有 Template | 實際參考結構 |
| --- | --- |
| GeneralAssets/AssetMovements/Create.cshtml（71–105 行） | flex grow、gap-5 lg:gap-7.5、230px shrink-0 self-stretch Sidebar、可收縮 Content |
| AgentTools/VendorDiscoveryTutorial/Session.cshtml（39–73、205–207 行） | 230px Sidebar + `main.w-0.min-w-0.flex-1.grid`；寬表置於 kt-scrollable-x-auto |
| OperationManuals/Manuals/_ManualPage.cshtml（191–199 行） | min-w-0 / max-w-full Sidebar + Content 容器邊界 |

Index 與 SessionDetails 均採 VendorDiscoveryTutorial/Session 既有的 `flex grow gap-5 lg:gap-7.5 items-stretch min-w-0 max-w-full` + `main.w-0.min-w-0.flex-1.grid.gap-5.lg:gap-7.5` 結構。

移除兩頁重複的 container-fixed 包覆，沿用 Shared Layout 既有 `#contentContainer.kt-container-fixed`。Card 使用 w-full min-w-0，Card Content 使用 min-w-0 max-w-full；Table scroller 使用 w-full min-w-0 max-w-full overflow-x-auto。保留 Index 1550px、SessionDetails 1800px 表寬及所有欄寬。

_CollectionSidebar 外層由 self-start 改為成熟頁面的 self-stretch，內層既有 sticky 保留，沒有新增 Sidebar pattern。_CollectionToolbar 未修改。

ConstrainPageWidth 已從 Index 與 Shared Layout 完全移除。Shared Layout 只刪除 R07 flag 及對應兩個條件 class，恢復既有外層結構；未新增全站 min-width 規則、global overflow hidden 或 CSS。

## 實際 Browser Layout 驗證

重用 R07 已存在的 SQL Server runtime、隔離 TestProcurixDb、既有登入使用者與 Session id=17；僅重新啟動既有環境，沒有重建 DB、套用 Schema、匯入 Excel 或建立測試資料。以正常登入及真實 Razor Render 驗證兩條路由，使用既有 Chromium，保留原生 scrollbar。

- /Inventory/OpeningExcelImport/Index
- /Inventory/OpeningExcelImport/SessionDetails?id=17

| 頁面 | Viewport | Page scrollWidth | Page clientWidth | Content 寬度 | Table client / scroll | 結果 |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| Index | 1920 | 1905 | 1905 | 960 | 958 / 1550 | PASS |
| Index | 1536 | 1521 | 1521 | 960 | 958 / 1550 | PASS |
| Index | 1440 | 1425 | 1425 | 960 | 958 / 1550 | PASS |
| Index | 1280 | 1265 | 1265 | 865 | 863 / 1550 | PASS |
| Index | 1024 | 1009 | 1009 | 621 | 619 / 1550 | PASS |
| SessionDetails | 1920 | 1905 | 1905 | 960 | 958 / 1800 | PASS |
| SessionDetails | 1536 | 1521 | 1521 | 960 | 958 / 1800 | PASS |
| SessionDetails | 1440 | 1425 | 1425 | 960 | 958 / 1800 | PASS |
| SessionDetails | 1280 | 1265 | 1265 | 865 | 863 / 1800 | PASS |
| SessionDetails | 1024 | 1009 | 1009 | 621 | 619 / 1800 | PASS |

兩頁各寬度左側 Sidebar 均為 230px，Content 隨可用空間縮小。Table 實際 scrollLeft=400；首欄 left 與末欄 right 捲動前後一致。Page 與外層 wrapper 均不被表格撐寬。沒有用 overflow hidden 遮蔽問題。

已實際操作 Index 三點 Menu、搜尋無結果、size=10、下一頁及上一頁（保留 #excel-session-list）；SessionDetails 三點 Menu 可開啟。下載連結與既有 Session／檔案／匯入結果／資料明細 Card、Badge、Alert 的 Razor 邏輯均保留；本輪未重新測試下載檔案內容或 Excel 上傳。

## Build / Changed Files Diff Review

Web / Razor Build succeeded，0 Errors、76 個既有 Warnings，38.52 秒。首次平行 Build 回傳失敗但沒有編譯錯誤，改以單一 MSBuild worker 完成正式 Razor Build；未為此修改程式或套件。

Diff Review：相對 R07 Full ZIP，只修改兩個頁面、_CollectionSidebar、Shared Layout 共四個 Razor 檔。所有 Controller、Service、Parser、Validation、Storage、ErrorLog、SQL、DB 定義與 JavaScript 均逐位元保持 R07。所有 asp-action、data-excel、data-kt-menu、sticky、分頁 helper 等操作掛鉤保留。

## 交付前自我驗收結果

| 項目 | 結果 | 證據／說明 |
| --- | --- | --- |
| Static Template Comparison | PASS | 比對上列三個既有成熟 Template |
| Index 標準 Sidebar + Content | PASS | 採既有教學 Session flex / w-0 Content contract |
| SessionDetails 標準 Sidebar + Content | PASS | 與 Index 相同 contract |
| 移除 ConstrainPageWidth | PASS | Index / Layout 均無 flag；無新增替代 flag |
| 移除 Index 局部 overflow hidden | PASS | 水平捲動僅 Table scroller |
| Page Horizontal Overflow | PASS | 兩頁 × 五種寬度，scrollWidth = clientWidth |
| Sidebar / Content 收縮 | PASS | Sidebar 230px；Content 960 → 865 → 621px |
| Table internal scroll / Sticky | PASS | 每種寬度 scrollLeft=400，首尾欄位置固定 |
| Menu / Search / Empty State / Paging | PASS | Browser 操作及原掛鉤保留 |
| Session Details 功能結構保留 | PASS | Cards、Badge、Alert、下載與資料列 Modal 的 Razor 邏輯未變 |
| Backend / DB / SQL / JS 範圍限制 | PASS | 四個 Razor 檔以外之原始成員逐位元相同 |
| Razor Build | PASS | 0 Errors；76 既有 Warnings |
| Changed Files Diff Review | PASS | 四個正式 Razor 檔，無測試碼或環境混入 |
| VERSION | PASS | 根目錄 VERSION = 661；R07 原始套件沒有第二份 Web/VERSION，未額外建立 |
| Full / ChangedFiles | PASS | ZIP CRC、根目錄結構、檔案集合與來源逐位元核對 |
| 完整 Excel / SQL E2E 重跑 | N/A | 本版明確排除；沿用 R07 已完成結果 |

無未解決 FAIL。未開發下一階段 Excel 功能。

套用：以目前 661 R07 為基準套用 ChangedFiles，或使用 Full。無本版 SQL / Migration，不需更新 DB。
