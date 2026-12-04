# 660 大園倉庫期初主檔與庫存初始化＋ProductAlias Foundation

日期：2026-10-27。VERSION：660；初版交付 Revision：R01。唯一程式基準：使用者本次上傳的 659 R04 完整包；沒有套用舊 ZIP 或其他工作樹。

## 交付狀態

已完成程式與 SQL 的靜態修改／比對。**未 Build、未 Run、未 Runtime Test、未部署、未執行 SQL**。下列數量是本次來源映射結果及在提供的空主檔資料狀態下的預期新增數，並非實際 DB 寫入成功宣告。

## 四份依據與來源完整性

| 檔案 | SHA-256 |
| --- | --- |
| 659_R04_Test.Procurix_DocumentCenterSidebarTemplateFix_20261019(2).zip | `952cf0d44cbe4b7b1f30ecff0196b8917950a465d76e45308a05c18b88a03996` |
| 659_TestProcurixDb_SchemaOnly_20261027.sql | `9df0e18b3d6842345bde889d1e96497c15d46047317975f1bbb5a4decb337208` |
| results(20261027-060034).zip | `b86e3bba1dacb4408baf3efbb89a3a37213dc1c877ff6e441795956a73fbe210` |
| 04_大園倉庫資材_期初開帳盤點_18筆回寫與現場確認(1).xlsx | `1e82042c4354e75ee870ed6626d5a50f12b184e99f9decb00ccee4e1f7d66691` |

原始 Excel 未修改；主清冊 201 筆，68 個原樣 Trim 後品名，按品名＋品牌形成 70 個 Product；41 個 Level、88 個實際使用 Bin。所有 LocationCode／BinCode 已與 results 資料逐項比對；同 Bin 無跨 Location 衝突。主清冊是來源真值，歷程工作表只提供說明，不反向覆蓋主清冊。

實際 Schema Script 已核對欄位、Nullable、鍵、索引與 Check／Default。此 Script 內容未列出 CREATE TRIGGER；既有期初保護 Trigger 語意另參考 659 隨附編號 SQL。本版不新增／變更任何既有 Trigger，也不宣稱已查核線上 Trigger 狀態。

## 執行順序與部署條件

1. 由使用者先確認 660_02 頂端 `@OpeningDate`（預設 2026-10-27，是可調整的開帳會計日期，不是聲稱 Excel 的實際盤點日）。
2. 使用者於正確目標資料庫執行 `GTec.Infrastructure/Sql/660_01_WarehouseOpening_ProductAlias_Schema.sql`。
3. 再執行 `GTec.Infrastructure/Sql/660_02_WarehouseOpening_InitialData.sql`。
4. 660 程式新增 Alias 查詢會讀新表，故 Schema SQL 必須先於 660 程式使用；未加「表不存在就假裝沒有 Alias」平行流程。
5. 使用者自行 Visual Studio Build／功能驗收。本次沒有替使用者執行上述步驟。

兩支 SQL 都不綁死 `USE TestProcurixDb`，由使用者選定目標。完整專案及 ChangedFiles 都包含兩支相同 SQL，另提供各自單檔連結。

## ProductAlias Foundation

- 新 Entity `GTec.Domain/Entities/ProductAlias.cs`，Product.Aliases 一對多；DbSet 位於正式 Infrastructure ApplicationDbContext。
- 欄位：int Identity Id、int ProductId、nvarchar(200) AliasName、nvarchar(30) AliasType、bit IsActive、datetime2(7) CreatedAt／nullable UpdatedAt。
- AliasName setter 使用 .NET Trim；EF 明確使用 Property access，寫入經過 setter。DB Check 另外拒絕空字串及未 Trim 的 ASCII 前後空格。
- AliasName 明確採 `Latin1_General_100_CI_AS_SC`；唯一索引 ProductId＋AliasName 涵蓋啟用與停用別名，避免以停用狀態繞過唯一性。不同 Product 可有相同 Alias。
- FK Restrict／NO ACTION，另有 AliasName＋IsActive 搜尋索引；AliasType 預設 Engineering，CreatedAt 預設 UTC。
- 來源不同工程用語共形成 67 個 Alias；工程用語與 ProductName 相同的不重建。未寫入／取代 ProductSkuSourceAlias。
- 寫入能力由正式 Entity／DbSet 與本次 Data SQL 提供；沒有新增管理 CRUD UI 或匿名 Endpoint。未新增 Permission。
- Product 管理清單 `Areas/Product/Controllers/ProductsController.cs` 與既有 PWA 資材清單 `Areas/Pwa/Controllers/MaterialsController.cs` 的 keyword OR 條件加入 active Alias `Any`，沿用既有權限、分類、啟用與分頁／筆數限制。
- 不變更 Stock Lookup、Capture、Material Review、Vendor Discovery、採購選料與其他 Workflow 的查詢規則；Alias 搜尋範圍為上述兩個既有 Product 搜尋入口。

