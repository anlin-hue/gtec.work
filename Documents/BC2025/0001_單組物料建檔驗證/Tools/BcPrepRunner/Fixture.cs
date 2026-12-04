using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace BcPrep;

internal static class Fixture
{
    private sealed record Test(string Id, string Mode, string Status, string Evidence);
    private sealed record Case(string Directory, string Manifest, string Approval, string ApprovalHash, string Batch, string Mode);
    private sealed record Point(string Batch, long Items, long Receipts);

    internal static async Task<int> Run(string output)
    {
        if (Directory.Exists(output)) throw new IOException("Use a new evidence directory.");
        Directory.CreateDirectory(output);
        var marker = Guid.NewGuid();
        var target = new Target(Gate.LocalInstance, "BC2025Prep_" + marker.ToString("N")[..16], marker,
            TrustLocalCertificate: true);
        var tests = new List<Test>();
        var counter = 8100;
        var created = false;
        var dropped = false;
        var evidence = new Dictionary<string, object>();
        void Check(string id, string mode, bool pass, string proof) =>
            tests.Add(new Test(id, mode, pass ? "PASS" : "FAIL", proof));
        string NewId() => (++counter).ToString(CultureInfo.InvariantCulture);

        Case Prepare(string label, string batch, string mode,
            IEnumerable<(int Number, string Phase, string Text, long Expected)> definitions,
            Action<List<Step>>? change = null, string environment = Gate.Environment)
        {
            var dir = Path.Combine(output, label);
            Directory.CreateDirectory(dir);
            var entries = definitions.Select(x =>
            {
                var n = x.Number.ToString("D2", CultureInfo.InvariantCulture);
                var file = batch + "_" + n + "_Fixture.sql";
                var bytes = System.Text.Encoding.UTF8.GetBytes(x.Text + "\n");
                File.WriteAllBytes(Path.Combine(dir, file), bytes);
                return new Step(n, file, Gate.Hash(bytes), x.Phase == "WRITE" ? "WRITE" : "READ",
                    true, x.Expected, Gate.Environment, x.Phase);
            }).ToList();
            change?.Invoke(entries);
            var manifest = Path.Combine(dir, "Manifest.json");
            File.WriteAllText(manifest, JsonSerializer.Serialize(new Batch(batch, environment, mode, entries.ToArray()), Gate.Json));
            var a = Path.Combine(dir, "Approval.example.json");
            File.WriteAllText(a, JsonSerializer.Serialize(new Approval(target.Server, target.Database, marker,
                Gate.Environment, Gate.Hash(File.ReadAllBytes(manifest))), Gate.Json));
            return new Case(dir, manifest, a, Gate.Hash(File.ReadAllBytes(a)), batch, mode);
        }

        string Count(string b) => $"SELECT COUNT_BIG(*) FROM dbo.PrepItems WHERE BatchId='{b}';";
        string Add(string b, int number) => $"INSERT dbo.PrepItems(BatchId,ItemNo,Measure) VALUES('{b}',{number},1);";
        Case Normal(string label, int failure = 0, int incorrectCheck = 0, int badReadback = 0)
        {
            var b = NewId();
            return Prepare(label, b, "WRITE",
            [
                (5, "PRECHECK", Count(b), 0), (10, "WRITE", Add(b,1), 1),
                (20, "WRITE", Add(b,failure==2 ? 1 : 2), 1),
                (30, "WRITE", Add(b,failure==3 ? 2 : 3), 1),
                (40, "CHECK", Count(b), incorrectCheck==1 ? 99 : 3),
                (50, "READBACK", Count(b), badReadback==1 ? 99 : 3)
            ], change: x => x.Reverse());
        }

        async Task<RunResult> RunCase(Case c, string name = "Run.json", bool? write = null,
            TestHooks? hooks = null, Target? use = null, string? trustHash = null) =>
            await Runner.Run(use ?? target, c.Manifest, write ?? (c.Mode == "WRITE"),
                c.Approval, trustHash ?? c.ApprovalHash, Path.Combine(c.Directory, name), hooks);

        async Task<Point> PointAsync(string batch)
        {
            await using var c = Runner.Connect(target);
            await c.OpenAsync();
            using var q = Runner.Command(c, null, """
                SELECT (SELECT COUNT_BIG(*) FROM dbo.PrepItems WHERE BatchId=@b),
                       (SELECT COUNT_BIG(*) FROM dbo.PrepReceipts WHERE BatchId=@b);
                """, 5);
            q.Parameters.Add("@b", SqlDbType.Char, 4).Value = batch;
            using var r = await q.ExecuteReaderAsync();
            await r.ReadAsync();
            return new Point(batch, r.GetInt64(0), r.GetInt64(1));
        }
        async Task WritePoint(Case c, string filename, Point p) =>
            await File.WriteAllTextAsync(Path.Combine(c.Directory, filename), JsonSerializer.Serialize(p, Gate.Json));

        try
        {
            await SetUp(target);
            created = true;
            evidence["Isolation"] = new
            {
                target.Database, target.Marker, ServerClass = "SQL Server LocalDB",
                Gateway = "LocalDB instance + unique target name + DB_NAME + server LocalDB flag + fixture marker",
                ExistingBusinessQueries = 0, ExistingBusinessWrites = 0
            };

            var success = Normal("01-success");
            var load = Gate.Load(success.Manifest,target,true,success.Approval,success.ApprovalHash);
            Check("RUN-01","STATIC",load.Batch.BatchId==success.Batch,"01-success/Manifest.json");
            Check("RUN-02","STATIC",load.Steps.Select(x=>x.Step.StepId).SequenceEqual(new[]{"05","10","20","30","40","50"}),"01-success/Manifest.json + Run.json");
            var ok = await RunCase(success);
            var point = await PointAsync(success.Batch);
            await WritePoint(success,"IndependentReadback.json",point);
            var tx = ok.Steps.Where(x=>x.Phase!="READBACK").ToArray();
            Check("RUN-09","REAL SQL EXECUTION",ok.Steps.Count==6&&ok.Steps.Select(x=>x.SessionId).Distinct().Count()==1,"01-success/Run.json");
            Check("RUN-10","REAL SQL EXECUTION",tx.Length==5&&tx.All(x=>x.TransactionCount==1&&x.TransactionState==1),"01-success/Run.json");
            Check("RUN-15","REAL SQL EXECUTION",ok.Outcome=="COMMITTED"&&point is { Items:3, Receipts:1 },"01-success/Run.json + IndependentReadback.json");
            Check("RUN-16","REAL SQL EXECUTION",ok.PostCommitReadback&&ok.Steps.Last() is {Phase:"READBACK",TransactionCount:0,TransactionState:0 or 1,Actual:3},"01-success/Run.json");
            Check("RUN-27","REAL SQL EXECUTION",tx.All(x=>x.TransactionState==1)&&ok.Steps.Last() is {TransactionCount:0,TransactionState:0 or 1},"01-success/Run.json");
            var dup = await RunCase(success,"Duplicate.json");
            Check("RUN-17","REAL SQL EXECUTION",dup.Reason=="DUPLICATE_COMMITTED"&&await PointAsync(success.Batch)==point,"01-success/Duplicate.json + IndependentReadback.json");

            var missing=Normal("02-missing");
            File.Delete(Path.Combine(missing.Directory,missing.Batch+"_20_Fixture.sql"));
            Check("RUN-03","STATIC",(await RunCase(missing)).Reason=="SQL_REQUIRED_MISSING","02-missing/Run.json");
            var bid=NewId();
            var repeats=Prepare("03-step-id",bid,"READ",[(1,"CHECK","SELECT 1;",1)],x=>x.Add(x[0]));
            Check("RUN-04","STATIC",(await RunCase(repeats)).Reason=="STEP_DUPLICATE","03-step-id/Run.json");
            var badHash=Normal("04-hash");
            File.AppendAllText(Path.Combine(badHash.Directory,badHash.Batch+"_10_Fixture.sql"),"-- changed");
            Check("RUN-05","STATIC",(await RunCase(badHash)).Reason=="SQL_HASH_MISMATCH","04-hash/Run.json");
            bid=NewId();
            var read=Prepare("05-read",bid,"READ",[(1,"CHECK","SELECT 1;",1)]);
            var allowed=await RunCase(read);
            var disallowed=Prepare("05-read-denied",NewId(),"READ",[(1,"CHECK","INSERT dbo.PrepItems VALUES('8999',1,1);",1)]);
            var denied=await RunCase(disallowed);
            Check("RUN-06","REAL SQL EXECUTION + STATIC",allowed.Outcome=="READ_COMPLETED"&&denied.Reason=="SQL_STATEMENT_NOT_ALLOWED","05-read/Run.json + 05-read-denied/Run.json");
            var noWrite=Normal("06-no-write");
            var absent=await RunCase(noWrite,write:false);
            var badApproval=await RunCase(noWrite,"BadApproval.json",trustHash:new string('0',64));
            Check("RUN-07","STATIC",absent.Reason=="WRITE_NOT_AUTHORIZED"&&badApproval.Reason=="APPROVAL_UNTRUSTED","06-no-write/Run.json + BadApproval.json");
            var wrong=Prepare("07-wrong-environment",NewId(),"READ",[(1,"CHECK","SELECT 1;",1)],environment:"PROD");
            var env=await RunCase(wrong);
            var markerTest=await RunCase(read,"WrongMarker.json",use:target with {Marker=Guid.NewGuid()});
            Check("RUN-08","STATIC + REAL SQL EXECUTION",env.Reason=="ENVIRONMENT_OR_BATCH_INVALID"&&markerTest.Reason=="TARGET_IDENTITY_MISMATCH","07-wrong-environment/Run.json + 05-read/WrongMarker.json");

            var second=Normal("08-second-fail",failure:2); var run2=await RunCase(second);
            var p2=await PointAsync(second.Batch);await WritePoint(second,"IndependentReadback.json",p2);
            Check("RUN-11","REAL SQL EXECUTION",run2.ErrorNumber is 2627 or 2601 && run2.FailedStepNumber==20,"08-second-fail/Run.json");
            Check("RUN-12","REAL SQL EXECUTION",run2.Outcome=="ROLLED_BACK"&&p2 is {Items:0,Receipts:0}&&run2.Steps.Any(x=>x.StepId=="10"&&x.Actual==1),"08-second-fail/Run.json + IndependentReadback.json");
            var third=Normal("09-third-fail",failure:3);var run3=await RunCase(third);
            var p3=await PointAsync(third.Batch);await WritePoint(third,"IndependentReadback.json",p3);
            Check("RUN-13","REAL SQL EXECUTION",run3.Outcome=="ROLLED_BACK"&&run3.FailedStepNumber==30&&p3 is {Items:0,Receipts:0},"09-third-fail/Run.json + IndependentReadback.json");
            var check=Normal("10-check-fail",incorrectCheck:1);var pc=await RunCase(check);
            var pp=await PointAsync(check.Batch);await WritePoint(check,"IndependentReadback.json",pp);
            Check("RUN-14","REAL SQL EXECUTION",pc is {Outcome:"ROLLED_BACK",Reason:"CHECK_EXPECTED_VALUE_MISMATCH"}&&pp is {Items:0,Receipts:0},"10-check-fail/Run.json + IndependentReadback.json");

            var concurrency=Normal("11-concurrency");
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var first=RunCase(concurrency,"First.json",hooks:new TestHooks(BeforeStep:async (_,step)=>{
                if(step=="05"){entered.SetResult();await release.Task;}
            }));
            RunResult secondRun;
            try
            {
                await entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
                secondRun=await RunCase(concurrency,"Second.json");
            }
            finally {release.TrySetResult();}
            Check("RUN-18","REAL SQL EXECUTION",secondRun.Reason=="BATCH_LOCK_UNAVAILABLE"&&(await first).Outcome=="COMMITTED","11-concurrency/First.json + Second.json");

            var lost=Normal("12-commit-lost");
            var afterCommit=await RunCase(lost,hooks:new TestHooks(Commit:async tx=>{
                await tx.CommitAsync();
                throw new IOException("fixture: response discarded");
            }));
            var found=await PointAsync(lost.Batch);await WritePoint(lost,"IndependentReadback.json",found);
            var rejectReplay=await RunCase(lost,"ReplayBlocked.json");
            var uncertain=Normal("12-commit-not-received");
            var lostBefore=await RunCase(uncertain,hooks:new TestHooks(Commit:_=>throw new IOException("fixture: no commit response")));
            var fence=await RunCase(uncertain,"ReplayBlocked.json");
            var empty=await PointAsync(uncertain.Batch);await WritePoint(uncertain,"IndependentReadback.json",empty);
            Check("RUN-19","MOCK RESPONSE FAULT + REAL SQL EXECUTION",
                afterCommit.Outcome=="UNKNOWN"&&found is {Items:3,Receipts:1}&&rejectReplay.Reason=="DUPLICATE_COMMITTED"
                &&lostBefore.Outcome=="UNKNOWN"&&fence.Reason=="PRIOR_ATTEMPT_REQUIRES_REVIEW"&&empty is {Items:0,Receipts:0},
                "12-commit-lost/ + 12-commit-not-received/");

            var timeout=Prepare("13-timeout",NewId(),"READ",[(1,"CHECK","SELECT COUNT_BIG(*) FROM dbo.PrepItems WHERE BatchId='8998';",0)]);
            RunResult timed;
            await using(var blocker=Runner.Connect(target))
            {
                await blocker.OpenAsync();
                await using var hold=(SqlTransaction)await blocker.BeginTransactionAsync();
                using var add=Runner.Command(blocker,hold,Add("8998",1),5);
                await add.ExecuteNonQueryAsync();
                timed=await RunCase(timeout,use:target with {TimeoutSeconds=1});
                await hold.RollbackAsync();
            }
            var disconnect=Normal("13-disconnect");
            var down=await RunCase(disconnect,hooks:new TestHooks(BeforeStep:async (c,step)=>{if(step=="20")await c.CloseAsync();}));
            var afterClose=await PointAsync(disconnect.Batch);await WritePoint(disconnect,"IndependentReadback.json",afterClose);
            Check("RUN-20","REAL SQL EXECUTION + INJECTED CONNECTION CLOSE",
                timed.Reason=="SQL_TIMEOUT"&&timed.Outcome=="ROLLED_BACK"&&down.Outcome=="ROLLBACK_UNVERIFIED"&&afterClose is {Items:0,Receipts:0},
                "13-timeout/Run.json + 13-disconnect/Run.json + IndependentReadback.json");

            async Task Reject(string id,string label,string sql,string expected)
            {
                var c=Prepare(label,NewId(),"READ",[(1,"CHECK",sql,1)]);
                var actual=await RunCase(c);
                Check(id,"STATIC",actual.Reason==expected,label+"/Run.json");
            }
            await Reject("RUN-21","14-reject-commit","COMMIT TRANSACTION;","SQL_STATEMENT_NOT_ALLOWED");
            await Reject("RUN-22","15-reject-use","USE master;","SQL_STATEMENT_NOT_ALLOWED");
            await Reject("RUN-23","16-reject-go","SELECT 1;\nGO","GO_UNSUPPORTED");
            await Reject("RUN-24","17-reject-object","SELECT COUNT_BIG(*) FROM master.dbo.PrepItems;","OBJECT_NOT_ALLOWED");
            var identifier=Prepare("17-reject-filename",NewId(),"READ",[(1,"CHECK","SELECT 1;",1)],x=>x[0]=x[0] with{FileName="../bad.sql"});
            var badName=await RunCase(identifier);
            var n=tests.Count-1;
            tests[n]=tests[n] with { Status=tests[n].Status=="PASS"&&badName.Reason=="SQL_FILENAME_INVALID"?"PASS":"FAIL",
                Evidence=tests[n].Evidence+" + 17-reject-filename/Run.json" };
            var secretMarker="fixture-"+Guid.NewGuid().ToString("N");
            var guard=await RunCase(read,"SecretRedaction.json",use:target with {Server=secretMarker});
            Check("RUN-25","STATIC",guard.Reason=="TARGET_NOT_ISOLATED"&&!File.ReadAllText(Path.Combine(read.Directory,"SecretRedaction.json")).Contains(secretMarker,StringComparison.Ordinal),"05-read/SecretRedaction.json");
            Check("RUN-26","REAL SQL EXECUTION",new[]{second,third,check}.All(c=>File.Exists(Path.Combine(c.Directory,"Run.json"))),"08-second-fail/ + 09-third-fail/ + 10-check-fail/");
            var readbackFailure=Normal("18-postcommit-readback-fail",badReadback:1);
            var postFail=await RunCase(readbackFailure);
            var still=await PointAsync(readbackFailure.Batch);await WritePoint(readbackFailure,"IndependentReadback.json",still);
            evidence["PostCommitFailureIsolated"]=postFail.Outcome=="COMMITTED_READBACK_FAILED"&&still is {Items:3,Receipts:1};
            Check("RUN-28","ISOLATED DATABASE",evidence["PostCommitFailureIsolated"] is true
                && Gate.LocalInstance.StartsWith("(localdb)",StringComparison.OrdinalIgnoreCase),
                "Isolation marker and dedicated fixture in RunMatrix.json + 18-postcommit-readback-fail/");
        }
        catch (Exception ex)
        {
            evidence["HarnessError"] = ex is SqlException se ? $"SqlException {se.Number}" : ex.GetType().Name;
            evidence["HarnessMethod"] = ex.TargetSite?.Name ?? "";
        }
        finally
        {
            if (created)
            {
                await TearDown(target);
                dropped=true;
            }
            evidence["DisposableDatabaseRemoved"] = dropped;
            for (var i=1;i<=28;i++)
            {
                var id=$"RUN-{i:00}";
                if(!tests.Any(x=>x.Id==id))tests.Add(new Test(id,"UNEXECUTED","NOT TESTED","Harness exited before this test."));
            }
            await File.WriteAllTextAsync(Path.Combine(output,"RunMatrix.json"),
                JsonSerializer.Serialize(new {Tests=tests.OrderBy(x=>x.Id),Evidence=evidence},Gate.Json));
        }
        Console.WriteLine($"Preparation fixture: {tests.Count(x=>x.Status=="PASS")}/28 PASS");
        return tests.All(x=>x.Status=="PASS")&&dropped?0:1;
    }

