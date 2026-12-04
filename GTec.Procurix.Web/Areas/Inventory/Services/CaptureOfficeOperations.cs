using GTec.Application.Inventory;
using GTec.Application.Inventory.Capture;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace GTec.Procurix.Web.Areas.Inventory.Services;
public sealed class CaptureOfficeOperations(ApplicationDbContext db,CaptureOfficeQuery query,ICaptureDraftService drafts,ICaptureStateService states,ICaptureValidationService validation)
{
 public static CaptureDraftEdit Edit(InventoryCaptureDraft d)=>new(){ItemId=d.ItemId,WarehouseId=d.WarehouseId,WarehouseLocationId=d.WarehouseLocationId,BinId=d.BinId,Quantity=d.Quantity,UnitId=d.UnitId,Specification=d.Specification,Note=d.Note,ResponsibleUserId=d.ResponsibleUserId,LocationCardId=d.LocationCardId};
 public async Task<CaptureValidationResult> Validate(int id,string actor,CancellationToken ct){var d=await drafts.GetAsync(id,actor,ct);return await validation.ValidateDraftAsync(d,CaptureValidationStage.ReceiveReadiness,actor,ct);}
 public async Task<List<CaptureOfficeOutcome>> Bulk(CaptureOfficeBulk input,string actor,CancellationToken ct)
 {
  await query.Require(actor,ct:ct);if(input.Rows.Count<1||input.Rows.Count>100||input.Rows.Select(x=>x.Id).Distinct().Count()!=input.Rows.Count)throw new CaptureRuleException("Input");
  if(input.Action!="Validate"&&!input.Confirmed)throw new CaptureRuleException("OfficeConfirm");
  if(input.Action is "Review" or "Revoke" or "Edit")await query.Require(actor,CapturePermissions.Review,ct);
  if(input.Action=="Edit" && input.Field=="BinId" && !string.IsNullOrWhiteSpace(input.Value)) {
   var selectedIds=input.Rows.Select(x=>x.Id).ToArray();
   var levels=await db.InventoryCaptureDrafts.Where(x=>selectedIds.Contains(x.Id)).Select(x=>x.WarehouseLocationId).Distinct().ToListAsync(ct);
   if(levels.Count!=1 || levels[0]==null)throw new CaptureRuleException("SameLocationRequired");
  }
  var result=new List<CaptureOfficeOutcome>();
  foreach(var row in input.Rows){try{
   var d=await drafts.GetAsync(row.Id,actor,ct);if(Convert.ToBase64String(d.RowVersion)!=row.Version)throw new CaptureConcurrencyException();
   if(input.Action=="Validate"||input.Action=="Review"){
    var v=await Validate(row.Id,actor,ct);
    if(d.IsDeleted||d.IsExcluded||d.ConvertedAt!=null||d.StatusCode=="Converted") {result.Add(new(row.Id,"Error",d.IsDeleted?"Deleted":d.IsExcluded?"Excluded":"Converted",v.Issues));continue;}
    if(!v.IsValid){result.Add(new(row.Id,"Error","ValidationFailed",v.Issues));continue;}
    if(input.Action=="Review"){
     if(!await db.InventoryCaptureSessions.AnyAsync(s=>s.Id==d.SessionId&&s.StatusCode=="Reviewing"&&!s.IsDeleted,ct))throw new CaptureRuleException("SessionStatus");
     if(d.StatusCode is "Draft" or "AiCompleted")d=await states.ChangeDraftAsync(d.Id,row.Version,"PendingReview",null,actor,ct);
     d=await states.ChangeDraftAsync(d.Id,Convert.ToBase64String(d.RowVersion),"Reviewed",null,actor,ct);
    }
    result.Add(new(row.Id,v.Issues.Any(x=>x.Severity==CaptureSeverity.Warning)?"Warning":"Success","Validated",v.Issues));continue;
   }
   if(input.Action=="Revoke")await states.ChangeDraftAsync(d.Id,row.Version,"PendingReview",input.Reason,actor,ct);
   else if(input.Action=="Exclude"){var version=row.Version;if(d.StatusCode=="AiCompleted"){d=await states.ChangeDraftAsync(d.Id,version,"PendingReview",null,actor,ct);version=Convert.ToBase64String(d.RowVersion);}await states.ChangeDraftAsync(d.Id,version,"Excluded",input.Reason,actor,ct);}
   else if(input.Action=="Delete")await states.ChangeDraftAsync(d.Id,row.Version,"Deleted",input.Reason,actor,ct);
   else if(input.Action=="Restore")await states.RestoreDraftAsync(d.Id,row.Version,input.Reason??"",actor,ct);
   else if(input.Action=="Edit"){
    var edit=Edit(d);int? value=null; if(input.Field is "WarehouseId" or "WarehouseLocationId" or "BinId" or "ItemId" or "UnitId") { if(!string.IsNullOrWhiteSpace(input.Value))value=int.TryParse(input.Value,out var n)?n:throw new CaptureRuleException("Input"); }
    switch(input.Field){
     case "ResponsibleUserId":edit.ResponsibleUserId=input.Value;break;
     case "WarehouseId":edit.WarehouseId=value;edit.WarehouseLocationId=null;edit.BinId=null;break;
     case "WarehouseLocationId":edit.WarehouseLocationId=value;edit.WarehouseId=await db.WarehouseLocations.Where(x=>x.Id==value).Select(x=>(int?)x.WarehouseId).SingleOrDefaultAsync(ct);break;
     case "BinId":edit.BinId=value;break;
     case "ItemId":edit.ItemId=value;var item=await db.LiveProductSkus.Where(x=>x.Id==value&&x.IsActive&&x.Product.IsActive).Select(x=>new{x.BaseUnitId,x.Product.SpecificationSummary}).SingleOrDefaultAsync(ct)??throw new CaptureRuleException("Item");edit.UnitId=item.BaseUnitId;if(string.IsNullOrWhiteSpace(edit.Specification))edit.Specification=item.SpecificationSummary;break;
     case "UnitId":edit.UnitId=value;break;
     case "Specification":edit.Specification=input.Value;break;
     case "Note":edit.Note=input.Value;break;
     default:throw new CaptureRuleException("Input");
    }
    await drafts.UpdateForOfficeAsync(d.Id,row.Version,edit,actor,ct);
   }else throw new CaptureRuleException("Input");
   result.Add(new(row.Id,"Success","Saved"));
  }catch(Exception ex)when(ex is not OperationCanceledException){db.ChangeTracker.Clear();result.Add(new(row.Id,"Error",ex is InventoryStorageException storageError?storageError.Code:ex is CaptureRuleException rule?rule.Code:ex is CaptureConcurrencyException or DbUpdateConcurrencyException?"Concurrency":"OperationFailed",ex is InventoryStorageException se?new[]{new CaptureIssue(se.Code,CaptureSeverity.Error,null,null,se.Arguments)}:(ex as CaptureRuleException)?.Validation?.Issues));}}
  return result;
 }
}
