# 0002 SPEC-v0.7.0-0002-01 契約差異

狀態 BLOCKED / REVIEW_REQUIRED。四份正式資料包已讀取，三份內容檔原始SHA256與WorkExecute所列完全一致。WorkExecute自身SHA256由原始位元組實測，使用者本次回覆未附獨立的自身預期SHA256，記錄其測得值及Drive File ID；未假稱完成外部預期值比對。

## D01 Vendor必填簡稱缺值

凍結工作簿Vendor工作表沒有ShortName列，其他三份SPEC也未定案此欄。實際TEST org.Vendor.ShortName為NOT NULL。VendorEditDto第18～20行以Required限制，VendorService.CreateAsync第250行呼叫NormalizeRequired；空值會拋出必填欄位不可為空。TEST以22198499統編、公司名稱、簡稱、英文或網站查詢0筆，現況無可沿用Vendor。

需ChatGPT在新版SPEC中核定ShortName。既往未凍結對話不作為本次替代資料包。

## D02 VendorCode產碼契約不一致

凍結工作簿Vendor B7/C7要求Existing org.Vendor standard／GENERATED_AT_WRITE。實際VendorService.CreateAsync第251～260行接受model.VendorCode，空白轉NULL，僅驗證非空代碼unique。VendorEditDto第9～11行未標Required，TEST Schema VendorCode可空；repository目標搜尋未找到VendorCode自動產碼器。

需ChatGPT核定依現有可空輸入契約保存NULL，或交付明確且已核准的VendorCode／既有規則。無法從現有程式自動產生這個未定案代碼。

## D03 必要屬性待核定

真實PIPE CategoryAttribute為0。可沿用LENGTH_M，另外四個專用屬性與五個分類關聯的精確技術提案列於MasterDataProposal.md，需新版SPEC或具體主檔授權確認。沒有擅改既有屬性、建立主檔或修改Schema。

## 對執行門檻的影響

凍結WorkExecute規定業務必需Gate FAIL／NOT TESTED應回報BLOCKED，供應商必填契約不符時須停止其依賴寫入。現在停於上述規格差異。原Runner整合已獲允許，但本組Vendor輸入與必要主檔尚無完整可驗證契約，尚未修改Runner或啟動隔離業務寫入。原PREP28項完全沿用，不重跑。

0002_01唯讀SQL已實際執行。0002_02～06未產生、未凍結、未執行。完成缺項定案後從此批次證據續作單組Runner整合、隔離AT與SQL；目前尚未到AWAITING_TEST_WRITE_APPROVAL。
