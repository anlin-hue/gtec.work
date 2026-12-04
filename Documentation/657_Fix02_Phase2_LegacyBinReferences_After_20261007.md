# 657 Fix02 — 修改後 Bin-as-Location 保留參照（2026-10-07）

搜尋範圍：全 Solution 的 C#、Razor、JavaScript、SQL、resx、文件，包含歷史 Migration／Snapshot。第三方資產／minified JS 除外。搜尋 Bin LocationType、Level or Bin 等價寫法、BinId 與 LocationId 混用、祖先／BinWithinLocation／舊 Bin FK。

新流程已移除 WarehouseLocation Bin 查詢、箱子祖先鏈驗證與 BinId ?? WarehouseLocationId。WarehouseLocations 查 CurrentWarehouseLocationId 是取得箱子目前固定 Level 的合法查詢；沒有把 Bin ID 當 Location ID。

以下每個命中逐項說明，正常獨立箱模型的文字命中也保留，避免把關鍵字命中誤當缺陷。

| 檔案 | 行 | 保留原因 | Legacy compatibility | 新流程影響 |
|---|---:|---|---|---|
| `Documentation/656_OfficeCaptureReviewWorkbench_From655_20261005.md` | 133 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/656_OfficeCaptureReviewWorkbench_From655_20261005.md` | 173 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 5 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 88 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 159 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 176 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 180 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 181 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 191 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 193 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 194 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 202 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 203 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 211 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 221 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 242 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 250 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 290 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 323 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md` | 324 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_InventoryLocationMovableBinDatabaseRefactor_20261007.md` | 19 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_InventoryLocationMovableBinDatabaseRefactor_20261007.md` | 21 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_InventoryLocationMovableBinDatabaseRefactor_20261007.md` | 23 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_InventoryLocationMovableBinDatabaseRefactor_20261007.md` | 71 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_InventoryLocationMovableBinDatabaseRefactor_20261007.md` | 82 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_InventoryLocationMovableBinDatabaseRefactor_20261007.md` | 86 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_InventoryLocationMovableBinDatabaseRefactor_20261007.md` | 106 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_InventoryLocationMovableBinDatabaseRefactor_20261007.md` | 154 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase1_InventoryLocationMovableBinDatabaseRefactor_20261007.md` | 169 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 12 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 20 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 21 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 27 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 31 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 36 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 39 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 40 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 42 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 53 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 64 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 65 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 110 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 111 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 118 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 134 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 156 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 161 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 164 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 165 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 166 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 167 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 168 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 169 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 170 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 172 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 176 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 183 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 185 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 200 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 211 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 212 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 229 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 230 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 231 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 240 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 244 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 246 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 256 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 267 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 309 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 315 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 316 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 317 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 319 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 325 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 331 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 337 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 350 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 357 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 379 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 421 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 423 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 468 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 476 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 484 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 497 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 562 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 575 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 579 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 580 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 602 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 649 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 652 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 653 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 654 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 741 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 742 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 744 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 752 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 759 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 760 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 800 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 871 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 887 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 893 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 905 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 932 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 963 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 999 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 1000 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 1160 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md` | 1166 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/Warehouse/636_InventoryOpeningBalanceCore.md` | 16 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/Warehouse/637_InventoryPolicyAndDevelopmentTesting.md` | 19 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/Warehouse/637_InventoryPolicyAndDevelopmentTesting.md` | 55 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/Warehouse/637_InventoryPolicyAndDevelopmentTesting.md` | 81 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/Warehouse/637_InventoryPolicyAndDevelopmentTesting.md` | 98 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/Warehouse/638_InventoryInitialOpening.md` | 11 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/Warehouse/639_OpeningExcelImport.md` | 29 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/Warehouse/639_VisualStudio_Verification.md` | 14 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/Warehouse/646_InventoryMasterDataAndReceiptSource.md` | 14 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/Warehouse/653_PwaCaptureOfficeReviewCoreFoundation.md` | 19 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `Documentation/Warehouse/654_PwaPhotoReceiving.md` | 103 | 舊版本／修改前盤點／Before 範例的歷史文字與原始搜尋證據 | 僅文件歷史 | 不參與程式執行；現行規則見 Phase 2 主文件 |
| `GTec.Application/Inventory/IOpeningExcelImportService.cs` | 72 | 合法的 Level 儲位與獨立 WarehouseBin 共同出現在同一行；不是 Bin Location 判斷 | 否 | 使用 CurrentWarehouseLocationId 配對 Level，BinId 獨立保存 |
| `GTec.Domain/Entities/CaptureImportEntities.cs` | 43 | 合法的 Level 儲位與獨立 WarehouseBin 共同出現在同一行；不是 Bin Location 判斷 | 否 | 使用 CurrentWarehouseLocationId 配對 Level，BinId 獨立保存 |
| `GTec.Domain/Entities/CaptureImportEntities.cs` | 61 | 合法的 Level 儲位與獨立 WarehouseBin 共同出現在同一行；不是 Bin Location 判斷 | 否 | 使用 CurrentWarehouseLocationId 配對 Level，BinId 獨立保存 |
| `GTec.Infrastructure/Migrations/20261005010000_PwaCaptureOfficeReviewCoreFoundation653.Designer.cs` | 4282 | 歷史 Snapshot／Designer 的舊 FK；依指示不修改 | 是（schema 歷史） | 正常 EF Runtime 使用現行 Configuration，不依賴此 FK；本版不執行 Migration |
| `GTec.Infrastructure/Migrations/ApplicationDbContextModelSnapshot.cs` | 4282 | 歷史 Snapshot／Designer 的舊 FK；依指示不修改 | 是（schema 歷史） | 正常 EF Runtime 使用現行 Configuration，不依賴此 FK；本版不執行 Migration |
| `GTec.Infrastructure/Sql/20261001_170000_636_InventoryOpeningBalanceCore.sql` | 100 | 舊版本部署 script／function／constraint 的歷史定義 | 是（歷史部署來源） | 新程式無舊 function 呼叫，不回套／執行這些 script |
| `GTec.Infrastructure/Sql/20261001_170000_636_InventoryOpeningBalanceCore.sql` | 718 | 舊版本部署 script／function／constraint 的歷史定義 | 是（歷史部署來源） | 新程式無舊 function 呼叫，不回套／執行這些 script |
| `GTec.Infrastructure/Sql/20261001_170000_636_InventoryOpeningBalanceCore.sql` | 719 | 舊版本部署 script／function／constraint 的歷史定義 | 是（歷史部署來源） | 新程式無舊 function 呼叫，不回套／執行這些 script |
| `GTec.Infrastructure/Sql/20261001_170000_636_InventoryOpeningBalanceCore.sql` | 743 | 舊版本部署 script／function／constraint 的歷史定義 | 是（歷史部署來源） | 新程式無舊 function 呼叫，不回套／執行這些 script |
| `GTec.Infrastructure/Sql/656_OfficeCaptureReviewWorkbench_Production.sql` | 101 | 舊版本部署 script／function／constraint 的歷史定義 | 是（歷史部署來源） | 新程式無舊 function 呼叫，不回套／執行這些 script |
| `GTec.Infrastructure/Sql/656_OfficeCaptureReviewWorkbench_Production.sql` | 102 | 舊版本部署 script／function／constraint 的歷史定義 | 是（歷史部署來源） | 新程式無舊 function 呼叫，不回套／執行這些 script |
| `GTec.Infrastructure/Sql/656_OfficeCaptureReviewWorkbench_Production.sql` | 108 | 舊版本部署 script／function／constraint 的歷史定義 | 是（歷史部署來源） | 新程式無舊 function 呼叫，不回套／執行這些 script |
| `GTec.Infrastructure/Sql/657Fix02Phase1_DayuanWarehouseLocations_Seed.sql` | 21 | Phase 1 來源中偵測並拒絕舊 Bin Location，或辨識舊 constraint | 僅來源保護／參考 | 本工作階段不修改、不執行 SQL |
| `GTec.Infrastructure/Sql/657Fix02Phase1_InventoryLocationMovableBin_Production.sql` | 2 | Phase 1 來源中偵測並拒絕舊 Bin Location，或辨識舊 constraint | 僅來源保護／參考 | 本工作階段不修改、不執行 SQL |
| `GTec.Infrastructure/Sql/657Fix02Phase1_InventoryLocationMovableBin_Production.sql` | 34 | Phase 1 來源中偵測並拒絕舊 Bin Location，或辨識舊 constraint | 僅來源保護／參考 | 本工作階段不修改、不執行 SQL |
| `GTec.Infrastructure/Sql/657Fix02Phase1_InventoryLocationMovableBin_Production.sql` | 284 | Phase 1 來源中偵測並拒絕舊 Bin Location，或辨識舊 constraint | 僅來源保護／參考 | 本工作階段不修改、不執行 SQL |
| `GTec.Procurix.Web/Areas/Inventory/Controllers/CaptureIntakeController.cs` | 98 | 合法的 Level 儲位與獨立 WarehouseBin 共同出現在同一行；不是 Bin Location 判斷 | 否 | 使用 CurrentWarehouseLocationId 配對 Level，BinId 獨立保存 |
| `GTec.Procurix.Web/Areas/Inventory/Controllers/OpeningBalancesController.cs` | 161 | 合法的 Level 儲位與獨立 WarehouseBin 共同出現在同一行；不是 Bin Location 判斷 | 否 | 使用 CurrentWarehouseLocationId 配對 Level，BinId 獨立保存 |
| `GTec.Procurix.Web/Areas/Inventory/Services/CaptureHandwrittenService.cs` | 63 | 合法的 Level 儲位與獨立 WarehouseBin 共同出現在同一行；不是 Bin Location 判斷 | 否 | 使用 CurrentWarehouseLocationId 配對 Level，BinId 獨立保存 |
| `GTec.Procurix.Web/Areas/Pwa/Services/CaptureAiStructuredService.cs` | 41 | 合法的 Level 儲位與獨立 WarehouseBin 共同出現在同一行；不是 Bin Location 判斷 | 否 | 使用 CurrentWarehouseLocationId 配對 Level，BinId 獨立保存 |
| `GTec.Procurix.Web/wwwroot/js/capture-intake.js` | 33 | 合法的 Level 儲位與獨立 WarehouseBin 共同出現在同一行；不是 Bin Location 判斷 | 否 | 使用 CurrentWarehouseLocationId 配對 Level，BinId 獨立保存 |
| `GTec.Procurix.Web/wwwroot/js/capture-intake.js` | 51 | 合法的 Level 儲位與獨立 WarehouseBin 共同出現在同一行；不是 Bin Location 判斷 | 否 | 使用 CurrentWarehouseLocationId 配對 Level，BinId 獨立保存 |

