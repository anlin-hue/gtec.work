# 661 R05 Self Acceptance

日期：2026/10/30（台灣）。VERSION：661；Revision：R05。經使用者 Recovery 授權，僅以指定 R04 Full ZIP 恢復原工作樹狀態，未使用 ChangedFiles、未退版。

|項目|結果|證據／範圍|
|---|---|---|
|VERSION 661 / R05 / R04 Recovery Baseline|PASS|經授權從指定 R04 Full 恢復；SHA256 532c37803693b4a8eb2cdad8b0000445724c2fd49d3a97db6eb6b95ac75abd46|
|Id 明確 GeneratedOnAdd|PASS|既有 Session Configuration 僅加一行，未加第二套 Identity 設定|
|Entity Id 不手動指定|PASS|Entity / Excel service bytes 原樣；Id 由 DB insert 產生|
|複合 FK / Key / 關聯與其他 Configuration 原樣|PASS|除一行 generated mapping，整份配置逐字相同|
|無 SQL / Migration / DB Identity 修改|PASS|所有原 SQL / Domain 檔 bytes 相同；未執行 DB 指令|
|Page / Flex Row 限制父層寬度|PASS|僅 Index 直接父容器；不碰 Layout / Body / Main|
|Sidebar 右側 flex child 可縮小|PASS|flex-1 在現有 bundle 為 flex:1，避免 table intrinsic width 成為 flex basis|
|Card / Scroller constraint 與內部水平捲動|PASS|Card/scroller w-full + min-w-0 + max-w-full；不以隱藏 overflow 修補|
|使用既有可用 utility|PASS|已核對目前 CSS bundle；原 w-0 無定義，改現有 flex-1|
|10 欄 / 欄寬 / sticky / menu / badge 全部原樣|PASS|完整 table markup 逐字比對；min-width:1550px 保留|
|空表格 / 搜尋無結果原樣|PASS|空列在上述 table byte-equivalent 區段|
|Search / PageSize / Paging / QueryString / Return Anchor 原樣|PASS|查詢、Footer、分頁條件、anchor 均逐字相同|
|Upload UI 逐字相同|PASS|Upload / Dropzone / Alert / 按鈕未改|
|不新增 global overflow hidden / 100vw|PASS|View 無此樣式；Layout / CSS 全部 bytes 相同|
|R04 Storage / ErrorLog / JS / Parser / Template / Batch 原樣|PASS|對 R04 Full 所有原檔逐位元比對；僅兩個既有正式檔修改|
|無新測試架構 / 平行程式|PASS|只做靜態與正式 Build；無 Browser/DB/Parser 執行測試|
|一次正式 Web / Razor Build|PASS|0 Errors、156 Warnings；相依套件 restore 屬恢復 Build 環境，未修改套件版本；只執行一次正式 Build|
|Changed Files Diff Review|PASS|僅兩個既有正式程式檔，無新架構、測試、SQL、Migration|
|Full / ChangedFiles 封裝|PASS|CRC、Root VERSION 661、GTec 目錄、內容一致與差異範圍通過|
|SQL Server 實際 Excel Upload|N/A|依指令未連 DB、未執行 upload；僅 Identity Mapping 靜態核對，待使用者 UAT|
|1920×1080 Browser overflow / sticky 實測|N/A|依指令不使用 Browser Automation；結構與 CSS utility 已核對，實際視覺待使用者 UAT|
|JS syntax check|N/A|JS 未修改|

無 FAIL。上述 PASS 為明列的實作、靜態及 Build 證據，不代表 DB 或 Browser 操作已實測；N/A 僅限本版禁止或環境未執行的實測。

## 修改原因

Session Id 在既有複合 FK 中同時作 dependent member，不能依賴一般單欄 PK 的自動生成慣例。補一行 ValueGeneratedOnAdd 明確要求 INSERT 時由 SQL Server Identity 取值；沒有移除 FK、Alternate Key 或其他關聯。DB Identity 正確性依使用者提供的定案，Work 未改 SQL。

Index 右側內容原先使用 w-0，但目前 CSS bundle 沒有對應 class；改用現有 flex-1（flex:1）、min-w-0，配合 page / row / Card / scroller 的 w-full、max-w-full 約束，使 Table 既有 min-width 留在 scroller 內，不以 global overflow hidden 遮蔽。Upload markup、完整 Table markup、Search / Footer / Return Anchor 均逐字不變。

## 套用與 UAT

1. 停止網站，套用 Full 或 ChangedFiles，重新建置後啟動。ChangedFiles 不是 Baseline。
2. 本版無 SQL、無 Migration，不重跑 661_01、653 或 654 SQL。
3. 重新上傳同一份 661 格式 Excel，確認 Session Id 由 SQL Server 產生，不再出現 IDENTITY_INSERT；後續 FileMaster、ImportBatch / File、Draft 流程仍依既有程式。若遇下一個 technical error，保留 TraceId 查 R04 ErrorLog。
4. 1920×1080 核對 Page 不產生整頁水平捲軸；Session Table 內可水平捲動，sticky 首尾欄正常；有資料、無資料、搜尋無結果、分頁均核對。
