# 660 R07 — Posting 前核對報告

本報告區分「已提供 DB 匯出現況」、「離線修正計畫」與「尚待使用者實際執行」。未連線 Test DB、未執行 660_03、未呼叫 Check／Prepare／Post，未宣稱實際入庫成功。

## 唯一依據

- Baseline：660_R06_Test.Procurix_StockLookupCancellationFix_20261027(3).zip。
- Data Truth：06_大園倉庫資材_期初開帳盤點_完整定案版(3).xlsx，加上 2026-10-29 本輪定案。
- DB Truth：results(20261029-011403).zip；結構依「貼上的文字 (2)(1).txt」。Schema Script 含 CREATE DATABASE，僅供核對，切勿當作本版執行腳本。
- 批次：Id=1，OB-DY-660-20261027，WarehouseId=1／WH-DY，INITIAL，OpeningDate=2026-10-27，Status=Draft。
- 開帳日期、批次名稱與原備註保留，不用日期猜測現場盤點日；批次名稱仍含舊「04版」歷程文字。

## 實際匯出現況與預期結果

| 項目 | 最新 DB 匯出（實際） | 660_03 後計畫值（未執行） | Service 檢查／Prepare 後 | 正式 Posting 後預期 |
|---|---:|---:|---|---|
| Total | 201 | 201 | 201 | 201 |
| Excluded | 0 | 4 | 4 | 4 |
| Included | 201 | 197 | 197 | 197 |
| Draft | 189 | 197 | Prepare 後 0 | 0 |
| PendingReview | 12 | 0 | 必須實查為 0 | 0 |
| Blocking | 5 | 0（已解決 Mapping／排除；尚未執行正式驗證） | CheckBatchAsync 必須實查為 0 | 0 |
| Warning | 196 | 197 | 成本為 NULL，預期仍 197 | 197 |
| Excluded 的 ValidationStatus=Valid | 0 | 4 | 既有 Check 回傳 Excluded，不變更其資料列狀態 | 4 |
| Included ProductSkuId=NULL | 5 | 0 | 必須實查為 0 | 0 |
| Posted Item | 0 | 0 | 0 | 197 |
| Source Lot／Opening Transaction／Balance | 0／0／0 | 0／0／0 | 0／0／0 | 197／197／197 |

197／197／197 以本批每筆只有 Available>0、其他狀態數量=0 為依據；正式結果須由批次限定 SQL 驗證，不是所有批次均保證一筆只有一條狀態交易。

## 201 筆數量與儲位核對

PASS（離線匯出比對）：201 筆的項次／既有 ItemId／LocationCode／BinCode／AvailableQuantity 與 06 主清冊一致；其餘三種數量皆為 0，InventoryLotId 皆為 NULL。所有儲位為 WH-DY 啟用 Level；有箱號者皆為啟用 Active 且目前儲位一致。

既有 196 筆已有正式 SKU，Product／SKU／基本單位皆啟用，庫存管理有效且非序號管理。項次 136 補 4吋 SKU；139～142 排除，無需假 SKU。這些是匯出與修正計畫檢查，不能取代執行時的 Service Validation。

## 來源 5 筆 Blocking 的本次定案

| ItemId／來源項次 | Excel 列 | 正式處理 | 過帳數量 |
|---|---:|---|---:|
| 136 | 142 | PVC 45°彎頭／4吋；完整屬性比對既有 SKU，無相符才依現行代碼規則建立 | 11 |
| 139 | 145 | Excluded，保留原始 5 個與來源，不建立 SKU | 0 |
| 140 | 146 | Excluded，保留原始 2 個與來源，不建立 SKU | 0 |
| 141 | 147 | Excluded，保留原始 2 個與來源，不建立 SKU | 0 |
| 142 | 148 | Excluded，保留原始 1 個與來源，不建立 SKU | 0 |

## 最新匯出 12 筆 PendingReview 與本次處理

下表是本次 DB 匯出的實際狀態，不將歷史 R05 判斷當成新的未確認事項。

