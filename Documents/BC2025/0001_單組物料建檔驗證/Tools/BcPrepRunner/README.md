# BC2025 PREP Transaction Runner

## Current manifest runner (E003 finalization)

`business-run <BusinessManifest.json> <approved-file.json> <new-output-directory>` is the shared business entry. `business-run-0002` is a compatibility alias to the same implementation; its old E002 scope format is superseded. `Business0002.cs` retains only the historical fixture/compatibility adapter. New batches supply manifests/SQL and do not add a Business0003 class. Original PREP `run`/`self-test` and gates remain intact.

The strict `BC2025-Business-1` manifest supplies the target identity, object/read-write lists, string SQL parameters, exact SQL byte hashes, phases, primary keys, subject snapshot SELECTs, Before counts, INSERT counts, expected database Audit actions and Drive destination parent. Actual TEST requires an external `BC2025_TRUSTED_APPROVAL_SHA256` and an approval file containing `Status=AUTHORIZED_TEST_WRITE`, the exact `ManifestSHA256`, and `ExecutionIdentitySHA256`. An untrusted/pre-approval file is rejected before opening a connection. PROD is always denied. Changes to the manifest require fresh approval. The fixed infrastructure policy still permits only the previously verified TEST endpoint or isolated LocalDB; adding infrastructure requires separate review, not a new batch class.

`BusinessRunner` owns environment verification, manifest loading, SQL policy, durable fence, one write connection/Serializable transaction, exact keyed row differences, rollback and UNKNOWN, all Before/After evidence, independently connected readback, eight-or-more SQL result sets, CSV/Execution Audit, ZIP CRC/SHA256, and the reusable Drive delivery plan. Caller supplies a brand-new execution directory. `Before/` is captured inside the transaction before writes; `After/` and confirmed Changes exist only after acknowledged commit and independent readback. The original raw manifest/SQL bytes are included. Per-row Execution Audit covers master inserts without inventing new log.AuditLog business rules. All write steps share one connection; the additional post-commit connection is read-only. UNKNOWN retains the fence and never grants retry.

LocalDB on this machine reports `Named pipe` / `encrypt_option=FALSE` even with Encrypt=true. The core records and permits this only when the configured LocalDB instance, actual IsLocalDB=1, local Windows machine/identity, database name pattern and isolation marker all match. TEST TCP still requires actual encryption TRUE. No network encryption exception is applied to TEST.

On completion the core automatically emits Before/, After/, Changes.csv, RelatedData/, Validation.json, ExecutionLog.txt, Result.zip, 完整執行稽核報告.md, DeliveryManifest.json and DriveDeliveryPlan.json. The connected Google Drive adapter creates/selects the unique user-authorized execution folder, binds that folder into a resolved delivery plan, uploads every planned file through upload_file, and materializes original bytes through fetch(download_raw_file=true). `VerifyDriveDelivery.py <resolved-plan.json> <receipts.json> <new-report.json>` checks each observed File ID/URL/parent, SHA256, ZIP CRC and every ZIP payload hash. This boundary uses connector credentials; no OAuth token, password or signed download URL is written into the runner/package. Drive is not accessed through application credentials or a database transaction. Cloud verification is a separate sidecar because a ZIP cannot contain its own final hash/cloud ID.

`targeted-finalization <E003 directory>` runs only the affected full evidence chain, one rollback, one UNKNOWN/resend and focused policy gates, using retained E002 LocalDB lookup data/DDL. It does not query/write TestProcurixDb or rerun the 34 business assertions/PREP 28. `business-package <directory> <manifest>` reruns packaging only, without a SQL connection. Existing execution directories and source-history bundles are preserved.

Deferred: migrate the old PREP fixture runner onto the common business core, support non-string user parameters, expand infrastructure targets, and fully unattended cloud connector scheduling. These do not require per-batch C# subclasses and are outside this targeted finalization.

## Historical E002 adapter notes (superseded entry contract)

`business-at-0002 <new execution directory>` loads the five SQL files in `SQL/`, parses a dedicated object/statement allowlist, clones compatible TEST metadata into a uniquely named LocalDB database, and executes only isolated business writes. `ApprovalState.json` comes from the authorized read-only tooling. Attempts use unique `BusinessAT[-NN]` evidence directories. This command never writes to TestProcurixDb. Original PREP fixtures and their gates remain unchanged and are not rerun.