## Schema／Data 分離

`660_01` 只建立／驗證 prd.ProductAlias、PK／FK／索引／Default／Check，沒有任何業務資料 INSERT。對已存在表驗證欄位、Identity、CI Collation、鍵與索引及啟用的約束；異形物件中止，不覆寫既有結構。

`660_02` 只做資料初始化；使用臨時表，不新增永久 Staging、Mapping、Sequence 或替代流程。開頭清除本腳本的臨時表，支援同 SSMS 連線重跑。所有業務寫入包在同一個 SERIALIZABLE＋XACT_ABORT 交易，任一前置／後置檢查失敗即回滾。

Data SQL 亦核對實際部署的欄位型別／長度／精度／Nullable。只核對不修 Schema，不修改 Snapshot，不使用 EF Migration。

## 主檔與初始化映射

| 資料 | 提供的 DB 狀態下之預期 |
| --- | --- |
| ProductType | 沿用 MATERIAL，不新增工程資材 |
| Unit | 沿用 PCS／ROLL／LOT／M；新增 CTN（箱） |
| 屬性量綱 Unit | 必要的 INCH、CM、MM、MM2、DEG、V、DEGC，共 7 個；只表示規格量綱，不建立包裝換算 |
| Category | 18 個，兩層；管件／管材／電氣／支撐固定／線材／弱電依全部品名分類 |
| Brand | 南亞、伸泰、連米，共 3 個；空白維持 NULL |
| Product | 70 個，品名＋品牌判斷 |
| SKU | 164 個正式屬性組合；5 筆明細暫無 SKU |
| ProductAttribute | 19 個 |
| CategoryAttribute | 52 個，IsRequired=false、IsSkuAttribute=true，排序依屬性 |
| ProductAttributeValue | 437 個 typed value，沒有整段規格假 Attribute |
| Engineering Alias | 67 個 |
| Bin | 不新增；88 個使用中的 Unassigned Bin 首次指派為 Active／來源 Level，其餘不動 |
| Bin Movement | 僅本次實際首次指派寫一筆 Movement，保留既有歷史，OperationId 可追溯本次初始化 |
| Opening | 1 個 INITIAL Draft 批次、201 筆明細；189 Draft、12 PendingReview，其中 5 Blocking |
| Lot／Transaction／Balance | 本 SQL 不建立、不寫入 |

Category：管件→彎頭、三通／四通、大小頭、接頭／塞頭／清潔口；管材→金屬軟管；電氣材料→接線盒／接電箱、護口／護線套；支撐固定材料→管束／固定環、吊架／吊掛；線材→電纜、電線／配線；弱電材料→網路／電腦線。沒有無法分類而整批塞入其他。

Attribute：接口尺寸1／2／3、孔徑、尺寸、公尺長度、線徑、截面積、芯數、對數、孔數、角度、額定電壓、耐熱溫度、材質、表面處理、顏色、型式、傳輸規格。數值寫 ValueNumber，文字寫 ValueText。介面顯示可由單位還原；INCH 1.25 對應 Excel 1-1/4吋。未把線徑 mm 擅改 mm²。

未確認的顏色／材質維持缺值；熱浸鍍鋅獨立 FINISH，不當作本體材質；只有 Excel 品名已明載橘色或規格明載顏色時才建立 COLOR。沒有自行猜品牌／尺寸／材質，沒有新增無規格 Attribute。

Product BaseUnit 為該品名＋品牌主清冊第一筆的正式來源單位；每筆 SKU 使用自己的盤點單位。FR-CV 950°C 耐熱電纜同時有 ROLL／LOT，HR 耐熱電纜有 M／LOT，因此不把 Product BaseUnit 強制套回不同單位 SKU，不新增換算，PurchaseUnitId／SalesUnitId 保持 NULL，不猜採購包裝。

## 取號與 SKU 唯一性

Product 沿用 659 `PreviewProductCodeAsync` 的 CategoryCode＋D5 規則，以既有 ProductCode 最大正式流水計算；與 659 Product Create 使用同一 `GTec.Numbering.Product` transaction app lock，另有本初始化專用 lock。沒有使用 Excel 項次當 PK／正式代碼，DB Identity 自行產生 Id，沒有更新或新增 NumberingSequence。

659 的預設 SKU 使用 ProductCode，額外 SKU 頁原本是人工填碼，沒有可沿用的額外 SKU 自動流水 Service。本次初始化第一個預設 SKU 沿用 ProductCode；額外 SKU 在同一鎖／交易內計算 `ProductCode-D5` 最大尾碼下一號；超過五位不截斷。不改既有 SKU UI 或日後一般建立規則。