## 原始命中內容

### Documentation/656_OfficeCaptureReviewWorkbench_From655_20261005.md

```text
133: 不是新 DB Status。Reviewed＋未刪除／未排除／未 Converted／無正式入庫 Link＋案件可編輯＋有效庫存品／Item／Base Unit／Unit＋Quantity>0＋有效 Warehouse／Location＋合法 Bin。明細採用共用 ReceiveReadiness；清單／KPI 以同等必要條件投影查詢，`inv.fnCaptureBinWithinLocation` 支援 Bin 祖先驗證，循環路徑返回 false。
173: | inv.fnCaptureBinWithinLocation | 新增／更新 scalar function，供 server-side readiness 篩選 |
```

### Documentation/657_Fix02_Phase1_BinReferenceInventory_20261007.md

```text
5: 全 Solution 的 .cs／.cshtml／.js 來源以 BinId、CurrentBinId、LocationType 與 Bin、BinLocation、ParentLocation 查找；排除歷史 Migrations 與第三方 JS。找到 93 個來源命中、36 個檔案。SQL 的四個原 Bin FK、唯一鍵、三個既有階層/來源 Trigger 另由既有 636、653、654、657 編號脚本核對；舊腳本與 Migrations 不回寫。
88: 18:     public static readonly IReadOnlyList<string> LocationTypes = Array.AsReadOnly(new[] { "Zone", "Rack", "Level", "Bin" });
159: 161:                 var item = await receiving.CreateItemAsync(new(batch.Id, d.ItemId, d.BinId ?? d.WarehouseLocationId,
176: 34:             var bin = await db.WarehouseLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == d.BinId && x.IsActive && x.LocationType == "Bin", ct);
180: 66:         if (location != null && location.LocationType is not ("Level" or "Bin") && !d.BinId.HasValue) r.Error("Location", "WarehouseLocationId");
181: 103:                     if (receipt == null || receipt.Status != "Posted" || receipt.ProductSkuId != d.ItemId || receipt.WarehouseId != d.WarehouseId || receipt.WarehouseLocationId != (d.BinId ?? d.WarehouseLocationId)) r.Error("ConvertedInconsistent", id: d.Id);
191: 58:             if (parent.LocationType != expected) throw new InvalidOperationException("儲位必須依 Zone → Rack → Level → Bin 建立。");
193: 113:         if (!await db.Warehouses.AnyAsync(x=>x.Id==item.WarehouseId && x.IsActive,ct) || location is null || !location.IsActive || location.WarehouseId!=item.WarehouseId || location.LocationType is not ("Level" or "Bin"))
194: 232:         if(locationId.HasValue && !await db.WarehouseLocations.AnyAsync(x=>x.Id==locationId && x.WarehouseId==warehouseId && x.IsActive && (x.LocationType=="Level" || x.LocationType=="Bin"),ct))throw new InvalidOperationException("儲位須為同倉庫的啟用 Level 或 Bin。");
202: 45:         if (location is null || location.LocationType is not ("Level" or "Bin")) throw new InvalidOperationException("須指定啟用的 Level 或 Bin。");
203: 77:         if (!location.IsActive || location.LocationType is not ("Level" or "Bin")) throw new InvalidOperationException("儲位未啟用或層級不正確。");
211: 164:         var locations=await db.WarehouseLocations.AsNoTracking().Where(x=>x.WarehouseId==batch.WarehouseId&&x.IsActive&&(x.LocationType=="Level"||x.LocationType=="Bin")).ToListAsync(ct);
221: 93:   bool Match(WarehouseLocation l){var seen=new HashSet<int>();var chain=new List<WarehouseLocation>();WarehouseLocation? cursor=l;while(cursor!=null&&seen.Add(cursor.Id)){chain.Add(cursor);cursor=cursor.ParentLocationId.HasValue?index.GetValueOrDefault(cursor.ParentLocationId.Value):null;}bool Layer(string? code,string type)=>code==null||chain.Any(x=>x.LocationType.Equals(type,StringComparison.OrdinalIgnoreCase)&&x.SegmentCode.Equals(code,StringComparison.OrdinalIgnoreCase));return Layer(r.ZoneCode,"Zone")&&Layer(r.RackCode,"Rack")&&Layer(r.BinCode,"Bin");}
242: 104:             where l.IsActive && w.IsActive && (l.LocationType=="Level" || l.LocationType=="Bin") orderby l.Id
250: 157:             case "Location":q=from l in db.WarehouseLocations.AsNoTracking() join w in db.Warehouses on l.WarehouseId equals w.Id where warehouse.HasValue && l.WarehouseId==warehouse && w.IsActive && l.IsActive && (l.LocationType=="Level"||l.LocationType=="Bin") && (l.LocationCode.Contains(k)||l.LocationName.Contains(k)) select new PickerRow {Id=l.Id,Code=l.LocationCode,Text=l.LocationName,Meta=w.WarehouseName};break;
290: 22:     || !db.WarehouseLocations.Any(l=>l.Id==d.WarehouseLocationId && l.WarehouseId==d.WarehouseId && l.IsActive && (l.LocationType=="Level"||l.LocationType=="Bin"||d.BinId!=null))
323: 175:                 query = query.Where(x => x.LocationType == "Bin" && allowed.Contains(x.Id));
324: 176:             } else query = query.Where(x => x.LocationType != "Bin");
```

