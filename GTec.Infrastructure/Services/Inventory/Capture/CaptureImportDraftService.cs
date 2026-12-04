using GTec.Application.Inventory.Capture;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace GTec.Infrastructure.Services.Inventory.Capture;
// Uses core NewDraft/validation/audit and atomically links each human-confirmed source row.
public sealed class CaptureImportDraftService(ApplicationDbContext db,ICaptureAccessService access,ICaptureAuditService audit,ICaptureValidationService validation)
 : CaptureServiceSupport(db,access,audit)
{
 public async Task<InventoryCaptureDraft> Create(int rowId,string version,string actor,CancellationToken ct)
 {
  await RequireAsync(actor,GTec.Domain.Inventory.CapturePermissions.HandwrittenImport,ct);await RequireAsync(actor,GTec.Domain.Inventory.CapturePermissions.Review,ct);
  return await AtomicAsync(async()=>{
   var row=await Db.CaptureImportRows.SingleOrDefaultAsync(x=>x.Id==rowId,ct)??throw new CaptureRuleException("NotFound");Version(row,row.RowVersion,version);
   var page=await Db.CaptureImportPages.SingleAsync(x=>x.Id==row.PageId,ct);var file=await Db.CaptureImportFiles.SingleAsync(x=>x.Id==page.FileId,ct);var batch=await Db.CaptureImportBatches.SingleAsync(x=>x.Id==file.BatchId,ct);
   if(batch.UploadedBy!=actor&&!await Access.HasAsync(actor,GTec.Domain.Inventory.CapturePermissions.ManageAll,ct))throw new CaptureRuleException("Permission");
   if(!row.IsConfirmed||!page.LocationConfirmed||page.SessionId==null||row.DraftId!=null)throw new CaptureRuleException("ImportConfirm");
   var s=await SessionAsync(page.SessionId.Value,true,ct);var d=CaptureDraftService.NewDraft(s,new("HandwrittenAiImport"),actor);
   d.ItemId=row.ItemId;d.Quantity=row.Quantity;d.UnitId=row.UnitId;d.WarehouseLocationId=row.LocationId??page.LocationId;d.BinId=row.LocationId.HasValue?row.BinId:page.BinId;
   d.WarehouseId=await Db.WarehouseLocations.Where(x=>x.Id==d.WarehouseLocationId&&x.IsActive).Select(x=>(int?)x.WarehouseId).SingleOrDefaultAsync(ct);d.Note=row.ItemName;
   Valid(await validation.ValidateDraftAsync(d,CaptureValidationStage.Basic,actor,ct));Touch(s,actor);Db.InventoryCaptureDrafts.Add(d);await Db.SaveChangesAsync(ct);
   var photo=await Db.InventoryCapturePhotos.AsNoTracking().SingleAsync(x=>x.Id==page.PhotoId&&!x.IsRemoved,ct);
   Db.InventoryCapturePhotos.Add(new(){SessionId=s.Id,DraftId=d.Id,FileMasterId=photo.FileMasterId,PhotoType="HandwrittenForm",OriginalStoragePath=photo.OriginalStoragePath,ProcessedStoragePath=photo.ProcessedStoragePath,OriginalFilename=photo.OriginalFilename,ContentType=photo.ContentType,FileSize=photo.FileSize,FileHash=photo.FileHash,CapturedAt=photo.CapturedAt,ExifJson=photo.ExifJson,SortOrder=1,IsPrimary=true,CreatedBy=actor,CreatedAt=DateTime.UtcNow});
   row.DraftId=d.Id;batch.DraftCount++;await AuditAsync(actor,d,d.Id,"Capture.ImportDraftCreated",null,null,Operation(),ct);return d;
  },ct,System.Data.IsolationLevel.Serializable);
 }
}
