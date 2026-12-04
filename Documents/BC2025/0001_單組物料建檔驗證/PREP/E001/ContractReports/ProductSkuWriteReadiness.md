# 0001 PREP / Product 與 SKU WRITE 就緒判定

**NOT READY**。既有程式契約已整理，隔離交易 Runner 已演練。首組物料及規格尚未核定，業務寫入的等價性與授權仍待完成。

| 項目 | 結論及開始 WRITE 前的條件 |
| --- | --- |
| 1 Product INSERT | 未具備。先核准試行名稱、型號、類型、分類、基礎單位、品牌歸屬、生命週期、兩種 Profile 與已解析屬性。 |
| 2 SKU INSERT | 未具備。先核准父 Product、各規格、原廠料號或明確缺值、必要單位、Default 策略並完成既有 SKU 對照。 |
| 3 Vendor | E002 的名稱比對沒有識別到百宸。需法定名稱與統編或正式 VendorCode，由管理人員核准沿用或另立；目前無法核定需要新增。Vendor 與 Brand 各自確認。 |
| 4 Category / Unit | E002 提供主檔可供對照。分類與單位能否涵蓋首組資料，待來源品名、尺寸、規格與包裝換算核定。 |
| 5 Attribute / CategoryAttribute | E002 的兩組案例顯示現有簽章可能缺少關鍵維度。逐一核對類型、允許值、單位、IsRequired、IsSkuAttribute 與必要的 typed spec。 |
| 6 ProductCode | 既有產碼、前綴與鎖已核對。正式 T-SQL 的 .NET 行為等價與併發測試待驗。 |
| 7 SkuCode | 現行父碼、五位序號、歷史列、上限與鎖已核對。待驗實際父碼及業務環境下的等價結果。 |
| 8 Audit Log | Product／SKU 應用程式稽核契約已記錄。Runner 有執行稽核與交易收據，正式業務 Audit 尚需實測 Actor、結構及同交易保存。 |
| 9 Transaction Runner | PREP 方案已實作且以隔離 fixture 驗證。現有 allowlist 僅接受此 fixture 的資料庫、物件及識別標記。 |
| 10 Batch Rollback | 實測第二步、第三步唯一約束故障以及提交前預期值失敗。獨立 SQL 讀回均為零筆合成資料與收據。 |
| 11 COMMIT UNKNOWN | 模擬回應遺失，實測有提交與無提交的資料狀態。兩路保留稽核並阻止重送，待操作人員獨立讀回與裁決。 |
| 12 正式區共用 SQL | 環境中立業務 SQL 是未來可驗證目標。此輪只交付隔離 fixture SQL，正式業務 SQL、執行器授權、環境識別及等價性均待審查。 |
| 13 來源資料 | 需原始牌價本或可追溯的頁面及列、供應商統編／VendorCode、型號與規格、原廠料號、單位與包裝換算、必要技術標準。 |
| 14 人工裁決 | 選定一組試行 Product，核准 Vendor／Brand、分類屬性及型別規格，裁決既有候選與軟刪行、Default、單位換算及 Audit Actor。 |
| 15 開始 0001 WRITE | 尚未授權。取得 ChatGPT 獨立驗收、上述裁決、隔離環境的實際業務等價證據及下一階段明確 WRITE 授權後再評估。 |

法蘭 296／298 與逆止閥 300／302 的最終等價判定皆為 INSUFFICIENT DATA。兩組各自的結構化屬性、名稱與型別證據界限列於 SKU 重複比對報告。
