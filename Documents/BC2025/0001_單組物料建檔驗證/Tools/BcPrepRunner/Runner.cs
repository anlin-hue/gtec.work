using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace BcPrep;

internal sealed record StepResult(string StepId, string Phase, string Access, long Actual, long Expected,
    int SessionId, int TransactionCount, int TransactionState);
internal sealed record RunResult(string ExecutionId, string Outcome, string? Reason, string? BatchId,
    string? ManifestSha256, string Environment, string CertificatePolicy, int? ErrorNumber, int? FailedStepNumber,
    bool PostCommitReadback, IReadOnlyList<StepResult> Steps, DateTimeOffset StartedUtc, DateTimeOffset FinishedUtc);

internal sealed record TestHooks(Func<SqlConnection, string, Task>? BeforeStep = null,
    Func<SqlTransaction, Task>? Commit = null);

internal static class Runner
{
    internal static SqlConnection Connect(Target t, string? database = null)
    {
        Gate.ValidateTarget(t);
        var cs = new SqlConnectionStringBuilder
        {
            DataSource = t.Server,
            InitialCatalog = database ?? t.Database,
            IntegratedSecurity = true,
            Encrypt = true,
            TrustServerCertificate = t.TrustLocalCertificate,
            Pooling = false,
            ConnectRetryCount = 0,
            ConnectTimeout = 5,
            MultipleActiveResultSets = false,
            ApplicationName = "BC2025 isolated preparation"
        };
        return new SqlConnection(cs.ConnectionString);
    }

