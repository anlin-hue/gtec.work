# 0001 PREP / Runner Verification

**28 PASS、0 FAIL、0 NOT TESTED**。REAL SQL EXECUTION 均在暫時的 SQL Server LocalDB，資料庫及標記見 RunnerVerification/RunMatrix.json。本輪隔離資料庫已清除。未接入 TestProcurixDb 或 Production。

成功案以同一 SPID 執行 05、10、20、30、40，明確交易深度 1、XACT_STATE 1，提交後以同一 SPID 在交易深度 0 讀回三筆，獨立連線確認三筆資料及一筆收據。本環境在交易外的 autocommit 探測可回報原始 XACT_STATE 1；保留原始讀數，以 @@TRANCOUNT 0 證明無顯式交易，且不接受 XACT_STATE -1。第二步、第三步及預期結果故障均在執行稽核中標記 ROLLED_BACK，獨立讀回各為 0 筆資料與 0 筆收據。

RUN-19 以程式注入提交回應遺失。實際提交完成後中斷回應時，獨立讀回 3 筆合成資料及 1 筆收據；送出提交前中斷時讀回 0／0。兩案皆報 UNKNOWN，重送分別由資料庫收據及本機嘗試檔拒絕。實體網路封包中斷 NOT TESTED。RUN-20 使用實際 SQL 鎖等待逾時，以及由 harness 主動關閉 SqlConnection。關閉連線案由獨立讀回證明 0／0，Runner 保留 ROLLBACK_UNVERIFIED。附件內有提交後驗證失敗的額外案例證明 COMMITTED_READBACK_FAILED 不會重送。

隔離工具 Restore 與 Build 實際執行，最終 0 錯誤、0 警告。初期 harness 修正 SQL 狀態欄位型別及交易外 XACT_STATE 判讀後以新資料庫重新測完 28 項。工具以本機 NuGet 套件快取還原，未執行網路弱點來源查詢。

| ID | 要求 | 實作位置 | 模式 | 執行證據（RunnerVerification/） | 結果 |
| --- | --- | --- | --- | --- | --- |
| RUN-01 | Manifest 讀取 | Contract.cs / Gate.Load、SQL AST | STATIC | 01-success/Manifest.json | PASS |
| RUN-02 | Step 排序 | Contract.cs / Gate.Load、SQL AST | STATIC | 01-success/Manifest.json + Run.json | PASS |
| RUN-03 | 必要 SQL 存在檢查 | Contract.cs / Gate.Load、SQL AST | STATIC | 02-missing/Run.json | PASS |
| RUN-04 | 重複 Step ID 阻擋 | Contract.cs / Gate.Load、SQL AST | STATIC | 03-step-id/Run.json | PASS |
| RUN-05 | SHA256 不符阻擋 | Contract.cs / Gate.Load、SQL AST | STATIC | 04-hash/Run.json | PASS |
| RUN-06 | READ / WRITE 分離 | Contract.cs、Runner.cs / Gate.Load、Verify | REAL SQL EXECUTION + STATIC | 05-read/Run.json + 05-read-denied/Run.json | PASS |
| RUN-07 | 未授權 WRITE 阻擋 | Contract.cs / Gate.Load、SQL AST | STATIC | 06-no-write/Run.json + BadApproval.json | PASS |
| RUN-08 | 不符環境阻擋 | Contract.cs、Runner.cs / Gate.Load、Verify | STATIC + REAL SQL EXECUTION | 07-wrong-environment/Run.json + 05-read/WrongMarker.json | PASS |
| RUN-09 | 多檔共用連線 | Runner.cs / Run、Session、ExecuteStep | REAL SQL EXECUTION | 01-success/Run.json | PASS |
| RUN-10 | 多檔共用交易 | Runner.cs / Run、Session、ExecuteStep | REAL SQL EXECUTION | 01-success/Run.json | PASS |
| RUN-11 | 第二步 SQL 失敗 | Runner.cs / RollbackAndVerify、稽核 | REAL SQL EXECUTION | 08-second-fail/Run.json | PASS |
| RUN-12 | 第二步失敗後回復 | Runner.cs / RollbackAndVerify、稽核 | REAL SQL EXECUTION | 08-second-fail/Run.json + IndependentReadback.json | PASS |
| RUN-13 | 第三步失敗後整批回復 | Runner.cs / RollbackAndVerify、稽核 | REAL SQL EXECUTION | 09-third-fail/Run.json + IndependentReadback.json | PASS |
| RUN-14 | 提交前檢查失敗後回復 | Runner.cs / RollbackAndVerify、稽核 | REAL SQL EXECUTION | 10-check-fail/Run.json + IndependentReadback.json | PASS |
| RUN-15 | 全部檢查通過才提交 | Runner.cs / Run、Session、ExecuteStep | REAL SQL EXECUTION | 01-success/Run.json + IndependentReadback.json | PASS |
| RUN-16 | 提交後重讀 | Runner.cs / Run、Session、ExecuteStep | REAL SQL EXECUTION | 01-success/Run.json | PASS |
| RUN-17 | 重複執行防護 | Runner.cs / Reserve、application lock、receipt | REAL SQL EXECUTION | 01-success/Duplicate.json + IndependentReadback.json | PASS |
| RUN-18 | 同批併發互斥 | Runner.cs / Reserve、application lock、receipt | REAL SQL EXECUTION | 11-concurrency/First.json + Second.json | PASS |
| RUN-19 | 不明提交停止重試 | Runner.cs / Reserve、application lock、receipt | MOCK RESPONSE FAULT + REAL SQL EXECUTION | 12-commit-lost/ + 12-commit-not-received/ | PASS |
| RUN-20 | 逾時與中斷處理 | Runner.cs / RollbackAndVerify；Fixture.cs / 故障注入 | REAL SQL EXECUTION + INJECTED CONNECTION CLOSE | 13-timeout/Run.json + 13-disconnect/Run.json + IndependentReadback.json | PASS |
| RUN-21 | 阻擋 SQL 自行 COMMIT | Contract.cs / Gate.Load、SQL AST | STATIC | 14-reject-commit/Run.json | PASS |
| RUN-22 | 阻擋 USE | Contract.cs / Gate.Load、SQL AST | STATIC | 15-reject-use/Run.json | PASS |
| RUN-23 | 阻擋 GO | Contract.cs / Gate.Load、SQL AST | STATIC | 16-reject-go/Run.json | PASS |
| RUN-24 | SQL 與識別碼注入檢查 | Contract.cs / Gate.Load、SQL AST | STATIC | 17-reject-object/Run.json + 17-reject-filename/Run.json | PASS |
| RUN-25 | 機密不輸出 | Runner.cs、Program.cs / 安全錯誤代碼；Fixture.cs / 掃描 | STATIC | 05-read/SecretRedaction.json | PASS |
| RUN-26 | 失敗稽核保留 | Runner.cs / RollbackAndVerify、稽核 | REAL SQL EXECUTION | 08-second-fail/ + 09-third-fail/ + 10-check-fail/ | PASS |
| RUN-27 | 交易狀態 | Runner.cs / Run、Session、ExecuteStep | REAL SQL EXECUTION | 01-success/Run.json | PASS |
| RUN-28 | 業務資料零異動 | Contract.cs、Runner.cs、Fixture.cs / 隔離資料庫與清理 | ISOLATED DATABASE | Isolation marker and dedicated fixture in RunMatrix.json + 18-postcommit-readback-fail/ | PASS |
