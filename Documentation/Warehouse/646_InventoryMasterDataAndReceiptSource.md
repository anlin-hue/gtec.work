# 646 倉儲基本資料與入庫來源整理

日期：2026-10-03。程式唯一基準：本次提供的 645 完整 ZIP；資料庫唯一參考：本次 results(5).zip。

## 完成內容

- `OpeningBalanceBatch` / `BatchType` 原名保留，未新增重複 SourceType。Entity、表單 Model、DTO 預設均改為 `GENERAL`；Service 以固定英文 Code 與啟用 CodeList 驗證。
- `INV_RECEIPT_SOURCE_TYPE`：GENERAL／一般入庫、PURCHASE／採購入庫、INITIAL／期初批次、SUPPLEMENTAL／一般補登、RETURN／退料入庫、ADJUSTMENT／其他調整。
- 21 筆 AUTO Unit 依「既有 Id＋舊 Code＋中文 Name」精確對照更新；不刪除、不合併、不換 PK／FK。中文名稱、OriginalValue、CreatedSource、IsAutoCreated 等來源紀錄保留，Aliases 補入舊／新 Code。
- 箱與盒、雙與對、付與套維持不同 UnitId，不推測合併語意。`FU_COUNT` 等獨立計數代碼保留原字義，未假設等同 SET／PAIR。正式資料若出現 Code／Name／Alias 衝突即 STOP。
- Unit Matching 改為查正式 Code，再查 Name／DisplaySymbol／Aliases；多筆命中即要求人工確認。移除 C# 硬編的另一份 KnownUnits 顯示／別名主檔，避免 `CM3`（現有工程 C.M3）誤匹配為立方公分。
- 未知來源只在既有 cmn.Unit 保存 `PENDING_`＋穩定識別值的停用候選，回傳 null，保留來源；不另建候選 Table。此識別值不是可使用的正式 UnitCode。沿用既有單位主檔管理，篩選「停用＋自動建立」，編輯正式英文 Code 並啟用，即完成人工確認。人工編輯也保留來源文字與舊 Code 別名。
- Agent 草稿保留來源 Unit Text；正式化須完成 Unit 確認才可生成成本分析表單。既有正式專案主檔建立順序／其他工作流程未重構。
- Inventory Seed 由正式區 SQL 提供。批次／明細／驗證／AI／交易 Status Code 沿用既有英文值。Location 使用 Zone/Rack/Level/Bin；庫存狀態使用 Available/PendingInspection/Damaged/Scrap，避免改動現有 645 邏輯與庫存資料。未增加 Receipt/Issue/Return/Transfer 交易 Workflow。
- 舊 `INV_OPENING_BATCH_TYPE` 優先原地轉到 `INV_RECEIPT_SOURCE_TYPE`，保留 CodeList.Id；若新類型已存在，舊列僅停用保存，不 DELETE。Seed 防重；僅更新已知系統 Seed 的中文名稱／排序，保留其他人工資料。
- `InventoryCodes.cs` 只保留邏輯／Constraint 固定 Code；既有下拉與狀態顯示讀取 CodeList 名稱、排序和啟用狀態。Razor 異動僅資料綁定，沒有版面、Sidebar、Dashboard 或 Preview Route 重整。
- 636 初始化 SQL 移除實際倉庫 Seed；646 不 Seed Warehouse、Location、Product、ProductSku、Lot、Serial。歷史 636 的舊結構定義保留，646 為接續升級腳本；正式 645 升級勿重跑 636。
- Global-ready：固定英文 Code／PK／FK 與中文顯示分離；未新增 Translation Table、Culture Switch 或 Localization Framework。

## Schema / Migration

沒有新增 Table／Column，也沒有 Rename。只更新 BatchType CHECK、Posted INITIAL Filtered Unique Index、GENERAL Default Constraint。

同一 Warehouse 僅一筆 Posted INITIAL；其他五種來源不受該唯一索引限制。開帳政策與 Service 驗證同步引用 INITIAL。

Migration：`20261003000000_InventoryMasterDataReceiptSource646`。

Migration 使用嵌入的同一份安全 SQL，避免 C# 與 SQL 維持不同 Seed／資料清理邏輯；SQL 自管交易。Down 主動停止，防止已有新來源／確認單位時盲目回退。Migration 已含於完整包與異動包。

附件 Migration History 只有 `20260518054125_InitialCreate_20260518`，與程式的歷史 Migration 不一致，且舊 ModelSnapshot 未含目前 Inventory Schema。本版不重建全站 Snapshot，也不重播歷史 Migration。正式區請直接執行指定 SQL；此 Migration 僅供已校準 History 的開發環境選用，不能直接以一般 Update-Database 補跑全套舊 Migration。

## 正式區 SQL 執行（Schema／Data 分開）

請在 SSMS 開兩個 Query，分別載入：

- `646_InventoryMasterDataReceiptSource_Schema.sql`：只修改 Constraint、Index、Default 與 Schema 階段註記，不 UPDATE 主檔／批次資料。
- `646_InventoryMasterDataReceiptSource_Data.sql`：只做 Unit 清理、CodeList Seed、既有 BatchType 轉碼，不改正式 Table 的 Schema；暫存表只用於前置檢查。

