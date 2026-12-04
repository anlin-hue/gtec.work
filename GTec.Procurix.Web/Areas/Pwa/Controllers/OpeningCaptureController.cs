using System.Security.Claims;
using GTec.Application.Inventory;
using GTec.Application.Inventory.Capture;
using GTec.Domain.Inventory;
using Microsoft.Extensions.Localization;
using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Pwa.Controllers;

[Area("Pwa"),Authorize,Route("Pwa/OpeningCapture")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class OpeningCaptureController(ApplicationDbContext db,IOpeningImageImportService images,
    IAntiforgery antiforgery,ILogger<OpeningCaptureController> logger,
    ICaptureSessionService sessions,ICapturePhotoService photos,ICaptureAccessService captureAccess,
    IAuthorizationService authorization,IStringLocalizer<GTec.Procurix.Web.Inventory.InventoryResource> text):Controller
{
    private string UserId=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new InvalidOperationException("請重新登入。");
    private Task<bool> CanUseCore(CancellationToken ct) => captureAccess.HasAsync(UserId, CapturePermissions.Use, ct);
    private async Task<bool> CanUseLegacy() => (await authorization.AuthorizeAsync(User, "Inventory.Foundation.Manage")).Succeeded;
    private IActionResult CoreError(Exception ex)
    {
        var code = ex is CaptureRuleException rule ? rule.Code : ex is CaptureConcurrencyException ? "Concurrency" : "UploadFailed";
        var issues = (ex as CaptureRuleException)?.Validation?.Issues.Select(x => new { x.Code, severity = x.Severity.ToString(), x.Field, x.EntityId, message = text[x.ResourceKey].Value });
        return StatusCode(code == "Permission" ? 403 : code == "Concurrency" ? 409 : 400, new { code, message = text["Capture.Validation." + code].Value, issues });
    }
    [HttpPost("CreateSession"),ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateSession(string? name,CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest(text["Capture.Validation.Name"].Value);
        try
        {
            var session = await sessions.CreateAsync(new(name,"PwaPhoto"),UserId,ct);
            return RedirectToAction("Session", "Capture", new { area = "Pwa", id = session.Id });
        }
        catch (Exception ex) when(ex is CaptureRuleException or CaptureConcurrencyException) { return CoreError(ex); }
    }
    [HttpGet("Image")]
    public async Task<IActionResult> Image(int photoId,CancellationToken ct)
    {
        try { var image = await photos.ReadAsync(photoId,UserId,ct); return File(image.Content,image.ContentType,image.FileName); }
        catch (Exception ex) when(ex is CaptureRuleException or CaptureConcurrencyException) { return CoreError(ex); }
    }
    [HttpGet("")]
    public async Task<IActionResult> Index(string? keyword,int page=1,CancellationToken ct=default)
    {
        return RedirectToAction("Index", "Capture", new { area = "Pwa", keyword, page });
    }
    // The public offline shell contains no identity, tokens or batch data. Live data is authorized below.
    [HttpGet("Capture")]
    public async Task<IActionResult> Capture(int batchId=0,int sessionId=0,CancellationToken ct=default)
    {
        if(batchId>0&&sessionId>0)return BadRequest(text["Capture.Validation.PhotoOwnership"].Value);
        if(sessionId>0) { return RedirectToAction("Session", "Capture", new { area = "Pwa", id = sessionId }); }
        else if(batchId>0) { if(!await CanUseLegacy())return Forbid(); }
        else return RedirectToAction(nameof(Index));
        ViewBag.CoreCapture=sessionId>0;
        return View();
    }
    [HttpGet("Context")]
    public async Task<IActionResult> Context(int batchId=0,int sessionId=0,CancellationToken ct=default)
    {
        if(batchId>0&&sessionId>0)return BadRequest(text["Capture.Validation.PhotoOwnership"].Value);
        if(sessionId>0)
        {
            try
            {
                var s=await sessions.GetAsync(sessionId,UserId,ct);
                var coreTokens=antiforgery.GetAndStoreTokens(HttpContext);
                return Json(new{ownerId=UserId,ownerName=User.Identity?.Name??UserId,sessionId=s.Id,batchId=0,
                    batchCode=s.SessionCode,status=s.StatusCode,warehouseId=0,warehouseCode="",warehouseName=s.Name,
                    sessionVersion=Convert.ToBase64String(s.RowVersion),canCapture=CaptureCodes.SessionEditable(s.StatusCode),
                    token=coreTokens.RequestToken,tokenField=coreTokens.FormFieldName,
                    captureStatuses=CaptureCodes.DraftStatuses.ToDictionary(x=>x,x=>text["Capture.DraftStatus."+x].Value),
                    captureUi=new{title=text["Capture.Pwa.Title"].Value,list=text["Capture.Pwa.List"].Value,help=text["Capture.Pwa.Help"].Value,
                        captured=text["Capture.Pwa.Captured"].Value,readOnly=text["Capture.Pwa.ReadOnly"].Value,prepared=text["Capture.Pwa.Prepared"].Value,
                        offlinePicker=text["Capture.Pwa.OfflinePicker"].Value}});
            }
            catch(Exception ex) when(ex is CaptureRuleException or CaptureConcurrencyException) {return CoreError(ex);}
        }
        if(!await CanUseLegacy())return Forbid();
        var info=await (from batch in db.OpeningBalanceBatches.AsNoTracking()
                       join warehouse in db.Warehouses.AsNoTracking() on batch.WarehouseId equals warehouse.Id
                       where batch.Id==batchId
                       select new{batch.Id,batch.BatchCode,batch.Status,batch.WarehouseId,warehouse.WarehouseCode,warehouse.WarehouseName,warehouse.IsActive}).SingleOrDefaultAsync(ct);
        if(info==null)return NotFound(new{message="找不到盤點批次；本機照片仍保留。"});
        var tokens=antiforgery.GetAndStoreTokens(HttpContext);
        return Json(new{ownerId=UserId,ownerName=User.Identity?.Name??UserId,batchId=info.Id,info.BatchCode,info.Status,info.WarehouseId,info.WarehouseCode,info.WarehouseName,
            canCapture=info.Status=="Draft"&&info.IsActive,token=tokens.RequestToken,tokenField=tokens.FormFieldName,
            imageStatuses=new{pendingUpload=GTec.Domain.Inventory.OpeningImageStatus.PendingUpload,pendingRecognition=GTec.Domain.Inventory.OpeningImageStatus.PendingRecognition}});
    }
    [HttpPost("Upload"),ValidateAntiForgeryToken,RequestSizeLimit(7*1024*1024),RequestFormLimits(MultipartBodyLengthLimit=7*1024*1024)]
    public async Task<IActionResult> Upload(int batchId,int warehouseId,string clientUploadId,DateTimeOffset capturedAt,string ownerId,IFormFile? file,int sessionId=0,CancellationToken ct=default)
    {
        if(!ModelState.IsValid)return BadRequest(new{message=text["Capture.Validation.File"].Value});
        if(batchId>0&&sessionId>0)return BadRequest(new{message=text["Capture.Validation.PhotoOwnership"].Value});
        if(sessionId>0)
        {
            if(ownerId!=UserId)return StatusCode(403,new{message=text["Capture.Validation.UploadIdentity"].Value});
            if(file==null||file.Length is <=0 or >6*1024*1024)return BadRequest(new{message=text["Capture.Validation.File"].Value});
            try
            {
                await using var content=file.OpenReadStream();
                var receipt=await photos.UploadAsync(new(sessionId,null,"ItemPhoto",clientUploadId,file.FileName,content,capturedAt),UserId,ct);
                return Json(new{imageId=receipt.PhotoId,draftId=receipt.DraftId,clientUploadId=receipt.ClientUploadId,status=receipt.DraftStatus});
            }
            catch(Exception ex) when(ex is not OperationCanceledException)
            {
                logger.LogWarning(ex,"Capture upload failed. Session {SessionId}, client {ClientUploadId}",sessionId,clientUploadId);
                return CoreError(ex);
            }
        }
        if(!await CanUseLegacy())return Forbid();
        if(ownerId!=UserId)return StatusCode(403,new{message="目前登入帳號與照片採集帳號不同，請切回原帳號後重試。"});
        if(file==null||file.Length is <=0 or >6*1024*1024)return BadRequest(new{message="每張圖片須大於 0 且不超過 6 MB；照片未刪除。"});
        try
        {
            await using var stream=file.OpenReadStream();
            var id=await images.UploadCaptureAsync(batchId,warehouseId,clientUploadId,capturedAt,file.FileName,stream,UserId,ct);
            var status=await db.OpeningBalanceImages.AsNoTracking().Where(x=>x.Id==id).Select(x=>x.Status).SingleAsync(ct);
            return Json(new{imageId=id,clientUploadId,status});
        }
        catch(Exception ex) when(ex is not OperationCanceledException)
        {
            logger.LogWarning(ex,"Opening photo upload failed. Batch {BatchId}, client {ClientUploadId}, user {UserId}",batchId,clientUploadId,UserId);
            var message=ex is InvalidOperationException&&ex.InnerException==null&&(ex.Source is "GTec.Infrastructure" or "GTec.Procurix.Web")
                ?ex.Message:"照片上傳失敗，仍保留在本機；請重試或請管理員查看 Log。";
            return BadRequest(new{message});
        }
    }
}
public sealed record OpeningCaptureBatch(int Id,string BatchCode,string BatchName,string WarehouseName,DateTime OpeningDate);
