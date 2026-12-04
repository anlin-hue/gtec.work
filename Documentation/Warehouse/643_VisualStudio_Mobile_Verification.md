# 643 使用者驗證清單（未執行）

請在獨立測試環境／測試 DB 使用暫存 Batch 與圖片，不在 Production 建立 fixture。應用程式每個 HTTP request 會自行 Commit，無法用 SSMS 外層 Transaction 自動回復 Web 操作；Web／AI／PWA 情境請用可還原的測試 DB／獨立檔案儲存。資料庫服務測試若使用同連線外層 Transaction，可 Rollback；否則測試後依既有正式規則清理，不直接刪除歷史 Ledger。

以下全部狀態：**NOT RUN**，不是 PASS。

1. Visual Studio Build Solution，確認既有 MaterialReviewService 的匿名快照屬性修正仍在；OpeningPresentation／Trace 與 Razor 頁面可編譯。
2. 建立 Draft Batch，手動選 SKU：基本單位／規格／候選提示正確；候選比較另開頁，不丟失尚未儲存表單。無效 Batch Location Lookup 不列出跨倉庫資料。
3. Excel 多 Worksheet／不同標題列 → Mapping → Preview → 人工 Alias → 回 Preview；既有 Alias 下次 Excel／圖片都能使用。全形數字、倉庫／儲位前後空白共用清理；非空錯誤成本拒絕，空成本警告可經確認匯入。
4. Excel 解析期間另頁確認或 Posting：新的 Session 寫入應拒絕；同 Session Confirm 重送／並行只匯入一次。需修正列不寫入 Draft。
5. 多張桌面圖片上傳只保存、狀態待辨識，不呼叫 AI；全部失敗不能顯示成功。選支援 Vision 的既有 Provider 執行，個別失敗不丟棄其他成功結果。
6. 圖片 Preview 修正／逐頁確認／物料候選／Validation → Draft。待上傳／待辨識／辨識中／已匯入候選不可修改；重新辨識仍需明確選擇取代；已匯入圖片不得再次 Import。
7. 手機 HTTPS／PWA：拍照有網路只 Upload；斷線保存 Blob、重新載入仍有 Queue、恢復網路自動補傳，失敗照片保留。相同 ClientUploadId 重試只有一張 Server Image。
8. Desktop 同一 Batch 可看到 PWA 圖片並走同一 AI／Preview／Matching／Draft。伺服器已成功但回應遺失時，再次上傳取得同一 Image Id；Batch 已 Posted 時只能取原回執，不能建立新照片。
9. Draft 明細來源追溯：Excel 原檔／Worksheet／Session、圖片原圖／候選列、PWA 拍照時間；未建立 Lot 時不顯示其他 Balance。人工替換 Draft SKU 後必須重新檢查；不改歷史 Ledger。
10. Draft 修改成功；Reviewing／ReadyToPost 撤回到 Draft 才能修改。確認明細 → ReadyToPost → Modal「確認正式入庫」，仍做最後 Item／Warehouse／Location／Unit／Tracking Validation。
11. Qty 10、nullable Cost 可 Posting；兩儲位 10／20 分開 Balance；同 Batch 雙擊／重送／並行只有一次入庫。模擬既有 Transaction 途中失敗，Ledger／Balance／Batch 一起回復。
12. Posted：Header／Detail、Excel、圖片候選、AI Import、PWA 新 Upload 的畫面與直接 POST 都拒絕寫入；來源及已完成資料可查看；物料問題只能記錄，不修改歷史。
13. 權限：Inventory.Foundation.Manage 可使用 Opening／圖片／PWA；沒有 Product.Products.Edit 不顯示主檔編輯或 Alias 啟停，直接 POST 仍拒絕。錯誤頁不显示 EF／SQL／Stack Trace。
14. 637 regression：無 Opening Batch Receive 10 → Issue 4 → Ledger／Balance 6，nullable Cost 仍成立；用既有測試入口或服務測試，完成後 Rollback／環境還原。
15. SSMS 可執行新增唯讀 `643_CheckOpeningPhase1.sql`，並按需執行原 640／641／642 schema check；它們只檢查 metadata，不是 runtime 驗收。

未通過項目請提供操作、錯誤訊息、檔案／行號；不要把未執行項目標成 PASS。