`business-run-0002 <BusinessScope.json> <approved-file.json> <new-audit.json>` requires an independently supplied `BC2025_0002_TRUSTED_APPROVAL_SHA256` matching the exact approved file. That file must say `AUTHORIZED_TEST_WRITE` and bind `ScopeSHA256` plus `ExecutionIdentitySHA256`. A pre-approval request is not an authorization. The scope binds Batch 0002, TEST, WMULTRA16/TestProcurixDb, the exact Windows execution identity, object allowlist, five SQL hashes, the validated SKU name and per-table Before/INSERT expectations. UPDATE/DELETE, other targets, and production are denied. No TEST WRITE authorization was created by this work.

All business steps plus 06 execute on one connection in one Serializable transaction with XACT_ABORT ON. Real execution rechecks Before counts inside the transaction and exact INSERT deltas before commit. Original numbering lock resources are retained. A durable per-target/batch local attempt fence is flushed before writes. Known verified rollback releases it; COMMITTED/UNKNOWN retain it. UNKNOWN is never automatically retried. Fences must be preserved with the audit on this machine; recovery is an explicit operator reconciliation, not deleting a file and rerunning. Isolated tests alone inject failures. The artifact bundle labels all retained LocalDB data as isolated AT and includes no fabricated TEST After dataset.

The adapter links the existing pure SkuNameFormatter and SkuCodeRules source without editing either. The approved explicit SKU name is normalized to `厚2.5 mm` to pass the existing validator. The formatter's automatic Build output omits unknown attribute names, so automatic display-name generation is not used. ProductCode/SkuCode are generated at write time. The existing SqlClient transitive PKCS dependency was pinned to 10.0.14 to pass current NuGet audit; application dependencies were not changed.

獨立 .NET 10 工具。使用 Microsoft.Data.SqlClient 及 Microsoft.SqlServer.TransactSql.ScriptDom，專案無應用程式相依。Windows LocalDB fixture instance 為 `(localdb)\Codex_664_R12_At`。需有該 instance 的本機 Windows 權限。起動 self-test 時以 Windows 整合驗證、強制加密、明示本機憑證例外，建立隨機命名的隔離資料庫，結束時移除。輸出資料夾須是新路徑。

```powershell
dotnet restore BcPrepRunner.csproj
dotnet build BcPrepRunner.csproj --no-restore
dotnet run --project BcPrepRunner.csproj --no-build -- self-test 'D:/Temp/BC2025Prep-NewRun'
```

預設是 READ。run 指令需提供 manifest、安全的稽核輸出路徑、外部指定的伺服器、資料庫及隔離標記。正式的 CLI 格式由無參數呼叫列出。WRITE 另需明示 `--allow-write <approval>`，並由外部核准來源設定 `BC_PREP_TRUSTED_APPROVAL_SHA256`。核准檔綁定 manifest SHA256、環境、伺服器、資料庫與隔離標記。合成測試自行產生的 Approval.example.json 只用於本輪 fixture。僅允許指定 LocalDB、合規資料庫名稱、實際隔離 marker 和明列的 fixture SQL 物件。新增可執行業務 SQL／物件要獨立設計及授權。

Manifest 依 StepId 排序，要求檔名、模式、SHA256、環境及預期結果。READ 步驟回傳單一整數值，WRITE 步驟比對影響列數。每個 SQL 檔須為一個可解析的允許陳述式。以參數傳入執行器識別值，關閉連線重試，使用一條連線與 Serializable 交易。業務前置讀取、寫入、提交前檢查共用交易及快照；提交後以原連線在交易外重新讀取。session application lock 依 BatchId 互斥。收據與資料共同提交，機器本地嘗試檔在發出提交前保存，提供不明結果的重送阻擋。單機磁碟和 receipt 屬 PREP 的安全假設，移至其他執行環境需要重新驗證持久性及營運流程。

`UNKNOWN`、`ROLLBACK_UNVERIFIED` 與 `COMMITTED_READBACK_FAILED` 需要獨立核對並由操作人員裁決。不得以移除嘗試檔或自動重跑取代裁決。輸出保留原始 SQL 狀態、編號及安全錯誤代碼。fixture 的中斷注入只能由測試入口使用。

[Microsoft ADO.NET Local Transactions](https://learn.microsoft.com/en-us/sql/connect/ado-net/local-transactions?view=sql-server-ver17)
