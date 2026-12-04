# 639 建議在 Visual Studio／測試區驗證

本版依指示未執行 Build、SQL 或實際測試，以下是待驗證項目，不是 PASS 報告。
先執行 639 T-SQL，再於具備 .NET 10 的 Visual Studio 編譯 Web／Solution。
測試資料只使用測試環境，驗證完成以測試資料庫快照還原清理；不要直接刪改正式不可變 Ledger。

1. **正常匯入**：建立啟用 SKU／基本單位及同倉庫儲位；Draft 批次上傳任意欄名 `.xlsx`。檢查 Mapping 預選、Preview 不新增明細，確認後才增加 Draft，Ledger / Balance 不變。
2. **Worksheet / Header**：兩張工作表、Header 在第 3 列；只匯入選定工作表／標題後資料，空白列忽略，原始列號正確。
3. **Mapping**：料號 / 品號 / Item No / SKU、品名、規格、儲位、庫存數量等別名；手動更改、忽略欄、目標重複／必填缺少，應有明確錯誤。
4. **混合結果**：有效列、找不到 SKU、跨倉庫儲位、錯誤數字混合；預覽可見全部列與訊息，確認只匯入 Valid。
5. **成本空白**：空成本欄／無成本欄為 Warning；預設跳過，勾選包含 Warning 後可匯入，UnitCost 仍 null。非空文字成本為 Error。
6. **數量／單位**：零、負數、五位小數、過大數、文字、`1,5` 應標 Error；合法千分位與數值儲存格可解析。非 SKU 基本單位 Error；省略單位時採基本單位。
7. **SKU Matching**：前置零 SKU；唯一／歧義 ProductCode、Barcode、品名；唯一品名 Warning，歧義 Error，沒有新物料建立。
8. **Location**：完整 LocationCode、唯一名稱／分段碼、重複 B01、Level 的 -000 顯示；只對應同倉庫既有 Level / Bin，不造 Bin。
9. **Tracking**：序號品數量非 1、缺序號、正式來源 Lot 重複、同批次既有序號、Excel 內兩筆重複序號：不可直接匯入；非序號 SKU 不得帶 Serial。來源 Lot 記於來源說明，正式入庫仍由 638 建立 Lot。
10. **重複提交／並行**：同 Session 連按、重新整理重送、兩個視窗同時 Confirm：最多成功一次；不得多一套 Draft。重新上傳取得新 Session 可明確再匯入。
11. **重新驗證**：Preview 後停用 SKU、單位、Warehouse、Location；Confirm 必須以最新驗證處理。Mapping Revision 改變後舊確認拒絕。
12. **交易失敗**：用 debugger／測試 SaveChanges 注入中途失敗；明細不得部分留下，Session 不得 Completed。之後可重試或重新上傳。
13. **權限／Session**：不同使用者不能使用別人的 Token；兩小時到期需重傳；非 Draft、Posted 批次沒有 Excel 匯入入口且 Server 拒絕上傳／確認。
14. **追溯與結果**：成功總列／Warning／Error／跳過數正確；SourceDescription 保留檔名、Worksheet、列號、Session ID；長備註有截短 Warning；Session 成功後 payload 清空。
15. **638 正式入庫回歸**：匯入 Draft 仍可人工改／刪，之後 Check → Prepare → Post；Ledger / Balance 依儲位／Lot／Status 正確，Posted 唯讀，重複 Posting 拒絕。
16. **637 Policy 回歸**：無 Opening Batch 的 Receive 10 / Issue 4 仍可執行，Balance = 6。Policy / appsettings 未修改。
17. **檔案處理**：空檔、偽裝／加密 XLSX、.xls、超大檔、公式無快取、Excel 錯誤值；UI 提供清楚訊息，Technical Exception 只記 Log。
18. **KTUI**：Upload / Confirm Modal、Mapping Select、預覽 Table 橫向捲動／分頁、Alert、Loading、Back 操作，沿用既有樣式，沒有新框架。

既有 Tests/Inventory637 與 Tests/Inventory638 只為新 Session 表作最小 model 計數／fixture 相容性調整，本版未執行；原本 638 報告是該版歷史驗證，不能當作 639 驗證結果。
