# 660 R02 — 最新資料核對／Autocomplete／庫存明細帳名稱修正

日期：2026-10-27。VERSION=660；Revision=R02。唯一延續基準為已交付的660 R01工作樹。

## 資料庫核對結果

使用使用者新上傳的 results(20261027-065404).zip，按實際Schema欄位順序讀取，逐筆與04 Excel主清冊及R01來源映射核對。這是匯出內容核對，沒有連線／修改DB，亦未執行SQL。

| 資料 | 匯出筆數 | 結果 |
| --- | ---: | --- |
| Product | 70 | 符合來源品名＋品牌 |
| ProductSku | 164 | 符合來源單位＋typed屬性組合 |
| ProductAlias | 67 | 與來源工程用語集合相符，無同Product重複 |
| ProductCategory | 18 | 與R01分類規劃相符 |
| ProductAttribute | 19 | 與R01正式屬性相符 |
| CategoryAttribute | 52 | 與R01映射數相符 |
| ProductAttributeValue | 437 | 每筆已指定SKU的正式值與來源逐項相符 |
| OpeningBalanceBatch | 1 | OB-DY-660-20261027，INITIAL／Draft |
| OpeningBalanceItem | 201 | 189 Draft＋12 PendingReview；5筆SKU NULL；全部Lot NULL |
| WarehouseBin | 139 | 88 Active＋51 Unassigned；使用中Bin的CurrentLocation與各明細相符 |
| WarehouseBinMovement | 88 | 與首次指派箱子數相符 |
| InventoryLot | 0 | 尚未Posting，符合定案 |
| InventoryTransaction | 0 | 尚未Posting，符合定案 |
| InventoryBalance | 0 | 尚未Posting，符合定案 |

201筆的來源追蹤全文、數量、Level、Bin、SKU單位、品名、品牌以及各typed Attribute已核對一致。PendingInspection／Damaged／Scrap均為0。資料已正常寫入Draft及主檔，沒有發現本次匯出內容的初始化異常。

這份匯出不能證明其他資料庫也已執行，不推定正式／測試兩庫都已同步。使用者已回報執行660_01／660_02；本次不要求重跑。

## 為何Autocomplete有資料、查詢清單卻空白

Suggestions原本就查SKU主檔，不需要InventoryBalance，所以輸入「八角」可以取得候選；DataTable預設隱藏零庫存，而目前Balance尚無任何資料，因此結果空白是既有規則。

若僅要查看已建主檔，可在品項Filter勾選「顯示零庫存」，不要啟用Warehouse／Zone／Storage等需庫存位置的條件；正式庫存仍須依既有Opening流程整理並Posting後才會出現。沒有為了讓畫面有資料而寫入庫存或修改Zero Stock規則。

## Autocomplete實際修正

1. Desktop Suggestions Item查詢加入啟用ProductAlias，例「白鐵束環」可匹配不鏽鋼管束底下SKU。
2. 共用StockLookupService Item文字搜尋加入同一active Alias條件，避免候選可查、Enter文字卻查不到的差異；共用Web／PWA Core未分裂，既有權限／數量狀態／位置／零庫存邏輯保留。
3. 候選不再把代碼＋品名＋整段SkuName串成一個長段落。改用KTUI menu item／link，依序顯示品名、代碼、規格三行。規格移除重複的ProductName前綴；長字串使用專案既有truncate，全內容保留於button.title。
4. 沿用現有debounce、AbortController、IME composition、防舊回應覆蓋、方向鍵／Enter／Escape與點選流程。選候選仍留在原Tab刷新DataTable，再按查看進Detail；不直接跳頁。
5. 保留原Search Input、w-72寬度、Tab、Filter、Sort、PageSize、Paging、Bin Input及PWA Card。沒有新增CSS／第三方套件，沒有更改SKU正式名稱或資料。

實際Template參考：`ThemeReference/metronic-9.5.0/demo1/index.html` 的 `search_modal_mixed`／Integrations搜尋候選（kt-menu、kt-menu-default、kt-menu-item、kt-menu-link、flex flex-col gap-0.5、text-sm／text-xs）。所用class均核對現有wwwroot/assets/css/styles.css；[hidden]樣式為display:none!important，原開關不受kt-menu flex影響。

## 台帳名稱

中文「庫存台帳」統一改為「庫存明細帳」：InventoryResource.resx、InventoryResource.zh-TW.resx 的既有Feature.ledger Key，以及WarehousePreviewModels的後備名稱／說明。沿用既有Key與ledger route，不改Permission、Sidebar結構或Active規則。英文Stock Ledger保留。

原ledger目前是功能預覽頁；本次只改名，不宣稱新增完整明細帳功能，也未擴張其他預覽入口。

## DB／SQL與交付

本版沒有DB／Seed／SQL／Migration／Snapshot變更；不需另外執行T-SQL。完整包保留R01原SQL作版本歷史，ChangedFiles僅含本次修改與root VERSION=660。完整包與異動包主名稱一致，只差_ChangedFiles。

## 交付前自我驗收結果

| 項目 | 結果 | 證據／範圍 |
| --- | --- | --- |
| 新results與201筆來源逐列核對 | PASS | SourceDescription／Qty／Level／Bin／Unit／Product／Brand／typed Attribute一致 |
| 草稿與Posting邊界 | PASS | Draft189、PendingReview12、SKU NULL5；Lot／Transaction／Balance均0 |
| Alias資料集合 | PASS | 67個來源別名與匯出相同，無同Product重複 |
| Autocomplete＋Enter Alias一致 | PASS | Suggestions與共用Core均僅加active Alias Any |
| 候選樣式與安全文字輸出 | PASS | 依Template menu三行，textContent賦值，無innerHTML，完整值title保留 |
| 鍵盤／IME／留在Tab／查看Detail | PASS | 靜態Diff顯示原處理函式保留，只改候選DOM與文字輸出 |
| 中文台帳殘留 | PASS | Web .cs／.cshtml／.resx已無台帳／臺帳，沿用Feature.ledger |
| XML Resources／改動範圍 | PASS | XML可解析、資源Key集合未改；逐檔與R01比較 |
| 既有SQL／Domain／Sidebar保留 | PASS | 與R01 ZIP位元比較未改 |
| Full／ChangedFiles | PASS | 打包時CRC、相對路徑、VERSION與兩包同名檔位元核對 |
| Build／Run／Runtime Test／SQL執行／部署 | N/A | 使用者明確禁止；本次是靜態確認，等待使用者Visual Studio與UI驗收 |

尚未完成使用者Runtime驗收，沒有宣稱畫面已實測通過；未發現本次修改範圍內其他靜態Blocking Issue。
