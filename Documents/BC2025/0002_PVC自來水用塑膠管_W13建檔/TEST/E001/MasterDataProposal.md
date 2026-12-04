# 0002 必要主檔精確方案（待 ChatGPT 核定）

以下為基於現有Schema的技術映射提案，尚未納入任何已核准WRITE SQL。SPEC要求屬性不足時先提交必要新增清單。既有Category PIPE、Brand南亞、UnitCode M／INCH／MM均啟用。PIPE現有CategoryAttribute為0。近似內徑13mm與公稱3/8吋分別保存，OuterDiameter保持NULL。

| 物件／Code提案 | 名稱／型別 | Unit自然鍵 | 來源值 | 提案列數 |
| --- | --- | --- | --- | --- |
| prd.ProductAttribute / NOMINAL_DIAMETER_IN | 公稱尺寸／Number | INCH | 0.375 | 新增1 |
| prd.ProductAttribute / APPROX_INNER_DIAMETER_MM | 近似內徑／Number | MM | 13 | 新增1 |
| prd.ProductAttribute / APPROX_WALL_THICKNESS_MM | 近似壁厚／Number | MM | 2.5 | 新增1 |
| prd.ProductAttribute / ENGINEERING_STANDARD | 工程標準／Text | NULL | CNS 4053-1 | 新增1 |
| prd.ProductAttribute / LENGTH_M | 長度／Number | M | 4 | 沿用現有啟用定義 |
| prd.CategoryAttribute | PIPE與上述五個屬性關聯 | 由CategoryCode／AttributeCode解析 | IsSkuAttribute=true，IsRequired建議true，排序10／20／30／40／50待核定 | 新增5 |
| prd.ProductAttributeValue | 同一指定SKU的五個正確維度 | 由自然鍵解析 | 數值或文字欄位擇一 | 新增5（如新建SKU） |

四個新Code與名稱是待核准提案，新增前需在交易內重驗代碼／名稱／型別／單位。不得改變現有PORT1_IN（接口尺寸1）或SIZE_MM（一般尺寸）的語意。公稱尺寸新定義獨立於近似內徑。重量0.174kg/m及4m／支保留SourceMapping.json，不新增「支」、正式換算或價格。

Typed提案使用既有prd.ProductSpec_PlasticPipe。NominalDiameter保存3/8吋、Thickness保存2.5、Length保存4；OuterDiameter為NULL。13mm保存在APPROX_INNER_DIAMETER_MM。PipeType、Color若來源不足保持NULL，標準由ENGINEERING_STANDARD保存。近似性以專用AttributeCode及來源標題追溯。這份typed提案尚未寫入、未進行隔離業務AT。

Vendor須先解決凍結資料包缺口。新增時必填ShortName未提供，請ChatGPT新SPEC定案。資料包將VendorCode標為GENERATED_AT_WRITE，現行VendorService接受輸入、空白轉NULL並查unique，未找到自動產碼。請明定沿用可空契約的NULL，或提供經核准的VendorCode與來源規則。不得自行創造Vendor編碼。

若最終新增一組資料，粗略候選列數為Vendor1、Attribute4、CategoryAttribute5、Product1、InternalProfile1、CommerceProfile1、SKU1、AttributeValue5、Typed1、SkuVendor1，另有必需Audit。Audit數及Actor／來源追溯資料、實際Reuse與名稱校驗均未凍結，因此目前沒有可核准的最終ExpectedChanges。預期UPDATE=0、DELETE=0；實際INSERT／UPDATE／DELETE皆0。
