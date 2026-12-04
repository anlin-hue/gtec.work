# SKU Create Contract

來源簡寫

- **SC** `GTec.Infrastructure/Services/Products/ProductSkuCrudService.SkuCreate.cs`
- **SR** `GTec.Infrastructure/Services/Products/ProductSkuCrudService.Receive.cs`
- **CRUD** `GTec.Infrastructure/Services/Products/ProductSkuCrudService.cs`
- **Naming** `GTec.Infrastructure/Services/Products/ProductSkuNamingService.cs` 與 `GTec.Domain/Products/SkuNameFormatter.cs`
- **EF** `GTec.Infrastructure/Persistence/Configurations/ProductCoreConfigurations.cs`
- **Gen** `GTec.Infrastructure/Services/Products/ProductSkuCodeGenerator.cs` 與 `GTec.Domain/Inventory/SkuCodeRules.cs`

| 項目 | Actual source / Method | Rule | Required data | SQL implementation consideration |
| --- | --- | --- | --- | --- |
| 01 SkuCode | SC CreateSkuAsync／Gen NextAsync、Sequence | ProductCode＋五碼；解析同父 Product 歷史碼，畸形碼阻擋 | 父物料當前 ProductCode | Serializable、鎖、全歷史、唯一索引 |
| 02 SkuName | SC ReviewSkuCreateAsync／Naming Build、Validate | 自動產生或手動合法名稱，必填，最多 200 | 名稱模式與核准穩定規格 | 依現有 formatter 產生及驗證，禁止把 code 當規格 |
| 03 ProductId | SC CreateSkuAsync、EF | 已有啟用且未刪父物料 | 父 Product 的核准自然鍵 | 重新解析實際 ID，先有 Product |
| 04 BaseUnit | SC／CRUD ValidateProductAsync、EF | 沿用 Product BaseUnit，必須有效 | Product BaseUnit | 不以 SKU 自由覆寫 |
| 05 第一個 Default | SC CreateSkuAsync | 當 LiveProductSkus 無資料即 true。活躍範圍依 IsDeleted 取，不依 IsActive 過濾 | 所有未軟刪子列 | 同交易查數 |
| 06 唯一 Default | SC、EF | 有未刪子列時，現有 Default 數需為 1，新 SKU 為 false；過濾 unique 為 IsDefault=1 且 IsDeleted=0，涵蓋停用子列 | 未刪 Default 數 | 不自行轉移既有 Default |
| 07 完全相同 | SC FindSkuIdentityAsync | 同父 FormKC／折空白／Upper 名稱相同，或完整屬性 key 相等即阻擋；空規格特例見查重報告 | 候選名、料號、屬性值 | 依應用程式重驗，資料維度缺失交業務 |
| 08 相似 | SC FindSkuIdentityAsync | 對結構化 key 交集設 Similar；完全相同優先。條碼全表相同亦阻擋 | 結構化 key、可選 Barcode | 相似需人工裁決，不能直接合併 |
| 09 規格屬性 | SC Review/Create、SR DraftValuesAsync | 同分類 SKU 層允許屬性。最多 100，AttributeId 不重複 | 核准規格、定義與型別 | Precheck 及 commit 前校驗內容 |
| 10 CategoryAttribute | SC ValidateSkuAttributeCategoryAsync、SR DraftValuesAsync | IsSkuAttribute 且 Master IsActive；檢查分類要求的屬性 | 分類與屬性對照 | 按自然鍵解析，寫入欠缺主檔需另授權 |
| 11 ProductAttributeValue | CRUD SaveAttributesAsync、ApplyAttributeInput、EF | 同交易寫入 SKU 層資料，型別欄位擇一，OPTION 從 AllowedValuesJson 取字串；數值上限 12+6 位 | ProductId、ProductSkuId、AttributeId 與合法值 | 保留一對一邏輯、同父關係及屬性稽核 |
| 12 規格格式 | Naming InputFromValuesAsync／Display | SKU 層覆蓋 Product 同屬性；附適用單位，數值 Invariant；布林／日期不推測文字規格 | 可用屬性單位、規格表示法 | C# formatter 的完整語意需驗證等價 |
| 13 ManufacturerPartNumber | SC／SR OptionalDraftText | 可空，Trim，最多 100，參與空規格的重複條件 | 正式料號 | 原廠料號與 VendorProductCode 不同 |
| 14 PurchaseUnitId | SR ValidateReceiveSkuAsync、EF | 可空，指定時須啟用單位 | UnitCode 或核准 NULL | 確認採購／基本單位跨單位語意 |
| 15 SalesUnitId | SR ValidateReceiveSkuAsync、EF | 可空，指定時須啟用單位 | UnitCode 或核准 NULL | 換算不由 Create 自動產生 |
| 16 IsActive | SC、EF | Create true 及 DB default true | 無 | 不隱藏條件 |
| 17 IsDeleted | EF | DB default false，ConcurrencyToken | 無 | 禁止復原既有列 |
| 18 Soft Delete | SC FindSkuIdentityAsync／Create | 建立時採全表同父候選，包含已刪列，條碼亦查全表 | 歷史候選 | 衝突停止並提供管理裁決 |
| 19 Audit | SC／CRUD AuditAsync | Create 與 AttributeAdd/Edit/Remove pending event 進同一交易 | Actor 與 evidence 設計 | 應用端稽核與封裝報告各自保留 |
| 20 Transaction／Lock | SC Create、Gen、NumberingCommitLock | Serializable，依序 GTec.Numbering.ProductSkuCrud、GTec.Numbering.ProductSku | 交易，現有 DB lock scope | 不用平行的自創鎖取代既有鎖 |
| 21 ProductSpec_* | SC Create、ProductsController.Catalog.cs ReadCatalogSpecificationsAsync、ProductSpec*Configuration | Flange、Valve 等按 SKU PK 可被 Catalog 讀取。現行 Create 沒有寫入這些分型資料。 | 類型專屬來源及欄位契約 | 依來源決定何時需要分型資料，禁止假定已建立 |
| 22 Vendor | SC Create、CRUD SaveVendorAsync、EF ProductSkuVendorConfiguration | Create 不自動建立 Vendor；Vendor 關聯為另一路徑，SKU＋Vendor 唯一 | 核准供應商、料號、採購單位 | 獨立對照，價格與交易資料需核准 |
| 23 完成一致性 | SC Create、CRUD、EF | 校驗讀回 SKU/FK/Default/Code、輸入的屬性與 Audit。照片附件有獨立副作用。新增 SKU 不會另建 Product Profiles | 預期資料清單 | 驗證同交易及提交後讀回，排除本批未授權照片 |

資料庫核心為 Identity、ProductId、SkuCode、BaseUnitId、狀態和建立時間。SkuName 欄位可空性依既有 Schema，建立服務實際要求有效且非空的名稱。Purchase/SalesUnit、原廠料號及 Barcode 可空。應用程式在主列外保存屬性及稽核。只插入主列無法證明完整建立。