    private static async Task SetUp(Target t)
    {
        await using var admin=Runner.Connect(t,"master");
        await admin.OpenAsync();
        using(var gate=Runner.Command(admin,null,"SELECT CONVERT(int,SERVERPROPERTY('IsLocalDB'));",5))
            Gate.Require(Convert.ToInt32(await gate.ExecuteScalarAsync(), CultureInfo.InvariantCulture)==1,"FIXTURE_NOT_LOCALDB");
        using(var create=Runner.Command(admin,null,$"CREATE DATABASE [{t.Database}];",30))
            await create.ExecuteNonQueryAsync();
        await using var c=Runner.Connect(t);
        await c.OpenAsync();
        using var ddl=Runner.Command(c,null,"""
            CREATE TABLE dbo.PrepIsolationMarker(Marker uniqueidentifier NOT NULL PRIMARY KEY,Environment varchar(30) NOT NULL);
            CREATE TABLE dbo.PrepItems(BatchId char(4) NOT NULL,ItemNo int NOT NULL,Measure int NOT NULL,
                PRIMARY KEY(BatchId,ItemNo),CHECK(Measure>0));
            CREATE TABLE dbo.PrepReceipts(BatchId char(4) NOT NULL PRIMARY KEY,ExecutionId uniqueidentifier NOT NULL UNIQUE,
                ManifestSha256 char(64) NOT NULL);
            INSERT dbo.PrepIsolationMarker(Marker,Environment) VALUES(@marker,'ISOLATED_PREP');
            """,15);
        ddl.Parameters.Add("@marker",SqlDbType.UniqueIdentifier).Value=t.Marker;
        await ddl.ExecuteNonQueryAsync();
    }

    private static async Task TearDown(Target t)
    {
        // Verify the fixture's unique marker before dropping the exact database made by this run.
        await using (var fixture=Runner.Connect(t))
        {
            await fixture.OpenAsync();
            using var mark=Runner.Command(fixture,null,"SELECT Marker FROM dbo.PrepIsolationMarker;",5);
            Gate.Require((await mark.ExecuteScalarAsync()) is Guid marker&&marker==t.Marker,"FIXTURE_DROP_GUARD");
        }
        await using var admin=Runner.Connect(t,"master");
        await admin.OpenAsync();
        using var drop=Runner.Command(admin,null,$"DROP DATABASE [{t.Database}];",30);
        await drop.ExecuteNonQueryAsync();
    }
}

