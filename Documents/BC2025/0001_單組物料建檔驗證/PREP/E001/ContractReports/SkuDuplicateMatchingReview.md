# SKU Duplicate Matching Review

證據源為 TEST/E002 Result.zip，SHA-256 `cc967f5e13889590baf9e70f5c2422aec300640eac6c0d0b9259e7b58c265266`。取既有 Product、ProductSku、ProductCategory、ProductAttribute、ProductAttributeValue 及 SkuSpecificationReview CSV 四筆關聯，未重跑查重。

| Pair | Product／SKU、實際屬性 | 名稱差異與定案判讀 | 尚缺交叉驗證 |
| --- | --- | --- | --- |
| A | Product 189 `FIT-FLANGE-00001`；296 `…00002`、298 `…00004`。同 BaseUnit 1、未刪除、兩 SKU 均為不鏽鋼和 PORT1_IN=3。原廠料號皆 NULL。 | 兩名稱為 `不鏽鋼法蘭 / 3吋 / 10KA` 與 `不鏽鋼法蘭 / 3吋 / 10KB`。等級字尾顯示可能不同標準或型式，簽章缺少此維度。候選篩查為 **SIMILAR ONLY**，正式等價裁決 **INSUFFICIENT DATA**。 | E002 未交付該 SKU 的 ProductSpec_Flange 列；模型可承載 Size、Standard、Rating、Type、MaterialComposition。需要來源 10KA/10KB 定義和型式／標準比對。 |
| B | Product 191 `FIT-VALVE-00002`；300 `…00001`、302 `…00003`。同 BaseUnit 1、未刪除；屬性僅材質不鏽鋼。原廠料號 NULL。 | 名稱分別為 `不鏽鋼逆止閥 / 80A / 10K` 與 `不鏽鋼逆止閥 / 100A / 16K`，公稱尺寸和壓力等級都有差異。來源或 typed 值確認後應為 **DISTINCT SPECIFICATION**；現有證據只支持文字中的差異，正式裁決 **INSUFFICIENT DATA**。 | E002 未交付該 SKU 的 ProductSpec_Valve 列；模型可承載 Size、PressureRating、ConnectionType、BodyMaterial、ModelNumber、ValveType。需可靠的 80A/100A 與 10K/16K 對照。 |

本輪只核對 typed table 的 repository 映射及 Catalog 讀取方法，個別 typed 實際資料標記 **NOT TESTED**。四列均無原廠料號。不得把 typed 列缺席於匯出解讀為資料庫沒有 typed 列。兩組均未確認 EXACT DUPLICATE。

現行 `FindSkuIdentityAsync` 比對同 Product 正規化名稱或結構化 key 完全相同；key 使用 AttributeId、FormKC／折空白／Upper 後文字、Invariant 數字、布林、日期。Create 的空屬性特例會再比對正規化原廠料號，兩個空料號可相等。非空部分規格恰好相同時，目前邏輯會阻擋，即使名稱中的壓力等級或尺寸不同，因此需先補齊規格或另行修訂規則。單位表記、不同 Attribute 設碼、先前資料只填 typed 或名稱、及跨父 Product 之別名關聯則會讓等價候選漏判。

後續順序為核准來源／Vendor 料號及父物料識別、typed／結構化規格按類型補齊、單位換算與型別校驗、原廠料號佐證、名稱與成套規格相互核對，再於同一交易依現有規則重查歷史及軟刪。關鍵未知維度列人工裁決。採用能容納試行規格的 CategoryAttribute 如有缺項，要另行取得建置授權。

