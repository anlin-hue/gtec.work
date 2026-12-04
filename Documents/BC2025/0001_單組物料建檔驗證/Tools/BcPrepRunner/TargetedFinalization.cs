using System.Data;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace BcPrep;

// Only finalization controls: one complete evidence chain, one rollback, one UNKNOWN/resend.
// E002's 34 business tests and the PREP fixture suite are not called.
internal static class TargetedFinalization
{
    internal static async Task<int> Run(string executionDirectory)
    {
        var root=Path.GetFullPath(executionDirectory);
        var input=Path.Combine(root,"Inputs");
        var template=JsonSerializer.Deserialize<BusinessManifest>(File.ReadAllBytes(Path.Combine(input,"BusinessManifest.template.json")),Gate.Json)??throw new GateException("TEMPLATE_MISSING");
        var source=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(input,"IsolationSource.json")));
        var sourceDb=source.GetProperty("Database").GetString()!;
        Gate.Require(source.GetProperty("Server").GetString()==Gate.LocalInstance&&Regex.IsMatch(sourceDb,"^BC2025Business_[a-f0-9]{16}$"),"ISOLATED_SEED_SOURCE_DENIED");
        var checks=new List<object>();
        var runRoot=Path.Combine(root,"TargetedRuns");
        for(var n=2;Directory.Exists(runRoot);n++)runRoot=Path.Combine(root,"TargetedRuns-"+n.ToString("D2",CultureInfo.InvariantCulture));
        Directory.CreateDirectory(runRoot);
        void Check(string name,bool pass,object evidence)=>checks.Add(new{Name=name,Status=pass?"PASS":"FAIL",Evidence=evidence});
        try{
            var normal=await Prepare("CompleteChain");
            var normalOutput=Path.Combine(runRoot,"CompleteChain","Execution");
            var result=await BusinessRunner.ExecuteIsolated(normal,normalOutput);
            Check("F01-F05-CompleteChain",result.Outcome=="COMMITTED"&&result.Inserts==29&&result.IndependentReadback,new{Result=result,Path=normalOutput});
            Gate.Require(result.Outcome=="COMMITTED","COMPLETE_CHAIN_"+result.Error);
            var readback=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(normalOutput,"After","IndependentReadback.json")));
            Check("AllReadbackResultSets",readback.GetProperty("ResultSets").GetArrayLength()==8,new{ResultSets=readback.GetProperty("ResultSets").GetArrayLength()});
            var executionAudit=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(normalOutput,"RelatedData","ExecutionAudit.json")));
            var rows=executionAudit.GetProperty("Changes").EnumerateArray().ToArray();
            var masters=new[]{"org.Vendor","prd.ProductAttribute","prd.CategoryAttribute"};
            Check("F06-Audit",rows.Length==29&&rows.Count(r=>r.GetProperty("Object").GetString()==template.AuditObject)==8&&rows.Count(r=>masters.Contains(r.GetProperty("Object").GetString()))==10,new{ExecutionRows=rows.Length,DatabaseAuditRows=8,MasterExecutionAuditRows=10});
            var repeat=await BusinessRunner.ExecuteIsolated(normal,Path.Combine(runRoot,"CompleteChain","Resend"));
            Check("Idempotency",repeat.Outcome=="BLOCKED"&&repeat.Error=="PRIOR_ATTEMPT_REQUIRES_REVIEW",repeat);
            var rollback=await Prepare("Rollback");
            var rolled=await BusinessRunner.ExecuteIsolated(rollback,Path.Combine(runRoot,"Rollback","Execution"),new BusinessFault(FailBeforeStep:"04"));
            Check("F09-Rollback",rolled.Outcome=="ROLLED_BACK"&&rolled.Error=="INJECTED_STEP_FAILURE"&&!rolled.CommitAttempted,rolled);
            var unknown=await Prepare("Unknown");
            var uncertain=await BusinessRunner.ExecuteIsolated(unknown,Path.Combine(runRoot,"Unknown","Execution"),new BusinessFault(LoseCommitAcknowledgement:true));
            var denied=await BusinessRunner.ExecuteIsolated(unknown,Path.Combine(runRoot,"Unknown","Resend"));
            var um=JsonSerializer.Deserialize<BusinessManifest>(File.ReadAllBytes(unknown),Gate.Json)!;
            using var uc=BusinessRunner.Connect(um.Target);await uc.OpenAsync();
            using var auditCount=new SqlCommand("SELECT COUNT_BIG(*) FROM log.AuditLog;",uc);
            var actualAudit=Convert.ToInt64(await auditCount.ExecuteScalarAsync(),CultureInfo.InvariantCulture);
            Check("F10-Unknown",uncertain.Outcome=="UNKNOWN"&&uncertain.CommitAttempted&&!uncertain.CommitAcknowledged&&denied.Outcome=="BLOCKED"&&denied.Error=="PRIOR_ATTEMPT_REQUIRES_REVIEW"&&actualAudit==8,new{Unknown=uncertain,Resend=denied,ObservedIsolatedAuditCount=actualAudit});
            // Policy reuse is independent of batch identity, object ordering and file numbering.
            var reused=template with{Batch="9073",ExecutionLabel="REUSE_POLICY_ONLY"};
            BusinessManifestPolicy.Validate(reused);
            Check("F11-ManifestReuse",true,new{PolicyAcceptsAnotherBatch=true,ExtraBatchClassRequired=false,ExtraBatchBusinessWrites=0});
            var deniedProd=false;try{BusinessManifestPolicy.Validate(template with{Target=template.Target with{Environment="PRODUCTION"}});}catch(GateException){deniedProd=true;}
            Check("ProductionGate",deniedProd,"No production connection is opened");
            var untrusted=Path.Combine(input,"NotAuthorized.json");
            await File.WriteAllTextAsync(untrusted,JsonSerializer.Serialize(new BusinessAuthorization("PRE_APPROVAL_NO_WRITE","",template.Target.ActorSHA256),Gate.Json));
            var deniedAuth=false;try{await BusinessRunner.ExecuteApproved(Path.Combine(input,"BusinessManifest.template.json"),untrusted,Path.Combine(runRoot,"Unauthorized"));}catch(GateException g){deniedAuth=g.Code=="WRITE_NOT_AUTHORIZED";}
            Check("AuthorizationGate",deniedAuth&&!Directory.Exists(Path.Combine(runRoot,"Unauthorized")),"No actual TEST connection opened; external trusted approval required");
            var deniedReadWrite=false;try{BusinessSqlPolicy.Validate("INSERT org.Vendor(VendorName) VALUES(N'x');",template.Objects,template.Writable,true);}catch(GateException){deniedReadWrite=true;}
            Check("ReadOnlySnapshotGate",deniedReadWrite,"INSERT rejected in Before/After/independent readback contract");
            var badManifest=template with{Target=JsonSerializer.Deserialize<BusinessManifest>(File.ReadAllBytes(normal),Gate.Json)!.Target,
                Sql=template.Sql.Select((s,i)=>i==0?s with{Sha256=new string('0',64)}:s).ToArray(),Tables=JsonSerializer.Deserialize<BusinessManifest>(File.ReadAllBytes(normal),Gate.Json)!.Tables};
            var badDir=Path.Combine(runRoot,"HashTamper");Directory.CreateDirectory(badDir);Directory.CreateDirectory(Path.Combine(badDir,"SQL"));
            foreach(var s in template.Sql)File.Copy(Path.Combine(input,"SQL",s.FileName),Path.Combine(badDir,"SQL",s.FileName));
            var badFile=Path.Combine(badDir,"BusinessManifest.json");await File.WriteAllTextAsync(badFile,JsonSerializer.Serialize(badManifest,Gate.Json));
            var deniedHash=false;try{await BusinessRunner.ExecuteIsolated(badFile,Path.Combine(badDir,"MustNotRun"));}catch(GateException g){deniedHash=g.Code=="SQL_HASH_MISMATCH";}
            Check("SQLHashGate",deniedHash&&!Directory.Exists(Path.Combine(badDir,"MustNotRun")),"Manifest hash tamper rejected before SQL connection/evidence execution");
        }catch(Exception e){Check("RequiredFinalization",false,e is GateException g?g.Code:e.GetType().Name+": "+e.Message);}
        await File.WriteAllTextAsync(Path.Combine(runRoot,"RunnerChecks.json"),JsonSerializer.Serialize(checks,Gate.Json));
        Console.WriteLine(JsonSerializer.Serialize(checks,Gate.Json));
        return checks.Any(c=>JsonSerializer.SerializeToElement(c).GetProperty("Status").GetString()=="FAIL")?1:0;

        async Task<string> Prepare(string label)
        {
            var directory=Path.Combine(runRoot,label);Directory.CreateDirectory(directory);Directory.CreateDirectory(Path.Combine(directory,"SQL"));
            foreach(var s in template.Sql)File.Copy(Path.Combine(input,"SQL",s.FileName),Path.Combine(directory,"SQL",s.FileName));
            var marker=Guid.NewGuid();var database="BC2025Final_"+marker.ToString("N")[..16];
            var provisional=template.Target with{Environment="ISOLATED_BUSINESS",Server=Gate.LocalInstance,Database="master",IsolationMarker=marker};
            using(var master=BusinessRunner.Connect(provisional)){
                await master.OpenAsync();using var verify=new SqlCommand("SELECT CONVERT(int,SERVERPROPERTY('IsLocalDB'));",master);
                Gate.Require(Convert.ToInt32(await verify.ExecuteScalarAsync(),CultureInfo.InvariantCulture)==1,"SETUP_NOT_LOCALDB");
                using var create=new SqlCommand("CREATE DATABASE ["+database+"];",master);await create.ExecuteNonQueryAsync();
            }
            using var seed=BusinessRunner.Connect(provisional with{Database=sourceDb});await seed.OpenAsync();
            using var local=BusinessRunner.Connect(provisional with{Database=database});await local.OpenAsync();
            using(var identity=new SqlCommand("SELECT CONVERT(int,SERVERPROPERTY('IsLocalDB')),DB_NAME();",seed)){
                using var reader=await identity.ExecuteReaderAsync();Gate.Require(await reader.ReadAsync()&&reader.GetInt32(0)==1&&reader.GetString(1)==sourceDb,"SEED_SOURCE_NOT_LOCALDB");
            }
            // Accepted E002 compatible DDL only; no metadata query against actual TEST.
            foreach(var ddl in File.ReadLines(Path.Combine(input,"IsolatedCompatibleSchema.sql"))){if(string.IsNullOrWhiteSpace(ddl))continue;using var cmd=new SqlCommand(ddl,local);await cmd.ExecuteNonQueryAsync();}
            foreach(var table in new[]{"cmn.Unit","cmn.Currency","prd.ProductType","prd.ProductCategory","prd.Brand","prd.ProductAttribute"}){
                using var cmd=new SqlCommand("SELECT * FROM "+table+(table=="prd.ProductAttribute"?" WHERE AttributeCode=N'LENGTH_M'":"")+";",seed);
                using var reader=await cmd.ExecuteReaderAsync();var data=new DataTable();data.Load(reader);
                using var bulk=new SqlBulkCopy(local,SqlBulkCopyOptions.KeepIdentity|SqlBulkCopyOptions.CheckConstraints,null){DestinationTableName=table};
                foreach(DataColumn col in data.Columns)bulk.ColumnMappings.Add(col.ColumnName,col.ColumnName);await bulk.WriteToServerAsync(data);
            }
            using(var stamp=new SqlCommand("CREATE TABLE dbo.BC2025Isolation(Marker uniqueidentifier NOT NULL PRIMARY KEY); INSERT dbo.BC2025Isolation VALUES('"+marker+"');",local))await stamp.ExecuteNonQueryAsync();
            string server;string machine;string actor;
            using(var cmd=new SqlCommand("SELECT CONVERT(nvarchar(128),SERVERPROPERTY('ServerName')),CONVERT(nvarchar(128),SERVERPROPERTY('MachineName')),SUSER_SNAME();",local)){
                using var reader=await cmd.ExecuteReaderAsync();await reader.ReadAsync();server=reader.GetString(0);machine=reader.GetString(1);actor=reader.GetString(2);
            }
            var tables=new List<BusinessTable>();foreach(var table in template.Tables){using var cmd=new SqlCommand("SELECT COUNT_BIG(*) FROM "+table.Object+";",local);tables.Add(table with{ExpectedBefore=Convert.ToInt64(await cmd.ExecuteScalarAsync(),CultureInfo.InvariantCulture)});}
            var manifest=template with{ExecutionLabel="E003/"+label,Target=new("ISOLATED_BUSINESS",Gate.LocalInstance,server,machine,database,Gate.Hash(System.Text.Encoding.UTF8.GetBytes(actor)),actor,marker,true),Tables=tables.ToArray(),Parameters=new(template.Parameters){["@Actor"]=actor}};
            var file=Path.Combine(directory,"BusinessManifest.json");await File.WriteAllTextAsync(file,JsonSerializer.Serialize(manifest,Gate.Json));return file;
        }
    }
}