### Documentation/657_Fix02_Phase1_InventoryLocationMovableBinDatabaseRefactor_20261007.md

```text
19: Before：Warehouse → Zone → Rack → Level → Bin。舊 Level Code 帶 `-000`，舊 Bin 是 WarehouseLocation。
21: After：Warehouse → Zone → Rack → Level；Bin 是獨立可移動的 WarehouseBin。Zone 的 ParentLocationId=NULL，Rack 的 parent=Zone，Level 的 parent=Rack，父子都在同一 Warehouse。Warehouse 是獨立主檔，不是 LocationType Root 節點。
23: `InventoryCodes.LocationTypes` 只保留 Zone、Rack、Level。正式 LocationCode 範例：`WH-DY-A-R03-L02`。CreateLocation 接受 Rack 分段 `03` 或 `R03`，新建時存 `03`，組碼加 R；Level 存 `L02`。既有合法的 R03 分段也能由新階層 Trigger 接受，不為顯示另加欄位。禁止新建 Bin Location；取消 Level 的 -000 與舊 Bin 的截尾組碼。
71: 新增 nullable int BinId→WarehouseBin，NoAction。維度為 ProductSkuId + WarehouseLocationId(Level) + BinId(optional) + InventoryLotId + InventoryStatus。本 Baseline 的 InventoryLotId **必填 int**，沒有 nullable Lot，也沒有 Owner/Project/Batch 欄位作為 Balance 唯一維度；不擅自變更現有 Lot 或增加其他維度。
82: InventoryTransaction 與 OpeningBalanceItem 各新增 nullable BinId FK。交易的 WarehouseLocationId 是交易當時 Level，BinId 是當時容器；日後 Bin 搬移不改歷史交易。交易既有 Remarks、OpeningBalanceBatchId、OpeningBalanceItemId、ReversalOfTransactionId 全保留；Capture Source Trace 仍透過原 CaptureDraftFormalReceiveLink，沒有刪改 SourceType／OperationId／來源關聯。
86: 既有 Foundation Posting 只補上必要 BinId persistence：Item→Transaction、Item→Balance；Reverse 查詢鍵與反向交易加入 source.BinId；測試庫存服務的既有出庫交易保留 Balance.BinId，Level 判斷不再承認 Bin Location。沒有新增 DirectReceive 流程、Opening 表單或 Bin 輸入 API。既有 Source trigger 補 BinId 的 null-safe 對應比對，保留原開帳／反向交易來源規則。
106: 使用者已確認：**遇到任何舊 LocationType=Bin，Phase 1 THROW 並完整 Rollback，不自動轉換、停用、刪除或封存。** 原始需求的舊 Bin 資料轉換策略由此後續確認取代；若未來出現舊 Bin，另行確認獨立移轉方案。這避免保留 Bin row 卻把 LocationType CHECK 改為三種的衝突。
154: 2. 現有 LocationType：原 Zone/Rack/Level/Bin，無 Root 型別。
169: 17. InventoryCodes：三 LocationTypes、新 BinStatuses／INV_BIN constants。
```

