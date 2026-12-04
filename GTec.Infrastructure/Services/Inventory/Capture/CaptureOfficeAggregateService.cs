using System.Text.Json;
using GTec.Application.Inventory.Capture;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace GTec.Infrastructure.Services.Inventory.Capture;
// Only new split/merge aggregate transactions. Existing edits/review/restore remain shared Core operations.
public sealed class CaptureOfficeAggregateService(ApplicationDbContext db, ICaptureAccessService access, ICaptureAuditService audit)
 : CaptureServiceSupport(db,access,audit)
{
 public async Task<IReadOnlyList<int>> Relate(CaptureOfficeOperation input,string type,string actor,CancellationToken ct)
 {
  await RequireAsync(actor,ct:ct);await RequireAsync(actor,CapturePermissions.Review,ct);Length(input.Reason,1000);
  if(Text(input.Reason)==null||input.OperationId==Guid.Empty||type is not ("Split" or "Merge")||input.Rows.Count<1||input.Rows.Count>20||input.Rows.Select(x=>x.Id).Distinct().Count()!=input.Rows.Count)throw new CaptureRuleException("Input");
  if(type=="Split"&&(input.Rows.Count!=1||input.Count<2||input.Count>20))throw new CaptureRuleException("Input");
  if(type=="Merge"&&(input.Rows.Count<2||!input.Rows.Any(x=>x.Id==input.TargetId)))throw new CaptureRuleException("Input");
  var existing=await Db.CaptureDraftRelations.AsNoTracking().Where(x=>x.OperationId==input.OperationId).ToListAsync(ct);
  if(existing.Count>0){if(existing.Any(x=>x.CreatedBy!=actor||x.RelationType!=type||!input.Rows.Any(r=>r.Id==x.SourceDraftId)))throw new CaptureRuleException("Permission");return existing.Select(x=>x.TargetDraftId).Distinct().ToList();}
  return await AtomicAsync<IReadOnlyList<int>>(async()=>{
   var ids=input.Rows.Select(x=>x.Id).ToArray();var rows=await Db.InventoryCaptureDrafts.Where(x=>ids.Contains(x.Id)).OrderBy(x=>x.Id).ToListAsync(ct);
   if(rows.Count!=ids.Length||rows.Select(x=>x.SessionId).Distinct().Count()!=1)throw new CaptureRuleException("OfficeSameSession");
   var s=await SessionAsync(rows[0].SessionId,true,ct);
   foreach(var d in rows){Version(d,d.RowVersion,input.Rows.Single(x=>x.Id==d.Id).Version);EditableDraft(d);await UnconvertedAsync(d,ct);if(await Db.InventoryCaptureAiExecutions.AnyAsync(x=>x.DraftId==d.Id&&x.Status=="Running",ct))throw new CaptureRuleException("AiRunning");}
   var photos=await Db.InventoryCapturePhotos.AsNoTracking().Where(p=>ids.Contains(p.DraftId!.Value)&&!p.IsRemoved).OrderBy(p=>p.Id).ToListAsync(ct);
   var result=new List<int>();var op=input.OperationId.ToString("N");
   void Exclude(InventoryCaptureDraft d){d.PreviousStatusCode=d.StatusCode;d.StatusCode="Excluded";d.IsExcluded=true;d.ExcludedReason=input.Reason;d.ExcludedAt=DateTime.UtcNow;d.ExcludedBy=actor;d.UpdatedAt=DateTime.UtcNow;d.UpdatedBy=actor;}
   void ClonePhotos(int target,IEnumerable<InventoryCapturePhoto> originals,bool primaryExists){var order=1;foreach(var p in originals.OrderByDescending(x=>x.IsPrimary).ThenBy(x=>x.SortOrder)){Db.InventoryCapturePhotos.Add(new(){SessionId=s.Id,DraftId=target,FileMasterId=p.FileMasterId,PhotoType=p.PhotoType,OriginalStoragePath=p.OriginalStoragePath,ProcessedStoragePath=p.ProcessedStoragePath,OriginalFilename=p.OriginalFilename,ContentType=p.ContentType,FileSize=p.FileSize,FileHash=p.FileHash,CapturedAt=p.CapturedAt,Latitude=p.Latitude,Longitude=p.Longitude,GpsAccuracy=p.GpsAccuracy,ExifJson=p.ExifJson,SortOrder=order++,IsPrimary=!primaryExists&&order==2,CreatedBy=actor,CreatedAt=DateTime.UtcNow});}}
   if(type=="Split"){
    var source=rows[0];var before=Json(source);var field=await Db.CaptureOfficeSnapshots.Where(x=>x.DraftId==source.Id).Select(x=>x.FieldJson).SingleOrDefaultAsync(ct)??before;
    for(var n=0;n<input.Count;n++){
     var d=CaptureDraftService.NewDraft(s,new(source.SourceType),actor);d.CapturedAt=source.CapturedAt;d.CapturedBy=source.CapturedBy;d.Latitude=source.Latitude;d.Longitude=source.Longitude;d.GpsAccuracy=source.GpsAccuracy;d.WarehouseId=source.WarehouseId;d.WarehouseLocationId=source.WarehouseLocationId;d.BinId=source.BinId;d.LocationCardId=source.LocationCardId;d.ResponsibleUserId=source.ResponsibleUserId;d.Note=source.Note;
     Db.InventoryCaptureDrafts.Add(d);await Db.SaveChangesAsync(ct);ClonePhotos(d.Id,photos,false);
     Db.CaptureOfficeSnapshots.Add(new(){DraftId=d.Id,FieldJson=field,CreatedBy=actor,CreatedAt=DateTime.UtcNow});Db.CaptureDraftRelations.Add(new(){SourceDraftId=source.Id,TargetDraftId=d.Id,RelationType=type,OperationId=input.OperationId,CreatedBy=actor,CreatedAt=DateTime.UtcNow});
     await AuditAsync(actor,d,d.Id,CaptureActions.DraftSplit,before,input.Reason,op,ct);result.Add(d.Id);
    }
    Exclude(source);await AuditAsync(actor,source,source.Id,CaptureActions.DraftSplit,before,input.Reason,op,ct);
   } else {
    var target=rows.Single(x=>x.Id==input.TargetId);var before=Json(target);var files=photos.Where(x=>x.DraftId==target.Id).Select(x=>x.FileMasterId).ToHashSet();
    ClonePhotos(target.Id,photos.Where(x=>x.DraftId!=target.Id&&!files.Contains(x.FileMasterId)).DistinctBy(x=>x.FileMasterId),photos.Any(x=>x.DraftId==target.Id&&x.IsPrimary));
    foreach(var source in rows.Where(x=>x.Id!=target.Id)){var old=Json(source);Exclude(source);Db.CaptureDraftRelations.Add(new(){SourceDraftId=source.Id,TargetDraftId=target.Id,RelationType=type,OperationId=input.OperationId,CreatedBy=actor,CreatedAt=DateTime.UtcNow});await AuditAsync(actor,source,source.Id,CaptureActions.DraftMerged,old,input.Reason,op,ct);}
    target.UpdatedAt=DateTime.UtcNow;target.UpdatedBy=actor;await AuditAsync(actor,target,target.Id,CaptureActions.DraftMerged,before,input.Reason,op,ct);result.Add(target.Id);
   }
   Touch(s,actor);return result;
  },ct);
 }
}
