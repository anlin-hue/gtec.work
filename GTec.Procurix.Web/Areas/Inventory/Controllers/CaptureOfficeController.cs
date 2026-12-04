using GTec.Application.Inventory;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GTec.Application.Inventory.Capture;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Services.Inventory.Capture;
using GTec.Procurix.Web.Areas.Inventory.Services;
using GTec.Procurix.Web.Inventory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
namespace GTec.Procurix.Web.Areas.Inventory.Controllers;
[Area("Inventory"),Authorize,Route("Inventory/CaptureOffice")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class CaptureOfficeController(ApplicationDbContext db,CaptureOfficeQuery query,CaptureOfficeOperations operations,CaptureOfficeAggregateService aggregates,
 ICaptureDraftService drafts,ICaptureSessionService sessions,ICaptureStateService states,ICaptureLocationCardService cards,ICapturePhotoService photos,ICaptureAccessService access,ICaptureValidationService validation,IAuthorizationService authorization,
 IStringLocalizer<InventoryResource> text,ILogger<CaptureOfficeController> logger):Controller
{
 private object Outcome(CaptureOfficeOutcome o) => new { o.Id, o.Severity, o.Code, message = text["Capture.Validation."+o.Code].ResourceNotFound ? text["Office.Result."+o.Code].Value : text["Capture.Validation."+o.Code,o.Issues?.FirstOrDefault(x=>x.Code==o.Code)?.Arguments ?? Array.Empty<object>()].Value, issues = o.Issues?.Select(x=>new { x.Code, severity=x.Severity.ToString(), x.Field, message=text[x.ResourceKey,x.Arguments ?? Array.Empty<object>()].Value }) };
 private static string PreferenceVersion(string? value)=>Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(value??"")));
 private string Actor=>User.FindFirstValue(ClaimTypes.NameIdentifier)??"";
 private async Task<IActionResult> Run(Func<Task<IActionResult>> action){if(!ModelState.IsValid)return BadRequest(new{code="Input",message=text["Capture.Validation.Input"].Value});try{return await action();}catch(Exception ex)when(ex is not OperationCanceledException){logger.LogWarning(ex,"Office Capture {Trace}",HttpContext.TraceIdentifier);var conflict=ex is CaptureConcurrencyException or DbUpdateConcurrencyException || ex is DbUpdateException { InnerException: Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 } };var code=ex is InventoryStorageException storageError?storageError.Code:ex is CaptureRuleException r?r.Code:conflict?"Concurrency":"OperationFailed";return StatusCode(code=="Permission"?403:code=="Concurrency"?409:400,new{code,message=text["Capture.Validation."+code,(ex as InventoryStorageException)?.Arguments ?? Array.Empty<object>()].Value,issues=(ex as CaptureRuleException)?.Validation?.Issues.Select(x=>new{x.Code,severity=x.Severity.ToString(),message=text[x.ResourceKey,x.Arguments ?? Array.Empty<object>()].Value})});}}
 [HttpGet("")]
 public Task<IActionResult> Index([FromQuery]CaptureOfficeFilter filter,CancellationToken ct)=>Run(async()=>{await query.Require(Actor,ct:ct);ViewBag.Filter=filter;return View();});
 [HttpGet("Detail/{id:int}")]
 public Task<IActionResult> Detail(int id,string? returnUrl,CancellationToken ct)=>Run(async()=>{await drafts.GetAsync(id,Actor,ct);ViewBag.DraftId=id;ViewBag.ReturnUrl=Url.IsLocalUrl(returnUrl)?returnUrl:Url.Action(nameof(Index));return View();});
 [HttpGet("Rows")]
 public Task<IActionResult> Rows([FromQuery]CaptureOfficeFilter filter,CancellationToken ct)=>Run(async()=>Json(await query.List(filter,Actor,ct)));
 [HttpGet("Dashboard")]
 public Task<IActionResult> Dashboard(bool mine=true,CancellationToken ct=default)=>Run(async()=>Json(await query.Dashboard(Actor,mine,ct)));
 [HttpGet("Permissions")]
 public Task<IActionResult> Permissions(CancellationToken ct)=>Run(async()=>{await query.Require(Actor,ct:ct);var result=new Dictionary<string,bool>();foreach(var p in new[]{CapturePermissions.ManageAll,CapturePermissions.Review,CapturePermissions.Restore,CapturePermissions.AiSingle,CapturePermissions.AiBatch,CapturePermissions.HandwrittenImport,CapturePermissions.AiLog,CapturePermissions.Convert})result[p.Split('.').Last()]=await access.HasAsync(Actor,p,ct);result["ViewReceive"]=(await authorization.AuthorizeAsync(User,"Inventory.Foundation.Manage")).Succeeded;return Json(result);});
 [HttpGet("Sessions")]
 public Task<IActionResult> Sessions(bool mine=true,string? q=null,string? status=null,int page=1,CancellationToken ct=default)=>Run(async()=>{
  await query.Require(Actor,ct:ct);mine=await query.Mine(Actor,mine,ct);var rows=db.InventoryCaptureSessions.AsNoTracking().Where(s=>!s.IsDeleted&&(s.SourceType=="PwaPhoto"||s.SourceType=="PwaDirectReceive"||s.SourceType=="OfficePhotoUpload"||s.SourceType=="HandwrittenAiImport")&&(!mine||s.ResponsibleUserId==Actor||db.InventoryCaptureDrafts.Any(d=>d.SessionId==s.Id&&(d.ResponsibleUserId??s.ResponsibleUserId)==Actor)));
  if(!string.IsNullOrWhiteSpace(q))rows=rows.Where(s=>s.Name.Contains(q));if(status=="Pending")rows=rows.Where(s=>s.StatusCode=="Collecting"||s.StatusCode=="PendingReview");else if(!string.IsNullOrEmpty(status))rows=rows.Where(s=>s.StatusCode==status);
  var total=await rows.CountAsync(ct);return Json(new{total,rows=await rows.OrderByDescending(s=>s.UpdatedAt??s.CreatedAt).Skip((Math.Clamp(page,1,100000)-1)*25).Take(25).Select(s=>new{s.Id,s.Name,s.StatusCode,s.ResponsibleUserId,s.RowVersion,version=Convert.ToBase64String(s.RowVersion)}).ToListAsync(ct)});
 });
 [HttpGet("Draft/{id:int}")]
 public Task<IActionResult> Draft(int id,CancellationToken ct)=>Run(async()=>{
  var d=await drafts.GetAsync(id,Actor,ct);if(d.IsDeleted)await query.Require(Actor,CapturePermissions.Restore,ct);var s=await sessions.GetAsync(d.SessionId,Actor,ct);
  var baseline=await db.CaptureOfficeSnapshots.AsNoTracking().Where(x=>x.DraftId==id).Select(x=>x.FieldJson).SingleOrDefaultAsync(ct);
  var card=d.LocationCardId.HasValue?await db.InventoryCaptureLocationCards.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==d.LocationCardId,ct):null;
  var v=await operations.Validate(id,Actor,ct);var ready=d.StatusCode=="Reviewed"&&v.IsValid&&!d.IsDeleted&&!d.IsExcluded&&d.ConvertedAt==null&&s.StatusCode=="Reviewing"&&!await db.CaptureDraftFormalReceiveLinks.AnyAsync(x=>x.DraftId==id,ct);
  var auditAllowed=await access.HasAsync(Actor,CapturePermissions.Review,ct);var ids=new[]{id.ToString(),s.Id.ToString()};
  return Json(new{draft=d,version=Convert.ToBase64String(d.RowVersion),session=s,sessionVersion=Convert.ToBase64String(s.RowVersion),fieldSnapshot=baseline==null?d:JsonSerializer.Deserialize<InventoryCaptureDraft>(baseline),snapshotAvailable=baseline!=null,locationCard=card,
   photos=await db.InventoryCapturePhotos.AsNoTracking().Where(p=>p.DraftId==id&&!p.IsRemoved).Select(p=>new{p.Id,p.IsPrimary,p.OriginalFilename,thumbnail=p.ProcessedStoragePath!=null,url="/Pwa/Capture/Image/"+p.Id}).ToListAsync(ct),
   validation=v.Issues.Select(x=>new{x.Code,severity=x.Severity.ToString(),x.Field,message=text[x.ResourceKey,x.Arguments ?? Array.Empty<object>()].Value}),ready,
   canEdit=await access.HasAsync(Actor,CapturePermissions.Review,ct)&&CaptureCodes.SessionEditable(s.StatusCode)&&CaptureCodes.DraftEditable(d.StatusCode)&&!d.IsDeleted&&!d.IsExcluded&&d.ConvertedAt==null,
   formalLinks=await (from link in db.CaptureDraftFormalReceiveLinks.AsNoTracking() join item in db.OpeningBalanceItems on link.OpeningBalanceItemId equals item.Id join batch in db.OpeningBalanceBatches on item.OpeningBalanceBatchId equals batch.Id where link.DraftId==id select new{batch.Id,batch.BatchCode,link.OpeningBalanceItemId,link.InventoryTransactionId}).ToListAsync(ct),
   workflow=await db.StatusLogs.AsNoTracking().Where(x=>(x.DocType=="CAPTURE_DRAFT"&&x.DocId==id)||(x.DocType=="CAPTURE_SESSION"&&x.DocId==s.Id)).OrderByDescending(x=>x.Id).Take(100).ToListAsync(ct),
   relations=await db.CaptureDraftRelations.AsNoTracking().Where(x=>x.SourceDraftId==id||x.TargetDraftId==id).OrderBy(x=>x.Id).ToListAsync(ct),
   audit=auditAllowed?await db.AuditLogs.AsNoTracking().Where(x=>(x.TargetType==nameof(InventoryCaptureDraft)&&x.TargetId==id.ToString())||(x.TargetType==nameof(InventoryCaptureSession)&&x.TargetId==s.Id.ToString())).OrderByDescending(x=>x.Id).Take(20).Select(x=>new{x.Id,x.OccurredAt,x.ActorUserName,x.ActorUserId,x.Action,x.Remark,x.OldValuesJson,x.NewValuesJson}).ToListAsync(ct):null});
 });
 [HttpGet("Audit/{id:int}")]
 public Task<IActionResult> Audit(int id,int page=1,CancellationToken ct=default)=>Run(async()=>{
  await query.Require(Actor,CapturePermissions.Review,ct);var d=await drafts.GetAsync(id,Actor,ct);
  var q=db.AuditLogs.AsNoTracking().Where(x=>(x.TargetType==nameof(InventoryCaptureDraft)&&x.TargetId==id.ToString())||(x.TargetType==nameof(InventoryCaptureSession)&&x.TargetId==d.SessionId.ToString()));
  var total=await q.CountAsync(ct);page=Math.Clamp(page,1,Math.Max(1,(total+49)/50));return Json(new{total,page,rows=await q.OrderByDescending(x=>x.Id).Skip((page-1)*50).Take(50).Select(x=>new{x.Id,x.OccurredAt,x.ActorUserName,x.ActorUserId,x.Action,x.Remark,x.OldValuesJson,x.NewValuesJson}).ToListAsync(ct)});
 });
 [HttpGet("Thumbnail/{id:int}")]
 public Task<IActionResult> Thumbnail(int id,CancellationToken ct)=>Run(async()=>{await query.Require(Actor,ct:ct);if(!await db.InventoryCapturePhotos.AnyAsync(x=>x.Id==id&&!x.IsRemoved&&x.ProcessedStoragePath!=null,ct))return NoContent();var image=await photos.ReadPreviewAsync(id,Actor,ct);return File(image.Content,image.ContentType);});
 [HttpPost("Save/{id:int}"),ValidateAntiForgeryToken]
 public Task<IActionResult> Save(int id,[FromBody]CaptureOfficeEditRequest input,CancellationToken ct)=>Run(async()=>{await query.Require(Actor,CapturePermissions.Review,ct);if(!input.Confirmed)throw new CaptureRuleException("OfficeConfirm");await drafts.UpdateForOfficeAsync(id,input.Version,input.Input,Actor,ct);return Json(new{ok=true});});
 [HttpPost("Bulk"),ValidateAntiForgeryToken]
 public Task<IActionResult> Bulk([FromBody]CaptureOfficeBulk input,CancellationToken ct)=>Run(async()=>Json((await operations.Bulk(input,Actor,ct)).Select(Outcome)));
 [HttpPost("Relate/{type}"),ValidateAntiForgeryToken]
 public Task<IActionResult> Relate(string type,[FromBody]CaptureOfficeOperation input,CancellationToken ct)=>Run(async()=>Json(new{ids=await aggregates.Relate(input,type,Actor,ct)}));
 [HttpPost("Session/{id:int}"),ValidateAntiForgeryToken]
 public Task<IActionResult> Session(int id,[FromBody]SessionAction input,CancellationToken ct)=>Run(async()=>{
  await query.Require(Actor,CapturePermissions.Review,ct);
  if(input.Action=="Assign"){var s=await sessions.GetAsync(id,Actor,ct);await sessions.UpdateAsync(id,input.Version,new(s.Name,input.UserId),Actor,ct);}
  else {var version=input.Version;if(input.Action=="Reviewing"){var s=await sessions.GetAsync(id,Actor,ct);if(s.StatusCode=="Collecting"){s=await states.ChangeSessionAsync(id,version,"PendingReview",input.Reason,Actor,ct);version=Convert.ToBase64String(s.RowVersion);}}await states.ChangeSessionAsync(id,version,input.Action,input.Reason,Actor,ct);}return Json(new{ok=true});
 });
 [HttpGet("Segments/{id:int}")]
 public Task<IActionResult> Segments(int id,CancellationToken ct)=>Run(async()=>{
  await sessions.GetAsync(id,Actor,ct);
  var list=await db.InventoryCaptureLocationCards.AsNoTracking().Where(x=>x.SessionId==id).OrderBy(x=>x.StartSequence).Select(c=>new{card=c,end=c.EndSequence??db.InventoryCaptureLocationCards.Where(n=>n.SessionId==id&&n.StartSequence>c.StartSequence).Select(n=>(int?)(n.StartSequence-1)).Min()}).ToListAsync(ct);
  return Json(list.Select(x=>new{x.card,version=Convert.ToBase64String(x.card.RowVersion),x.end}));
 });
 [HttpGet("SegmentRows/{id:int}")]
 public Task<IActionResult> SegmentRows(int id,int? start=null,int? end=null,int page=1,CancellationToken ct=default)=>Run(async()=>{
  var c=await db.InventoryCaptureLocationCards.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct)??throw new CaptureRuleException("NotFound");await sessions.GetAsync(c.SessionId,Actor,ct);
  var first=start??c.StartSequence;var last=end??c.EndSequence??await db.InventoryCaptureLocationCards.Where(n=>n.SessionId==c.SessionId&&n.StartSequence>first).Select(n=>(int?)(n.StartSequence-1)).MinAsync(ct);
  if(first<1||last<first)throw new CaptureRuleException("OfficeSegmentRange");
  var q=db.InventoryCaptureDrafts.AsNoTracking().Where(d=>d.SessionId==c.SessionId&&!d.IsDeleted&&d.OriginalCaptureOrder>=first&&(!last.HasValue||d.OriginalCaptureOrder<=last));
  var total=await q.CountAsync(ct);page=Math.Clamp(page,1,Math.Max(1,(total+99)/100));
  var rows=await q.OrderBy(d=>d.OriginalCaptureOrder).Skip((page-1)*100).Take(100).Select(d=>new{d.Id,d.OriginalCaptureOrder,d.WarehouseLocationId,d.BinId,d.StatusCode,d.RowVersion}).ToListAsync(ct);
  return Json(new{total,page,rows=rows.Select(d=>new{d.Id,d.OriginalCaptureOrder,d.WarehouseLocationId,d.BinId,d.StatusCode,version=Convert.ToBase64String(d.RowVersion)})});
 });
 [HttpPost("Segment"),ValidateAntiForgeryToken]
 public Task<IActionResult> Segment([FromBody]CaptureOfficeSegment input,CancellationToken ct)=>Run(async()=>{
  await query.Require(Actor,CapturePermissions.Review,ct);var card=await db.InventoryCaptureLocationCards.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==input.CardId,ct)??throw new CaptureRuleException("NotFound");
  if(input.Apply&&!input.Confirmed)throw new CaptureRuleException("OfficeConfirm");
  if(input.Apply&&(input.LocationId==null||input.Rows.Count>100||input.Rows.Select(x=>x.Id).Distinct().Count()!=input.Rows.Count))throw new CaptureRuleException("Input");
  if(input.Apply){var warehouse=await db.WarehouseLocations.Where(x=>x.Id==input.LocationId).Select(x=>(int?)x.WarehouseId).SingleOrDefaultAsync(ct);var check=await validation.ValidateDraftAsync(new(){SessionId=card.SessionId,StatusCode="Draft",SourceType="PwaPhoto",SortOrder=1,OriginalCaptureOrder=1,CapturedAt=DateTime.UtcNow,WarehouseId=warehouse,WarehouseLocationId=input.LocationId,BinId=input.BinId},CaptureValidationStage.Basic,Actor,ct);if(!check.IsValid)throw new CaptureRuleException("ValidationFailed",check);}
  card=await cards.UpdateAsync(card.Id,input.Version,new(input.Note,input.Start,input.Order,card.SuggestedWarehouseLocationId,input.LocationId,input.End),Actor,ct);
  var result=new List<CaptureOfficeOutcome>();if(input.Apply){
   if(!input.LocationId.HasValue)throw new CaptureRuleException("Location");var next=await db.InventoryCaptureLocationCards.Where(x=>x.SessionId==card.SessionId&&x.StartSequence>card.StartSequence).Select(x=>(int?)x.StartSequence).MinAsync(ct);var end=input.End??(next-1);
   if(input.Rows.Count>100)throw new CaptureRuleException("Input");
   foreach(var row in input.Rows){try{var d=await drafts.GetAsync(row.Id,Actor,ct);if(d.SessionId!=card.SessionId||d.OriginalCaptureOrder<input.Start||(end.HasValue&&d.OriginalCaptureOrder>end))throw new CaptureRuleException("OfficeSegmentRange");
    if(d.WarehouseLocationId.HasValue){result.Add(new(d.Id,"Info","OfficeLocationRetained"));continue;}
    var edit=CaptureOfficeOperations.Edit(d);edit.WarehouseLocationId=input.LocationId;edit.WarehouseId=await db.WarehouseLocations.Where(x=>x.Id==input.LocationId&&x.IsActive).Select(x=>(int?)x.WarehouseId).SingleAsync(ct);edit.BinId=input.BinId;edit.LocationCardId=card.Id;
    await drafts.UpdateForOfficeAsync(d.Id,row.Version,edit,Actor,ct);result.Add(new(d.Id,"Success","Saved"));
   }catch(Exception ex)when(ex is not OperationCanceledException){db.ChangeTracker.Clear();result.Add(new(row.Id,"Error",ex is InventoryStorageException storageError?storageError.Code:ex is CaptureRuleException r?r.Code:ex is CaptureConcurrencyException?"Concurrency":"OperationFailed"));}}
  }return Json(result.Select(Outcome));
 });
 [HttpGet("AiRaw/{id:int}")]
 public Task<IActionResult> AiRaw(int id,CancellationToken ct)=>Run(async()=>{await query.Require(Actor,CapturePermissions.AiLog,ct);var e=await db.InventoryCaptureAiExecutions.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id&&x.Purpose=="Item",ct)??throw new CaptureRuleException("NotFound");await drafts.GetAsync(e.DraftId!.Value,Actor,ct);return Json(new{e.RawResponse,e.ResultJson,e.PhotoSnapshotJson});});
 [HttpGet("Warehouses")]
 public Task<IActionResult> Warehouses(string? q=null,int? selectedId=null,CancellationToken ct=default)=>Run(async()=>{await query.Require(Actor,ct:ct);q=(q??"").Trim();if(q.Length>200)throw new CaptureRuleException("Input");var rows=db.Warehouses.AsNoTracking().Where(x=>x.IsActive);if(selectedId.HasValue)rows=rows.Where(x=>x.Id==selectedId);else rows=rows.Where(x=>x.WarehouseCode.Contains(q)||x.WarehouseName.Contains(q));return Json(await rows.OrderBy(x=>x.WarehouseCode).Take(100).Select(x=>new{x.Id,code=x.WarehouseCode,name=x.WarehouseName}).ToListAsync(ct));});
 [HttpGet("UserState")]
 public Task<IActionResult> UserState(CancellationToken ct)=>Run(async()=>{await query.Require(Actor,ct:ct);return Json(new{filters=await db.CaptureSavedFilters.AsNoTracking().Where(x=>x.UserId==Actor).OrderBy(x=>x.Name).Select(x=>new{x.Id,x.Name,x.FilterJson,x.IsDefault,version=Convert.ToBase64String(x.RowVersion)}).ToListAsync(ct),preference=(await db.UserUiPreferences.AsNoTracking().Where(x=>x.UserId==Actor&&x.Scope=="CaptureOffice"&&x.PreferenceKey=="Columns").Select(x=>x.PreferenceValue).SingleOrDefaultAsync(ct)) is string value?new{PreferenceJson=value,version=PreferenceVersion(value)}:null});});
 [HttpPost("Filter"),ValidateAntiForgeryToken]
 public Task<IActionResult> Filter([FromBody]FilterAction input,CancellationToken ct)=>Run(async()=>{
  await query.Require(Actor,ct:ct);if(string.IsNullOrWhiteSpace(input.Name)||input.Name.Length>120)throw new CaptureRuleException("Input");
  var f=input.Filter??new();f.Page=1;f.Mine=await query.Mine(Actor,f.Mine,ct);f.Q=f.Q?[..Math.Min(f.Q.Length,200)];
  await using var tx=await db.Database.BeginTransactionAsync(ct);var row=input.Id.HasValue?await db.CaptureSavedFilters.SingleOrDefaultAsync(x=>x.Id==input.Id&&x.UserId==Actor,ct):null;
  if(input.Id.HasValue){if(row==null)throw new CaptureRuleException("NotFound");if(Convert.ToBase64String(row.RowVersion)!=input.Version)throw new CaptureConcurrencyException();}
  if(input.Delete){if(row==null)throw new CaptureRuleException("NotFound");db.CaptureSavedFilters.Remove(row);}
  else{if(await db.CaptureSavedFilters.AnyAsync(x=>x.UserId==Actor&&x.Name==input.Name.Trim()&&x.Id!=(input.Id??0),ct))throw new CaptureRuleException("OfficeFilterName");if(input.IsDefault)await db.CaptureSavedFilters.Where(x=>x.UserId==Actor&&x.IsDefault&&x.Id!=(input.Id??0)).ExecuteUpdateAsync(u=>u.SetProperty(x=>x.IsDefault,false),ct);row??=new(){UserId=Actor,CreatedAt=DateTime.UtcNow};if(row.Id==0)db.CaptureSavedFilters.Add(row);row.Name=input.Name.Trim();row.FilterJson=JsonSerializer.Serialize(f);row.IsDefault=input.IsDefault;row.UpdatedAt=DateTime.UtcNow;}
  await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Json(new{ok=true});
 });
 [HttpPost("Preference"),ValidateAntiForgeryToken]
 public Task<IActionResult> Preference([FromBody]PreferenceAction input,CancellationToken ct)=>Run(async()=>{
  await query.Require(Actor,ct:ct);var allowed=new[]{"Photo","Session","Status","AiStatus","Item","Quantity","Location","Bin","Responsible","Source","CapturedAt","UpdatedAt"};
  if(input.Preference.Columns.Any(x=>!allowed.Contains(x))||input.Preference.Columns.Distinct().Count()!=input.Preference.Columns.Count||input.Preference.Sort is not ("new" or "old" or "item" or "session"))throw new CaptureRuleException("Input");
  var row=await db.UserUiPreferences.AsNoTracking().SingleOrDefaultAsync(x=>x.UserId==Actor&&x.Scope=="CaptureOffice"&&x.PreferenceKey=="Columns",ct);
  var json=JsonSerializer.Serialize(input.Preference);
  if(row==null){if(!string.IsNullOrEmpty(input.Version))throw new CaptureConcurrencyException();db.UserUiPreferences.Add(new(){UserId=Actor,Scope="CaptureOffice",PreferenceKey="Columns",ValueType="Json",PreferenceValue=json,SchemaVersion=1,CreatedAt=DateTime.UtcNow});await db.SaveChangesAsync(ct);}
  else{if(PreferenceVersion(row.PreferenceValue)!=input.Version)throw new CaptureConcurrencyException();var original=row.PreferenceValue;var changed=await db.UserUiPreferences.Where(x=>x.Id==row.Id&&x.UserId==Actor&&x.PreferenceValue==original).ExecuteUpdateAsync(u=>u.SetProperty(x=>x.PreferenceValue,json).SetProperty(x=>x.UpdatedAt,DateTime.UtcNow),ct);if(changed!=1)throw new CaptureConcurrencyException();}
  return Json(new{ok=true});
 });
 public sealed record SessionAction(string Version,string Action,string? UserId,string? Reason);
 public sealed record FilterAction(int? Id,string? Version,string Name,CaptureOfficeFilter? Filter,bool IsDefault,bool Delete);
 public sealed record PreferenceAction(string? Version,CaptureOfficePreference Preference);
}
