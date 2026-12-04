using System.Text.Json;
using GTec.Application.Common.Interfaces;
using GTec.Application.Common.Models;
using GTec.Application.Inventory.Capture;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
namespace GTec.Infrastructure.Services.Inventory.Capture;

public sealed class CaptureAuditService(IAuditLogService shared, ApplicationDbContext db) : ICaptureAuditService
{
    public Task AddPendingAsync(CaptureAuditEvent entry, CancellationToken ct = default)
    {
        if (entry.EntityType is nameof(InventoryCaptureDraft) or nameof(InventoryCaptureSession))
        {
            static string Status(string? json) { if (json == null) return ""; using var doc=JsonDocument.Parse(json); return doc.RootElement.ValueKind==JsonValueKind.Object && doc.RootElement.TryGetProperty("StatusCode",out var value)?value.GetString()??"":""; }
            var before=Status(entry.BeforeJson); var after=Status(entry.AfterJson);
            if (after.Length>0 && before!=after)
            {
                db.StatusLogs.Add(new StatusLog { DocType=entry.EntityType==nameof(InventoryCaptureDraft)?"CAPTURE_DRAFT":"CAPTURE_SESSION",DocId=entry.EntityId,
                    OldStatus=before,NewStatus=after,Action=entry.ActionCode,ChangedById=entry.UserId,ChangedAt=DateTime.UtcNow,Remark=entry.Reason?.Length>500?entry.Reason[..500]:entry.Reason });
                if (after=="Reviewed") db.StatusLogs.Add(new StatusLog {DocType="CAPTURE_DRAFT",DocId=entry.EntityId,OldStatus="Reviewed",NewStatus="Reviewed",Action="Capture.Ready",ChangedById=entry.UserId,ChangedAt=DateTime.UtcNow});
            }
        }
        return shared.AddPendingAsync(new AuditLogCreateDto
    {
        Action = entry.ActionCode, TargetType = entry.EntityType, TargetId = entry.EntityId.ToString(),
        ActorUserId = entry.UserId, OccurredAtUtc = DateTime.UtcNow,
        OldValuesJson = entry.BeforeJson, NewValuesJson = entry.AfterJson,
        // Reason is retained in full in DataJson; the legacy Remark field is limited to 500 characters.
        DataJson = JsonSerializer.Serialize(new { entry.OperationId, entry.Reason }), Remark = entry.Reason?.Length > 500 ? entry.Reason[..500] : entry.Reason
    }, ct);
    }
}
