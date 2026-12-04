# Product Create Contract

工作樹 665 R18，分析基於原始程式及 E002 已交付證據。Product 建立流程先保存 Product 取得 ID，再保存兩個 Profile、輸入屬性和稽核，可以獨立完成。初始化 SKU 是獨立的 Create 路徑。

來源簡寫

- **PC** `GTec.Procurix.Web/Areas/Product/Controllers/ProductsController.cs`
- **VM** `GTec.Procurix.Web/Areas/Product/Models/ProductViewModels.cs`
- **EF** `GTec.Infrastructure/Persistence/Configurations/ProductCoreConfigurations.cs`
- **CRUD** `GTec.Infrastructure/Services/Products/ProductSkuCrudService.cs`，接收轉接位於同類別的 `ProductSkuCrudService.Receive.cs`
- **Name** `GTec.Infrastructure/Services/Products/ProductSkuNamingService.cs`／`GTec.Domain/Products/SkuNameFormatter.cs`
- **Generator** `GTec.Infrastructure/Services/Products/ProductSkuCodeGenerator.cs`

| 項目 | Actual source / Method | Rule | Required data | SQL implementation consideration |
| --- | --- | --- | --- | --- |
| 01 ProductCode | PC Create／Generator NextProductCodeAsync | 由伺服器取得，分類前綴及五碼序號 | 已核准且有效的 CategoryCode | 交易與鎖內即時計算，保存實際 ID／Code |
| 02 ProductType | PC Create、Validate | 由分類帶出，分類及類型均須啟用 | Category→Type 唯一且有效 | 同交易重查，避免傳入不同 Type |
| 03 ProductCategory | VM ProductCategoryId、PC Create、EF ProductConfiguration | 有效分類，必要 FK | 核准分類業務鍵 | 目標 DB 唯一解析，未知停止 |
| 04 CategoryCode | Generator NextProductCodeAsync | Trim、ToUpperInvariant，空值報錯 | 分類真實代碼 | 舊序號及比較邏輯須一致，見產碼報告 |
| 05 BaseUnit | VM BaseUnitId、PC Validate、EF | 必填，有效 Unit，FK Restrict | UnitCode | 使用單位主檔，自購／採購單位歧義先確認 |
| 06 Brand | PC Validate、EF ProductConfiguration | 可空，已指定須有效 | 可用 BrandCode 或核准空值 | 與 Vendor 分開解析 |
| 07 Name 正規化 | PC N()/Validate、Name ValidateProductAsync／ValidateProductName、VM | Trim、空白無效、最多 200。專用名稱驗證使用品牌資料 | 核准物料名及品牌 | 遵守現有名稱格式驗證，再比對 DB collation |
| 08 完全相同 | PC MatchingProducts／Create | Trim 名稱、Category、Brand、Trim Model 四條件一致阻擋；NULL Model 合併至空字串 | 四欄 Natural Identity 候選 | 名稱本身不是全球唯一鍵，須重驗四欄 |
| 09 相似 | PC SimilarProducts／CreateCandidates | 活躍範圍指未軟刪候選。名稱互含或同 Model，最多 10 列，完全相同優先 | 名稱、Model、查對範圍 | 相似回報人工裁決，不變更現有資料 |
| 10 Alias | PC Create、EF ProductAliasConfiguration | 此 Create 未附帶建立 Alias。Alias 有 Product＋名稱唯一約束，讀取查詢使用啟用 Alias | 核准別名及來源 | 需要別名時另定案關聯與分類，不能隨正式名稱猜建 |
| 11 IsActive | PC Create／VM、EF | 應用程式明確 true，EF default true | 無用戶輸入 | 保持 Create 行為 |
| 12 IsDeleted | EF ProductConfiguration | 預設 false，ConcurrencyToken | 無用戶輸入 | 保持未刪除，DeletedAt／By 初始空 |
| 13 Soft Delete | PC MatchingProducts／Create | 查 Products 包含軟刪，精確重複應停止並提示檢查復原 | 軟刪現況 | 不復原、不重用歷史 ID 或代碼 |
| 14 InternalProfile | PC Create、Validate、VM，EF ProductInternalProfileConfiguration | 每次 Create 存一筆，ProductId 一對一；IsStockItem 由 Type.AllowsStock；VM 採購預設 true；資產／序號／批號預設 false。安全庫存需啟用庫存 | 類型和核准設定 | 同交易建立 Profile；成本、安全庫存按核准規則，牌價不能當標準成本 |
| 15 CommerceProfile | PC Create／Validate、VM，EF | 每次 Create 存一筆；可銷售、發布預設 false，未發布時 PublishedAt NULL；發布需可銷售與唯一非空 Slug | 核准銷售／發布設定 | 同交易建立；試行未授權時維持未發布 |
| 16 CreatedAt／CreatedBy | PC Create、EF ProductConfiguration | 應用程式使用同一 UTC now，CreatedBy 為 Actor；DB CreatedAt 另有 UTC 預設 | 可稽核 Actor、UTC | 不猜帳號或寫死跨環境 ID |
| 17 Audit | PC Create／CRUD AuditAsync | 同交易 pending 事件，Create/Target/Actor/新值／ChangedFields；屬性另有事件 | 核准 Actor、歸因與變更內容 | 應用稽核語意與 Runner 交易收據不同，兩者都要設計 |
| 18 Transaction | PC Create | Serializable，Product／Profiles／屬性／Audit 同交易；照片走外部資源補償 | 交易範圍 | 本批排除照片副作用 |
| 19 Concurrency | PC Create、NumberingCommitLock.AcquireAsync、EF | Transaction-owned 數字鎖 GTec.Numbering.Product，代碼 unique | 真實 scope、同 DB principal | 交易內重驗候選、拿鎖才計碼 |
| 20 完整性 | PC Create、CRUD SaveAttributesAsync、EF | Product + Profiles + 有提供的屬性及稽核；Product-level ProductSkuId=NULL，無 SKU 要求 | 核准屬性和必填策略 | 查驗 FK、Profile 兩筆與預期屬性。此 Create 呼叫 SaveReceiveAttributesAsync／SaveAttributesAsync，未見另呼叫 ValidateAttributeIntegrityAsync；分類必填須在試行規格明訂並預驗。 |

**欄位分類**。資料庫核心為 PK Identity、ProductCode、ProductName、ProductTypeId、ProductCategoryId、BaseUnitId、生命週期值及 CreatedAt。Brand／Model／製造商料號／描述／刪除欄位可空。應用程式額外補 Actor、兩 Profile、核准的屬性及稽核。產品代碼、Identity 與 UTC 由執行端或資料庫生成。直接寫入測試不在本輪授權。

