# 662 Migration 前後資料驗證摘要

本次未連線／執行使用者正式或測試 DB。以下是已完成的靜態／語法驗證與 SQL 執行時的保護；不將使用者提供的 98 筆／629 等背景數字當成本次量測。

## 映射核對

| ProductCode（不變） | 原 SkuCode | 目標 SkuCode |
| --- | --- | --- |
| ELEC-BOX-00006 | ELEC-BOX-00006 | ELEC-BOX-00006-00001 |
| ELEC-BOX-00006 | ELEC-BOX-00006-00001 | ELEC-BOX-00006-00002 |
| ELEC-BOX-00006 | ELEC-BOX-00006-00002 | ELEC-BOX-00006-00003 |

這是指令範例的靜態映射核對，非正式 DB 匯出。SQL 執行時另輸出真實 SkuId / ProductId / ProductCode / OldCode / NewCode / OldBarcode / NewBarcode 對照。

## Mapping 規則與 Idempotency

- 已完全符合 ProductCode + 五碼數字、最小序號 1 的 Product 群組：保留代碼與既有缺號，不再次位移。
- 裸碼 + 合法舊五碼序號群組：裸碼變 1，其餘舊序號 + 1，正如上例。
- 原本人工輸入的其他不合規代碼或缺少首號的群組：以裸碼優先、數字序號其次、其餘 SkuId 排序，穩定配成從 1 開始的序號。SkuId 保留；不依 IsActive 篩選。
- 序號大於 99999、NULL／空碼、ProductCode 不合法或唯一性衝突：Rollback / Throw；不截斷序號。
- 全部合規時輸出 Already Applied / NO ACTION，SkuCode 不變；首次合規檢查可寫入中央 Audit marker。
- marker=`Inventory.SkuCode.Normalized662`。若已執行過、之後又有人寫回舊規則，重跑會拒絕再次位移，而不是把新 -00001 推成 -00002。

## 執行前後保護

| 資料 | SQL 執行時驗證 |
| --- | --- |
| Product | Count 與完整欄位快照完全相同，包含所有 ProductCode / ProductId |
| ProductSku | Count、SkuId、ProductId 及所有非 SkuCode 欄位相同；若資料庫有自動 rowversion，只排除其自動變動 |
| OpeningBalanceBatch / Item | Count 與完整資料快照相同，涵蓋 660 未入庫與 661 已入庫，不篩選狀態 |
| InventoryLot | Count、SkuId、LotCode、SourceReference 等完整快照相同 |
| InventoryTransaction | Count、Quantity Total 與完整快照相同 |
| InventoryBalance | Count、Quantity Total 與完整快照相同 |
| 所有實際指向 ProductSku 的 FK 表 | 從 sys.foreign_keys 取得，依實際 PK 排序做完整欄位快照，包含規格／供應商／Alias／Capture 等；不只查七張表 |
| SkuCode 格式 | 唯一、非空、精確 ProductCode 前綴與五碼正整數、每個 Product 首號 00001、同 Product 無重複序號、沒有裸碼 |
| Barcode | 為人工輸入的獨立識別值；全程不更新，即使文字剛好等於舊 SkuCode |

所有比較完成後才 Commit。任一失敗均 Rollback / Throw。執行成功會輸出各表 BeforeCount / AfterCount / BeforeQuantity / AfterQuantity 與 PASS，不預填未知正式數值。

## 關聯與冗餘文字檢查

- ProductSku、OpeningBalanceItem、InventoryLot、InventoryTransaction、InventoryBalance、CaptureDraft.ItemId、FormalReceiveLink、規格、供應商與 SourceAlias 等用整數 Id 關聯；改碼不改 Id，不重建資料。
- InventoryLot.SourceReference 由既有入庫流程寫入 BatchCode，與 SkuCode 無關；保留。
- OpeningBalanceImageCandidate.Sku、Excel DataJson、Capture SourceDataJson、SourceAlias.SourceJson/SourceHash、OpeningMaterialDecision.SourceJson/SourceReference/Hash、AI 輸入／輸出與 Audit/History 是原始來源或歷史證據，不是目前主檔代碼的副本；保留原始語意與 hash。Excel 預覽每次重新讀取目前 ProductSku 主檔，解析來源與對照邏輯保持既有。
- 目前 EF Entity／Configuration 中，唯一目前主檔 SkuCode 儲存欄位是 prd.ProductSku.SkuCode。SQL 執行時仍檢查實際資料庫是否有額外 *SkuCode* 文字欄位或以 SkuCode 為目標的文字 FK；若出現未審查結構，整筆中止並列出欄位，避免漏改或盲目重寫歷史。
- Stock Lookup 查詢／排序／明細與匯出皆由當次主檔 join 取得 SkuCode，不需修改 UI Template。現有 Label/QR 路由只供 Layer / Bin，payload 是儲位／箱號，不受影響。外部若另外保存舊 SKU 文字，應依 SQL 輸出 mapping 同步，原始歷史資料不回寫成新值。

## 套用

1. 停止站台寫入，備妥既有 DB 備份；在正確目標 DB 執行 `662_01_SkuCodeNormalization.sql`。
2. 檢查真實 mapping、各表前後比較與最終 Applied / PASS 或 Already Applied / NO ACTION。失敗時依 Throw 原因處理；不要重跑 660 / 661 舊匯入腳本。
3. 套用 662 Full 或 ChangedFiles，重新 Build／部署並啟動。新程式遇到尚未正規化的既有 SKU 會明確要求先執行 662 SQL，不產生混合編碼。
4. 本機 UAT 確認新增 SKU、查詢／明細／匯出，以及 660 / 661 關聯；本次沒有宣稱已實際執行正式 DB Migration。
