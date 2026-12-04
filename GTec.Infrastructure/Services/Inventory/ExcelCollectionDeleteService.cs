using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GTec.Application.Common.Interfaces;
using GTec.Application.Common.Models;
using GTec.Application.Inventory;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace GTec.Infrastructure.Services.Inventory;

// Only the existing Capture aggregate is traversed. Unknown live FK dependencies fail closed.
public sealed class ExcelCollectionDeleteService(ApplicationDbContext db, IFileStorageAppService storage,
    IAuditLogService audit, IErrorLogService errors, ILogger<ExcelCollectionDeleteService> logger) : IExcelCollectionDeleteService
{
    public const string DeletedAction = "Inventory.ExcelCollection.SessionDeleted";
    private const string CleanupAction = "Inventory.ExcelCollection.StorageCleanup";
    private const string FormalReason = "此 Session 已進入正式入庫流程，無法刪除，請重新整理後確認。";
    private const string ChangedReason = "此 Session 的資料已更新，請重新整理後再確認刪除。";
    private sealed class Row(Dictionary<string, object?> values)
    {
        public Dictionary<string, object?> Values { get; } = values;
        public int Id(string key = "Id") => Values.GetValueOrDefault(key) is { } x ? Convert.ToInt32(x) : 0;
        public string Text(string key) => Values.GetValueOrDefault(key)?.ToString() ?? "";
    }
    private sealed class Scope
    {
        public Dictionary<string, List<Row>> Tables { get; } = new();
        public HashSet<int> ReferencedFiles { get; } = new();
        public string? Reason { get; set; }
        public List<Row> this[string table] => Tables[table];
        public string Version => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new {
            Rows = Tables.Select(x => new { x.Key, Values = x.Value.Select(r => r.Values) }), Referenced = ReferencedFiles.Order(), Reason
        }))));
    }
    private static string Q(string name) => "[" + name.Replace("]", "]]") + "]";
    private static string Table(string name) => "[inv]." + Q(name);
    private static string Ids(IEnumerable<Row> rows, string key = "Id") => string.Join(",", rows.Select(x => x.Id(key)).Where(x => x > 0).Distinct().DefaultIfEmpty(0));
    private async Task<List<Row>> Query(string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        await using var cmd = db.Database.GetDbConnection().CreateCommand();
        cmd.Transaction = db.Database.CurrentTransaction?.GetDbTransaction(); cmd.CommandText = sql; cmd.CommandTimeout = 60;
        foreach (var (name, value) in parameters) { var p = cmd.CreateParameter(); p.ParameterName = name; p.Value = value; cmd.Parameters.Add(p); }
        var result = new List<Row>(); await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var values = new Dictionary<string, object?>();
            for (var i = 0; i < reader.FieldCount; i++) values[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            result.Add(new(values));
        }
        return result;
    }
    // Only integer Id lists and the fixed, quoted Capture table allowlist reach this helper.
    private async Task Execute(string sql, CancellationToken ct)
    {
        await using var cmd = db.Database.GetDbConnection().CreateCommand();
        cmd.Transaction = db.Database.CurrentTransaction?.GetDbTransaction(); cmd.CommandText = sql; cmd.CommandTimeout = 60;
        await cmd.ExecuteNonQueryAsync(ct);
    }
    private async Task Load(Scope scope, string name, string predicate, CancellationToken ct, params (string Name, object Value)[] parameters)
        => scope.Tables[name] = await Query($"SELECT * FROM {Table(name)} WITH (UPDLOCK,HOLDLOCK) WHERE {predicate} ORDER BY {(name == "CaptureOfficeSnapshot" ? "DraftId" : "Id")}", ct, parameters);

    private async Task<Scope> ReadScope(int importId, CancellationToken ct)
    {
        var s = new Scope();
        // Import Id is the established List/Details route identifier; never accept a Session Id as an import Id.
        var root = await Query("SELECT SessionId FROM inv.CaptureImportBatch WITH (UPDLOCK,HOLDLOCK) WHERE Id=@id AND SourceType=N'Excel'", ct, ("@id", importId));
        if (root.Count != 1 || root[0].Id("SessionId") == 0) throw new ExcelCollectionDeleteConflict("找不到 Excel 收集 Session，請重新整理。");
        var id = root[0].Id("SessionId");
        await Load(s, "InventoryCaptureSession", "Id=@id", ct, ("@id", id));
        if (s["InventoryCaptureSession"].Count != 1 || s["InventoryCaptureSession"][0].Text("SourceType") != "Excel")
            throw new ExcelCollectionDeleteConflict("此功能僅適用於 Excel 資料收集 Session。");
        await Load(s, "InventoryCaptureDraft", "SessionId=@id", ct, ("@id", id));
        await Load(s, "CaptureImportBatch", "SessionId=@id", ct, ("@id", id));
        await Load(s, "CaptureImportFile", $"BatchId IN ({Ids(s["CaptureImportBatch"])})", ct);
        await Load(s, "CaptureImportPage", $"SessionId={id} OR FileId IN ({Ids(s["CaptureImportFile"])})", ct);
        await Load(s, "CaptureImportRow", $"PageId IN ({Ids(s["CaptureImportPage"])}) OR DraftId IN ({Ids(s["InventoryCaptureDraft"])})", ct);
        await Load(s, "InventoryCapturePhoto", $"SessionId={id} OR DraftId IN ({Ids(s["InventoryCaptureDraft"])})", ct);
        await Load(s, "InventoryCaptureLocationCard", $"SessionId={id}", ct);
        await Load(s, "InventoryCaptureAiExecution", $"DraftId IN ({Ids(s["InventoryCaptureDraft"])}) OR ImportPageId IN ({Ids(s["CaptureImportPage"])})", ct);
        await Load(s, "CaptureAiGroupingOperation", $"ExecutionId IN ({Ids(s["InventoryCaptureAiExecution"])})", ct);
        await Load(s, "CaptureAiGroupingMember", $"DraftId IN ({Ids(s["InventoryCaptureDraft"])}) OR OperationId IN ({Ids(s["CaptureAiGroupingOperation"])})", ct);
        await Load(s, "CaptureDraftRelation", $"SourceDraftId IN ({Ids(s["InventoryCaptureDraft"])}) OR TargetDraftId IN ({Ids(s["InventoryCaptureDraft"])})", ct);
        await Load(s, "CaptureOfficeSnapshot", $"DraftId IN ({Ids(s["InventoryCaptureDraft"])})", ct);
        var formal = await Query($"SELECT TOP(1) Id FROM inv.CaptureDraftFormalReceiveLink WITH (UPDLOCK,HOLDLOCK) WHERE DraftId IN ({Ids(s["InventoryCaptureDraft"])})", ct);
        var session = s["InventoryCaptureSession"][0];
        // LegacyOpeningBatchId and the exact provenance written by CaptureFormalReceiveService are explicit links,
        // not inference from lifecycle status. Any link blocks deletion, even if posting was later reversed.
        var batches = await Query("SELECT Id FROM inv.OpeningBalanceBatch WITH (UPDLOCK,HOLDLOCK) WHERE Remarks=@capture OR Id=@legacy", ct,
            ("@capture", "Capture " + session.Text("SessionCode")), ("@legacy", session.Id("LegacyOpeningBatchId")));
        if (formal.Count != 0 || batches.Count != 0 || s["InventoryCaptureDraft"].Any(x => x.Values.GetValueOrDefault("ConvertedAt") != null)) s.Reason = FormalReason;
        // All actual inbound FKs to this small aggregate are inspected. A new/unknown dependency is never silently deleted.
        var fks = await Query("""
            SELECT fk.object_id FkId, ps.name ParentSchema, pt.name ParentTable, pc.name ParentColumn,
                   rt.name TargetTable, rc.name TargetColumn
            FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fc ON fc.constraint_object_id=fk.object_id
            JOIN sys.tables pt ON pt.object_id=fk.parent_object_id JOIN sys.schemas ps ON ps.schema_id=pt.schema_id
            JOIN sys.columns pc ON pc.object_id=pt.object_id AND pc.column_id=fc.parent_column_id
            JOIN sys.tables rt ON rt.object_id=fk.referenced_object_id JOIN sys.schemas rs ON rs.schema_id=rt.schema_id
            JOIN sys.columns rc ON rc.object_id=rt.object_id AND rc.column_id=fc.referenced_column_id
            WHERE (rs.name=N'inv' AND rt.name IN (N'InventoryCaptureSession',N'InventoryCaptureDraft',N'CaptureImportBatch',N'CaptureImportFile',N'CaptureImportPage',N'CaptureImportRow',N'InventoryCapturePhoto',N'InventoryCaptureLocationCard',N'InventoryCaptureAiExecution',N'CaptureAiGroupingOperation',N'CaptureAiGroupingMember',N'CaptureDraftRelation',N'CaptureOfficeSnapshot'))
               OR (rs.name=N'doc' AND rt.name=N'FileMaster')
            ORDER BY fk.object_id,fc.constraint_column_id
            """, ct);
        foreach (var fk in fks.Where(x => x.Text("TargetTable") != "FileMaster").GroupBy(x => x.Id("FkId")))
        {
            var f = fk.First(); var target = f.Text("TargetTable"); var parent = f.Text("ParentTable");
            var join = string.Join(" AND ", fk.Select(x => $"p.{Q(x.Text("ParentColumn"))}=t.{Q(x.Text("TargetColumn"))}"));
            var filter = target == "CaptureOfficeSnapshot" ? "DraftId" : "Id";
            var except = f.Text("ParentSchema") == "inv" && s.Tables.ContainsKey(parent)
                ? $" AND p.{Q(parent == "CaptureOfficeSnapshot" ? "DraftId" : "Id")} NOT IN ({Ids(s[parent], parent == "CaptureOfficeSnapshot" ? "DraftId" : "Id")})" : "";
            var foreign = await Query($"SELECT TOP(1) 1 Found FROM {Q(f.Text("ParentSchema"))}.{Q(parent)} p WITH (UPDLOCK,HOLDLOCK) JOIN {Table(target)} t ON {join} WHERE t.{Q(filter)} IN ({Ids(s[target], filter)}){except}", ct);
            if (f.Text("ParentSchema") == "inv" && s.Tables.ContainsKey(parent))
            {
                var parentKey = parent == "CaptureOfficeSnapshot" ? "DraftId" : "Id";
                var crossing = await Query($"SELECT TOP(1) 1 Found FROM {Table(parent)} p WITH (UPDLOCK,HOLDLOCK) JOIN {Table(target)} t ON {join} WHERE p.{Q(parentKey)} IN ({Ids(s[parent], parentKey)}) AND t.{Q(filter)} NOT IN ({Ids(s[target], filter)})", ct);
                if (crossing.Count > 0) s.Reason ??= "此 Session 有跨 Session 暫存資料關聯，請重新整理後確認。";
            }
            if (foreign.Count > 0) s.Reason ??= parent == "CaptureDraftFormalReceiveLink" ? FormalReason : "此 Session 有其他資料關聯，請重新整理後確認。";
        }
        var fileIds = s["CaptureImportFile"].Select(x => x.Id("FileMasterId")).Concat(s["InventoryCapturePhoto"].Select(x => x.Id("FileMasterId"))).Distinct().ToArray();
        s.Tables["FileMaster"] = await Query($"SELECT * FROM doc.FileMaster WITH (UPDLOCK,HOLDLOCK) WHERE Id IN ({string.Join(",", fileIds.DefaultIfEmpty(0))}) ORDER BY Id", ct);
        if (s["FileMaster"].Count != fileIds.Length) throw new InvalidOperationException("Collection file metadata is incomplete.");
        foreach (var file in s["FileMaster"])
        {
            foreach (var fk in fks.Where(x => x.Text("TargetTable") == "FileMaster").GroupBy(x => x.Id("FkId")))
            {
                var f = fk.First(); var parent = f.Text("ParentTable");
                var join = string.Join(" AND ", fk.Select(x => $"p.{Q(x.Text("ParentColumn"))}=m.{Q(x.Text("TargetColumn"))}"));
                var except = f.Text("ParentSchema") == "inv" && s.Tables.ContainsKey(parent)
                    ? $" AND p.Id NOT IN ({Ids(s[parent])})" : "";
                var refs = await Query($"SELECT TOP(1) 1 Found FROM {Q(f.Text("ParentSchema"))}.{Q(parent)} p WITH (UPDLOCK,HOLDLOCK) JOIN doc.FileMaster m ON {join} WHERE m.Id=@id{except}", ct, ("@id", file.Id()));
                if (refs.Count > 0) s.ReferencedFiles.Add(file.Id());
            }
            // ObjectName is an existing explicit storage reference, even if a legacy row uses a different FileMaster Id.
            var aliases = await Query("SELECT TOP(1) Id FROM doc.FileMaster WITH (UPDLOCK,HOLDLOCK) WHERE Id<>@id AND BucketName=@bucket AND ObjectName=@object", ct,
                ("@id", file.Id()), ("@bucket", file.Text("BucketName")), ("@object", file.Text("ObjectName")));
            var paths = await Query($"SELECT TOP(1) Id FROM inv.InventoryCapturePhoto WITH (UPDLOCK,HOLDLOCK) WHERE Id NOT IN ({Ids(s["InventoryCapturePhoto"])}) AND (OriginalStoragePath=@object OR ProcessedStoragePath=@object)", ct, ("@object",file.Text("ObjectName")));
            if (aliases.Count > 0 || paths.Count > 0) s.ReferencedFiles.Add(file.Id());
        }
        s.Tables["StatusLog"] = await Query($"SELECT * FROM log.StatusLog WITH (UPDLOCK,HOLDLOCK) WHERE (DocType=N'CAPTURE_SESSION' AND DocId={id}) OR (DocType=N'CAPTURE_DRAFT' AND DocId IN ({Ids(s["InventoryCaptureDraft"])})) ORDER BY Id", ct);
        return s;
    }
    private static ExcelCollectionDeletePreview Preview(Scope s) => new(s.Reason == null, s.Reason, s["InventoryCaptureSession"][0].Id(),
        s["InventoryCaptureDraft"].Count, s["CaptureImportBatch"].Count, s["CaptureImportFile"].Count,
        s["CaptureImportFile"].Select(x => x.Text("OriginalFilename")).ToArray(), s.ReferencedFiles.Count, s.Version);
    public async Task<ExcelCollectionDeletePreview> PreviewAsync(int importId, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var result = Preview(await ReadScope(importId, ct)); await tx.CommitAsync(ct); return result;
    }
    public async Task DeleteAsync(int importId, string version, string actor, string traceId, CancellationToken ct = default)
    {
        var tickets = new List<FileDeletionTicket>(); var committed = false; var commitAttempted = false; var auditId = 0;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var s = await ReadScope(importId, ct);
            if (s.Reason != null) throw new ExcelCollectionDeleteConflict(s.Reason);
            if (string.IsNullOrEmpty(version) || s.Version != version) throw new ExcelCollectionDeleteConflict(ChangedReason);
            foreach (var file in s["FileMaster"].Where(x => !s.ReferencedFiles.Contains(x.Id())))
            {
                var ticket = storage.CreateDeletionTicket(file.Id(), file.Text("BucketName"), file.Text("ObjectName"));
                tickets.Add(ticket); await storage.StageDeletionAsync(ticket, ct);
            }
            // The serializable Session/Draft/FK range locks are held across staging and commit. FormalReceive
            // uses the same Session UPDLOCK; no concurrent conversion can cross this boundary.
            var session = s["InventoryCaptureSession"][0]; var sessionId = session.Id();
            await Execute($"DELETE FROM log.StatusLog WHERE (DocType=N'CAPTURE_SESSION' AND DocId={sessionId}) OR (DocType=N'CAPTURE_DRAFT' AND DocId IN ({Ids(s["InventoryCaptureDraft"])}))", ct);
            // Break nullable aggregate cycles before deleting child rows. Entire aggregate is still transactionally protected.
            await Execute($"UPDATE inv.InventoryCaptureSession SET PrimaryLocationSourceType=N'None',PrimaryWarehouseLocationId=NULL,PrimaryLocationNote=NULL,PrimaryLocationCardId=NULL,ActiveLocationCardId=NULL,IsLocationLocked=0 WHERE Id={sessionId}", ct);
            await Execute($"UPDATE inv.InventoryCaptureDraft SET LocationCardId=NULL WHERE Id IN ({Ids(s["InventoryCaptureDraft"])})", ct);
            await Execute($"UPDATE inv.CaptureImportPage SET ExecutionId=NULL WHERE Id IN ({Ids(s["CaptureImportPage"])})", ct);
            await Execute($"UPDATE inv.InventoryCaptureAiExecution SET RetryOfId=NULL WHERE Id IN ({Ids(s["InventoryCaptureAiExecution"])})", ct);
            foreach (var table in new[] {"CaptureAiGroupingMember","CaptureAiGroupingOperation","CaptureDraftRelation","CaptureOfficeSnapshot","CaptureImportRow","InventoryCaptureAiExecution","CaptureImportPage","InventoryCaptureLocationCard","InventoryCapturePhoto","InventoryCaptureDraft","CaptureImportFile","CaptureImportBatch","InventoryCaptureSession"})
                await Execute($"DELETE FROM {Table(table)} WHERE {Q(table == "CaptureOfficeSnapshot" ? "DraftId" : "Id")} IN ({Ids(s[table], table == "CaptureOfficeSnapshot" ? "DraftId" : "Id")})", ct);
            foreach (var ticket in tickets) await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM doc.FileMaster WHERE Id={ticket.FileMasterId}", ct);
            await audit.AddPendingAsync(new AuditLogCreateDto { Action=DeletedAction, TargetType="InventoryCaptureSession", TargetId=sessionId.ToString(), ActorUserId=actor,
                Summary="Excel Collection Session 已刪除", DataJson=JsonSerializer.Serialize(new {
                    SessionId=sessionId, Status=session.Text("StatusCode"), Preview(s).DraftCount, Preview(s).ImportBatchCount, Preview(s).ImportFileCount,
                    Preview(s).OriginalFilenames, FileMasterIds=s["FileMaster"].Select(x=>x.Id()), DeletedFileMasterCount=tickets.Count,
                    DeletedStorageFileCount=tickets.Count, ReferencedFileCount=s.ReferencedFiles.Count, Result="Succeeded", CleanupState="Pending", Tickets=tickets, TraceId=traceId
                }) },ct);
            await db.SaveChangesAsync(ct);
            auditId = db.ChangeTracker.Entries<GTec.Domain.Entities.AuditLog>().Select(x=>x.Entity).Single(x=>x.Action==DeletedAction).Id;
            commitAttempted=true; await tx.CommitAsync(ct); committed=true; await tx.DisposeAsync();
            // Commit is the success boundary. Cleanup failure MUST NOT turn a completed Delete into an HTTP failure.
            try { await Cleanup(tickets, auditId, actor, traceId); }
            catch(Exception ex)
            {
                logger.LogError(ex,"Excel Collection committed; cleanup remains pending for audit {AuditId}, trace {TraceId}",auditId,traceId);
                try { db.ChangeTracker.Clear(); await errors.AddAsync(new ErrorLogCreateDto { Source=nameof(ExcelCollectionDeleteService), Exception=ex, TraceId=traceId, UserId=actor, Handled=true, DataJson=JsonSerializer.Serialize(new { AuditId=auditId,CleanupState="Pending",Tickets=tickets }) },CancellationToken.None); }
                catch(Exception logEx) { logger.LogError(logEx,"Cleanup ErrorLog unavailable for audit {AuditId}",auditId); }
            }
        }
        catch(Exception ex) when (!committed)
        {
            try { await tx.RollbackAsync(CancellationToken.None); }
            catch(Exception rollback) { logger.LogError(rollback,"Rollback acknowledgement unavailable, trace {TraceId}",traceId); }
            finally { await tx.DisposeAsync(); db.ChangeTracker.Clear(); }
            if(commitAttempted)
            {
                // Commit acknowledgement can be lost. The Audit row is part of the same transaction:
                // never restore live bytes if that transaction actually committed.
                bool saved;
                try { saved=await db.AuditLogs.AsNoTracking().AnyAsync(x=>x.Id==auditId&&x.Action==DeletedAction,CancellationToken.None); }
                catch(Exception probe)
                {
                    logger.LogError(probe,"Commit outcome requires recovery. Trace {TraceId}, audit {AuditId}, tickets {Tickets}",traceId,auditId,JsonSerializer.Serialize(tickets));
                    throw new AggregateException("Commit outcome unavailable; quarantined bytes retained for recovery.",ex,probe);
                }
                if(saved)
                {
                    committed=true;
                    try { await Cleanup(tickets,auditId,actor,traceId); }
                    catch(Exception cleanup) { logger.LogError(cleanup,"Committed deletion cleanup remains pending in audit {AuditId}",auditId); }
                    return;
                }
            }
            var recoveryErrors = new List<Exception>();
            foreach(var ticket in tickets.AsEnumerable().Reverse())
                try { await storage.RestoreDeletionAsync(ticket, CancellationToken.None); } catch(Exception restore) { recoveryErrors.Add(restore); }
            // Retain recovery identifiers in host diagnostics even if the database is unavailable for ErrorLog.
            logger.LogError(ex,"Excel Collection delete rolled back. Import {ImportId}, trace {TraceId}, restoration failures {Count}, tickets {Tickets}",importId,traceId,recoveryErrors.Count,JsonSerializer.Serialize(tickets));
            await errors.AddAsync(new ErrorLogCreateDto { Source=nameof(ExcelCollectionDeleteService),Exception=ex,TraceId=traceId,UserId=actor,Handled=true,
                DataJson=JsonSerializer.Serialize(new { ImportId=importId, Tickets=tickets, RecoveryFailed=recoveryErrors.Count>0 }) },CancellationToken.None);
            if(recoveryErrors.Count>0) throw new AggregateException("Storage restoration requires recovery; see ErrorLog.", recoveryErrors.Prepend(ex));
            throw;
        }
    }
    private async Task<bool> Cleanup(List<FileDeletionTicket> tickets, int auditId, string actor, string traceId)
    {
        var pending = new List<FileDeletionTicket>();
        foreach(var ticket in tickets)
            try { await storage.FinalizeDeletionAsync(ticket,CancellationToken.None); }
            catch(Exception ex)
            {
                pending.Add(ticket);
                try { await errors.AddAsync(new ErrorLogCreateDto { Source=nameof(ExcelCollectionDeleteService),Exception=ex,TraceId=traceId,UserId=actor,Handled=true,
                    DataJson=JsonSerializer.Serialize(new { AuditId=auditId, CleanupState="Pending", Ticket=ticket }) },CancellationToken.None); }
                catch(Exception logEx) { logger.LogError(logEx,"Cleanup ErrorLog unavailable for audit {AuditId}",auditId); }
            }
        await audit.AddAsync(new AuditLogCreateDto {Action=CleanupAction,TargetType="AuditLog",TargetId=auditId.ToString(),ActorUserId=actor,
            DataJson=JsonSerializer.Serialize(new { DeleteAuditId=auditId,SessionDeleteResult="Succeeded",CleanupState=pending.Count==0?"Succeeded":"Pending",FinalizedFileCount=tickets.Count-pending.Count,Pending=pending,TraceId=traceId })},CancellationToken.None);
        return pending.Count==0;
    }
    public async Task<bool> RetryCleanupAsync(int auditId, string actor, string traceId, CancellationToken ct=default)
    {
        var entry = await db.AuditLogs.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==auditId&&x.Action==DeletedAction,ct)
            ?? throw new ExcelCollectionDeleteConflict("找不到已完成刪除的清理紀錄。");
        using var json=JsonDocument.Parse(entry.DataJson!);
        if(json.RootElement.GetProperty("Result").GetString()!="Succeeded") throw new ExcelCollectionDeleteConflict("此紀錄尚未完成刪除。");
        var tickets=json.RootElement.GetProperty("Tickets").Deserialize<List<FileDeletionTicket>>()!;
        return await Cleanup(tickets,auditId,actor,traceId);
    }
}