    internal static async Task<RunResult> Run(Target target, string manifest, bool write,
        string? approval, string? trustedApprovalHash, string auditPath, TestHooks? hooks = null)
    {
        var started = DateTimeOffset.UtcNow;
        var execution = Guid.NewGuid();
        var results = new List<StepResult>();
        GateResult? work = null;
        SqlConnection? connection = null;
        SqlTransaction? tx = null;
        var commitStarted = false;
        var committed = false;
        var postRead = false;
        string? fence = null;
        int? failedStep = null;
        int? number = null;
        var outcome = "BLOCKED";
        string? reason = null;
        using var audit = new FileStream(auditPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        // Record that work started, so a process interruption is distinguishable from a completed audit.
        using var attempt = new StreamWriter(audit, leaveOpen: true);
        attempt.WriteLine(JsonSerializer.Serialize(new { ExecutionId = execution, Outcome = "STARTED", StartedUtc = started }));
        attempt.Flush();
        audit.Flush(true);
        try
        {
            work = Gate.Load(manifest, target, write, approval, trustedApprovalHash);
            connection = Connect(target);
            await connection.OpenAsync();
            await Verify(connection, target);
            string? lockResource = null;
            if (write)
            {
                lockResource = "BC2025.PREP." + work.Batch.BatchId;
                using var acquire = Command(connection, null, """
                    DECLARE @result int;
                    EXEC @result = sys.sp_getapplock @Resource=@resource,@LockMode='Exclusive',
                      @LockOwner='Session',@LockTimeout=@ms,@DbPrincipal='public';
                    SELECT @result;
                    """, target.TimeoutSeconds);
                acquire.Parameters.Add("@resource", SqlDbType.NVarChar, 255).Value = lockResource;
                acquire.Parameters.Add("@ms", SqlDbType.Int).Value = target.LockMilliseconds;
                Gate.Require(Number(await acquire.ExecuteScalarAsync()) >= 0, "BATCH_LOCK_UNAVAILABLE");
                using var existing = Command(connection, null, "SELECT COUNT_BIG(*) FROM dbo.PrepReceipts WHERE BatchId=@batch;", target.TimeoutSeconds);
                existing.Parameters.Add("@batch", SqlDbType.Char, 4).Value = work.Batch.BatchId;
                Gate.Require(Number(await existing.ExecuteScalarAsync()) == 0, "DUPLICATE_COMMITTED");
                fence = Reserve(target, work.Batch.BatchId, execution);
            }
            using (var xa = Command(connection, null, "SET IMPLICIT_TRANSACTIONS OFF; SET XACT_ABORT ON;", target.TimeoutSeconds))
                await xa.ExecuteNonQueryAsync();
            tx = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable);
            var origin = await Session(connection, tx, target.TimeoutSeconds);
            Gate.Require(origin.Count == 1 && origin.State == 1, "TRANSACTION_NOT_COMMITTABLE");
            foreach (var step in work.Steps.Where(x => x.Step.Phase != "READBACK"))
            {
                failedStep = int.Parse(step.Step.StepId, CultureInfo.InvariantCulture);
                if (hooks?.BeforeStep is not null) await hooks.BeforeStep(connection, step.Step.StepId);
                await ExecuteStep(connection, tx, target, step, origin.Session, results);
                failedStep = null;
            }
            if (write)
            {
                using var receipt = Command(connection, tx,
                    "INSERT dbo.PrepReceipts(BatchId,ExecutionId,ManifestSha256) VALUES(@batch,@id,@sha);", target.TimeoutSeconds);
                receipt.Parameters.Add("@batch", SqlDbType.Char, 4).Value = work.Batch.BatchId;
                receipt.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = execution;
                receipt.Parameters.Add("@sha", SqlDbType.Char, 64).Value = work.ManifestSha256;
                Gate.Require(await receipt.ExecuteNonQueryAsync() == 1, "RECEIPT_NOT_WRITTEN");
            }
            var beforeCommit = await Session(connection, tx, target.TimeoutSeconds);
            Gate.Require(beforeCommit == origin, "TRANSACTION_STATE_CHANGED");
            commitStarted = true;
            if (hooks?.Commit is null) await tx.CommitAsync();
            else await hooks.Commit(tx);
            committed = true;
            var outside = await Session(connection, null, target.TimeoutSeconds);
            Gate.Require(outside.Session == origin.Session && NoExplicitTransaction(outside),
                "POSTCOMMIT_STATE_INVALID");
            foreach (var step in work.Steps.Where(x => x.Step.Phase == "READBACK"))
            {
                failedStep = int.Parse(step.Step.StepId, CultureInfo.InvariantCulture);
                await ExecuteStep(connection, null, target, step, origin.Session, results);
                failedStep = null;
                postRead = true;
            }
            outcome = write ? "COMMITTED" : "READ_COMPLETED";
        }
        catch (Exception error)
        {
            reason = error switch
            {
                GateException gate => gate.Code,
                SqlException sql when sql.Number == -2 => "SQL_TIMEOUT",
                SqlException => "SQL_ERROR",
                JsonException => "MANIFEST_JSON_INVALID",
                _ => "EXECUTION_ERROR"
            };
            number = (error as SqlException)?.Number;
            if (commitStarted)
                outcome = committed ? "COMMITTED_READBACK_FAILED" : "UNKNOWN";
            else if (tx is not null || fence is not null)
            {
                var verified = connection is not null &&
                    await RollbackAndVerify(connection, tx, target.TimeoutSeconds);
                outcome = verified ? "ROLLED_BACK" : "ROLLBACK_UNVERIFIED";
                if (verified && fence is not null) File.Delete(fence);
            }
        }
        finally
        {
            // Closing a known connection releases the session lock. Unknown commits are never retried.
            if (tx is not null) await tx.DisposeAsync();
            if (connection is not null) await connection.DisposeAsync();
        }

        var result = new RunResult(execution.ToString(), outcome, reason, work?.Batch.BatchId,
            work?.ManifestSha256, Gate.Environment, target.TrustLocalCertificate
                ? "EXPLICIT_LOCALDB_CERTIFICATE_EXCEPTION_ENCRYPTION_REQUIRED"
                : "VALIDATED_CERTIFICATE_ENCRYPTION_REQUIRED",
            number, failedStep, postRead, results, started, DateTimeOffset.UtcNow);
        attempt.Flush();
        audit.SetLength(0);
        audit.Position = 0;
        await JsonSerializer.SerializeAsync(audit, result, Gate.Json);
        audit.Flush(true);
        return result;
    }

