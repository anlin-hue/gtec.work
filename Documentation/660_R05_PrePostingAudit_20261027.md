# 660 R05 大園期初盤點 Posting 前資料核對

唯一資料內容依據：results(20261027-083530).zip。這是匯出快照靜態核對，不是連線DB執行Service的結果。

BatchCode=OB-DY-660-20261027，BatchId=1，Warehouse=WH-DY，Status=Draft。
201筆：189 Draft／12 PendingReview；Validation為196 Warning／5 Blocking。Lot、Transaction、Balance均0。未執行Review／Posting、未改資料。

## 5筆Blocking

以下5筆全部屬原12筆現場確認資料；正式SKU均NULL，並非成本問題。未根據相似名稱配對其他尺寸SKU。

|ItemId|Excel Row|SKU Id|Product／SKU|Location|Bin|Available／Unit|Status／Validation|ValidationMessage|本次判定|
|---|---|---|---|---|---|---|---|---|---|
|136|142|NULL|PVC 45°彎頭 / 尚無正式SKU|WH-DY-A-R06-L01|BIN-0064|11.0000 PCS|PendingReview / Blocking|現場尺寸未確認，未建立假規格SKU；確認後須指定正式SKU：11個PVC 45°彎頭是否可辨識實際尺寸|尺寸／型式未確認，ProductSkuId=NULL；不能推定現有SKU。Level、Bin、數量檢查通過。|
|139|145|NULL|不鏽鋼接電箱 / 尚無正式SKU|WH-DY-B-R03-L01|散裝|5.0000 PCS|PendingReview / Blocking|現場尺寸未確認，未建立假規格SKU；確認後須指定正式SKU：不鏽鋼接電箱第1種尺寸／型式|尺寸／型式未確認，ProductSkuId=NULL；不能推定現有SKU。Level、Bin、數量檢查通過。|
|140|146|NULL|不鏽鋼接電箱 / 尚無正式SKU|WH-DY-B-R03-L02|散裝|2.0000 PCS|PendingReview / Blocking|現場尺寸未確認，未建立假規格SKU；確認後須指定正式SKU：不鏽鋼接電箱第2種尺寸／型式|尺寸／型式未確認，ProductSkuId=NULL；不能推定現有SKU。Level、Bin、數量檢查通過。|
|141|147|NULL|不鏽鋼接電箱 / 尚無正式SKU|WH-DY-B-R03-L02|散裝|2.0000 PCS|PendingReview / Blocking|現場尺寸未確認，未建立假規格SKU；確認後須指定正式SKU：不鏽鋼接電箱第3種尺寸／型式|尺寸／型式未確認，ProductSkuId=NULL；不能推定現有SKU。Level、Bin、數量檢查通過。|
|142|148|NULL|不鏽鋼接電箱 / 尚無正式SKU|WH-DY-B-R03-L02|散裝|1.0000 PCS|PendingReview / Blocking|現場尺寸未確認，未建立假規格SKU；確認後須指定正式SKU：不鏽鋼接電箱第4種尺寸／型式|尺寸／型式未確認，ProductSkuId=NULL；不能推定現有SKU。Level、Bin、數量檢查通過。|

136為11個PVC 45°彎頭未有可確認尺寸；139～142為四種不鏽鋼接電箱尺寸／型式未記錄。「規格1／2／3」僅原稿識別，不能當正式規格。五筆均維持PendingReview／Blocking，沒有建立假SKU，也沒有自動排除或刪除。

## 12筆PendingReview

