# Batch 0001 單組來源選擇

狀態 SOURCE VERIFIED / CANDIDATE REVIEW REQUIRED。來源為使用者指定的 2025牌價本.pdf，共124頁，File ID、SHA256及頁面證據見 SourceManifest.json。

優先候選選自 PDF 第8頁、印刷第6頁。來源表格「南亞塑膠接頭新規格(2024.08)」第一列為 1½吋45°OL單放口接頭（灰色），牌價24.0元／PC、包裝55 PC／BX。牌價與包裝作來源參考，此輪沒有擬定價格或單位換算寫入。相鄰橘色列不屬本次候選。九組候選 Excel 尚未取得，這次選擇依PDF實際內容。

| 欄位 | 候選資料與證據界限 |
| --- | --- |
| ProductName | 提案 PVC OL單放口接頭。正式名稱待單放口型式與既有 Product 24／SKU45 對照後核定。 |
| SKU 規格 | 1½吋、45°、灰色。預定以現有 Formatter 產生並驗證名稱，當前業務執行 NOT TESTED。 |
| ProductType | MATERIAL／工程材料。由 FIT-ELBOW 分類現有關聯帶出。 |
| Category | FIT-ELBOW／彎頭，啟用。此為使用者授權選料下的提案。 |
| BaseUnit | 提案 PCS／個，對照來源每PC牌價，採基本計數單位。來源使用PC，系統使用PCS，需在正式計畫核定。 |
| Brand | DY-NANYA／南亞，啟用。獨立於供應商。 |
| Model | 保留來源 OL 原文於型式資料，不將整張表代碼或價格當作原廠型號。正式 ModelNumber 未定案。 |
| ManufacturerPartNumber | 來源該列沒有明列原廠料號，NULL 提案。 |
| SKU Attributes | PORT1_IN=1.5、ANGLE=45、MATERIAL=PVC、COLOR=灰色。四個定義和分類SKU層關聯均現有且啟用。PVC材質依同頁南亞PVC產品脈絡，來源列本身寫塑膠接頭，應於正式核准中確認。 |
| Typed Specification | 候選 prd.ProductSpec_Fitting。Size1=1-1/2吋、Type=OL單放口接頭、Angle=45、MaterialComposition=PVC 為提案。ConnectionMethod、Rating、Size2/3 未在來源列明列，不推補。不得轉寫到 ProductSpec_PlasticPipe。 |
| Engineering Standard / Pressure Rating | 來源接頭列沒有明列。相同頁上方管筏用 CNS12698 不得套給此接頭。 |
| Product Profiles | 新增 Product 時，InternalProfile 與 CommerceProfile 契約均須驗證。沿用既有 Product 時，須依現況核對；本次相關既有5筆有InternalProfile，CommerceProfile查無列。 |
| Vendor | PDF封面、公司簡介、目錄和封底皆為「百晨企業有限公司」，英文NAKOSIN ENTERPRISE CO.,LTD.。本輪名稱、英文、網站nakosin及電話29091617即時比對0筆。來源公司身份與任務中的「百宸」須裁決。 |
| VendorCode / TaxIdNumber | 來源頁面沒有提供。兩欄在現有Vendor契約可空，新增方案仍需具體核定VendorName、ShortName、VendorCode或NULL、TaxIdNumber或NULL與業務識別。 |
| 既有相似資料 | Product24「PVC 45°彎頭」的SKU45與本次尺寸、角度、材質相同。既有未標品牌、顏色或單放口型式。列為SIMILAR ONLY／REVIEW_REQUIRED，保留沿用方案。 |

PDF實際頁序6、7、8、9、11分別印刷4、5、6、7、8。PDF10是HI介紹頁，未顯示印刷頁碼。只對本次選定的一組進行即時資料查核。