### Documentation/657_Fix02_Phase2_LegacyBinInventory_Before_20261007.md

```text
12: - Location 必須為 Level；Bin 為 optional WarehouseBin，CurrentWarehouseLocationId 是目前所在 Level。
20: 搜尋包含 LocationType + Bin、LocationTypes.Bin、Level or Bin、WarehouseLocations + BinId/CurrentBinId、Parent/Ancestor + Bin、BinWithinLocation、BinId ?? WarehouseLocationId、Handwritten、Opening Picker、PWA／Office Lookup，以及一般 Bin/bin/箱。一般 BinId 與獨立 WarehouseBin 的正常使用也列入原始證據，不能將每個命中都視為錯誤。
21: 目前沒有找到 `LocationTypes.Bin` 這種常數使用；原本 LocationTypes 是包含 Bin 的字串清單，Phase 1 已改為 Zone/Rack/Level。
27: | Validation | GTec.Infrastructure/Services/Inventory/Capture/CaptureValidationService.cs:34–44,66,103 | 從 WarehouseLocation 取箱、以祖先鏈驗箱、接受 Level/Bin、Converted 比對使用 BinId ?? LocationId |
31: | SQL function mapping | GTec.Infrastructure/Persistence/Configurations/CaptureOfficeConfigurations.cs:30–31；Persistence/ApplicationDbContext.cs:258 | fnCaptureBinWithinLocation 仍供新 Office 查詢使用；需改新流程查詢，不能改 DB function |
36: | Foundation Picker | GTec.Procurix.Web/Areas/Inventory/Controllers/FoundationController.cs:104 | 測試儲位選擇仍接受 Level/Bin |
39: | Foundation View | GTec.Procurix.Web/Areas/Inventory/Views/Foundation/Test.cshtml:31 | 「請選擇 Level 或 Bin」舊文案 |
40: | Warehouse preview | GTec.Procurix.Web/Areas/Inventory/Models/WarehousePreviewModels.cs:81 | 入口說明仍為 Warehouse→Zone→Rack→Level→Bin |
42: | Test fixture | Tests/Inventory637/Program.cs:33 | 建立 LocationType=Bin 的舊測試資料；不得執行 |
53: - Web services：CaptureOfficeQuery、CaptureOfficeOperations（變更 Level 現在直接清 Bin）、CaptureHandwrittenService、CaptureAiStructuredService。
64: 歷史 636/653/656 等 SQL：保留舊版本來源，不執行、不修改。656 fnCaptureBinWithinLocation 原始 script 有 LocationType=Bin／祖先查詢；当前程式仍呼叫這個 function，會影響新流程，後續須從程式移除依賴。
65: Phase 1 SQLFIX2／Seed：只來源參考；其中 LocationType=Bin 偵測是拒絕 legacy 的保護，不是新 Bin-as-Location 設計；不執行或修改。
110: 133: 不是新 DB Status。Reviewed＋未刪除／未排除／未 Converted／無正式入庫 Link＋案件可編輯＋有效庫存品／Item／Base Unit／Unit＋Quantity>0＋有效 Warehouse／Location＋合法 Bin。明細採用共用 ReceiveReadiness；清單／KPI 以同等必要條件投影查詢，`inv.fnCaptureBinWithinLocation` 支援 Bin 祖先驗證，循環路徑返回 false。
111: 173: | inv.fnCaptureBinWithinLocation | 新增／更新 scalar function，供 server-side readiness 篩選 |
118: 5: 全 Solution 的 .cs／.cshtml／.js 來源以 BinId、CurrentBinId、LocationType 與 Bin、BinLocation、ParentLocation 查找；排除歷史 Migrations 與第三方 JS。找到 93 個來源命中、36 個檔案。SQL 的四個原 Bin FK、唯一鍵、三個既有階層/來源 Trigger 另由既有 636、653、654、657 編號脚本核對；舊腳本與 Migrations 不回寫。
134: 88: 18:     public static readonly IReadOnlyList<string> LocationTypes = Array.AsReadOnly(new[] { "Zone", "Rack", "Level", "Bin" });
156: 159: 161:                 var item = await receiving.CreateItemAsync(new(batch.Id, d.ItemId, d.BinId ?? d.WarehouseLocationId,
161: 176: 34:             var bin = await db.WarehouseLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == d.BinId && x.IsActive && x.LocationType == "Bin", ct);
164: 180: 66:         if (location != null && location.LocationType is not ("Level" or "Bin") && !d.BinId.HasValue) r.Error("Location", "WarehouseLocationId");
165: 181: 103:                     if (receipt == null || receipt.Status != "Posted" || receipt.ProductSkuId != d.ItemId || receipt.WarehouseId != d.WarehouseId || receipt.WarehouseLocationId != (d.BinId ?? d.WarehouseLocationId)) r.Error("ConvertedInconsistent", id: d.Id);
166: 191: 58:             if (parent.LocationType != expected) throw new InvalidOperationException("儲位必須依 Zone → Rack → Level → Bin 建立。");
167: 193: 113:         if (!await db.Warehouses.AnyAsync(x=>x.Id==item.WarehouseId && x.IsActive,ct) || location is null || !location.IsActive || location.WarehouseId!=item.WarehouseId || location.LocationType is not ("Level" or "Bin"))
168: 194: 232:         if(locationId.HasValue && !await db.WarehouseLocations.AnyAsync(x=>x.Id==locationId && x.WarehouseId==warehouseId && x.IsActive && (x.LocationType=="Level" || x.LocationType=="Bin"),ct))throw new InvalidOperationException("儲位須為同倉庫的啟用 Level 或 Bin。");
169: 202: 45:         if (location is null || location.LocationType is not ("Level" or "Bin")) throw new InvalidOperationException("須指定啟用的 Level 或 Bin。");
170: 203: 77:         if (!location.IsActive || location.LocationType is not ("Level" or "Bin")) throw new InvalidOperationException("儲位未啟用或層級不正確。");
172: 211: 164:         var locations=await db.WarehouseLocations.AsNoTracking().Where(x=>x.WarehouseId==batch.WarehouseId&&x.IsActive&&(x.LocationType=="Level"||x.LocationType=="Bin")).ToListAsync(ct);
176: 221: 93:   bool Match(WarehouseLocation l){var seen=new HashSet<int>();var chain=new List<WarehouseLocation>();WarehouseLocation? cursor=l;while(cursor!=null&&seen.Add(cursor.Id)){chain.Add(cursor);cursor=cursor.ParentLocationId.HasValue?index.GetValueOrDefault(cursor.ParentLocationId.Value):null;}bool Layer(string? code,string type)=>code==null||chain.Any(x=>x.LocationType.Equals(type,StringComparison.OrdinalIgnoreCase)&&x.SegmentCode.Equals(code,StringComparison.OrdinalIgnoreCase));return Layer(r.ZoneCode,"Zone")&&Layer(r.RackCode,"Rack")&&Layer(r.BinCode,"Bin");}
183: 242: 104:             where l.IsActive && w.IsActive && (l.LocationType=="Level" || l.LocationType=="Bin") orderby l.Id
185: 250: 157:             case "Location":q=from l in db.WarehouseLocations.AsNoTracking() join w in db.Warehouses on l.WarehouseId equals w.Id where warehouse.HasValue && l.WarehouseId==warehouse && w.IsActive && l.IsActive && (l.LocationType=="Level"||l.LocationType=="Bin") && (l.LocationCode.Contains(k)||l.LocationName.Contains(k)) select new PickerRow {Id=l.Id,Code=l.LocationCode,Text=l.LocationName,Meta=w.WarehouseName};break;
200: 290: 22:     || !db.WarehouseLocations.Any(l=>l.Id==d.WarehouseLocationId && l.WarehouseId==d.WarehouseId && l.IsActive && (l.LocationType=="Level"||l.LocationType=="Bin"||d.BinId!=null))
211: 323: 175:                 query = query.Where(x => x.LocationType == "Bin" && allowed.Contains(x.Id));
212: 324: 176:             } else query = query.Where(x => x.LocationType != "Bin");
229: 19: Before：Warehouse → Zone → Rack → Level → Bin。舊 Level Code 帶 `-000`，舊 Bin 是 WarehouseLocation。
230: 21: After：Warehouse → Zone → Rack → Level；Bin 是獨立可移動的 WarehouseBin。Zone 的 ParentLocationId=NULL，Rack 的 parent=Zone，Level 的 parent=Rack，父子都在同一 Warehouse。Warehouse 是獨立主檔，不是 LocationType Root 節點。
231: 23: `InventoryCodes.LocationTypes` 只保留 Zone、Rack、Level。正式 LocationCode 範例：`WH-DY-A-R03-L02`。CreateLocation 接受 Rack 分段 `03` 或 `R03`，新建時存 `03`，組碼加 R；Level 存 `L02`。既有合法的 R03 分段也能由新階層 Trigger 接受，不為顯示另加欄位。禁止新建 Bin Location；取消 Level 的 -000 與舊 Bin 的截尾組碼。
240: 71: 新增 nullable int BinId→WarehouseBin，NoAction。維度為 ProductSkuId + WarehouseLocationId(Level) + BinId(optional) + InventoryLotId + InventoryStatus。本 Baseline 的 InventoryLotId **必填 int**，沒有 nullable Lot，也沒有 Owner/Project/Batch 欄位作為 Balance 唯一維度；不擅自變更現有 Lot 或增加其他維度。
244: 82: InventoryTransaction 與 OpeningBalanceItem 各新增 nullable BinId FK。交易的 WarehouseLocationId 是交易當時 Level，BinId 是當時容器；日後 Bin 搬移不改歷史交易。交易既有 Remarks、OpeningBalanceBatchId、OpeningBalanceItemId、ReversalOfTransactionId 全保留；Capture Source Trace 仍透過原 CaptureDraftFormalReceiveLink，沒有刪改 SourceType／OperationId／來源關聯。
246: 86: 既有 Foundation Posting 只補上必要 BinId persistence：Item→Transaction、Item→Balance；Reverse 查詢鍵與反向交易加入 source.BinId；測試庫存服務的既有出庫交易保留 Balance.BinId，Level 判斷不再承認 Bin Location。沒有新增 DirectReceive 流程、Opening 表單或 Bin 輸入 API。既有 Source trigger 補 BinId 的 null-safe 對應比對，保留原開帳／反向交易來源規則。
256: 106: 使用者已確認：**遇到任何舊 LocationType=Bin，Phase 1 THROW 並完整 Rollback，不自動轉換、停用、刪除或封存。** 原始需求的舊 Bin 資料轉換策略由此後續確認取代；若未來出現舊 Bin，另行確認獨立移轉方案。這避免保留 Bin row 卻把 LocationType CHECK 改為三種的衝突。
267: 154: 2. 現有 LocationType：原 Zone/Rack/Level/Bin，無 Root 型別。
309: 16: Level 顯示 `WH-DY-A-03-L02-000`；它是真正的 Level 記錄，不建立 000 Bin。庫存可放於 Level 或 Bin。
315: 19: - Warehouse → Zone → Rack → Level → Bin 保持；Level 顯示尾碼 `000`，沒有虛擬 Bin。
316: 55: 測試入庫必須指定啟用的 stock-managed SKU、啟用倉庫的 Level 或 Bin、四種合法 InventoryStatus、正數及最多四位小數數量。成本可留空。序號品每筆數量為 1 並填寫唯一序號。每次入庫建立來源 `DevelopmentTest`、代碼 `TEST-637-...` 的獨立 Lot，建立一筆正值 Adjustment 與對應 Balance，不填 OpeningBalanceBatchId / ItemId。
317: 81: | 是否新增資料？ | 是，獨立 ProductType / Category / Product / SKU / InternalProfile / Warehouse / Zone / Rack / Level / Bin / Lot / Balance / 兩筆 Adjustment；必要時另新增 Unit |
319: 98: 7. 嘗試多扣、錯誤 SKU、非 Level/Bin、重複序號、非 Available 出庫；應拒絕且無新流水。關閉 EnableTestOperations 時頁面回應 404，服務也拒絕；Production 環境即使 flag=true 仍拒絕測試入口。
325: 11: 2. 新增明細：選擇啟用且管理庫存的 SKU、同倉庫的 Level / Bin；數量以 SKU 基本單位輸入。
331: 29: - 儲位先用完整 LocationCode；其次同倉庫唯一 LocationName／SegmentCode。只接受啟用的 Level / Bin；不跨倉庫、不建立虛擬 000 Bin。
337: 14: 8. **Location**：完整 LocationCode、唯一名稱／分段碼、重複 B01、Level 的 -000 顯示；只對應同倉庫既有 Level / Bin，不造 Bin。
350: 14: - Inventory Seed 由正式區 SQL 提供。批次／明細／驗證／AI／交易 Status Code 沿用既有英文值。Location 使用 Zone/Rack/Level/Bin；庫存狀態使用 Available/PendingInspection/Damaged/Scrap，避免改動現有 645 邏輯與庫存資料。未增加 Receipt/Issue/Return/Transfer 交易 Workflow。
357: 19: 物料沿用 `prd.ProductSku`；單位沿用 `cmn.Unit`；Bin 是 `inv.WarehouseLocation.LocationType = Bin`，不另外建立 Bin 主檔。使用者沿用 AspNetUsers 的 string Id。
379: 103: 依 653 規則只接受 Item 基本單位，不自行加入单位轉換。正式服務要求有效 stock-managed SKU 及 Level／Bin；序號管理品項須 Quantity=1 並填未使用序號。成本未知、GPS 未取得等 Warning 必須勾選確認。
421: 43:  // LocationId is the fixed Level; BinId references movable WarehouseBin.
423: 61:  // LocationId is the fixed Level; BinId references movable WarehouseBin.
468: 4282:                 b.HasOne("GTec.Domain.Entities.WarehouseLocation", null).WithMany().HasForeignKey("WarehouseId", "BinId").HasPrincipalKey("WarehouseId", "Id").OnDelete(DeleteBehavior.NoAction);
476: 4282:                 b.HasOne("GTec.Domain.Entities.WarehouseLocation", null).WithMany().HasForeignKey("WarehouseId", "BinId").HasPrincipalKey("WarehouseId", "Id").OnDelete(DeleteBehavior.NoAction);
484: 258:             builder.HasDbFunction(typeof(GTec.Infrastructure.Persistence.Configurations.CaptureOfficeSql).GetMethod(nameof(GTec.Infrastructure.Persistence.Configurations.CaptureOfficeSql.BinWithinLocation))!).HasName("fnCaptureBinWithinLocation").HasSchema("inv");
497: 30:  [DbFunction("fnCaptureBinWithinLocation", "inv")]
562: 161:                 var item = await receiving.CreateItemAsync(new(batch.Id, d.ItemId, d.BinId ?? d.WarehouseLocationId,
575: 34:             var bin = await db.WarehouseLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == d.BinId && x.IsActive && x.LocationType == "Bin", ct);
579: 66:         if (location != null && location.LocationType is not ("Level" or "Bin") && !d.BinId.HasValue) r.Error("Location", "WarehouseLocationId");
580: 103:                     if (receipt == null || receipt.Status != "Posted" || receipt.ProductSkuId != d.ItemId || receipt.WarehouseId != d.WarehouseId || receipt.WarehouseLocationId != (d.BinId ?? d.WarehouseLocationId)) r.Error("ConvertedInconsistent", id: d.Id);
602: 164:         var locations=await db.WarehouseLocations.AsNoTracking().Where(x=>x.WarehouseId==batch.WarehouseId&&x.IsActive&&(x.LocationType=="Level"||x.LocationType=="Bin")).ToListAsync(ct);
649: 100:     CONSTRAINT [CK_WarehouseLocation_Type] CHECK ([LocationType] IN (N'Zone',N'Rack',N'Level',N'Bin')),
652: 718:     IF EXISTS(SELECT 1 FROM inserted i JOIN inv.WarehouseLocation l ON l.Id=i.WarehouseLocationId WHERE i.Status IN(N''Confirmed'',N''Posted'') AND l.LocationType NOT IN(N''Level'',N''Bin''))
653: 719:         THROW 51636, ''Confirmed stock must reference a Level or Bin location.'', 1;
654: 743:            OR (i.LocationType=N''Bin'' AND (p.LocationType<>N''Level'' OR i.LocationCode<>LEFT(p.LocationCode,LEN(p.LocationCode)-4)+N''-''+i.SegmentCode OR i.SegmentCode NOT LIKE N''B[0-9][0-9]'')))
741: 101:  IF OBJECT_ID(N'inv.fnCaptureBinWithinLocation') IS NOT NULL AND OBJECT_ID(N'inv.fnCaptureBinWithinLocation',N'FN') IS NULL THROW 51656, '656 function name occupied by another object type.', 1;
742: 102:  EXEC(N'CREATE OR ALTER FUNCTION inv.fnCaptureBinWithinLocation(@binId int,@locationId int,@warehouseId int)
744: 108:  IF NOT EXISTS(SELECT 1 FROM inv.WarehouseLocation WHERE Id=@binId AND LocationType=N''Bin'' AND IsActive=1 AND WarehouseId=@warehouseId) RETURN 0;
752: 21:  IF EXISTS(SELECT 1 FROM inv.WarehouseLocation WHERE LocationType=N'Bin')
759: 2: -- User-approved policy: ANY legacy LocationType=Bin => THROW and full ROLLBACK.
760: 34:  IF EXISTS(SELECT 1 FROM inv.WarehouseLocation WHERE LocationType=N'Bin')
800: 284:  AND (cc.name=N'CK_WarehouseLocation_Type' OR (cc.definition LIKE N'%LocationType%' AND cc.definition LIKE N'%''Bin''%'));
871: 93:   bool Match(WarehouseLocation l){var seen=new HashSet<int>();var chain=new List<WarehouseLocation>();WarehouseLocation? cursor=l;while(cursor!=null&&seen.Add(cursor.Id)){chain.Add(cursor);cursor=cursor.ParentLocationId.HasValue?index.GetValueOrDefault(cursor.ParentLocationId.Value):null;}bool Layer(string? code,string type)=>code==null||chain.Any(x=>x.LocationType.Equals(type,StringComparison.OrdinalIgnoreCase)&&x.SegmentCode.Equals(code,StringComparison.OrdinalIgnoreCase));return Layer(r.ZoneCode,"Zone")&&Layer(r.RackCode,"Rack")&&Layer(r.BinCode,"Bin");}
887: 104:             where l.IsActive && w.IsActive && (l.LocationType=="Level" || l.LocationType=="Bin") orderby l.Id
893: 157:             case "Location":q=from l in db.WarehouseLocations.AsNoTracking() join w in db.Warehouses on l.WarehouseId equals w.Id where warehouse.HasValue && l.WarehouseId==warehouse && w.IsActive && l.IsActive && (l.LocationType=="Level"||l.LocationType=="Bin") && (l.LocationCode.Contains(k)||l.LocationName.Contains(k)) select new PickerRow {Id=l.Id,Code=l.LocationCode,Text=l.LocationName,Meta=w.WarehouseName};break;
905: 81:             new("locations","儲位管理","Inventory.Foundation.Manage","/Inventory/Foundation/Create?mode=Location","沿用 Warehouse → Zone → Rack → Level → Bin 基礎建立入口。"),
932: 22:     || !db.WarehouseLocations.Any(l=>l.Id==d.WarehouseLocationId && l.WarehouseId==d.WarehouseId && l.IsActive && (l.LocationType=="Level"||l.LocationType=="Bin"||d.BinId!=null))
963: 31:                     <div class="kt-form-item flex flex-col gap-2.5"><label asp-for="WarehouseLocationId" class="kt-form-label"></label><select asp-for="WarehouseLocationId" asp-items="Model.Locations" class="kt-select"><option value="">請選擇 Level 或 Bin</option></select></div>
999: 175:                 query = query.Where(x => x.LocationType == "Bin" && allowed.Contains(x.Id));
1000: 176:             } else query = query.Where(x => x.LocationType != "Bin");
1160: 33: var loc=new WarehouseLocation {WarehouseId=wh.Id,LocationType="Bin",SegmentCode="B01",LocationCode="WH-TEST-A-01-L01-B01",LocationName="TEST"};
1166: 145:         f.L1=await f.Service.CreateLocationAsync(new(f.Wh.Id,level.Id,"Bin","B01","B01"),"tester");f.L2=await f.Service.CreateLocationAsync(new(f.Wh.Id,level.Id,"Bin","B02","B02"),"tester");return f;
```