| ItemId／來源項次 | Excel列 | 正式 Product／規格 | Location | Bin | 原數量 | 原 SKU | 原驗證 | R07 處理 |
|---|---:|---|---|---|---:|---|---|---|
| 26 | 32 | 外牙護套／1-1/4吋；Engineering Alias 外牙護口 | WH-DY-A-R02-L03 | BIN-0026 | 16 | 14 | Warning | 資料定案後 Draft／Warning，再走 Check／Prepare |
| 44 | 50 | RSG 90°彎頭／1-1/4吋，ANGLE=90 | WH-DY-A-R03-L03 | BIN-0040 | 2 | 27 | Warning | 資料定案後 Draft／Warning，再走 Check／Prepare |
| 50 | 56 | 萬向吊架下部／42mm | WH-DY-A-R03-L04 | BIN-0045 | 30 | 32 | Warning | 資料定案後 Draft／Warning，再走 Check／Prepare |
| 62 | 68 | PVC 管接頭／1-1/4吋，Color=NULL | WH-DY-A-R04-L01 | BIN-0051 | 238 | 44 | Warning | 資料定案後 Draft／Warning，再走 Check／Prepare |
| 136 | 142 | PVC 45°彎頭／4吋 | WH-DY-A-R06-L01 | BIN-0064 | 11 | NULL | Blocking | 資料定案後 Draft／Warning，再走 Check／Prepare |
| 139 | 145 | 不鏽鋼接電箱／本次排除 | WH-DY-B-R03-L01 | 散裝 | 5 | NULL | Blocking | Excluded／Valid，禁止過帳 |
| 140 | 146 | 不鏽鋼接電箱／本次排除 | WH-DY-B-R03-L02 | 散裝 | 2 | NULL | Blocking | Excluded／Valid，禁止過帳 |
| 141 | 147 | 不鏽鋼接電箱／本次排除 | WH-DY-B-R03-L02 | 散裝 | 2 | NULL | Blocking | Excluded／Valid，禁止過帳 |
| 142 | 148 | 不鏽鋼接電箱／本次排除 | WH-DY-B-R03-L02 | 散裝 | 1 | NULL | Blocking | Excluded／Valid，禁止過帳 |
| 166 | 172 | 金屬軟管／1-1/4吋／50000mm | WH-DY-B-R05-L01 | 散裝 | 1 | 139 | Warning | 資料定案後 Draft／Warning，再走 Check／Prepare |
| 186 | 192 | 不鏽鋼 U 型環／1-1/4吋 | WH-DY-C-R01-L05 | BIN-0116 | 134 | 156 | Warning | 資料定案後 Draft／Warning，再走 Check／Prepare |
| 198 | 204 | 雙層吊架／1-1/4吋 | WH-DY-C-R02-L04 | BIN-0136 | 57 | 161 | Warning | 資料定案後 Draft／Warning，再走 Check／Prepare |

ValidationMessage 原文完整保留於匯出及 SQL 執行前的 AuditLog.OldValuesJson；SourceDescription 不改寫。SQL 只清掉已定案且列入白名單的現場待確認狀態，設 Warning「尚待執行正式批次檢查」，不偽造 Service 驗證已通過。

## 06 Excel → DB 差異摘要

- 唯一正式 Product 名稱差異：項次 26，既有 ProductId=7「外牙護口」改「外牙護套」；其餘已有 SKU 的正式 Product 名稱與 Excel 一致。
- 項次 50：既有未指定尺寸 SKU 補 SIZE_MM=42。優先比對現有正式 42mm SKU；不存在且原 SKU 仍與匯出一致、未被其他流程使用時，保留原 SKU Id 補正屬性。
- 項次 136：目前 ProductSkuId=NULL，定案為 PVC 45°彎頭／4吋；離線全屬性核對未找到既有相同 SKU，執行時仍重新查詢，再依現有規則決定沿用／補建，不預先指定新 Id。
- 項次 139～142：由 PendingReview／Blocking 改為 Excluded／Valid。既有 ValidationStatus 列舉只有 Valid／Warning／Blocking，不可填入不存在的 Excluded；排除語意由 Item.Status=Excluded 表示。
- 項次 61／62／63：最新 DB 本來就沒有 COLOR 值，維持 NULL，不補顏色。正式檢查 SQL 會檢查三筆皆無猜測顏色。
- 本批 1.2吋對應的既有 PORT1_IN 已是 1.25，沿用 1-1/4吋語意；不把名目管徑換成實體 mm，也不重猜尺寸。
- 項次 47／48：45mm，原稿 4.5cm 留於 SourceDescription；項次 49 的 2.5cm 同步正規化為 25mm；42mm 只屬於項次 50 下部。
- 27 個既有 SKU 的 SIZE_CM／LENGTH_M 轉為 SIZE_MM／LENGTH_MM；使用者最後追加的正式 mm 規則優先於 Excel 原始 cm／m 顯示。BaseUnit 與 AvailableQuantity 不轉換，例如「50 公尺」的數量仍為 50 M。
- 新增 SIZE_MM／LENGTH_MM 是現有 ProductAttribute 的主檔資料列，不是 Schema；舊 SIZE_CM／LENGTH_M 的定義不更名、不改單位，避免影響其他資料。
- 所有 Item Id／Batch Id／原始 SourceDescription／盤點數量／成本／倉庫與儲位箱號均保留；只有來源 136 原 NULL SKU 需要補 Mapping。30 個修正計畫含 27 個公制 SKU、外牙護套、下部 42mm 與新增彎頭 Mapping。