SKU 比對使用 Product＋SKU BaseUnit＋實際 typed Attribute 集合＋ManufacturerPartNumber（本來源未提供，保持 NULL）。雙向 EXCEPT 同時檢查缺值與多值，不以 SkuName 當 Key。既有同自然識別匹配超過一筆則中止，不任選；不新增重複規格。SkuName 由 ProductName＋正式屬性名稱／值／單位組成；超過 200 字則 THROW，不截字。

## 待現場確認資料

| Excel 項次 | 品名 | 本次狀態 | 待確認 |
| --- | --- | --- | --- |
| 26 | 外牙護口 | 已對應 SKU／Warning | 正式品名「外牙護口」是否需改為更正式名稱 |
| 44 | RSG 90°彎頭 | 已對應 SKU／Warning | 品名「RSG 90°彎頭」是否為正式名稱 |
| 50 | 萬向吊架下部 | 已對應 SKU／Warning | 萬向吊架下部是否確實沒有其他型式／尺寸規格 |
| 62 | PVC 管接頭 | 已對應 SKU／Warning | 確認實際顏色；顏色需作為SKU Attribute |
| 136 | PVC 45°彎頭 | 未指定 SKU／Blocking | 11個PVC 45°彎頭是否可辨識實際尺寸 |
| 139 | 不鏽鋼接電箱 | 未指定 SKU／Blocking | 不鏽鋼接電箱第1種尺寸／型式 |
| 140 | 不鏽鋼接電箱 | 未指定 SKU／Blocking | 不鏽鋼接電箱第2種尺寸／型式 |
| 141 | 不鏽鋼接電箱 | 未指定 SKU／Blocking | 不鏽鋼接電箱第3種尺寸／型式 |
| 142 | 不鏽鋼接電箱 | 未指定 SKU／Blocking | 不鏽鋼接電箱第4種尺寸／型式 |
| 166 | 金屬軟管 | 已對應 SKU／Warning | 確認金屬軟管實際管徑 |
| 186 | 不鏽鋼 U 型環 | 已對應 SKU／Warning | 確認不鏽鋼U型環實際尺寸 |
| 198 | 雙層吊架 | 已對應 SKU／Warning | 確認雙層吊架實際尺寸 |

四筆不鏽鋼接電箱建立一個 Product，但不產生假尺寸 SKU，不把「規格1／2／3」寫入正式 Attribute；四筆來源與各自數量維持獨立 Draft。PVC 45°彎頭已有其他已知尺寸，因此缺尺寸的第136筆也不混成 Default SKU。萬向吊架下部是該 Product 唯一來源規格，依規格允許建立無假 Attribute 的 Default SKU，仍維持 PendingReview。

12 筆均保留現場問題於 SourceDescription／ValidationMessage，沒有逐筆強制正式 Posting。原規格字串及頁次保存在來源追蹤，不是正式 SKU 屬性。確認後須補真正 SKU／屬性；既有 SKU UI 可建立 SKU，未有屬性管理 UI 的部分需後續以確認後的編號 Data SQL 維護，再透過既有 Opening 明細指定正確 SKU，不在本版新增屬性管理流程。

## Location／Bin

B 區完全沿用 04 主清冊更正後 LocationCode，不再重新 mapping；原稿 B-R01／B-R02／B-R03 頁名原樣保留。

BIN-0026 所有來源均為 WH-DY-A-R02-L03。BIN-0085 為主清冊項次174、WH-DY-B-R05-L03；不使用歷程頁較早項次敘述覆蓋最新主清冊。BIN-0086 亦照目前主清冊其各自來源，不互換。散裝 BinId NULL。

腳本不移動已在其他儲位的箱子、不重新啟用 Retired、不重寫 Movement 歷史；資料若與目前 DB 狀態衝突就整批 THROW。未使用箱子不 UPDATE。

## 安全重跑與來源追蹤

固定批次識別 OB-DY-660-20261027；SourceDescription 前綴 `660-DY-04|Row=...` 保存 Excel 項次、實體列號、原稿頁、工程用語、原規格、備註、現場問題與散裝包裝說明。Mapping CSV 另列正式屬性、Product／SKU mapping key（僅暫存關聯，不是 DB PK）、單位、數量。

若相同 201 筆未修改 Draft 已存在，核對來源／數量／儲位／箱子／SKU 品名品牌單位／狀態後回傳 no-op，沒有再插入、增加庫存或重寫主檔。若已編輯、已審核進入下一批次狀態、已過帳、有 Ledger、另有 INITIAL 工作集合或 WH-DY 已有正式 INITIAL，阻擋重跑，不回復使用者進度、不自行刪批次。重跑不是「同步覆蓋」工具。