### Documentation/Warehouse/636_InventoryOpeningBalanceCore.md

```text
16: Level 顯示 `WH-DY-A-03-L02-000`；它是真正的 Level 記錄，不建立 000 Bin。庫存可放於 Level 或 Bin。
```

### Documentation/Warehouse/637_InventoryPolicyAndDevelopmentTesting.md

```text
19: - Warehouse → Zone → Rack → Level → Bin 保持；Level 顯示尾碼 `000`，沒有虛擬 Bin。
55: 測試入庫必須指定啟用的 stock-managed SKU、啟用倉庫的 Level 或 Bin、四種合法 InventoryStatus、正數及最多四位小數數量。成本可留空。序號品每筆數量為 1 並填寫唯一序號。每次入庫建立來源 `DevelopmentTest`、代碼 `TEST-637-...` 的獨立 Lot，建立一筆正值 Adjustment 與對應 Balance，不填 OpeningBalanceBatchId / ItemId。
81: | 是否新增資料？ | 是，獨立 ProductType / Category / Product / SKU / InternalProfile / Warehouse / Zone / Rack / Level / Bin / Lot / Balance / 兩筆 Adjustment；必要時另新增 Unit |
98: 7. 嘗試多扣、錯誤 SKU、非 Level/Bin、重複序號、非 Available 出庫；應拒絕且無新流水。關閉 EnableTestOperations 時頁面回應 404，服務也拒絕；Production 環境即使 flag=true 仍拒絕測試入口。
```

