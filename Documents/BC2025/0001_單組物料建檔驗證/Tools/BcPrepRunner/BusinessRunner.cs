using System.Data;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace BcPrep;

// Batch-independent execution and evidence. Product/vendor semantics belong to signed manifests/SQL.
internal static class BusinessRunner
{
    internal sealed record Change(string Object,string Operation,string Key,
        SortedDictionary<string,object?>? Before,SortedDictionary<string,object?>? After,string[] Sources);
    internal sealed record Result(Guid ExecutionId,string Outcome,string? Error,bool CommitAttempted,bool CommitAcknowledged,
        bool IndependentReadback,int? WriteSession,int? ReadSession,int Inserts,string Output);
    private sealed record LoadedScript(BusinessSql Step,string Body,byte[] Bytes);
    private sealed record Loaded(BusinessManifest Manifest,string Hash,LoadedScript[] Sql,byte[] ManifestBytes);
    private sealed record Snapshot(Dictionary<string,Dictionary<string,SortedDictionary<string,object?>>> Tables);
    private sealed record Identity(string Server,string Machine,string Database,string ActorSHA256,int Session,
        int TransactionCount,int LocalDB,string Encryption,string Transport,Guid ConnectionId);

    internal static async Task<int> ExecuteApproved(string manifestFile,string approvalFile,string output)
    {
        var approvalBytes=File.ReadAllBytes(approvalFile);
        Gate.Require(System.Environment.GetEnvironmentVariable("BC2025_TRUSTED_APPROVAL_SHA256")==Gate.Hash(approvalBytes),"WRITE_NOT_AUTHORIZED");
        var a=JsonSerializer.Deserialize<BusinessAuthorization>(approvalBytes,Gate.Json)??throw new GateException("APPROVAL_INVALID");
        var loaded=Load(manifestFile);
        Gate.Require(a.Status=="AUTHORIZED_TEST_WRITE"&&loaded.Manifest.Target.Environment=="TEST"&&
            a.ManifestSHA256==loaded.Hash&&a.ExecutionIdentitySHA256==loaded.Manifest.Target.ActorSHA256,"APPROVAL_SCOPE_MISMATCH");
        var result=await Execute(loaded,output,null);
        Console.WriteLine(result.Outcome);
        return result.Outcome=="COMMITTED"?0:1;
    }
    internal static Task<Result> ExecuteIsolated(string manifestFile,string output,BusinessFault? fault=null)
    {
        var loaded=Load(manifestFile);
        Gate.Require(loaded.Manifest.Target.Environment=="ISOLATED_BUSINESS","ISOLATED_ENTRY_DENIED");
        return Execute(loaded,output,fault);
    }
    private static Loaded Load(string file)
    {
        var bytes=File.ReadAllBytes(file);
        var m=JsonSerializer.Deserialize<BusinessManifest>(bytes,Gate.Json)??throw new GateException("MANIFEST_INVALID");
        BusinessManifestPolicy.Validate(m);
        var root=Path.GetDirectoryName(Path.GetFullPath(file))!;
        var scripts=m.Sql.Select(step=>{
            var path=Path.Combine(root,"SQL",step.FileName);
            var info=new FileInfo(path);
            Gate.Require(!info.Attributes.HasFlag(FileAttributes.ReparsePoint)&&info.Length<=1024*1024,"SQL_FILE_UNSAFE");
            var bodyBytes=File.ReadAllBytes(path);Gate.Require(Gate.Hash(bodyBytes)==step.Sha256,"SQL_HASH_MISMATCH");
            var body=new UTF8Encoding(false,true).GetString(bodyBytes).TrimStart('\uFEFF');
            BusinessSqlPolicy.Validate(body,m.Objects,m.Writable,step.Phase!="WRITE");return new LoadedScript(step,body,bodyBytes);
        }).ToArray();
        foreach(var table in m.Tables)BusinessSqlPolicy.Validate(table.EvidenceSql,m.Objects,m.Writable,true);
        return new(m,Gate.Hash(bytes),scripts,bytes);
    }
    internal static SqlConnection Connect(BusinessTarget t)=>new(new SqlConnectionStringBuilder{
        DataSource=t.Server,InitialCatalog=t.Database,IntegratedSecurity=true,Encrypt=true,TrustServerCertificate=t.TrustLocalCertificate,
        ConnectRetryCount=0,Pooling=false,MultipleActiveResultSets=false,ConnectTimeout=8,ApplicationName="BC2025 manifest business runner"}.ConnectionString);
    private static string Q(string name)=>"["+name.Replace("]","]]",StringComparison.Ordinal)+"]";
    private static string ObjectName(string value)=>string.Join('.',value.Split('.').Select(Q));
    private static SqlCommand Command(SqlConnection c,SqlTransaction? tx,string sql,BusinessManifest m,Guid execution)
    {
        var cmd=new SqlCommand(sql,c,tx){CommandTimeout=30};
        foreach(var p in m.Parameters)if(sql.Contains(p.Key,StringComparison.Ordinal))cmd.Parameters.Add(p.Key,SqlDbType.NVarChar,450).Value=p.Value;
        if(sql.Contains("@Execution",StringComparison.Ordinal))cmd.Parameters.Add("@Execution",SqlDbType.UniqueIdentifier).Value=execution;
        return cmd;
    }
    private static async Task<List<List<SortedDictionary<string,object?>>>> Read(SqlCommand cmd)
    {
        var sets=new List<List<SortedDictionary<string,object?>>>();
        using var reader=await cmd.ExecuteReaderAsync();
        do{
            if(reader.FieldCount==0)continue;
            var rows=new List<SortedDictionary<string,object?>>();
            while(await reader.ReadAsync()){
                var row=new SortedDictionary<string,object?>(StringComparer.Ordinal);
                for(var i=0;i<reader.FieldCount;i++)row.Add(reader.GetName(i),reader.IsDBNull(i)?null:reader.GetValue(i));
                rows.Add(row);
            }
            sets.Add(rows);
        }while(await reader.NextResultAsync());
        return sets;
    }
    private static async Task<Identity> Verify(SqlConnection c,BusinessManifest m)
    {
        Gate.Require(System.Environment.MachineName==m.Target.MachineIdentity,"EXECUTION_MACHINE_DENIED");
        using var cmd=new SqlCommand("SELECT CONVERT(nvarchar(128),SERVERPROPERTY('ServerName')) ServerName,CONVERT(nvarchar(128),SERVERPROPERTY('MachineName')) MachineName,DB_NAME() DatabaseName,SUSER_SNAME() Actor,@@SPID SessionId,@@TRANCOUNT TransactionCount,CONVERT(int,SERVERPROPERTY('IsLocalDB')) IsLocalDB,encrypt_option Encryption,net_transport Transport FROM sys.dm_exec_connections WHERE session_id=@@SPID;",c);
        var rows=(await Read(cmd)).Single();Gate.Require(rows.Count==1,"TARGET_IDENTITY_MISSING");var r=rows[0];
        string S(string k)=>Convert.ToString(r[k],CultureInfo.InvariantCulture)!;
        int I(string k)=>Convert.ToInt32(r[k],CultureInfo.InvariantCulture);
        var identity=new Identity(S("ServerName"),S("MachineName"),S("DatabaseName"),Gate.Hash(Encoding.UTF8.GetBytes(S("Actor"))),I("SessionId"),I("TransactionCount"),I("IsLocalDB"),S("Encryption"),S("Transport"),c.ClientConnectionId);
        var t=m.Target;
        Gate.Require(identity.Server==t.ServerIdentity,"SERVER_IDENTITY_MISMATCH");
        Gate.Require(identity.Machine==t.MachineIdentity&&identity.Database==t.Database,"DATABASE_IDENTITY_MISMATCH");
        Gate.Require(identity.ActorSHA256==t.ActorSHA256,"ACTOR_IDENTITY_MISMATCH");
        Gate.Require(identity.TransactionCount==0,"TARGET_TRANSACTION_OPEN");
        // LocalDB uses local Windows named pipes/shared memory. This measured local-only exception never applies to TEST TCP.
        Gate.Require(identity.Encryption=="TRUE"||(t.Environment=="ISOLATED_BUSINESS"&&identity.LocalDB==1&&identity.Transport is "Shared memory" or "Named pipe"),"TARGET_ENCRYPTION_MISMATCH_"+identity.Encryption+"_"+identity.Transport);
        if(t.Environment=="ISOLATED_BUSINESS"){
            Gate.Require(identity.LocalDB==1,"NOT_LOCALDB");
            using var marker=new SqlCommand("SELECT Marker FROM dbo.BC2025Isolation;",c);
            var actual=await marker.ExecuteScalarAsync();Gate.Require(actual is Guid g&&g==t.IsolationMarker,"ISOLATION_MARKER_MISMATCH");
        }else Gate.Require(identity.LocalDB==0,"TEST_NOT_APPROVED_SERVER");
        return identity;
    }
    private static string Json(object? o)=>JsonSerializer.Serialize(o);
    private static string RowHash(object? o)=>Gate.Hash(Encoding.UTF8.GetBytes(Json(o)));
    private static string Key(BusinessTable table,SortedDictionary<string,object?> row)=>Json(table.KeyColumns.ToDictionary(k=>k,k=>row[k]));
    private static async Task<Snapshot> Capture(SqlConnection c,SqlTransaction? tx,BusinessManifest m,Guid id)
    {
        var tables=new Dictionary<string,Dictionary<string,SortedDictionary<string,object?>>>();
        foreach(var spec in m.Tables){
            using var cmd=Command(c,tx,$"SELECT * FROM {ObjectName(spec.Object)}"+(tx!=null?" WITH(UPDLOCK,HOLDLOCK)":"")+";",m,id);
            var rows=(await Read(cmd)).Single();tables.Add(spec.Object,rows.ToDictionary(r=>Key(spec,r),r=>r,StringComparer.Ordinal));
        }
        return new(tables);
    }
    private static List<Change> Diff(Snapshot before,Snapshot after,BusinessManifest m)
    {
        var result=new List<Change>();foreach(var table in m.Tables){
            var old=before.Tables[table.Object];var current=after.Tables[table.Object];
            foreach(var key in old.Keys.Union(current.Keys).Order(StringComparer.Ordinal)){
                old.TryGetValue(key,out var a);current.TryGetValue(key,out var b);
                if(a==null)result.Add(new(table.Object,"INSERT",key,null,b,table.Sources));
                else if(b==null)result.Add(new(table.Object,"DELETE",key,a,null,table.Sources));
                else if(RowHash(a)!=RowHash(b))result.Add(new(table.Object,"UPDATE",key,a,b,table.Sources));
            }
        }return result;
    }
    private static async Task Save(string path,object o)=>await File.WriteAllTextAsync(path,JsonSerializer.Serialize(o,Gate.Json),new UTF8Encoding(false));
    private static async Task ExportEvidence(SqlConnection c,SqlTransaction? tx,BusinessManifest m,Guid id,string folder)
    {
        Directory.CreateDirectory(folder);foreach(var table in m.Tables){
            using var cmd=Command(c,tx,table.EvidenceSql,m,id);
            await Save(Path.Combine(folder,table.Object+".json"),new{Object=table.Object,Environment=m.Target.Environment,CapturedUtc=DateTimeOffset.UtcNow,ResultSets=await Read(cmd)});
        }
    }
    private static async Task<string> Reserve(BusinessManifest m,Guid execution)
    {
        var key=RowHash(new{m.Target.Server,m.Target.Database,m.Batch});
        var folder=Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),"GTec.Procurix","BC2025BusinessFences",key);
        Directory.CreateDirectory(folder);var file=Path.Combine(folder,"batch.attempt");
        try{using var f=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.Read);await f.WriteAsync(Encoding.UTF8.GetBytes(Json(new{ExecutionId=execution,m.Batch,m.Target.Environment})));f.Flush(true);return file;}
        catch(IOException)when(File.Exists(file)){throw new GateException("PRIOR_ATTEMPT_REQUIRES_REVIEW");}
    }
    private static void ValidateChanges(List<Change> changes,BusinessManifest m,Guid execution)
    {
        Gate.Require(changes.All(c=>c.Operation=="INSERT")&&m.Tables.All(t=>changes.Count(c=>c.Object==t.Object)==t.Inserts),"EXPECTED_CHANGES_MISMATCH");
        var audit=changes.Where(c=>c.Object==m.AuditObject).Select(c=>c.After!).ToArray();
        Gate.Require(audit.Length==m.AuditRules.Sum(r=>r.Count)&&m.AuditRules.All(rule=>audit.Count(a=>
            (string?)a["Action"]==rule.Action&&(string?)a["TargetType"]==rule.TargetType)==rule.Count),"AUDIT_COVERAGE_MISMATCH");
        foreach(var row in audit){
            Gate.Require((string?)row["ActorUserName"]==m.Target.ActorName&&row["OccurredAt"]!=null&&row["TargetId"]!=null&&row["NewValuesJson"] is string&&row["DataJson"] is string,"AUDIT_FIELDS_MISSING");
            var data=JsonDocument.Parse((string)row["DataJson"]!).RootElement;
            Gate.Require(data.GetProperty("BatchId").GetString()==m.Batch&&data.GetProperty("ExecutionId").GetGuid()==execution,"AUDIT_EXECUTION_MISMATCH");
        }
    }
    private static async Task<Result> Execute(Loaded loaded,string output,BusinessFault? fault)
    {
        var m=loaded.Manifest;var id=Guid.NewGuid();output=Path.GetFullPath(output);
        Gate.Require(!Directory.Exists(output),"EXECUTION_OUTPUT_EXISTS");Directory.CreateDirectory(output);
        Directory.CreateDirectory(Path.Combine(output,"RelatedData"));Directory.CreateDirectory(Path.Combine(output,"Before"));Directory.CreateDirectory(Path.Combine(output,"After"));
        if(fault!=null)Gate.Require(m.Target.Environment=="ISOLATED_BUSINESS","FAULT_INJECTION_DENIED");
        using var logFile=new FileStream(Path.Combine(output,"ExecutionLog.txt"),FileMode.CreateNew,FileAccess.Write,FileShare.Read);
        var log=new StreamWriter(logFile,new UTF8Encoding(false),leaveOpen:true){AutoFlush=true};
        void Log(string type,object? data=null){log.WriteLine(Json(new{Utc=DateTimeOffset.UtcNow,ExecutionId=id,Event=type,Data=data}));logFile.Flush(true);}
        await File.WriteAllBytesAsync(Path.Combine(output,"RelatedData","BusinessManifest.json"),loaded.ManifestBytes);
        var sqlFolder=Path.Combine(output,"RelatedData","SQL");Directory.CreateDirectory(sqlFolder);
        foreach(var s in loaded.Sql)await File.WriteAllBytesAsync(Path.Combine(sqlFolder,s.Step.FileName),s.Bytes);
        await Save(Path.Combine(output,"RelatedData","SQLHashManifest.json"),new{ManifestSHA256=loaded.Hash,m.Sql});
        Log("STARTED",new{m.Batch,m.ExecutionLabel,m.Target.Environment,ManifestSHA256=loaded.Hash});
        string outcome="BLOCKED";string? error=null;string? fence=null;bool attempting=false,ack=false,readback=false;int? session=null,readSession=null;
        Snapshot? before=null;List<Change> proposed=[];List<Change> confirmed=[];Identity? writeIdentity=null;Identity? readIdentity=null;
        using var c=Connect(m.Target);SqlTransaction? tx=null;
        try{
            await c.OpenAsync();writeIdentity=await Verify(c,m);session=writeIdentity.Session;
            await Save(Path.Combine(output,"RelatedData","WriteIdentity.json"),writeIdentity);
            fence=await Reserve(m,id);Log("ATTEMPT_FENCED");
            using(var xa=new SqlCommand("SET IMPLICIT_TRANSACTIONS OFF; SET XACT_ABORT ON;",c))await xa.ExecuteNonQueryAsync();
            tx=(SqlTransaction)await c.BeginTransactionAsync(IsolationLevel.Serializable);
            using(var locking=new SqlCommand("DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=@batchLock,@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=15000; SELECT @r;",c,tx)){
                locking.Parameters.Add("@batchLock",SqlDbType.NVarChar,255).Value="BC2025."+m.Batch;
                Gate.Require(Convert.ToInt32(await locking.ExecuteScalarAsync(),CultureInfo.InvariantCulture)>=0,"BATCH_LOCK_UNAVAILABLE");
            }
            before=await Capture(c,tx,m,id);
            Gate.Require(m.Tables.All(t=>before.Tables[t.Object].Count==t.ExpectedBefore),"EXPECTED_BEFORE_MISMATCH");
            await ExportEvidence(c,tx,m,id,Path.Combine(output,"Before"));
            await Save(Path.Combine(output,"RelatedData","BeforeFingerprints.json"),before.Tables.ToDictionary(t=>t.Key,t=>t.Value.ToDictionary(r=>r.Key,r=>RowHash(r.Value))));
            Log("BEFORE_CAPTURED",new{Counts=before.Tables.ToDictionary(t=>t.Key,t=>t.Value.Count),TransactionCount=1});
            foreach(var script in loaded.Sql){
                var step=script.Step;var body=script.Body;
                using(var state=new SqlCommand("SELECT @@SPID SessionId,@@TRANCOUNT TransactionCount,XACT_STATE() TransactionState;",c,tx)){
                    var r=(await Read(state)).Single().Single();Gate.Require(Convert.ToInt32(r["SessionId"],CultureInfo.InvariantCulture)==session&&Convert.ToInt32(r["TransactionCount"],CultureInfo.InvariantCulture)==1&&Convert.ToInt32(r["TransactionState"],CultureInfo.InvariantCulture)==1,"SINGLE_TRANSACTION_BROKEN");
                }
                if(fault?.FailBeforeStep==step.Id)throw new GateException("INJECTED_STEP_FAILURE");
                Log("STEP_STARTED",new{step.Id,step.FileName,step.Sha256,Session=session});
                using var cmd=Command(c,tx,body,m,id);var resultSets=await Read(cmd);
                if(step.Phase=="VALIDATE_READBACK")await Save(Path.Combine(output,"RelatedData","PreCommitValidation.json"),resultSets);
                Log("STEP_COMPLETED",new{step.Id,ResultSets=resultSets.Count});
            }
            var pending=await Capture(c,tx,m,id);proposed=Diff(before,pending,m);ValidateChanges(proposed,m,id);
            await Save(Path.Combine(output,"RelatedData","ProposedExecutionAudit.json"),new{Status="UNCOMMITTED",ExecutionId=id,m.Batch,ManifestSHA256=loaded.Hash,Changes=proposed});
            Log("PRECOMMIT_VALIDATED",new{Inserts=proposed.Count,Updates=0,Deletes=0});
            attempting=true;Log("COMMIT_STARTED");await tx.CommitAsync();
            if(fault?.LoseCommitAcknowledgement==true)throw new IOException("ISOLATED_COMMIT_ACKNOWLEDGEMENT_LOST");
            ack=true;Log("COMMIT_ACKNOWLEDGED");
            using(var state=new SqlCommand("SELECT @@TRANCOUNT;",c))Gate.Require(Convert.ToInt32(await state.ExecuteScalarAsync(),CultureInfo.InvariantCulture)==0,"POSTCOMMIT_TRANSACTION_OPEN");
            using var independent=Connect(m.Target);await independent.OpenAsync();readIdentity=await Verify(independent,m);readSession=readIdentity.Session;
            Gate.Require(readIdentity.ConnectionId!=writeIdentity.ConnectionId,"READBACK_CONNECTION_NOT_INDEPENDENT");
            var rb=loaded.Sql.Single(s=>s.Step.Phase=="VALIDATE_READBACK");
            using(var cmd=Command(independent,null,rb.Body,m,id))await Save(Path.Combine(output,"After","IndependentReadback.json"),new{Connection=readIdentity,ResultSets=await Read(cmd)});
            var after=await Capture(independent,null,m,id);
            Gate.Require(proposed.All(change=>after.Tables[change.Object].TryGetValue(change.Key,out var row)&&RowHash(row)==RowHash(change.After)),"POSTCOMMIT_ROW_MISMATCH");
            await ExportEvidence(independent,null,m,id,Path.Combine(output,"After"));
            confirmed=proposed;readback=true;outcome="COMMITTED";
            await Save(Path.Combine(output,"After","InsertedRows.json"),confirmed);
            await Save(Path.Combine(output,"RelatedData","ReadIdentity.json"),readIdentity);
            Log("INDEPENDENT_READBACK_VERIFIED",new{ReadSession=readSession,ReadConnectionId=readIdentity.ConnectionId,InsertedRows=confirmed.Count});
        }catch(Exception e){
            error=e is GateException g?g.Code:e is SqlException sql?"SQL_ERROR_"+sql.Number.ToString(CultureInfo.InvariantCulture):e.GetType().Name;
            if(attempting&&!ack){outcome="UNKNOWN";Log("COMMIT_UNKNOWN",new{Error=error,RetryAllowed=false});}
            else if(ack){outcome="COMMITTED_READBACK_FAILED";Log(outcome,new{Error=error,RetryAllowed=false});}
            else if(tx!=null){
                try{
                    if(tx.Connection!=null)await tx.RollbackAsync();
                    using var state=new SqlCommand("SELECT @@TRANCOUNT;",c);
                    var noTransaction=Convert.ToInt32(await state.ExecuteScalarAsync(),CultureInfo.InvariantCulture)==0;
                    var actual=before==null?null:await Capture(c,null,m,id);
                    var equal=before==null||Diff(before,actual!,m).Count==0;
                    outcome=noTransaction&&equal?"ROLLED_BACK":"ROLLBACK_UNVERIFIED";
                    if(outcome=="ROLLED_BACK"&&fence!=null)File.Delete(fence);
                    await Save(Path.Combine(output,"RelatedData","RollbackEvidence.json"),new{NoOpenTransaction=noTransaction,FullRowsUnchanged=equal,Outcome=outcome});
                }catch{outcome="ROLLBACK_UNVERIFIED";}
                Log(outcome,new{Error=error});
            }else{outcome="BLOCKED";Log(outcome,new{Error=error});}
        }finally{
            if(tx!=null)try{await tx.DisposeAsync();}catch{
                if(attempting&&!ack)outcome="UNKNOWN";
                else if(ack)outcome="COMMITTED_READBACK_FAILED";
                else outcome="ROLLBACK_UNVERIFIED";
                error="TRANSACTION_DISPOSAL_FAILED";Log(outcome,new{Error=error,RetryAllowed=false});
            }
        }
        var result=new Result(id,outcome,error,attempting,ack,readback,session,readSession,confirmed.Count,output);
        await Save(Path.Combine(output,"Validation.json"),new{Result=result,Environment=m.Target.Environment,ActualTestCommit=m.Target.Environment=="TEST"?outcome:"NOT TESTED",Expected=m.Tables.Select(t=>new{t.Object,t.ExpectedBefore,t.Inserts,Update=0,Delete=0}),CommitEvidence=new{Attempted=attempting,Acknowledged=ack,WriteIdentity=writeIdentity,IndependentReadIdentity=readIdentity},EvidenceStatus=readback?"CONFIRMED_COMMITTED_ROWS":"NO_CONFIRMED_AFTER",RetryAllowed=outcome=="ROLLED_BACK"});
        await Save(Path.Combine(output,"RelatedData","ExecutionAudit.json"),new{ExecutionId=id,m.Batch,ManifestSHA256=loaded.Hash,Outcome=outcome,Changes=confirmed,UncommittedOrUnknownChanges=proposed.Where(p=>!readback),ActorSHA256=m.Target.ActorSHA256});
        var csv=new StringBuilder("ExecutionId,Environment,Object,Operation,KeyJson,BeforeJson,AfterJson,SourceSqlFiles\r\n");
        static string Cell(string? s)=>"\""+(s??"").Replace("\"","\"\"",StringComparison.Ordinal)+"\"";
        foreach(var change in confirmed)csv.AppendLine(string.Join(',',new[]{id.ToString(),m.Target.Environment,change.Object,change.Operation,change.Key,Json(change.Before),Json(change.After),Json(change.Sources)}.Select(Cell)));
        await File.WriteAllTextAsync(Path.Combine(output,"Changes.csv"),csv.ToString(),new UTF8Encoding(false));
        await File.WriteAllTextAsync(Path.Combine(output,"完整執行稽核報告.md"),$"# Execution audit\n\nBatch {m.Batch}; {m.ExecutionLabel}; {m.Target.Environment}.\n\nExecutionId: {id}\nOutcome: {outcome}\nManifest SHA256: {loaded.Hash}\nCommit attempted: {attempting}; acknowledged: {ack}; independent readback: {readback}.\nConfirmed INSERT rows: {confirmed.Count}; UPDATE=0; DELETE=0.\n\nBefore contains precommit subject rows; After contains independently read committed rows only. RelatedData/ExecutionAudit.json traces every affected row, including master data without an application log.AuditLog creation contract. UNKNOWN or readback failure never means retry permission. A local attempt fence remains after commit/UNKNOWN.\n\nActual TestProcurixDb commit: {(m.Target.Environment=="TEST"?outcome:"NOT TESTED — isolated verification only")}. Production is prohibited.\n");
        Log("EVIDENCE_COMPLETE",result);log.Dispose();logFile.Dispose();
        Package(output,m);
        return result;
    }
    internal static void Package(string output,BusinessManifest m)
    {
        var files=Directory.GetFiles(output,"*",SearchOption.AllDirectories)
            .Where(f=>!Path.GetRelativePath(output,f).Split(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar).Any(segment=>segment is "obj" or "bin" or ".git"))
            .Order(StringComparer.Ordinal).ToArray();
        var payload=files.Select(f=>new{Path=Path.GetRelativePath(output,f).Replace('\\','/'),Bytes=new FileInfo(f).Length,SHA256=Gate.Hash(File.ReadAllBytes(f))}).ToArray();
        File.WriteAllText(Path.Combine(output,"PayloadManifest.json"),JsonSerializer.Serialize(new{m.Batch,m.ExecutionLabel,Environment=m.Target.Environment,Files=payload},Gate.Json));
        var zipFile=Path.Combine(output,"Result.zip");
        using(var zip=ZipFile.Open(zipFile,ZipArchiveMode.Create))foreach(var file in files.Append(Path.Combine(output,"PayloadManifest.json")))zip.CreateEntryFromFile(file,Path.GetRelativePath(output,file).Replace('\\','/'),CompressionLevel.Optimal);
        using(var zip=ZipFile.OpenRead(zipFile))foreach(var entry in zip.Entries){using var stream=entry.Open();using var memory=new MemoryStream();stream.CopyTo(memory);var bytes=memory.ToArray();var expected=Gate.Hash(File.ReadAllBytes(Path.Combine(output,entry.FullName)));Gate.Require(Gate.Hash(bytes)==expected,"ZIP_CONTENT_HASH_MISMATCH");Gate.Require(Crc32(bytes)==entry.Crc32,"ZIP_CRC_MISMATCH");}
        var artifacts=Directory.GetFiles(output).Where(f=>!f.EndsWith("DeliveryManifest.json",StringComparison.Ordinal)).Select(f=>new{FileName=Path.GetFileName(f),LocalPath=Path.GetFullPath(f),SHA256=Gate.Hash(File.ReadAllBytes(f)),Bytes=new FileInfo(f).Length}).ToArray();
        File.WriteAllText(Path.Combine(output,"DeliveryManifest.json"),JsonSerializer.Serialize(new{Format="BC2025-Delivery-1",m.Batch,m.ExecutionLabel,Environment=m.Target.Environment,Folder=m.DeliveryFolder,Status="LOCAL_VERIFIED_CLOUD_PENDING",Artifacts=artifacts,ZipSHA256=Gate.Hash(File.ReadAllBytes(zipFile)),ZipCRC="PASS",Verification="entry SHA256 and CRC32 verified; uploader must verify remote bytes; no self-hash recursion"},Gate.Json));
        var deliveryFiles=Directory.GetFiles(output).Select(f=>new{FileName=Path.GetFileName(f),LocalPath=Path.GetFullPath(f),SHA256=Gate.Hash(File.ReadAllBytes(f)),Bytes=new FileInfo(f).Length}).ToArray();
        File.WriteAllText(Path.Combine(output,"DriveDeliveryPlan.json"),JsonSerializer.Serialize(new{Format="BC2025-Drive-Plan-1",m.Batch,FolderId=m.DeliveryFolder,Files=deliveryFiles,Adapter="Connected Google Drive upload_file and fetch(download_raw_file=true); then VerifyDriveDelivery.py. No connector credentials are stored."},Gate.Json));
    }
    private static uint Crc32(byte[] bytes){uint crc=0xffffffff;foreach(var b in bytes){crc^=b;for(var i=0;i<8;i++)crc=(crc&1)!=0?(crc>>1)^0xedb88320:crc>>1;}return ~crc;}
}
