# Product / SKU Code Generation Review

| 項目 | 實際程式 | 既有規則 |
| --- | --- | --- |
| Product 前綴及序號 | ProductSkuCodeGenerator.NextProductCodeAsync | CategoryCode Trim + ToUpperInvariant；列舉同前綴 ProductCode，逐筆取可解析整數尾碼最大值，checked 加 1 後格式 00000。不是對整串 MAX，也不依 ProductType 額外分段。當前 Product 路徑會再檢查重號及長度契約，不能私自改為另套序號。 |
| Product 正式產碼鎖 | ProductsController.Create，NumberingCommitLock.AcquireAsync | Serializable 交易取得 GTec.Numbering.Product，正式重新計碼後保存。同名查驗也在鎖內。GenerateProductCode 預覽只能顯示候選，其結果不是預留號碼。 |
| SKU 前綴及序號 | ProductSkuCodeGenerator.NextAsync，SkuCodeRules.Sequence／Format／Next | 父 ProductCode＋單一連字號＋五個 ASCII 數字。所有同父 SKU 包括停用、軟刪列，嚴格驗證前綴和長度。序號 1–99999，舊畸形資料使 Next 停止。 |
| SKU 正式產碼鎖 | ProductSkuCrudService.CreateSkuAsync，ProductSkuCodeGenerator.NextAsync | Serializable，依序 GTec.Numbering.ProductSkuCrud 及 GTec.Numbering.ProductSku。LockOwner=Transaction，超時或負結果必須停止。 |
| 最終約束 | ProductCoreConfigurations.cs／E002 SchemaIndexes.csv | ProductCode 及 SkuCode 各自 unique。首個 SKU 的 default 框架另受過濾索引保護。 |

**DIRECT T-SQL 為可設計，正式 WRITE 尚未具備安全等價證據。** 要與 UI 同時運作，必須在同資料庫、同 DB principal 與同鎖名稱上互斥，保持既有鎖順序及同 Serializable 計碼和寫入。使用核准自然鍵當場解析 Category、Product、Vendor 和 Unit 的實際 ID。ProductCode 前綴比對、.NET 整數解析及字串格式，SKU 的 Ordinal、ASCII 與界限須用邊界對照測試。單靠 MAX + 1 或 unique 違例重試不提供同樣契約。

最小後續方案是在隔離版本以現有 C# generator、命名及比對規則先建立等價案例，再經核准實作業務寫入。若可安全以 T-SQL 保持等價，保留原鎖、前置驗證及讀回證據。若無法保持，另外規劃 transaction-aware 共用應用程式服務的最小 Revision，避免呼叫會自行提交的 HTTP endpoint 破壞同批交易。當前 PREP Runner 僅驗證持有原子交易的框架，尚未進行正式產碼測試。