### Documentation/Warehouse/638_InventoryInitialOpening.md

```text
11: 2. 新增明細：選擇啟用且管理庫存的 SKU、同倉庫的 Level / Bin；數量以 SKU 基本單位輸入。
```

### Documentation/Warehouse/639_OpeningExcelImport.md

```text
29: - 儲位先用完整 LocationCode；其次同倉庫唯一 LocationName／SegmentCode。只接受啟用的 Level / Bin；不跨倉庫、不建立虛擬 000 Bin。
```

### Documentation/Warehouse/639_VisualStudio_Verification.md

```text
14: 8. **Location**：完整 LocationCode、唯一名稱／分段碼、重複 B01、Level 的 -000 顯示；只對應同倉庫既有 Level / Bin，不造 Bin。
```

### Documentation/Warehouse/646_InventoryMasterDataAndReceiptSource.md

```text
14: - Inventory Seed 由正式區 SQL 提供。批次／明細／驗證／AI／交易 Status Code 沿用既有英文值。Location 使用 Zone/Rack/Level/Bin；庫存狀態使用 Available/PendingInspection/Damaged/Scrap，避免改動現有 645 邏輯與庫存資料。未增加 Receipt/Issue/Return/Transfer 交易 Workflow。
```

### Documentation/Warehouse/653_PwaCaptureOfficeReviewCoreFoundation.md