主檔自然 Key 重用，不無條件 INSERT；既有不同分類／品牌代碼／屬性單位型別／啟用狀態／CategoryAttribute flags 衝突時中止。腳本不清資料、不刪 Seed。

## 後續正式 Posting

SQL 到 OpeningBalanceBatch／Item 草稿為止；入口 `/Inventory/OpeningBalances`，由批次清單進 Detail 逐筆整理／指定 SKU、確認現場問題與開帳日期，再使用原有檢查、確認、Reviewing、ReadyToPost、Posting。5 筆未指定 SKU 在原 Validation 即會 Blocking；其他 PendingReview 仍需人工確認，不增加新 Workflow。

沿用 `InventoryFoundationService.PostCoreAsync` 的 SERIALIZABLE 交易及來源唯一性保護。正式 Posting 時才產生 OB-{BatchId}-{ItemId} 系統來源 Lot、OpeningBalance Transaction 及 Balance。這是系統交易追溯，不是假造現場批號；不改 InventoryBalance.InventoryLotId 必填設計。此交付不代表已正式入庫。

## 數量靜態核對（不同單位分開）

| SKU Base Unit | 來源筆數 | 來源數量 |
| --- | ---: | ---: |
| PCS 個 | 175 | 6448 |
| ROLL 捲 | 19 | 44 |
| LOT 批 | 3 | 3 |
| M 公尺 | 3 | 232 |
| CTN 箱 | 1 | 4 |

沒有跨單位總數量，不做單位換算。PendingInspection／Damaged／Scrap 全為0，AvailableQuantity 為來源盤點數；成本來源空白保持 NULL，Barcode NULL。

## 修改範圍與未動項目

修改清單見 `660_ChangedFiles_20261027.md`。六個 C# 檔變動（兩個新增、四個既有），兩支新 SQL、一份 CSV、兩份說明、CHANGELOG、VERSION，共13個檔案。沒有修改 View、CSS、JS、Sidebar、Hold、SOP、取號既有流程、Warehouse UI、Inventory Service、Capture、Stock Lookup、Formal Receive、ProductSpecXXX、Migration／Snapshot、Secrets／appsettings。

## 交付前自我驗收結果

以下 PASS 僅表示靜態來源／檔案比對結果，不表示 SQL 已執行或應用已編譯。

| 項目 | 結果 | 證據／範圍 |
| --- | --- | --- |
| 唯一659 R04 Baseline與原檔保留 | PASS | 按ZIP逐檔位元比較；無刪除原檔，只有清單內13檔異動 |
| Entity／Navigation／DbSet／Configuration | PASS | 同一正式 ProductAlias、長度／Nullable／CI索引／FK／Default與Schema一致；正式Context自動載入Configuration |
| Product搜尋權限與分頁保留 | PASS | 兩個原搜尋入口僅增加 active Alias Any；無權限變更 |
| Schema／Data 分離與欄位名稱 | PASS | Schema無業務資料INSERT；Data無永久DDL；所有INSERT欄位對照實際Schema，含prd.Brand實體表名 |
| 無Migration／Snapshot／ProductSpec寫入 | PASS | 基準差異與SQL寫入目標檢查 |
| MATERIAL／CTN與BOX區分 | PASS | 來源單位映射逐列比對；沒有第二個ProductType |
| 201筆來源／數量／Bin／Location | PASS | 主清冊201筆、41 Level、88 Bin，無跨儲位箱號；逐列Mapping一致 |
| B區／BIN-0026／BIN-0085 | PASS | 對照最新主清冊及results，不反向套用舊頁次 |
| 正式屬性與待確認不猜值 | PASS | 164組SKU、437 typed values；5筆無SKU、12筆PendingReview，無假規格屬性 |
| 可重跑／防止重複過帳 | PASS | 靜態檢查no-op／衝突THROW／Posted與Ledger阻擋／Serializable和共用鎖；未聲稱已做DB重跑測試 |
| Draft Lot NULL與後續Posting邊界 | PASS | INSERT Lot為NULL；既有Posting未改；SQL無Lot／Ledger／Balance寫入 |
| 不同單位／不同SKU狀態語意 | PASS | 逐單位核對，不跨單位總和；不改既有狀態查詢 |
| Changed Files Diff Review | PASS | 六個C#檔逐一比對，其餘舊檔完全相同；無範圍外Refactor |
| ZIP完整性與相對路徑 | PASS | 交付打包時逐項CRC及Full／ChangedFiles同檔位元核對；VERSION在root |
| Build／Run／Runtime Test／SQL執行／部署 | N/A | 使用者明確禁止，本次僅靜態確認，由使用者驗收；不是以N/A代替實作 |

未發現本次範圍內尚未處理的靜態 Blocking Issue。現場確認、開帳日期確認及使用者Build／SQL／功能驗收是明確保留的後續步驟，沒有宣稱已完成。
