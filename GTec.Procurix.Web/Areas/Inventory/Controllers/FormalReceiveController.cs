using System.Security.Claims;
using GTec.Application.Inventory.Capture;
using GTec.Application.Localization;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Services.Inventory;
using GTec.Procurix.Web.Areas.Inventory.Models;
using GTec.Procurix.Web.Infrastructure.Pdf;
using GTec.Procurix.Web.Inventory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
namespace GTec.Procurix.Web.Areas.Inventory.Controllers;
[Area("Inventory"),Authorize(Policy="Inventory.Foundation.Manage"),Route("Inventory/FormalReceive/[action]")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class FormalReceiveController(ApplicationDbContext db,ICaptureFormalReceiveService service,ICaptureAccessService access,
    IFileStorageAppService files,ICapturePhotoService photos,ILocalizationLookupService lookup,InventoryReceivePdfGenerator pdf,IStringLocalizer<InventoryResource> text,
    ILogger<FormalReceiveController> logger):Controller
{
    private string Actor=>User.FindFirstValue(ClaimTypes.NameIdentifier)??"";
    private object Issue(CaptureIssue x)=>new{x.Code,severity=x.Severity.ToString(),x.Field,x.EntityId,message=text[x.ResourceKey,x.Arguments??[]].Value};
    private async Task<IActionResult> Run(Func<Task<IActionResult>> action)
    {
        if(!ModelState.IsValid)return BadRequest(new{message=text["Capture.Validation.Input"].Value});
        try{return await action();}
        catch(Exception ex) when(ex is not OperationCanceledException)
        {
            logger.LogWarning(ex,"Formal receive request failed {Trace}",HttpContext.TraceIdentifier);
            var code=ex is CaptureRuleException rule?rule.Code:ex is GTec.Application.Inventory.InventoryStorageException se?se.Code:ex is CaptureConcurrencyException or DbUpdateConcurrencyException?"Concurrency":"FormalReceiveFailed";
            return StatusCode(code=="Permission"?403:code=="Concurrency"?409:400,new{code,message=text["Capture.Validation."+code].Value,issues=(ex as CaptureRuleException)?.Validation?.Issues.Select(Issue)});
        }
    }
    [HttpGet,Authorize(Policy=CapturePermissions.Convert)]
    public Task<IActionResult> Sources(CancellationToken ct)=>Run(async()=>Json((await lookup.CodeListsAsync(new[]{InventoryCodes.ReceiptSourceCodeType},ct)).Where(x=>x.IsActive).Select(x=>new{x.Code,x.Name})));
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy=CapturePermissions.Convert)]
    public Task<IActionResult> Preview([FromBody]FormalReceiveRequest input,CancellationToken ct)=>Run(async()=>{
        var p=await service.PreviewAsync(input,Actor,ct);
        return Json(new{p.SessionId,p.SessionName,p.SessionVersion,p.ReceiptSource,p.ReceiveDate,p.CanPost,issues=p.Issues.Select(Issue),
            rows=p.Rows.Select(r=>new{r.Selection,r.SessionId,r.SessionName,r.ItemId,r.ItemCode,r.ItemName,r.Specification,r.Quantity,r.UnitId,r.Unit,r.WarehouseId,r.Warehouse,r.LocationId,r.Location,r.BinId,r.Bin,r.SourceType,r.SerialRequired,issues=r.Issues.Select(Issue)}),
            summary=p.Rows.Where(x=>x.UnitId.HasValue).GroupBy(x=>new{x.UnitId,x.Unit}).Select(g=>new{g.Key.UnitId,g.Key.Unit,quantity=g.Sum(x=>x.Quantity??0)})});
    });
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy=CapturePermissions.Convert)]
    public Task<IActionResult> Convert([FromBody]FormalReceiveRequest input,CancellationToken ct)=>Run(async()=>Json(await service.ConvertAsync(input,Actor,ct)));
    private async Task<FormalReceiveDocument?> Document(int id,CancellationToken ct)
    {
        var b=await db.OpeningBalanceBatches.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);if(b==null)return null;
        var warehouse=await db.Warehouses.AsNoTracking().Where(x=>x.Id==b.WarehouseId).Select(x=>x.WarehouseCode+" / "+x.WarehouseName).SingleAsync(ct);
        var final=b.Status is "Posted" or "Reversed";
        var rows=await (from i in db.OpeningBalanceItems.AsNoTracking() where i.OpeningBalanceBatchId==id && (!final || i.Status=="Posted")
            join sku in db.ProductSkus on i.ProductSkuId equals sku.Id into skus from sku in skus.DefaultIfEmpty()
            join product in db.Products on sku.ProductId equals product.Id into products from product in products.DefaultIfEmpty()
            join level in db.WarehouseLocations on i.WarehouseLocationId equals level.Id into levels from level in levels.DefaultIfEmpty()
            join bin in db.WarehouseBins on i.BinId equals bin.Id into bins from bin in bins.DefaultIfEmpty()
            join link in db.CaptureDraftFormalReceiveLinks on i.Id equals link.OpeningBalanceItemId into links from link in links.DefaultIfEmpty()
            join draft in db.InventoryCaptureDrafts on link.DraftId equals draft.Id into drafts from draft in drafts.DefaultIfEmpty()
            join unit in db.Units on (draft==null?(int?)sku.BaseUnitId:draft.UnitId) equals unit.Id into units from unit in units.DefaultIfEmpty()
            join session in db.InventoryCaptureSessions on draft.SessionId equals session.Id into sessions from session in sessions.DefaultIfEmpty()
            orderby i.Id select new FormalReceiveLine(i.Id,link==null?null:link.InventoryTransactionId,link==null?null:(int?)link.DraftId,
                sku==null?null:sku.SkuCode,product==null?null:product.ProductName,draft==null?sku==null?null:sku.SkuName:draft.Specification,
                i.AvailableQuantity+i.PendingInspectionQuantity+i.DamagedQuantity+i.ScrapQuantity,unit==null?null:unit.UnitName,
                level==null?null:level.LocationCode,bin==null?null:bin.BinCode,link==null?null:link.SourceType,
                draft==null?null:draft.ConvertedBy,draft==null?null:draft.ConvertedAt,session==null?null:(int?)session.Id,session==null?null:session.Name)).ToListAsync(ct);
        return new(b,warehouse,rows);
    }
    [HttpGet] public Task<IActionResult> Details(int id,CancellationToken ct)=>Run(async()=>{
        var model=await Document(id,ct);
        if (model == null) return NotFound();
        var target = id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        ViewData["SingleReceiveDocument"] = await db.AuditLogs.AsNoTracking().AnyAsync(x =>
            x.Action == SingleReceiveService.PostedAction && x.TargetType == nameof(GTec.Domain.Entities.OpeningBalanceBatch)
            && x.TargetId == target, ct);
        return View(model);
    });
    [HttpGet] public Task<IActionResult> Pdf(int id,CancellationToken ct)=>Run(async()=>{
        var model=await Document(id,ct);if(model==null)return NotFound();if(model.Batch.Status is not ("Posted" or "Reversed"))throw new CaptureRuleException("DraftStatus");
        return File(pdf.Generate(model),"application/pdf",model.Batch.BatchCode+".pdf");
    });
    [HttpGet] public Task<IActionResult> Print(int id,CancellationToken ct)=>Run(async()=>{
        var model=await Document(id,ct);if(model==null)return NotFound();if(model.Batch.Status is not ("Posted" or "Reversed"))throw new CaptureRuleException("DraftStatus");return View(model);
    });
    private async Task<FormalReceiveTrace?> TraceModel(int itemId,CancellationToken ct)
    {
        if(!await access.HasAsync(Actor,CapturePermissions.Use,ct))throw new CaptureRuleException("Permission");
        var link=await db.CaptureDraftFormalReceiveLinks.AsNoTracking().SingleOrDefaultAsync(x=>x.OpeningBalanceItemId==itemId,ct);if(link==null)return null;
        var d=await db.InventoryCaptureDrafts.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==link.DraftId,ct);
        var s=d==null?null:await db.InventoryCaptureSessions.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==d.SessionId,ct);
        var ids=new HashSet<int>{link.DraftId};var relations=new List<GTec.Domain.Entities.CaptureDraftRelation>();
        for(var depth=0;depth<100;depth++)
        {
            var next=await db.CaptureDraftRelations.AsNoTracking().Where(x=>ids.Contains(x.TargetDraftId)).ToListAsync(ct);
            foreach(var relation in next.Where(x=>!relations.Any(r=>r.Id==x.Id)))relations.Add(relation);
            var added=false;foreach(var relation in next)added|=ids.Add(relation.SourceDraftId);if(!added)break;
            if(depth==99)throw new CaptureRuleException("SourceTraceLimit");
        }
        var import=await (from row in db.CaptureImportRows.AsNoTracking() where row.DraftId!=null&&ids.Contains(row.DraftId.Value)
            join page in db.CaptureImportPages on row.PageId equals page.Id join file in db.CaptureImportFiles on page.FileId equals file.Id
            select new FormalHandwrittenSource(row.Id,row.RowNo,page.Id,page.PageNo,file.Id,file.OriginalFilename,page.PhotoId,page.ExecutionId)).ToListAsync(ct);
        var pageIds=import.Select(x=>x.PageId).ToArray();
        var groupingExecutions=await (from member in db.CaptureAiGroupingMembers where ids.Contains(member.DraftId) join operation in db.CaptureAiGroupingOperations on member.OperationId equals operation.Id select operation.ExecutionId).Distinct().ToArrayAsync(ct);
        var traceSessionId=s?.Id;
        var history=await db.StatusLogs.AsNoTracking().Where(x=>(x.DocType=="CAPTURE_DRAFT"&&ids.Contains(x.DocId))||(traceSessionId.HasValue&&x.DocType=="CAPTURE_SESSION"&&x.DocId==traceSessionId.Value)).OrderBy(x=>x.ChangedAt).ThenBy(x=>x.Id).ToListAsync(ct);
        return new(link,d,s,await db.InventoryCapturePhotos.AsNoTracking().Where(x=>x.DraftId!=null&&ids.Contains(x.DraftId.Value)).ToListAsync(ct),import,
            await db.InventoryCaptureAiExecutions.AsNoTracking().Where(x=>(x.DraftId!=null&&ids.Contains(x.DraftId.Value))||(x.ImportPageId!=null&&pageIds.Contains(x.ImportPageId.Value))||groupingExecutions.Contains(x.Id)).OrderBy(x=>x.Id).ToListAsync(ct),relations,history);
    }
    [HttpGet] public Task<IActionResult> Trace(int? itemId,int? transactionId,int? draftId,CancellationToken ct)=>Run(async()=>{
        if(transactionId.HasValue)itemId=await db.CaptureDraftFormalReceiveLinks.Where(x=>x.InventoryTransactionId==transactionId).Select(x=>(int?)x.OpeningBalanceItemId).SingleOrDefaultAsync(ct);
        else if(draftId.HasValue)itemId=await db.CaptureDraftFormalReceiveLinks.Where(x=>x.DraftId==draftId).Select(x=>(int?)x.OpeningBalanceItemId).SingleOrDefaultAsync(ct);
        var model=itemId.HasValue?await TraceModel(itemId.Value,ct):null;return model==null?View("SourceMissing"):View(model);
    });
    [HttpGet] public Task<IActionResult> Original(int itemId,int fileId,CancellationToken ct)=>Run(async()=>{
        var trace=await TraceModel(itemId,ct);if(trace==null||!trace.Handwritten.Any(x=>x.FileId==fileId))return NotFound();
        var import=await db.CaptureImportFiles.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==fileId,ct);if(import==null)return NotFound();
        var file=await db.FileMasters.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==import.FileMasterId,ct);if(file==null||!file.IsActive||file.DeletedAt.HasValue)return NotFound();
        var content=await files.DownloadAsync(file.ObjectName,Actor,HttpContext.Connection.RemoteIpAddress?.ToString(),Request.Headers.UserAgent.ToString(),ct);
        return File(content.Content,content.ContentType,import.OriginalFilename);
    });
    [HttpGet] public Task<IActionResult> Photo(int itemId,int photoId,CancellationToken ct)=>Run(async()=>{
        var trace=await TraceModel(itemId,ct);if(trace==null||(!trace.Photos.Any(x=>x.Id==photoId)&&!trace.Handwritten.Any(x=>x.PhotoId==photoId)))return NotFound();
        var content=await photos.ReadAsync(photoId,Actor,ct);return File(content.Content,content.ContentType);
    });
}