## 公制長度正規化明細

| 來源項次 | 既有 SKU Id | 原屬性 | 正式屬性 |
|---|---:|---|---|
| 47, 48 | 30 | SIZE_CM=4.5 | SIZE_MM=45 |
| 49 | 31 | SIZE_CM=2.5 | SIZE_MM=25 |
| 143 | 116 | LENGTH_M=200 | LENGTH_MM=200000 |
| 144 | 117 | LENGTH_M=100 | LENGTH_MM=100000 |
| 145 | 118 | LENGTH_M=200 | LENGTH_MM=200000 |
| 146 | 119 | LENGTH_M=100 | LENGTH_MM=100000 |
| 147 | 120 | LENGTH_M=100 | LENGTH_MM=100000 |
| 148 | 121 | LENGTH_M=200 | LENGTH_MM=200000 |
| 149 | 122 | LENGTH_M=100 | LENGTH_MM=100000 |
| 151 | 124 | LENGTH_M=200 | LENGTH_MM=200000 |
| 152 | 125 | LENGTH_M=200 | LENGTH_MM=200000 |
| 155 | 128 | LENGTH_M=200 | LENGTH_MM=200000 |
| 157 | 130 | LENGTH_M=100 | LENGTH_MM=100000 |
| 159 | 132 | LENGTH_M=100 | LENGTH_MM=100000 |
| 160 | 133 | LENGTH_M=100 | LENGTH_MM=100000 |
| 161 | 134 | LENGTH_M=200 | LENGTH_MM=200000 |
| 162 | 135 | LENGTH_M=300 | LENGTH_MM=300000 |
| 163 | 136 | LENGTH_M=200 | LENGTH_MM=200000 |
| 164 | 137 | LENGTH_M=50 | LENGTH_MM=50000 |
| 165 | 138 | LENGTH_M=50 | LENGTH_MM=50000 |
| 166 | 139 | LENGTH_M=50 | LENGTH_MM=50000 |
| 167 | 140 | LENGTH_M=10 | LENGTH_MM=10000 |
| 168 | 141 | SIZE_CM=6 | SIZE_MM=60 |
| 169 | 142 | SIZE_CM=5 | SIZE_MM=50 |
| 173, 176 | 146 | SIZE_CM=8 | SIZE_MM=80 |
| 174 | 147 | SIZE_CM=8 | SIZE_MM=80 |
| 175 | 148 | SIZE_CM=6 | SIZE_MM=60 |

## 數量控制（按單位，不跨單位加總）

| Unit | 原始筆數 | 納入筆數 | 原始數量 | 納入數量 |
|---|---:|---:|---:|---:|
| CTN | 1 | 1 | 4 | 4 |
| LOT | 3 | 3 | 3 | 3 |
| M | 3 | 3 | 232 | 232 |
| PCS | 175 | 171 | 6448 | 6438 |
| ROLL | 19 | 19 | 44 | 44 |

## 尚待本機實際驗收

660_03 交易執行、成功後重跑、CheckBatchAsync、PrepareBatchAsync、PostAsync、Posting 後 197 來源 Lot／交易／Balance、Stock Lookup 正式數量與 Alias 搜尋均未在使用者 Test DB 執行，全部為 N/A－待本機執行。修正後若 Service 回傳 Blocking，不可跳過；應保留錯誤與最新 DB Truth 再處理。

## 檔案 SHA-256

- `660_R06_Test.Procurix_StockLookupCancellationFix_20261027(3).zip`：`a635dad5ee37677a6578636224836af42cf7d0e750f568bac548b01893039140`
- `06_大園倉庫資材_期初開帳盤點_完整定案版(3).xlsx`：`7d96f2da1cc21bbe281ed9a5135612b0734416a0760e6c8c5756c32362afea62`
- `results(20261029-011403).zip`：`8afe512446a5622953b8ebef74d1784d7691d214faf3e58fa68a1c7053d79046`
