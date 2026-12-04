using System.Security.Claims;
using System.Text.Json;
using GTec.Application.Inventory.Capture;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using Microsoft.EntityFrameworkCore;
using GTec.Procurix.Web.Infrastructure;
namespace GTec.Procurix.Web.Areas.Pwa.Services;
public sealed partial class CaptureAiService
{
 // The same admission, provider transport, execution history, shared usage writer and completion path as 655.
 public async Task<InventoryCaptureAiExecution> Structured(string purpose, Guid requestId, string provider, int[] photoIds, string prompt, Guid operationId, int? pageId, ClaimsPrincipal user, CancellationToken ct)
 {
  await Require(user,CapturePermissions.AiSingle,ct);
  await Require(user,purpose=="Grouping"?CapturePermissions.AiBatch:CapturePermissions.HandwrittenImport,ct);
  if(requestId==Guid.Empty||photoIds.Length<1||photoIds.Length>20||prompt.Length>24000||purpose is not ("Grouping" or "Handwritten"))throw new CaptureRuleException("Input");
  var prior=await db.InventoryCaptureAiExecutions.AsNoTracking().SingleOrDefaultAsync(x=>x.ClientRequestId==requestId,ct);
  if(prior!=null){if(prior.CreatedBy!=Actor(user)||prior.Purpose!=purpose||prior.ImportPageId!=pageId)throw new CaptureRuleException("Permission");return prior;}
  var p=await RequireProvider(provider,ct);
  if(p.Code.Length>40||p.Model.Length>200||p.Code.ToUpperInvariant() is not ("OPENAI" or "GEMINI" or "DEEPSEEK"))throw new CaptureRuleException("AiProviderUnavailable");
  if(!p.SupportsVision||!p.SupportsStructuredOutput)throw new CaptureRuleException("AiVisionUnsupported");
  // Authorize source sessions/draft responsibility before admitting a billable operation.
  foreach(var id in photoIds)await AuthorizePhoto(id,user,ct);
  var e=new InventoryCaptureAiExecution{ClientRequestId=requestId,Purpose=purpose,OperationId=operationId,ImportPageId=pageId,Provider=p.Code,Model=p.Model,CreatedBy=Actor(user),StartedAt=DateTime.UtcNow,ExpiresAt=DateTime.UtcNow.AddMinutes(10),DraftVersion="",PhotoSnapshotJson=JsonSerializer.Serialize(photoIds)};
  if(pageId.HasValue){var expired=await db.InventoryCaptureAiExecutions.Where(x=>x.ImportPageId==pageId&&x.Status=="Running"&&x.ExpiresAt<DateTime.UtcNow).ToListAsync(ct);foreach(var old in expired){old.Status="Interrupted";old.ErrorCode="AiInterrupted";await Finish(old,user,ct);}}
  await using(var tx=await db.Database.BeginTransactionAsync(ct)){
   if(pageId.HasValue){
    await db.Database.ExecuteSqlInterpolatedAsync($"SELECT Id FROM inv.CaptureImportPage WITH (UPDLOCK,HOLDLOCK) WHERE Id={pageId.Value}",ct);
    if(await db.InventoryCaptureAiExecutions.AnyAsync(x=>x.ImportPageId==pageId&&x.Status=="Running",ct))throw new CaptureRuleException("AiRunning");
    e.RetryOfId=await db.InventoryCaptureAiExecutions.Where(x=>x.ImportPageId==pageId).OrderByDescending(x=>x.Id).Select(x=>(int?)x.Id).FirstOrDefaultAsync(ct);
   }
   db.InventoryCaptureAiExecutions.Add(e);await db.SaveChangesAsync(ct);
   await AiUsageLogWriter.WriteAsync(db,user,e.Provider,e.Model,"Inventory.Capture.AI","CaptureAI",0,0,0,null,null,null,0,false,nameof(InventoryCaptureAiExecution),e.Id.ToString(),errorMessage:"AiRunning",cancellationToken:ct,requireTable:true);
   await Audit(e,user,e.RetryOfId.HasValue?"Capture.ImportRetry":"Capture."+purpose+"AiStarted",null,null,ct);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
  }
  using var deadline=new CancellationTokenSource(TimeSpan.FromMinutes(6));
  try {
   var structured=await client.ExecuteAsync(p,e,photoIds,Actor(user),async token=>{e.Stage="Analyzing";await db.SaveChangesAsync(token);},deadline.Token,prompt);
   e.Stage="Structuring";await db.SaveChangesAsync(deadline.Token);
   using var parsed=JsonDocument.Parse(structured);if(parsed.RootElement.ValueKind!=JsonValueKind.Object)throw new CaptureRuleException("AiInvalidResult");
   if(purpose=="Handwritten"){var result=JsonSerializer.Deserialize<HandwrittenPageResult>(structured,Json);if(result?.Rows==null||result.Rows.Count>500||new[]{result.WarehouseCode,result.ZoneCode,result.RackCode,result.LevelCode,result.BinCode}.Any(x=>x?.Length>100)||result.Rows.Any(x=>x.ItemName?.Length>200||x.Notes?.Length>2000))throw new CaptureRuleException("AiInvalidResult");}
   else{var result=JsonSerializer.Deserialize<CaptureGroupingResult>(structured,Json);if(result?.Members==null||result.Members.Count>20||result.Members.Any(x=>x.GroupType is not ("SameItem" or "MultiAngle" or "SimilarSpecification" or "Unknown")||x.GroupKey?.Length>80||x.Reason?.Length>2000||x.SuggestedItem?.Length>200))throw new CaptureRuleException("AiInvalidResult");}
   e.ResultJson=structured;e.Status="Completed";
  }catch(OperationCanceledException){e.Status="TimedOut";e.ErrorCode="AiTimeout";}catch(JsonException){e.Status="Failed";e.ErrorCode="AiInvalidResult";}catch(Exception ex){e.Status="Failed";e.ErrorCode=ex is CaptureRuleException r?r.Code:"AiFailed";}
  using var finish=new CancellationTokenSource(TimeSpan.FromSeconds(30));await Finish(e,user,finish.Token);return e;
 }
 // Item Matching is shared by item-photo recognition and handwritten row review.
 public async Task<List<CaptureAiItem>> MatchItems(string? name,string? code,string? barcode,CancellationToken ct)
 {
  name=string.IsNullOrWhiteSpace(name)?null:name.Trim();if(name?.Length>200)throw new CaptureRuleException("Input");
  var rows=await db.LiveProductSkus.AsNoTracking().Where(x=>x.IsActive&&x.Product.IsActive&&((code!=null&&x.SkuCode==code)||(barcode!=null&&x.Barcode==barcode)||(name!=null&&((x.SkuName!=null&&x.SkuName.Contains(name))||x.Product.ProductName.Contains(name)))))
   .OrderByDescending(x=>barcode!=null&&x.Barcode==barcode).ThenByDescending(x=>code!=null&&x.SkuCode==code).ThenBy(x=>x.SkuCode).Take(20).Select(x=>new{x.Id,x.SkuCode,Name=x.SkuName??x.Product.ProductName,x.BaseUnitId,x.Barcode}).ToListAsync(ct);
  return rows.Select(x=>new CaptureAiItem(x.Id,x.SkuCode,x.Name,x.BaseUnitId,barcode!=null&&x.Barcode==barcode?"Barcode":code!=null&&x.SkuCode==code?"Code":"Name")).ToList();
 }
 private async Task AuthorizePhoto(int id,ClaimsPrincipal user,CancellationToken ct)
 {
  var photo=await db.InventoryCapturePhotos.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id&&!x.IsRemoved,ct)??throw new CaptureRuleException("NotFound");
  var s=await db.InventoryCaptureSessions.AsNoTracking().SingleAsync(x=>x.Id==(photo.SessionId??db.InventoryCaptureDrafts.Where(d=>d.Id==photo.DraftId).Select(d=>d.SessionId).First()),ct);
  if(s.ResponsibleUserId!=Actor(user)&&s.CreatedBy!=Actor(user)&&!await db.InventoryCaptureDrafts.AnyAsync(d=>d.Id==photo.DraftId&&d.ResponsibleUserId==Actor(user),ct)&&!await access.HasAsync(Actor(user),CapturePermissions.ManageAll,ct))throw new CaptureRuleException("Permission");

 }
}