```text
19: 物料沿用 `prd.ProductSku`；單位沿用 `cmn.Unit`；Bin 是 `inv.WarehouseLocation.LocationType = Bin`，不另外建立 Bin 主檔。使用者沿用 AspNetUsers 的 string Id。
```

### Documentation/Warehouse/654_PwaPhotoReceiving.md

```text
103: 依 653 規則只接受 Item 基本單位，不自行加入单位轉換。正式服務要求有效 stock-managed SKU 及 Level／Bin；序號管理品項須 Quantity=1 並填未使用序號。成本未知、GPS 未取得等 Warning 必須勾選確認。
```

### GTec.Application/Inventory/IOpeningExcelImportService.cs

```text
72:         new("Location","LocationCode / Level"),new("BinCode","BinCode"),new("Quantity","數量（SKU 基本單位）"),new("Unit","單位"),
```

### GTec.Domain/Entities/CaptureImportEntities.cs

```text
43:  // LocationId is the fixed Level; BinId references movable WarehouseBin.
61:  // LocationId is the fixed Level; BinId references movable WarehouseBin.
```

### GTec.Infrastructure/Migrations/20261005010000_PwaCaptureOfficeReviewCoreFoundation653.Designer.cs

```text
4282:                 b.HasOne("GTec.Domain.Entities.WarehouseLocation", null).WithMany().HasForeignKey("WarehouseId", "BinId").HasPrincipalKey("WarehouseId", "Id").OnDelete(DeleteBehavior.NoAction);
```

### GTec.Infrastructure/Migrations/ApplicationDbContextModelSnapshot.cs

```text
4282:                 b.HasOne("GTec.Domain.Entities.WarehouseLocation", null).WithMany().HasForeignKey("WarehouseId", "BinId").HasPrincipalKey("WarehouseId", "Id").OnDelete(DeleteBehavior.NoAction);
```

