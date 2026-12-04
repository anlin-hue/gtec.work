# RunnerVerification

共用核心：BusinessRunner.cs、BusinessManifest.cs、BusinessSqlPolicy.cs、VerifyDriveDelivery.py。正式入口：business-run；business-run-0002僅轉接相同核心。原Runner.cs/Contract.cs/Fixture.cs及應用程式不改。完整before/after source、八個檔案diff見SourceBefore/、SourceAfter/、ChangedFiles.diff。SourceAfter/Standalone.csproj可在套件內獨立建置，現有工具及可攜快照均0 warnings / 0 errors。

Manifest決定Environment/Target/Actor、參數、SQL bytes/hash/phase、read/write objects、snapshot PK/query、ExpectedBefore/INSERT及AuditRules。共用核心保留一條write connection＋Serializable tx、XACT_ABORT、app locks、持久fence、Rollback、UNKNOWN及postcommit獨立connection。SQL phase06所有8個結果集均讀取及落檔。commit開始/確認、SPID、ClientConnectionId、tx state、每步SQL SHA均落在log/Validation。

TargetedRuns-05/RunnerChecks.json共有11項PASS，非原34項業務AT重跑。完整鏈路實際隔離COMMIT，write SPID51/read SPID52（不同ClientConnectionId）；29筆rowimages確認。Rollback在04前注入錯誤，所有snapshot keys/rows不變；UNKNOWN在實際隔離COMMIT後遺失ack，第二次執行fence拒絕且Audit仍8筆。授權負向測試、PROD拒絕、snapshot唯讀拒絕INSERT、SQL hash tamper均在正式寫入前停止。

F11另將Batch改為9073只驗Manifest policy可重用；沒有對其他Batch寫入，也沒有聲稱其他Batch業務邏輯已測試。批次SQL與Audit DataJson仍須符合各自Manifest；新批次不新增C# class。

PK/row hash比較捕捉INSERT/UPDATE/DELETE，不只比較筆數。Before僅導出相關物料／主檔，其他row只保存fingerprints；After只在確認COMMIT並獨立SELECT成功後導出。DB Audit與所有Master/Profile/Typed的Execution Audit均在同一次diff中驗證。

Drive流程為共用可執行計畫＋已連接Google Drive工具adapter；adapter建立唯一execution folder並把目標縮小到該資料夾。Verifier比對upload id/parent與fetch實際id/parents，再比對raw SHA、ZIP CRC及payload每檔hash。CloudProof/Verification-final.json證明7份檔案全部PASS；錯誤FetchedId負向測試拒絕FETCHED_ID_MISMATCH。沒有把connector credentials或簽章URL封裝。

隔離LocalDB使用Named pipe，實測encrypt_option=FALSE；只對LocalDB=1、指定本機instance/Windows identity/DB pattern/marker全部吻合時允許。TEST TCP仍必須實際Encryption=TRUE。前三個setup failure及ObjectDisposed缺陷已修正並保留失敗證據；不列為最後驗收。

後續優化：將舊PREP fixture共用化、typed參數、其他基礎設施targets、背景無人值守connector排程；均不是本批正式寫入／本輪交付的必要阻擋。實際TEST COMMIT依規定NOT TESTED。
