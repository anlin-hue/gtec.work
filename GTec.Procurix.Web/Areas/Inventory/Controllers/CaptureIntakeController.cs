using GTec.Application.Inventory;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using GTec.Application.Inventory.Capture;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Inventory.Services;
using GTec.Procurix.Web.Inventory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
namespace GTec.Procurix.Web.Areas.Inventory.Controllers;
[Area("Inventory"),Authorize,Route("Inventory/CaptureIntake")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class CaptureIntakeController(ApplicationDbContext db,CaptureOfficeQuery query,CaptureHandwrittenService handwritten,CaptureOfficeAiBatchService batch,ICaptureSessionService sessions,ICaptureDraftService drafts,ICapturePhotoService photos,ICaptureAuditService audit,IFileStorageAppService storage,IStringLocalizer<InventoryResource> text,ILogger<CaptureIntakeController> logger):Controller
{
 private string Actor=>User.FindFirstValue(ClaimTypes.NameIdentifier)??"";
 private async Task<IActionResult> Run(Func<Task<IActionResult>> work){if(!ModelState.IsValid)return BadRequest(new{code="Input",message=text["Capture.Validation.Input"].Value});try{return await work();}catch(Exception ex)when(ex is not OperationCanceledException){logger.LogWarning(ex,"Capture intake {Trace}",HttpContext.TraceIdentifier);var code=ex is InventoryStorageException storageError?storageError.Code:ex is CaptureRuleException r?r.Code:ex is CaptureConcurrencyException or DbUpdateConcurrencyException or DbUpdateException{InnerException:Microsoft.Data.SqlClient.SqlException{Number:2601 or 2627}}?"Concurrency":"OperationFailed";return StatusCode(code=="Permission"?403:code=="Concurrency"?409:400,new{code,message=text["Capture.Validation."+code,(ex as InventoryStorageException)?.Arguments ?? Array.Empty<object>()].Value});}}
 [HttpGet("Photos")]
 public Task<IActionResult> Photos(CancellationToken ct)=>Run(async()=>{await query.Require(Actor,CapturePermissions.Review,ct);ViewBag.Mode="Photos";return View("Index");});
 [HttpGet("Handwritten")]
 public Task<IActionResult> Handwritten(CancellationToken ct)=>Run(async()=>{await query.Require(Actor,CapturePermissions.HandwrittenImport,ct);await query.Require(Actor,CapturePermissions.Review,ct);ViewBag.Mode="Handwritten";return View("Index");});
 [HttpGet("Groups")]
 public Task<IActionResult> Groups(CancellationToken ct)=>Run(async()=>{await query.Require(Actor,CapturePermissions.Review,ct);await query.Require(Actor,CapturePermissions.AiLog,ct);ViewBag.Mode="Groups";return View("Index");});
 [HttpPost("Session"),ValidateAntiForgeryToken]
 public Task<IActionResult> Session([FromBody]OfficeSession input,CancellationToken ct)=>Run(async()=>{await query.Require(Actor,CapturePermissions.Review,ct);return Json(await sessions.CreateAsync(new(input.Name,"OfficePhotoUpload",input.ResponsibleUserId??Actor,WarehouseLocationId:input.LocationId),Actor,ct));});
 [HttpGet("Session/{id:int}")]
 public Task<IActionResult> SessionInfo(int id,CancellationToken ct)=>Run(async()=>{await query.Require(Actor,CapturePermissions.Review,ct);return Json(await sessions.GetAsync(id,Actor,ct));});
 [HttpPost("Duplicates"),ValidateAntiForgeryToken,RequestSizeLimit(22020096)]
 public Task<IActionResult> Duplicates(int sessionId,IFormFile file,CancellationToken ct)=>Run(async()=>{
  await query.Require(Actor,CapturePermissions.Review,ct);await sessions.GetAsync(sessionId,Actor,ct);if(file.Length>20*1024*1024||file.Length<1)throw new CaptureRuleException("File");await using var stream=file.OpenReadStream();var hash=Convert.ToHexString(await SHA256.HashDataAsync(stream,ct));
  var rows=await db.InventoryCapturePhotos.AsNoTracking().Where(p=>p.SessionId==sessionId&&!p.IsRemoved&&(p.FileHash==hash||(p.FileSize==file.Length&&p.OriginalFilename==Path.GetFileName(file.FileName)))).Take(20).Select(p=>new{p.Id,p.DraftId,p.FileHash,p.FileSize,p.OriginalFilename,p.CapturedAt,p.ExifJson,exact=p.FileHash==hash,version=p.DraftId.HasValue?Convert.ToBase64String(db.InventoryCaptureDrafts.Where(x=>x.Id==p.DraftId).Select(x=>x.RowVersion).First()):null}).ToListAsync(ct);
  if(rows.Count>0){await audit.AddPendingAsync(new(Actor,nameof(InventoryCaptureSession),sessionId,"Capture.DuplicateWarning",null,JsonSerializer.Serialize(rows.Select(x=>new{x.Id,x.exact})),null,Guid.NewGuid().ToString("N")),ct);await db.SaveChangesAsync(ct);}return Json(rows);
 });
 [HttpPost("Photo"),ValidateAntiForgeryToken,RequestSizeLimit(24117248)]
 public Task<IActionResult> Photo(int sessionId,int? draftId,string sessionVersion,string? draftVersion,string uploadId,string? note,int? locationId,string? responsibleUserId,IFormFile file,IFormFile? preview,CancellationToken ct)=>Run(async()=>{
  await query.Require(Actor,CapturePermissions.Review,ct);if(draftId.HasValue&&string.IsNullOrWhiteSpace(draftVersion))throw new CaptureConcurrencyException();if(note?.Length>2000)throw new CaptureRuleException("Input");
  await using var stream=file.OpenReadStream();await using var thumbnail=preview?.OpenReadStream();var r=await photos.UploadAsync(new(sessionId,draftId,"ItemPhoto",uploadId,Path.GetFileName(file.FileName),stream,SessionVersion:sessionVersion,DraftVersion:draftVersion,PreviewContent:thumbnail,DraftSourceType:"OfficePhotoUpload"),Actor,ct);
  if(r.DraftId.HasValue&&!draftId.HasValue ){var d=await drafts.GetAsync(r.DraftId.Value,Actor,ct);var edit=CaptureOfficeOperations.Edit(d);edit.Note=note;if(locationId.HasValue){edit.WarehouseLocationId=locationId;edit.WarehouseId=await db.WarehouseLocations.Where(x=>x.Id==locationId&&x.IsActive).Select(x=>(int?)x.WarehouseId).SingleOrDefaultAsync(ct);edit.BinId=null;}if(responsibleUserId!=null)edit.ResponsibleUserId=responsibleUserId;await drafts.UpdateForOfficeAsync(d.Id,Convert.ToBase64String(d.RowVersion),edit,Actor,ct);}
  await audit.AddPendingAsync(new(Actor,nameof(InventoryCaptureSession),sessionId,"Capture.OfficePhotosUploaded",null,JsonSerializer.Serialize(r),null,uploadId),ct);await db.SaveChangesAsync(ct);return Json(new{receipt=r,session=await sessions.GetAsync(sessionId,Actor,ct),draft=r.DraftId.HasValue?await drafts.GetAsync(r.DraftId.Value,Actor,ct):null});
 });
 [HttpPost("AiBatch"),ValidateAntiForgeryToken]
 public Task<IActionResult> AiBatch([FromBody]CaptureAiBatchRequest input,CancellationToken ct)=>Run(async()=>Json(await batch.Run(input,User,ct)));
 [HttpPost("AiGrouping"),ValidateAntiForgeryToken]
 public Task<IActionResult> AiGrouping([FromBody]CaptureAiBatchRequest input,CancellationToken ct)=>Run(async()=>Json(new{id=await batch.Group(input,User,ct)}));
 [HttpGet("GroupRows")]
 public Task<IActionResult> GroupRows(int page=1,CancellationToken ct=default)=>Run(async()=>{
  await query.Require(Actor,CapturePermissions.Review,ct);await query.Require(Actor,CapturePermissions.AiLog,ct);var mine=await query.Mine(Actor,false,ct);
  var operations=db.CaptureAiGroupingOperations.AsNoTracking().Where(x=>!mine||x.CreatedBy==Actor);var total=await operations.CountAsync(ct);var list=await operations.OrderByDescending(x=>x.Id).Skip((Math.Clamp(page,1,100000)-1)*10).Take(10).ToListAsync(ct);var ids=list.Select(x=>x.Id).ToArray();
  var members=await (from m in db.CaptureAiGroupingMembers.AsNoTracking() join d in db.InventoryCaptureDrafts on m.DraftId equals d.Id where ids.Contains(m.OperationId) select new{m.Id,m.OperationId,m.DraftId,m.GroupKey,m.GroupType,m.SuggestedItem,m.Confidence,m.Reason,m.Decision,version=Convert.ToBase64String(m.RowVersion),draftVersion=Convert.ToBase64String(d.RowVersion),d.WarehouseLocationId,d.BinId,location=db.WarehouseLocations.Where(x=>x.Id==d.WarehouseLocationId).Select(x=>x.LocationCode).FirstOrDefault(),photoId=db.InventoryCapturePhotos.Where(x=>x.DraftId==d.Id&&!x.IsRemoved&&x.ProcessedStoragePath!=null).OrderByDescending(x=>x.IsPrimary).Select(x=>(int?)x.Id).FirstOrDefault()}).ToListAsync(ct);
  var execIds=list.Select(x=>x.ExecutionId).ToArray();var executions=await db.InventoryCaptureAiExecutions.AsNoTracking().Where(x=>execIds.Contains(x.Id)).Select(x=>new{x.Id,x.Provider,x.Model,x.CreatedBy,x.StartedAt,x.CostUsd,x.InputTokens,x.OutputTokens}).ToListAsync(ct);
  var usage=await db.Database.SqlQuery<GroupUsage>($"SELECT u.Id AS UsageLogId, e.Id AS ExecutionId FROM ai.AiUsageLog u INNER JOIN inv.InventoryCaptureAiExecution e ON u.EntityType=N'InventoryCaptureAiExecution' AND u.EntityId=CONVERT(nvarchar(20),e.Id) AND u.FeatureCode=N'Inventory.Capture.AI' AND u.ActionName=N'CaptureAI' WHERE e.Purpose=N'Grouping' AND e.Id IN (SELECT TRY_CAST(value AS int) FROM STRING_SPLIT({string.Join(",",execIds)},N','))").ToListAsync(ct);
  return Json(new{total,operations=list.Select(x=>new{x.Id,x.OperationId,x.CreatedAt,execution=executions.Single(e=>e.Id==x.ExecutionId),usageLogId=usage.FirstOrDefault(u=>u.ExecutionId==x.ExecutionId)?.UsageLogId,members=members.Where(m=>m.OperationId==x.Id)})});
 });
 [HttpPost("GroupDecision/{id:int}"),ValidateAntiForgeryToken]
 public Task<IActionResult> GroupDecision(int id,[FromBody]CaptureGroupDecision input,CancellationToken ct)=>Run(async()=>{
  await query.Require(Actor,CapturePermissions.Review,ct);if(input.Decision is not ("Accepted" or "Rejected" or "Removed"))throw new CaptureRuleException("Input");var m=await db.CaptureAiGroupingMembers.SingleOrDefaultAsync(x=>x.Id==id,ct)??throw new CaptureRuleException("NotFound");CaptureHandwrittenService.Version(m.RowVersion,input.Version);var op=await db.CaptureAiGroupingOperations.SingleAsync(x=>x.Id==m.OperationId,ct);if(op.CreatedBy!=Actor&&await query.Mine(Actor,false,ct))throw new CaptureRuleException("Permission");await drafts.GetAsync(m.DraftId,Actor,ct);m.Decision=input.Decision;await audit.AddPendingAsync(new(Actor,nameof(CaptureAiGroupingMember),id,input.Decision=="Accepted"?"Capture.GroupAccepted":"Capture.GroupRejected",null,JsonSerializer.Serialize(input),null,op.OperationId.ToString("N")),ct);await db.SaveChangesAsync(ct);return Json(new{ok=true});
 });
 [HttpPost("Import"),ValidateAntiForgeryToken]
 public Task<IActionResult> Import([FromBody]OfficeSession input,CancellationToken ct)=>Run(async()=>Json(await handwritten.New(input.Name,Actor,ct)));
 [HttpGet("Imports")]
 public Task<IActionResult> Imports(int page=1,CancellationToken ct=default)=>Run(async()=>{await query.Require(Actor,CapturePermissions.HandwrittenImport,ct);var mine=await query.Mine(Actor,false,ct);var q=db.CaptureImportBatches.AsNoTracking().Where(x=>!mine||x.UploadedBy==Actor);return Json(new{total=await q.CountAsync(ct),rows=await q.OrderByDescending(x=>x.Id).Skip((Math.Clamp(page,1,100000)-1)*20).Take(20).ToListAsync(ct)});});
 [HttpGet("Import/{id:int}")]
 public Task<IActionResult> ImportInfo(int id,CancellationToken ct)=>Run(async()=>{
  var b=await handwritten.Require(id,Actor,ct);var files=await db.CaptureImportFiles.AsNoTracking().Where(x=>x.BatchId==id).ToListAsync(ct);var ids=files.Select(x=>x.Id).ToArray();var pages=await db.CaptureImportPages.AsNoTracking().Where(x=>ids.Contains(x.FileId)).OrderBy(x=>x.FileId).ThenBy(x=>x.PageNo).ToListAsync(ct);
  // Page rows are requested separately; do not load every execution history or original into a list.
  var totals=await db.Database.SqlQuery<ImportUsage>($"SELECT CASE WHEN COUNT(*)=SUM(CASE WHEN e.UsageAvailable=1 THEN 1 ELSE 0 END) THEN SUM(u.TotalTokens) ELSE NULL END AS TotalTokens,CASE WHEN COUNT(*)=COUNT(u.TotalCostUsd) THEN SUM(u.TotalCostUsd) ELSE NULL END AS TotalCost,SUM(u.DurationMs) AS Duration FROM ai.AiUsageLog u JOIN inv.InventoryCaptureAiExecution e ON u.EntityType=N'InventoryCaptureAiExecution' AND u.EntityId=CONVERT(nvarchar(20),e.Id) AND u.FeatureCode=N'Inventory.Capture.AI' AND u.ActionName=N'CaptureAI' JOIN inv.CaptureImportPage p ON e.ImportPageId=p.Id JOIN inv.CaptureImportFile f ON p.FileId=f.Id WHERE f.BatchId={id}").SingleAsync(ct);
  var pageIds=pages.Select(x=>x.Id).ToArray();var rowCount=await db.CaptureImportRows.CountAsync(x=>pageIds.Contains(x.PageId),ct);return Json(new{batch=b,files,pages,totals,rowCount});
 });
 [HttpPost("ImportFile/{id:int}"),ValidateAntiForgeryToken,RequestSizeLimit(33554432)]
 public Task<IActionResult> ImportFile(int id,string version,int pageCount,IFormFile file,CancellationToken ct)=>Run(async()=>Json(await handwritten.Upload(id,version,file,pageCount,Actor,ct)));
 [HttpPost("ImportPage/{fileId:int}"),ValidateAntiForgeryToken,RequestSizeLimit(24117248)]
 public Task<IActionResult> ImportPage(int fileId,int pageNo,string version,IFormFile file,IFormFile? preview,CancellationToken ct)=>Run(async()=>Json(await handwritten.Page(fileId,pageNo,version,file,preview,Actor,ct)));
 [HttpGet("Original/{id:int}")]
 public Task<IActionResult> Original(int id,CancellationToken ct)=>Run(async()=>{var f=await db.CaptureImportFiles.AsNoTracking().SingleAsync(x=>x.Id==id,ct);await handwritten.Require(f.BatchId,Actor,ct);var master=await db.FileMasters.AsNoTracking().SingleAsync(x=>x.Id==f.FileMasterId&&x.IsActive,ct);var result=await storage.ReadAsync(master.ObjectName,ct);return File(result.Content,f.ContentType);});
 [HttpGet("PageImage/{id:int}")]
 public Task<IActionResult> PageImage(int id,bool thumbnail=false,CancellationToken ct=default)=>Run(async()=>{var p=await db.CaptureImportPages.AsNoTracking().SingleAsync(x=>x.Id==id,ct);var f=await db.CaptureImportFiles.AsNoTracking().SingleAsync(x=>x.Id==p.FileId,ct);await handwritten.Require(f.BatchId,Actor,ct);var image=thumbnail?await photos.ReadPreviewAsync(p.PhotoId,Actor,ct):await photos.ReadAsync(p.PhotoId,Actor,ct);return File(image.Content,image.ContentType);});
 [HttpPost("Parse/{id:int}"),ValidateAntiForgeryToken]
 public Task<IActionResult> Parse(int id,[FromBody]CaptureImportParse input,CancellationToken ct)=>Run(async()=>Json(await handwritten.Parse(id,input,User,ct)));
 [HttpGet("PageRows/{id:int}")]
 public Task<IActionResult> PageRows(int id,int page=1,CancellationToken ct=default)=>Run(async()=>{var p=await db.CaptureImportPages.AsNoTracking().SingleAsync(x=>x.Id==id,ct);var f=await db.CaptureImportFiles.AsNoTracking().SingleAsync(x=>x.Id==p.FileId,ct);await handwritten.Require(f.BatchId,Actor,ct);var q=db.CaptureImportRows.AsNoTracking().Where(x=>x.PageId==id);return Json(new{page=p,total=await q.CountAsync(ct),rows=await q.OrderBy(x=>x.RowNo).Skip((Math.Clamp(page,1,100000)-1)*500).Take(500).ToListAsync(ct)});});
 [HttpGet("LocationCandidates/{id:int}")]
 public Task<IActionResult> LocationCandidates(int id,CancellationToken ct)=>Run(async()=>{
  var p=await db.CaptureImportPages.AsNoTracking().SingleAsync(x=>x.Id==id,ct);var f=await db.CaptureImportFiles.AsNoTracking().SingleAsync(x=>x.Id==p.FileId,ct);await handwritten.Require(f.BatchId,Actor,ct);
  var r=JsonSerializer.Deserialize<HandwrittenPageResult>(p.AiResultJson??"{}",new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!;
  var warehouses=db.Warehouses.AsNoTracking().Where(x=>x.IsActive&&(r.WarehouseCode==null||x.WarehouseCode==r.WarehouseCode));var wids=await warehouses.Select(x=>x.Id).ToListAsync(ct);
  if(r.WarehouseCode==null&&r.ZoneCode==null&&r.RackCode==null&&r.LevelCode==null&&r.BinCode==null)return Json(Array.Empty<object>());
  // Compare every observed hierarchy layer to existing master segments; never infer/create a master.
  var locs=await db.WarehouseLocations.AsNoTracking().Where(x=>x.IsActive&&wids.Contains(x.WarehouseId)).ToListAsync(ct);var index=locs.ToDictionary(x=>x.Id);
  static string RackSegment(string code)=>code.StartsWith("R",StringComparison.OrdinalIgnoreCase)?code[1..]:code;
  bool Match(WarehouseLocation l){var seen=new HashSet<int>();var chain=new List<WarehouseLocation>();WarehouseLocation? cursor=l;while(cursor!=null&&seen.Add(cursor.Id)){chain.Add(cursor);cursor=cursor.ParentLocationId.HasValue?index.GetValueOrDefault(cursor.ParentLocationId.Value):null;}bool Layer(string? code,string type)=>code==null||chain.Any(x=>x.LocationType.Equals(type,StringComparison.OrdinalIgnoreCase)&&(type=="Rack"?RackSegment(x.SegmentCode).Equals(RackSegment(code),StringComparison.OrdinalIgnoreCase):x.SegmentCode.Equals(code,StringComparison.OrdinalIgnoreCase)));return l.LocationType=="Level"&&Layer(r.ZoneCode,"Zone")&&Layer(r.RackCode,"Rack")&&Layer(r.LevelCode,"Level");}
  var bin=r.BinCode==null?null:await db.WarehouseBins.AsNoTracking().SingleOrDefaultAsync(x=>x.BinCode==r.BinCode.Trim().ToUpper(),ct);
  var binLocation=bin==null?null:await db.WarehouseLocations.Where(x=>x.Id==bin.CurrentWarehouseLocationId).Select(x=>x.LocationCode).SingleOrDefaultAsync(ct);
  return Json(locs.Where(Match).OrderBy(x=>x.LocationCode).Take(100).Select(x=>new{x.Id,code=x.LocationCode,name=x.LocationName,x.WarehouseId,x.LocationType,binId=bin?.Id,binCode=r.BinCode,binLocation,binMatches=bin==null?false:bin.IsActive&&bin.Status=="Active"&&bin.CurrentWarehouseLocationId==x.Id}));
 });
 [HttpPost("Location/{id:int}"),ValidateAntiForgeryToken]
 public Task<IActionResult> Location(int id,[FromBody]CaptureImportLocation input,CancellationToken ct)=>Run(async()=>Json(await handwritten.Location(id,input,Actor,ct)));
 [HttpPost("Row/{id:int}"),ValidateAntiForgeryToken]
 public Task<IActionResult> Row(int id,[FromBody]CaptureImportRowEdit input,CancellationToken ct)=>Run(async()=>Json(await handwritten.Edit(id,input,Actor,ct)));
 [HttpPost("CreateDraft/{id:int}"),ValidateAntiForgeryToken]
 public Task<IActionResult> CreateDraft(int id,[FromBody]VersionInput input,CancellationToken ct)=>Run(async()=>Json(new{id=await handwritten.CreateDraft(id,input.Version,Actor,ct)}));
 [HttpGet("ItemCandidates/{id:int}")]
 public Task<IActionResult> ItemCandidates(int id,string? q,CancellationToken ct)=>Run(async()=>{var r=await db.CaptureImportRows.AsNoTracking().SingleAsync(x=>x.Id==id,ct);var p=await db.CaptureImportPages.AsNoTracking().SingleAsync(x=>x.Id==r.PageId,ct);var f=await db.CaptureImportFiles.AsNoTracking().SingleAsync(x=>x.Id==p.FileId,ct);await handwritten.Require(f.BatchId,Actor,ct);return Json(await HttpContext.RequestServices.GetRequiredService<GTec.Procurix.Web.Areas.Pwa.Services.CaptureAiService>().MatchItems(q??r.ItemName,null,null,ct));});
 [HttpGet("History/{id:int}")]
 public Task<IActionResult> History(int id,int page=1,CancellationToken ct=default)=>Run(async()=>{var p=await db.CaptureImportPages.AsNoTracking().SingleAsync(x=>x.Id==id,ct);var f=await db.CaptureImportFiles.AsNoTracking().SingleAsync(x=>x.Id==p.FileId,ct);await handwritten.Require(f.BatchId,Actor,ct);await query.Require(Actor,CapturePermissions.AiLog,ct);var history=db.InventoryCaptureAiExecutions.AsNoTracking().Where(x=>x.ImportPageId==id);return Json(new{total=await history.CountAsync(ct),rows=await history.OrderByDescending(x=>x.Id).Skip((Math.Clamp(page,1,100000)-1)*20).Take(20).Select(x=>new{x.Id,x.RetryOfId,x.Status,x.Stage,x.Provider,x.Model,x.StartedAt,x.CompletedAt,x.DurationMs,x.InputTokens,x.OutputTokens,x.CostUsd,x.ErrorCode,x.ResultJson,x.RawResponse}).ToListAsync(ct)});});
 [HttpGet("Status/{request:guid}")]
 public Task<IActionResult> Status(Guid request,CancellationToken ct)=>Run(async()=>{await query.Require(Actor,CapturePermissions.AiSingle,ct);var e=await db.InventoryCaptureAiExecutions.AsNoTracking().SingleOrDefaultAsync(x=>x.ClientRequestId==request&&x.CreatedBy==Actor,ct)??throw new CaptureRuleException("NotFound");return Json(new{e.Stage,e.Status,e.InputTokens,e.OutputTokens,e.CostUsd,e.DurationMs});});
 public sealed record OfficeSession(string? Name,string? ResponsibleUserId,int? LocationId);
 public sealed record VersionInput(string Version);
 public sealed class ImportUsage {public long? TotalTokens{get;set;}public decimal? TotalCost{get;set;}public long? Duration{get;set;}}
 public sealed class GroupUsage {public long UsageLogId{get;set;}public int ExecutionId{get;set;}}
}