執行順序（兩支 Query，三次執行）：

1. 備份目標 645 DB 並暫停應用程式寫入。確認 SSMS 目前連線與 Database，不包在既有交易內。
2. Schema Query 使用 `@Phase = N'PREPARE'` 整份執行。建立可信任的過渡 CHECK，接受兩個舊值與六個新值；唯一索引同時保護 Posted Initial／INITIAL，不放棄期初唯一性。
3. Data Query 整份執行。保留原有 Unit／CodeList／FK／批次資料檢查及衝突停止規則，完成 Seed／Unit 清理／Initial→INITIAL／Supplemental→SUPPLEMENTAL。未知值或衝突 THROW 並回復本次 Data 交易。
4. 回到同一個 Schema Query，只將 `@Phase` 改為 `N'FINALIZE'`，整份再執行。確認 Data 後置條件，收斂為六個新 Code 的嚴格 CHECK 與 Posted INITIAL 唯一索引。
5. 三步均成功後才恢復寫入並部署 646。若 Data 失敗，Schema PREPARE 的過渡結構仍保留；維持暫停寫入，處理衝突後重跑 Data，最後 FINALIZE。拆分後各 Query 自管交易，無法跨三次執行整體回復。

不能只用兩次執行同時滿足「不混寫 DDL／DML、舊大小寫資料可轉換、最後 CHECK 嚴格限制新 Code」。所以同一支 Schema Query 先準備、後收斂，Data Query 全程不包含正式結構變更。

附件 DB ZIP 僅有資料列 TXT，沒有 Schema／Constraint／Index DDL。兩支 Query 讀取 live catalog，結構不同或資料有衝突即停止，不猜測修改。

原 `646_InventoryMasterDataReceiptSource_Production.sql` 已修正 `AS [RowCount]`，保留作為既有 Migration 的嵌入單一交易升級來源；本次手動 SSMS 升級請使用上述兩支 Query，勿在 PREPARE 與 FINALIZE 之間混跑原合併 Script。Migration History 尚未校準時不要重播舊 Migration。

## 交付與檢查範圍

依指示，未 Build、未跑實際測試、未連線或執行正式 DB SQL。完成來源對照、異動內容及封裝範圍的靜態檢視；這不代表編譯或資料庫執行已驗證。

完整包保留本次 645 所有既有檔案；645 PDF Preview 修正與相關檔案內容保持不變。異動包僅含相對本次 645 新增／修改的檔案，沒有刪除檔案。

## 附件資料參考

| Table | 匯出筆數 |
|---|---:|
| cmn.Unit | 41 |
| cmn.CodeList | 259 |
| inv.OpeningBalanceBatch | 0 |

附件 OpeningBalanceBatch 沒有資料列；SQL 仍包含既有批次轉碼與未知值檢查，以處理正式區不同步的資料。

## AUTO Unit 對照

| Id | 中文 Name | 舊 Code | 正式 Code |
|---:|---|---|---|
| 20 | 座 | AUTO_001D9C64F7F1 | SEAT_COUNT |
| 21 | 支 | AUTO_BD73499CE772 | ROD_COUNT |
| 22 | 處 | AUTO_201AF5FC3A9C | SITE_COUNT |
| 23 | 環 | AUTO_76C9AE3D0CB1 | RING_COUNT |
| 24 | 樘 | AUTO_FEA666807A24 | FRAME_COUNT |
| 25 | 株 | AUTO_0F66DC544AAB | PLANT_COUNT |
| 26 | 具 | AUTO_F2CB95FE3372 | IMPLEMENT_COUNT |
| 27 | 箱 | AUTO_702DFF992262 | CARTON |
| 28 | 盞 | AUTO_70FFE8A909C2 | LIGHT_COUNT |
| 30 | 處月 | AUTO_E7149CDF6166 | SITE_MONTH |
| 31 | 月 | AUTO_1625179BADC0 | MONTH |
| 32 | 面 | AUTO_E0CE2334B50C | FACE_COUNT |
| 33 | 人時 | AUTO_7A44650D94E0 | MAN_HOUR |
| 34 | 頂 | AUTO_094A14694A14 | TOP_COUNT |
| 35 | 付 | AUTO_FF2EEBBCEABC | FU_COUNT |
| 36 | 雙 | AUTO_B85E4D26DD06 | DOUBLE_COUNT |
| 37 | 人月 | AUTO_F5582D626FEC | MAN_MONTH |
| 38 | 根 | AUTO_092E4D5A181E | STEM_COUNT |
| 39 | 件 | AUTO_7C0025557708 | ITEM_COUNT |
| 40 | 次 | AUTO_172FB7E67B9B | OCCURRENCE |
| 41 | 孔 | AUTO_B96706168567 | HOLE_COUNT |

## 基準 SHA-256

- 645Test.Procurix_PdfPreviewSharedStorageFix_From644_20261002(4).zip：`9485d1d97853d405d6cadb9f170732f0f7528c419a2acabc75bff1330cc5ee6f`
- results(5).zip：`a58b8b29b451d0ecb38e03a2d7aeac2f17a3897d36910c0a5ce5a1667f46f1ab`