    private static async Task Verify(SqlConnection c, Target t)
    {
        using var cmd = Command(c, null, """
            SELECT DB_NAME(),CONVERT(int,SERVERPROPERTY('IsLocalDB')),Marker,Environment
            FROM dbo.PrepIsolationMarker;
            """, t.TimeoutSeconds);
        using var reader = await cmd.ExecuteReaderAsync();
        Gate.Require(await reader.ReadAsync() && reader.GetString(0) == t.Database && reader.GetInt32(1) == 1
            && reader.GetGuid(2) == t.Marker && reader.GetString(3) == Gate.Environment
            && !await reader.ReadAsync(), "TARGET_IDENTITY_MISMATCH");
    }

    private static string Reserve(Target target, string batch, Guid execution)
    {
        var root = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
            "GTec.Procurix", "BC2025PrepFences", target.Marker.ToString("N"));
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, batch + ".attempt");
        try
        {
            using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            file.Write(execution.ToByteArray());
            file.Flush(true);
            return path;
        }
        catch (IOException) when (File.Exists(path)) { throw new GateException("PRIOR_ATTEMPT_REQUIRES_REVIEW"); }
    }

    private static async Task<bool> RollbackAndVerify(SqlConnection c, SqlTransaction? tx, int timeout)
    {
        if (c.State != ConnectionState.Open) return false;
        try
        {
            if (tx?.Connection is not null)
            {
                try { await tx.RollbackAsync(); }
                catch (InvalidOperationException) { /* The server may already have rolled back via XACT_ABORT. */ }
                catch (SqlException) { /* Resolve with a server-state check when the session survived. */ }
            }
            var state = await Session(c, null, timeout);
            return NoExplicitTransaction(state);
        }
        catch (InvalidOperationException) { return false; }
        catch (SqlException) { return false; }
    }

    // LocalDB reports XACT_STATE() = 1 during some autocommit probes even at @@TRANCOUNT = 0.
    // Use the server's nesting count to establish that no explicit transaction remains,
    // and never accept a doomed transaction. Preserve the raw state in step evidence.
    private static bool NoExplicitTransaction((int Session, int Count, int State) state) =>
        state.Count == 0 && state.State is 0 or 1;

    private static async Task ExecuteStep(SqlConnection c, SqlTransaction? tx, Target t, CommandStep s,
        int session, List<StepResult> results)
    {
        var before = await Session(c, tx, t.TimeoutSeconds);
        var inTx = tx is not null;
        Gate.Require(before.Session == session && (inTx ? before is { Count: 1, State: 1 } : NoExplicitTransaction(before)), "STEP_SESSION_OR_TRANSACTION_CHANGED");
        using var cmd = Command(c, tx, s.Sql, t.TimeoutSeconds);
        long actual;
        if (s.Step.ExecutionMode == "WRITE") actual = await cmd.ExecuteNonQueryAsync();
        else
        {
            using var r = await cmd.ExecuteReaderAsync();
            Gate.Require(r.FieldCount == 1 && await r.ReadAsync(), "CHECK_EXPECTS_SCALAR");
            actual = Number(r.GetValue(0));
            Gate.Require(!await r.ReadAsync() && !await r.NextResultAsync(), "CHECK_EXPECTS_SCALAR");
        }
        results.Add(new StepResult(s.Step.StepId, s.Step.Phase, s.Step.ExecutionMode, actual,
            s.Step.ExpectedResult, before.Session, before.Count, before.State));
        Gate.Require(actual == s.Step.ExpectedResult, "CHECK_EXPECTED_VALUE_MISMATCH");
    }

    internal static SqlCommand Command(SqlConnection c, SqlTransaction? tx, string text, int timeout) =>
        new(text, c, tx) { CommandTimeout = timeout };

    private static long Number(object? value) => value switch
    {
        long x => x, int x => x, short x => x, byte x => x, bool x => x ? 1 : 0,
        _ => throw new GateException("CHECK_EXPECTS_INTEGER")
    };

    private static async Task<(int Session, int Count, int State)> Session(SqlConnection c, SqlTransaction? tx, int timeout)
    {
        using var q = Command(c, tx, "DECLARE @session int = @@SPID, @depth int = @@TRANCOUNT, @state int = XACT_STATE(); SELECT @session,@depth,@state;", timeout);
        using var r = await q.ExecuteReaderAsync();
        Gate.Require(await r.ReadAsync(), "SESSION_EVIDENCE_UNAVAILABLE");
        return (r.GetInt32(0), r.GetInt32(1), r.GetInt32(2));
    }
}

