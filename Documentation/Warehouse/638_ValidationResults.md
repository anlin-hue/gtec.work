# 638 驗證結果

Baseline：637。新版本：638。日期：2026-10-01。

| 檢查 | 結果 | 實際證據／範圍 |
|---|---|---|
| Build：Web + Application + Domain + Infrastructure + Razor | PASS | 0 Error、132 Warning，完整 Log 隨包 |
| Build：整個 GTec.Procurix.slnx | FAIL | 既有 Mobile 需要 maui-android workload；本環境未安裝，NETSDK1147 |
| Draft Opening Batch / Case A | PASS | 草稿 Qty 10，Ledger / Balance 無資料 |
| Opening Detail CRUD | PASS | 新增、修改、刪除；草稿已確認明細修改後重驗；Posted 編輯／刪除拒絕 |
| Posting / Case B | PASS | Posted、PostedBy / PostedAt、明細 Posted |
| Ledger / Case B | PASS | OpeningBalance +10、正確 batch / item / lot 來源 |
| Balance / Case B | PASS | 對應來源 Lot Balance 10 |
| Multi-Location / Case C | PASS | A01 = 10、A02 = 20，沒有合併儲位 |
| Nullable Cost / Case D | PASS | 成本 null 可確認／入庫，流水成本仍為 null |
| Duplicate Posting / Case E | PASS（連續呼叫） | 第二次 Reject，流水只有 1 筆、Balance 仍 10 |
| 並行 SQL Server Posting | 未驗證 | 既有 Serializable / RowVersion / Unique Index 保留；沒有 SQL Server 執行環境，不能宣稱並行實測 PASS |
| Validation / Case F | PASS | 不同倉庫儲位 Reject，無 Ledger / Balance；另驗證單位未啟用、負量、小數精度、重複序號 |
| Transaction Rollback / Case G | PASS（SQLite） | 第三次 Save 完成後注入失敗，批次恢復 ReadyToPost，明細 Confirmed；部分 Lot、Ledger、Balance 全數回復 |
| 637 Regression / Case H | PASS | 無 Opening Batch，Receive 10 / Issue 4，Ledger / Balance = 6 |
| 637 原測試 | PASS | 原封不動測試程式共 40 項通過（InMemory，含 SQL Server Provider model / T-SQL 語法檢查） |
| 638 Service 檢查 | PASS | 共 39 項通過；獨立 SQLite 暫存資料庫結束完整清除 |
| SQL Server Provider Model | PASS（離線） | 9 個 inv Table、int PK、Restrict FK、RowVersion、唯一來源索引 |
| SQL Server Trigger 執行 | 未驗證 | 離線 Model 檢查不等於 SQL Server 實際執行 |
| Browser / KTUI E2E | 未驗證 | Razor 編譯 PASS；沒有登入測試站執行瀏覽器驗收 |
| Migration | N/A | 無 Schema 變更，未新增／執行 EF Migration 或升級 SQL |

## FAIL 與尚未完成驗證

- 整個 Solution Build FAIL：缺少既有 MAUI Android workload，影響 Mobile 建置驗證；不是本版 Web compile error。尚未完成具備 MAUI Android／macOS iOS 環境的完整 Solution 驗證。本版未修改 Mobile／Solution。
- SQL Server Trigger、並行 Posting 與瀏覽器 UI：尚未實測，影響完整整合驗收可信度；沒有將 SQLite / Razor 編譯結果冒充 SQL Server 或 UI E2E 成功。
- 所有 A～H 都已執行於 Application Service 測試；SQL Server 及瀏覽器端驗收仍需在現有測試環境執行。

## 原始 Log

- `638_ValidationLogs/WebBuild.log`
- `638_ValidationLogs/SolutionBuild.log`
- `638_ValidationLogs/Opening638.log`
- `638_ValidationLogs/Regression637.log`

以上測試未連線 Production DB；沒有任何測試資料留下於專案或正式資料庫。
