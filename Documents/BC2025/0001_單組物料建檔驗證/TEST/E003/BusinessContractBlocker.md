# Batch 0001 業務執行契約阻擋

狀態 BLOCKED — RUNNER BUSINESS CONTRACT。來源讀取已成功，指定PDF已驗證124頁、14,750,657 bytes。

使用PREP/E001已建置的原Runner做兩個READ整合探測，未修改原始碼、未執行WRITE。BusinessTarget.json顯示目標 tcp:127.0.0.1,1433／TestProcurixDb 被 Gate.ValidateTarget 拒絕，原因 TARGET_NOT_ISOLATED。BusinessObject.json顯示以合規fixture目標檢查讀取 prd.Product 的SQL時，被 OBJECT_NOT_ALLOWED 拒絕。兩案在建立資料庫連線前終止。證據見 RunnerProbes/Compatibility.json。

| 既有檔案 | 實際限制 | 支援本次業務的最小待設計差異 |
| --- | --- | --- |
| Tools/BcPrepRunner/Contract.cs / ValidateTarget、Environment | 環境限定ISOLATED_PREP，伺服器限定原LocalDB，DB名稱限定BC2025Prep_格式。 | 由外部明確核准的單組業務manifest提供TEST目標、來源、自然鍵、預期異動、SQL雜湊與授權範圍；核對受控loopback與既有TEST身份。 |
| Tools/BcPrepRunner/Contract.cs / ValidateSql | 僅單一Select／Insert／Update／Delete，物件僅dbo.PrepItems；禁止OUTPUT、一般函式與多陳述式。 | 對03～06實際凍結SQL的AST建立精確契約，安全涵蓋自然鍵解析、Identity回收、既有產碼鎖、必要驗證與稽核。維持DDL、跨庫、GO及外部副作用阻擋。 |
| Tools/BcPrepRunner/Runner.cs / Verify、Run、Reserve | 要求dbo.PrepIsolationMarker及dbo.PrepReceipts；目前驗證標記與收據屬fixture。 | TEST禁止Schema修改，需另設計可用的身份證據、持久執行紀錄與既有Audit相容的提交識別方案，明確處理UNKNOWN及獨立讀回。 |
| Tools/BcPrepRunner/Runner.cs / ExecuteStep | READ只接受單一整數結果，WRITE只比對影響列數。 | 為本批的異動明細、Before／After、必要多結果集及提交後證據定義有界匯出與預期值校驗。保留現有單連線、Serializable交易及故障處理核心。 |

上述差異可限定在兩個獨立工具檔案的執行契約與直接測試支援，應保留已驗收交易核心。如需CLI新增輸入，才評估Program.cs的必要直接相依。這是待核准的最小修正範圍，未實作。依本輪「不得修改現有C#」及業務契約無法確保時停止的要求，本輪停在此處。

03～06正式WRITE SQL尚未產生或凍結，業務等價AT標為NOT TESTED。02新增Vendor尚需身份及欄位核定。本次尚未具備可綁定SQL雜湊的TEST WRITE APPROVAL REQUEST。應先解決工具業務契約，再完成單組隔離驗證並提出一次具體WRITE核准。

資料疑義同時保留。來源公司印作百晨企業有限公司。既有SKU45與來源有尺寸、角度、材質相同的候選，OL單放口、品牌及顏色未能從既有列確認。應先裁決沿用或新增，不因試行目標而強制新增。