### GTec.Infrastructure/Sql/20261001_170000_636_InventoryOpeningBalanceCore.sql

```text
100:     CONSTRAINT [CK_WarehouseLocation_Type] CHECK ([LocationType] IN (N'Zone',N'Rack',N'Level',N'Bin')),
718:     IF EXISTS(SELECT 1 FROM inserted i JOIN inv.WarehouseLocation l ON l.Id=i.WarehouseLocationId WHERE i.Status IN(N''Confirmed'',N''Posted'') AND l.LocationType NOT IN(N''Level'',N''Bin''))
719:         THROW 51636, ''Confirmed stock must reference a Level or Bin location.'', 1;
743:            OR (i.LocationType=N''Bin'' AND (p.LocationType<>N''Level'' OR i.LocationCode<>LEFT(p.LocationCode,LEN(p.LocationCode)-4)+N''-''+i.SegmentCode OR i.SegmentCode NOT LIKE N''B[0-9][0-9]'')))
```

### GTec.Infrastructure/Sql/656_OfficeCaptureReviewWorkbench_Production.sql

```text
101:  IF OBJECT_ID(N'inv.fnCaptureBinWithinLocation') IS NOT NULL AND OBJECT_ID(N'inv.fnCaptureBinWithinLocation',N'FN') IS NULL THROW 51656, '656 function name occupied by another object type.', 1;
102:  EXEC(N'CREATE OR ALTER FUNCTION inv.fnCaptureBinWithinLocation(@binId int,@locationId int,@warehouseId int)
108:  IF NOT EXISTS(SELECT 1 FROM inv.WarehouseLocation WHERE Id=@binId AND LocationType=N''Bin'' AND IsActive=1 AND WarehouseId=@warehouseId) RETURN 0;
```

### GTec.Infrastructure/Sql/657Fix02Phase1_DayuanWarehouseLocations_Seed.sql

```text
21:  IF EXISTS(SELECT 1 FROM inv.WarehouseLocation WHERE LocationType=N'Bin')
```

### GTec.Infrastructure/Sql/657Fix02Phase1_InventoryLocationMovableBin_Production.sql

```text
2: -- User-approved policy: ANY legacy LocationType=Bin => THROW and full ROLLBACK.
34:  IF EXISTS(SELECT 1 FROM inv.WarehouseLocation WHERE LocationType=N'Bin')
284:  AND (cc.name=N'CK_WarehouseLocation_Type' OR (cc.definition LIKE N'%LocationType%' AND cc.definition LIKE N'%''Bin''%'));
```

### GTec.Procurix.Web/Areas/Inventory/Controllers/CaptureIntakeController.cs

```text
98:   return Json(locs.Where(Match).OrderBy(x=>x.LocationCode).Take(100).Select(x=>new{x.Id,code=x.LocationCode,name=x.LocationName,x.WarehouseId,x.LocationType,binId=bin?.Id,binCode=r.BinCode,binLocation,binMatches=bin==null?false:bin.IsActive&&bin.Status=="Active"&&bin.CurrentWarehouseLocationId==x.Id}));
```

### GTec.Procurix.Web/Areas/Inventory/Controllers/OpeningBalancesController.cs

```text
161:             case "Bin":q=db.WarehouseBins.AsNoTracking().Where(b=>b.IsActive&&b.Status=="Active"&&b.CurrentWarehouseLocationId==locationId&&db.WarehouseLocations.Any(l=>l.Id==locationId&&l.WarehouseId==warehouse&&l.IsActive&&l.LocationType=="Level")&&(b.BinCode.Contains(k)||(b.BinName!=null&&b.BinName.Contains(k)))).Select(b=>new PickerRow {Id=b.Id,Code=b.BinCode,Text=b.BinName??b.BinCode});break;
```

### GTec.Procurix.Web/Areas/Inventory/Services/CaptureHandwrittenService.cs

```text
63:    var result=JsonSerializer.Deserialize<HandwrittenPageResult>(e.ResultJson!,Json)??throw new CaptureRuleException("AiInvalidResult");if(result.Rows==null||result.Rows.Count>500||new[]{result.WarehouseCode,result.ZoneCode,result.RackCode,result.LevelCode,result.BinCode}.Any(x=>x?.Length>100))throw new CaptureRuleException("AiInvalidResult");
```

### GTec.Procurix.Web/Areas/Pwa/Services/CaptureAiStructuredService.cs

```text
41:    if(purpose=="Handwritten"){var result=JsonSerializer.Deserialize<HandwrittenPageResult>(structured,Json);if(result?.Rows==null||result.Rows.Count>500||new[]{result.WarehouseCode,result.ZoneCode,result.RackCode,result.LevelCode,result.BinCode}.Any(x=>x?.Length>100)||result.Rows.Any(x=>x.ItemName?.Length>200||x.Notes?.Length>2000))throw new CaptureRuleException("AiInvalidResult");}
```

### GTec.Procurix.Web/wwwroot/js/capture-intake.js

```text
33:   const locations=info.pages.filter(p=>p.aiResultJson).map(p=>{const r=JSON.parse(p.aiResultJson);return[r.WarehouseCode,r.ZoneCode,r.RackCode,r.LevelCode,r.BinCode].map(x=>x??'').join('|');});const warning=new Set(locations).size>1;$('import-warning').classList.toggle('hidden',!warning);$('import-warning').textContent=t('DifferentLocations');$('import-pages').replaceChildren();info.pages.forEach(p=>{const b=document.createElement('button');b.type='button';b.className='kt-btn kt-btn-outline';b.textContent=info.files.find(f=>f.id===p.fileId).originalFilename+' · '+t('PageNo')+' '+p.pageNo+' · '+t('Status.'+p.status);b.onclick=()=>guard(()=>openPage(p.id));$('import-pages').append(b);});}
51:  async function openPage(id){const data=await api('PageRows/'+id);currentPage=data.page;rows=data.rows;$('page-image').src=base+'PageImage/'+id;$('page-original').href=base+'Original/'+currentPage.fileId;const observed=JSON.parse(currentPage.aiResultJson||'{}');$('page-result').textContent=['Warehouse','Zone','Rack','Level','Bin'].map(k=>t(k)+': '+(observed[k+'Code']??observed[k.toLowerCase()+'Code']??t('None'))).join(' / ')+'\n'+(currentPage.aiResultJson||'');$('confirm-all-check').checked=false;
```