|ItemId|Excel Row|SKU Id|Product／SKU|Location|Bin|Available／Unit|Status／Validation|ValidationMessage|本次判定|
|---|---|---|---|---|---|---|---|---|---|
|26|32|14|外牙護口 / ELEC-BUSH-00002|WH-DY-A-R02-L03|BIN-0026|16.0000 PCS|PendingReview / Warning|待現場確認：正式品名「外牙護口」是否需改為更正式名稱|技術驗證通過；仍需人工核對現場事項後才能確認，未代為確認。|
|44|50|27|RSG 90°彎頭 / FIT-ELBOW-00004|WH-DY-A-R03-L03|BIN-0040|2.0000 PCS|PendingReview / Warning|待現場確認：品名「RSG 90°彎頭」是否為正式名稱|技術驗證通過；仍需人工核對現場事項後才能確認，未代為確認。|
|50|56|32|萬向吊架下部 / SUP-HANGER-00002|WH-DY-A-R03-L04|BIN-0045|30.0000 PCS|PendingReview / Warning|待現場確認：萬向吊架下部是否確實沒有其他型式／尺寸規格|技術驗證通過；仍需人工核對現場事項後才能確認，未代為確認。|
|62|68|44|PVC 管接頭 / FIT-CONNECTOR-00007|WH-DY-A-R04-L01|BIN-0051|238.0000 PCS|PendingReview / Warning|待現場確認：確認實際顏色；顏色需作為SKU Attribute|技術驗證通過；仍需人工核對現場事項後才能確認，未代為確認。|
|136|142|NULL|PVC 45°彎頭 / 尚無正式SKU|WH-DY-A-R06-L01|BIN-0064|11.0000 PCS|PendingReview / Blocking|現場尺寸未確認，未建立假規格SKU；確認後須指定正式SKU：11個PVC 45°彎頭是否可辨識實際尺寸|尺寸／型式未確認，ProductSkuId=NULL；不能推定現有SKU。Level、Bin、數量檢查通過。|
|139|145|NULL|不鏽鋼接電箱 / 尚無正式SKU|WH-DY-B-R03-L01|散裝|5.0000 PCS|PendingReview / Blocking|現場尺寸未確認，未建立假規格SKU；確認後須指定正式SKU：不鏽鋼接電箱第1種尺寸／型式|尺寸／型式未確認，ProductSkuId=NULL；不能推定現有SKU。Level、Bin、數量檢查通過。|
|140|146|NULL|不鏽鋼接電箱 / 尚無正式SKU|WH-DY-B-R03-L02|散裝|2.0000 PCS|PendingReview / Blocking|現場尺寸未確認，未建立假規格SKU；確認後須指定正式SKU：不鏽鋼接電箱第2種尺寸／型式|尺寸／型式未確認，ProductSkuId=NULL；不能推定現有SKU。Level、Bin、數量檢查通過。|
|141|147|NULL|不鏽鋼接電箱 / 尚無正式SKU|WH-DY-B-R03-L02|散裝|2.0000 PCS|PendingReview / Blocking|現場尺寸未確認，未建立假規格SKU；確認後須指定正式SKU：不鏽鋼接電箱第3種尺寸／型式|尺寸／型式未確認，ProductSkuId=NULL；不能推定現有SKU。Level、Bin、數量檢查通過。|
|142|148|NULL|不鏽鋼接電箱 / 尚無正式SKU|WH-DY-B-R03-L02|散裝|1.0000 PCS|PendingReview / Blocking|現場尺寸未確認，未建立假規格SKU；確認後須指定正式SKU：不鏽鋼接電箱第4種尺寸／型式|尺寸／型式未確認，ProductSkuId=NULL；不能推定現有SKU。Level、Bin、數量檢查通過。|
|166|172|139|金屬軟管 / PIPE-FLEX-00001-00002|WH-DY-B-R05-L01|散裝|1.0000 ROLL|PendingReview / Warning|待現場確認：確認金屬軟管實際管徑|技術驗證通過；仍需人工核對現場事項後才能確認，未代為確認。|
|186|192|156|不鏽鋼 U 型環 / SUP-CLAMP-00004|WH-DY-C-R01-L05|BIN-0116|134.0000 PCS|PendingReview / Warning|待現場確認：確認不鏽鋼U型環實際尺寸|技術驗證通過；仍需人工核對現場事項後才能確認，未代為確認。|
|198|204|161|雙層吊架 / SUP-HANGER-00003-00001|WH-DY-C-R02-L04|BIN-0136|57.0000 PCS|PendingReview / Warning|待現場確認：確認雙層吊架實際尺寸|技術驗證通過；仍需人工核對現場事項後才能確認，未代為確認。|

26、44為正式品名需核對；50需確認確實無其他型式／尺寸；62需確認顏色Attribute；166、186、198需確認實際管徑／尺寸。這7筆有正式可用SKU，現行技術Validate可通過，但不等於現場問題已解決。本版不替使用者作人工確認。若核對發現規格影響SKU，先在Draft依真實資訊修正主檔與Mapping，再檢查。

## 全201筆一致性核對

- 201筆來源追溯與已定案04 Excel整理映射相同；未重新解讀來源。
- 201筆Warehouse=WH-DY且Active；Level存在、Active、屬同倉庫。
- 有Bin者均Active／IsActive，CurrentWarehouseLocationId與明細Level一致；沒有Bin者為散裝。
- 所有Available>0，PendingInspection／Damaged／Scrap均0；Draft Lot均NULL。
- 196筆已指定SKU：SKU與Product Active、InternalProfile.IsStockItem、SKU BaseUnit Active全通過；無序號管理衝突。
- 5筆SKU NULL，BaseUnit因此無法依SKU驗證，待現場補尺寸並指定正式SKU；不能因原稿寫「個」就虛構SKU單位。
- 所有201筆UnitCost=NULL；196筆沒有其他技術阻擋，成本未知僅Warning。5筆Blocking來源為缺SKU，不是成本。

## Excluded／部分Posting結論

現有狀態、Check／Prepare／Post可略過既有Excluded紀錄，但全Solution並無把一般OpeningBalanceItem正式設為Excluded的Application Service／Controller／UI操作；MaterialReview的排除語意不等於排除期初明細。

依本版限制，不新增Excluded Workflow、不用SQL改Excluded、不刪五筆來湊196筆Posting。因此本批目前不能ReadyToPost或Posted；可先開始Reviewing並人工核對資料，待五筆現場資訊補齊。這是規格允許的等待現場分支，不宣稱已完成整批Review或Posting。

## 預期正式結果（條件成立後）

若201筆均以真實SKU完成確認且數量維持本快照、沒有Excluded：預期201個來源Lot、201筆OpeningBalance Transaction、201筆按Lot分開的Balance。原因是每筆僅Available>0且每筆自有來源Lot。這是條件式預期，不是已發生的DB結果；不可把跨單位Qty相加。

LotCode依實際BatchId／ItemId為OB-1-{ItemId}。若之後改Quantity狀態或排除項目，應按正式非零狀態列數重新核對，不能強制期待固定201筆。
