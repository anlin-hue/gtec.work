using System.Text.RegularExpressions;
namespace BcPrep;

internal sealed record BusinessTarget(string Environment,string Server,string ServerIdentity,string MachineIdentity,
    string Database,string ActorSHA256,string ActorName,Guid? IsolationMarker,bool TrustLocalCertificate);
internal sealed record BusinessSql(string Id,string FileName,string Sha256,string Phase);
internal sealed record BusinessTable(string Object,string[] KeyColumns,string EvidenceSql,string[] Sources,long ExpectedBefore,long Inserts);
internal sealed record BusinessAuditRule(string Action,string TargetType,int Count);
internal sealed record BusinessManifest(string Format,string Batch,string ExecutionLabel,BusinessTarget Target,
    string[] Objects,string[] Writable,Dictionary<string,string> Parameters,BusinessSql[] Sql,
    BusinessTable[] Tables,BusinessAuditRule[] AuditRules,string AuditObject,string DeliveryFolder);
internal sealed record BusinessAuthorization(string Status,string ManifestSHA256,string ExecutionIdentitySHA256);
internal sealed record BusinessFault(string? FailBeforeStep=null,bool LoseCommitAcknowledgement=false);

internal static class BusinessManifestPolicy
{
    internal static void Validate(BusinessManifest m)
    {
        Gate.Require(m.Format=="BC2025-Business-1"&&Regex.IsMatch(m.Batch,"^[0-9]{4}$")&&
            Regex.IsMatch(m.ExecutionLabel,"^[A-Za-z0-9_/-]{1,100}$"),"MANIFEST_FORMAT_DENIED");
        var t=m.Target;
        Gate.Require(t.Environment is "TEST" or "ISOLATED_BUSINESS","ENVIRONMENT_DENIED");
        Gate.Require(t.ActorName.Length is >0 and <=100&&Gate.Hash(System.Text.Encoding.UTF8.GetBytes(t.ActorName))==t.ActorSHA256,"EXECUTION_IDENTITY_DENIED");
        if(t.Environment=="TEST")Gate.Require(t.Server=="tcp:WMULTRA16,1433"&&t.ServerIdentity=="WMULTRA16"&&
            t.MachineIdentity=="WMULTRA16"&&t.Database=="TestProcurixDb"&&t.IsolationMarker==null&&
            t.ActorSHA256=="c0fa4d678e5f7342f4badf573e04205b7860ca2cad12cd09205ba7c710bda0c9","TEST_TARGET_DENIED");
        else Gate.Require(t.Server==Gate.LocalInstance&&Regex.IsMatch(t.Database,"^BC2025Final_[a-f0-9]{16}$")&&
            t.IsolationMarker.HasValue&&t.IsolationMarker!=Guid.Empty,"ISOLATED_TARGET_DENIED");
        Gate.Require(m.Objects.Length is >0 and <=64&&m.Objects.Distinct(StringComparer.Ordinal).Count()==m.Objects.Length&&
            m.Objects.All(o=>Regex.IsMatch(o,"^[A-Za-z_][A-Za-z0-9_]*\\.[A-Za-z_][A-Za-z0-9_]*$")),"OBJECT_ALLOWLIST_INVALID");
        Gate.Require(m.Writable.Length>0&&m.Writable.All(o=>m.Objects.Contains(o,StringComparer.Ordinal))&&
            m.Tables.Length==m.Writable.Length&&m.Tables.Select(x=>x.Object).Order().SequenceEqual(m.Writable.Order()),"SNAPSHOT_CONTRACT_INVALID");
        foreach(var table in m.Tables)Gate.Require(table.KeyColumns.Length>0&&table.KeyColumns.All(k=>Regex.IsMatch(k,"^[A-Za-z_][A-Za-z0-9_]*$"))&&
            table.Inserts>=0&&table.ExpectedBefore>=0&&table.Sources.All(source=>m.Sql.Any(s=>s.FileName==source)),"TABLE_CONTRACT_INVALID");
        Gate.Require(m.Sql.Length is >1 and <=99&&m.Sql.Select(s=>s.Id).Distinct().Count()==m.Sql.Length&&
            m.Sql.Any(s=>s.Phase=="WRITE")&&m.Sql.Count(s=>s.Phase=="VALIDATE_READBACK")==1&&m.Sql[^1].Phase=="VALIDATE_READBACK"&&
            m.Sql.All(s=>(s.Phase is "WRITE" or "VALIDATE_READBACK")&&s.FileName==Path.GetFileName(s.FileName)&&
                Regex.IsMatch(s.FileName,"^[0-9]{4}_[0-9]{2}_[\\p{L}\\p{N}_-]+\\.sql$")&&Regex.IsMatch(s.Sha256,"^[0-9a-f]{64}$")),"SQL_MANIFEST_INVALID");
        Gate.Require(m.Parameters.Keys.All(k=>Regex.IsMatch(k,"^@[A-Za-z][A-Za-z0-9_]*$")&&k!="@Execution")&&
            m.Parameters.Values.All(v=>v.Length<=450)&&m.Parameters.GetValueOrDefault("@Actor")==t.ActorName,"PARAMETER_CONTRACT_INVALID");
        Gate.Require(m.Writable.Contains(m.AuditObject,StringComparer.Ordinal)&&m.AuditRules.Length>0&&m.AuditRules.All(r=>r.Count>=0),"AUDIT_CONTRACT_INVALID");
    }
}
