# 661 R05 Requirement-to-Changed-File Review

在正式 Build 前完成。

|需求|結果|證據|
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
