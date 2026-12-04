# 660 R05 使用者本機 Review／Posting 操作

本版未執行DB狀態轉換或Posting。最新快照仍是201筆、12 PendingReview、5 Blocking；現在不能直接正式入庫。先閱讀同版PrePostingAudit的5筆與12筆清單。

## 現場資料未齊時

可以開啟批次、執行檢查、開始審核，但必須停留Draft／Reviewing。不得用SQL設Confirmed／ReadyToPost、不得刪五筆來湊Posting，也沒有提供新Excluded操作。本版不會替您完成現場尺寸判定。

## 正常操作順序

1. 套用完整包或本次ChangedFiles，確認VERSION=660、Revision R05；R05已完成Web及相依專案的Build／Razor編譯。由您啟動本機Test DB環境。
2. 以具Inventory.Foundation.Manage權限帳號進入`/Inventory/OpeningBalances`。也保留原`/Inventory/OpeningBalances/Index`路徑。以批次碼`OB-DY-660-20261027`搜尋，再開詳細頁。最新匯出BatchId=1。
3. 確認明細總數201，使用PageSize=100瀏覽3頁；目前順序按ItemId。每筆有Status／ValidationMessage／Remark與來源追溯，使用三點選單編輯／逐筆確認／Trace。
4. 先在Draft完成現場核對。136及139～142必須取得真實尺寸／型式後，透過既有主檔功能建立或選用正確Active Stock SKU，基本單位須與原數量語意一致，再編輯明細指定SKU。不得把規格1／2／3作正式規格，不做單位換算。原來源追溯保留，不假造資料。
5. 其餘7筆26、44、50、62、166、186、198亦先核對PrePostingAudit所列問題。若規格會影響SKU，先修正對應主檔／Mapping；有SKU不代表已現場確認。不用補單價，UnitCost可留NULL。
6. 執行「批次入庫操作 → 執行批次檢查」。目前五筆未補齊前仍會Blocking，這是正確結果。Check只驗證，不會把PendingReview改Confirmed。
7. 資料齊全後選「開始審核」進Reviewing。每一筆仍為PendingReview的資料，核對後在該筆三點選單按「逐筆確認」；這呼叫既有ConfirmItemAsync並重新驗證，無效SKU／位置／數量不能確認。若需改資料，先「撤回確認，返回草稿」。
8. 所有PendingReview都處理好且無Blocking，再選「確認明細，待正式入庫」。Prepare使用同一既有Service；未待審的Draft依原流程驗證後確認。仍有PendingReview時整次Prepare停止，不會一部分確認、一部分失敗。
9. 確認Batch=ReadyToPost，明細均Confirmed（若原本已有合法Excluded則略過），開「正式入庫確認」Modal。核對批次碼、倉庫、明細數及依Unit拆分的QuantitySummary，再按「確認正式入庫」。
10. **此按鈕由您本機執行**。成功後Batch=Posted、有PostedAt／PostedBy；Included Item=Posted。進Trace確認Opening Transaction、OB-{BatchId}-{ItemId}系統來源Lot與目前Balance。若顯示資料庫忙碌／併發失敗，先重新載入檢查Batch狀態，勿用SQL硬改；Service交易會回復未完成的寫入。

若先在Reviewing後才要編輯，請用既有Reopen回Draft；原已Confirmed的資料會變PendingReview並要求再確認，這是原本撤回規則，不代表可以重複Posting。

## Posting後驗證

在正確Test DB由您執行`660_R05_DayuanOpening_PostingVerification_ReadOnly_20261027.sql`。此檔只有讀取／變數／查核，**不是Schema SQL、不是Seed、不是Posting SQL**；不需要重跑660_01／660_02。所有結果限定本批BatchCode，不用全表COUNT代替驗證。

- HeaderCheck=POSTED，有PostedAt／PostedBy，ReviewCount／BlockingCount=0。
- Included Item=Posted；LotCheck=OK；ImmediatePostCheck=OK。Excluded列依原規則不產生Lot／Transaction／Balance。
- 重複Opening狀態列與孤立來源Lot查詢應0列。
- 依SKU／Level／Bin／Lot／InventoryStatus／Unit核對數量。此SQL的ImmediatePostCheck是**剛Posting後**比較；之後若移庫、出庫、調整、沖銷，Current Balance不同須按後續交易解釋，不可直接修改Balance來讓查核通過。
- 未Posting前執行會看到NOT_POSTED，不應當成已成功入庫。

再開綜合查詢驗收：品項ELEC-BOX-00006、八角盒、1-1/4、RSG 管保護蓋；儲位WH-DY-A-R01-L01、WH-DY-A-R02-L03；箱子BIN-0026、BIN-0085、BIN-0137。確認庫存來自正式Balance，點「查看」在Detail按SKU／狀態／BaseUnit核對正數量。

Layer／Bin清單不把不同SKU的量混成一個Qty；非空時顯示材料種類數，實際Qty由Detail分列核對。主檔存在但所選條件沒有正式庫存時，清單顯示0與既有「目前無符合條件的庫存」標示，不會說主檔不存在。

Browser Posting／Hover／Click／HTTP實測：N/A－由使用者本機Test DB執行。本版沒有替您執行上述按鈕或SQL。
