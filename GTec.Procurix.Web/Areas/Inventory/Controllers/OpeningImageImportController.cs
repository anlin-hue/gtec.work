using GTec.Procurix.Web.Areas.Inventory.Models;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;
using System.Security.Claims;
using GTec.Application.Inventory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace GTec.Procurix.Web.Areas.Inventory.Controllers;

[Area("Inventory"),Authorize(Policy="Inventory.Foundation.Manage"),Route("Inventory/OpeningImageImport/[action]")]
public sealed class OpeningImageImportController(IOpeningImageImportService service,ILogger<OpeningImageImportController> logger):Controller
{
    private string UserId=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new InvalidOperationException("請重新登入。");
    private IActionResult PreviewRedirect(int batchId,IReadOnlyList<int> images,int page=1)
    {
        var url=Url.Action(nameof(Preview),new{batchId,page})!;
        return Redirect(QueryHelpers.AddQueryString(url,new Dictionary<string,StringValues>{["images"]=new StringValues(images.Select(x=>x.ToString()).ToArray())}));
    }
    private string Error(Exception ex)
    {
        logger.LogWarning(ex,"Opening image workflow failed. User {UserId}",User.FindFirstValue(ClaimTypes.NameIdentifier));
        return OpeningPresentation.Error(ex,"圖片處理失敗，請確認批次狀態；詳細原因已記錄供管理員查詢。");
    }
    [HttpGet("/Inventory/OpeningImageImport/Index", Name="Inventory.OpeningImageImport.Index")]
    public async Task<IActionResult> Index(int batchId,[FromServices] IAuthorizationService authorization,int page=1,
        string? keyword=null,string? status=null,CancellationToken ct=default)
    {
        try
        {
            ViewData["CanEditImages"]=(await authorization.AuthorizeAsync(User,OpeningBatchPermissions.Edit)).Succeeded;
            return View(await service.ListAsync(batchId,page,ct,keyword,status));
        }
        catch(Exception ex) when(ex is not OperationCanceledException){TempData["OpeningError"]=Error(ex);return RedirectToAction("Details","OpeningBalances",new{id=batchId});}
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy=OpeningBatchPermissions.Edit),RequestSizeLimit(63*1024*1024),RequestFormLimits(MultipartBodyLengthLimit=63*1024*1024)]
    public async Task<IActionResult> Upload(int batchId,List<IFormFile> files,bool ajax,bool allowDuplicate,CancellationToken ct)
    {
        var messages=new List<string>();var uploaded=0;
        if(files.Count is <1 or >10){if(ajax)return BadRequest(new{ok=false,message="每次請選擇 1 至 10 張 JPG／PNG 圖片。"});TempData["OpeningError"]="每次請選擇 1 至 10 張 JPG／PNG 圖片。";return RedirectToAction(nameof(Index),new{batchId});}
        foreach(var file in files)
        {
            try
            {
                if(file.Length==0||file.Length>6*1024*1024)throw new InvalidOperationException("每張圖片須大於 0 且不超過 6 MB。");
                await using var content=file.OpenReadStream();await service.UploadAsync(batchId,file.FileName,content,UserId,ct,allowDuplicate);uploaded++;
            }
            catch(Exception ex) when(ex is not OperationCanceledException){messages.Add($"{Path.GetFileName(file.FileName)}：{Error(ex)}");}
        }
        if(ajax)return Json(new{ok=uploaded>0,uploaded,messages,message=uploaded==0?string.Join("；",messages):null});
        if(uploaded>0)TempData["OpeningSuccess"]=$"已保存 {uploaded} 張圖片，狀態為待辨識。尚未呼叫 AI，也未建立盤點明細。";
        if(messages.Count>0)TempData["OpeningError"]=string.Join("；",messages);
        return RedirectToAction(nameof(Index),new{batchId});
    }
    [HttpGet]public async Task<IActionResult> Image(int batchId,int imageId,CancellationToken ct)
    {
        try
        {
            var image=await service.ReadImageAsync(batchId,imageId,ct,UserId,HttpContext.Connection.RemoteIpAddress?.ToString(),Request.Headers.UserAgent.ToString());
            Response.Headers["Cache-Control"]="private, no-store";Response.Headers["X-Content-Type-Options"]="nosniff";
            image.Content.Position=0;return File(image.Content,image.ContentType);
        }
        catch(Exception ex) when(ex is not OperationCanceledException){logger.LogWarning(ex,"Opening image read failed {ImageId}",imageId);return NotFound("無法取得此批次的原始圖片。");}
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy=OpeningBatchPermissions.Edit)]public async Task<IActionResult> Recognize(int batchId,List<int> images,string provider,bool replaceResults,CancellationToken ct)
    {
        try
        {
            if(!ModelState.IsValid)return BadRequest(new{ok=false,message="圖片選取資料格式無效。"});
            var result=await service.RecognizeAsync(batchId,images,provider,replaceResults,UserId,ct);
            return Json(new{ok=true,results=result});
        }
        catch(Exception ex) when(ex is not OperationCanceledException){return BadRequest(new{ok=false,message=Error(ex)});}
    }
    [HttpGet]public async Task<IActionResult> Preview(int batchId,List<int> images,int page=1,CancellationToken ct=default)
    {
        try
        {
            var preview=await service.PreviewAsync(batchId,images,ct);ViewBag.Page=Math.Clamp(page,1,Math.Max(1,(preview.Rows.Count+19)/20));return View(preview);
        }
        catch(Exception ex) when(ex is not OperationCanceledException){TempData["OpeningError"]=Error(ex);return RedirectToAction(nameof(Index),new{batchId});}
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy=OpeningBatchPermissions.Edit)]public async Task<IActionResult> Save(int batchId,List<int> images,List<OpeningImageCandidateEdit> candidates,int page,CancellationToken ct)
    {
        try
        {
            if(!ModelState.IsValid)throw new InvalidOperationException("候選資料格式錯誤，請重新開啟 Preview。");
            await service.SaveCandidatesAsync(batchId,candidates,UserId,ct);TempData["OpeningSuccess"]="本頁候選資料已儲存並標記人工確認；仍未匯入 Draft。";
        }
        catch(Exception ex) when(ex is not OperationCanceledException){TempData["OpeningError"]=Error(ex);}
        return PreviewRedirect(batchId,images,page);
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy=OpeningBatchPermissions.Edit)]public async Task<IActionResult> Import(int batchId,List<OpeningImageSelection> images,bool includeWarnings,bool confirmed,CancellationToken ct)
    {
        try
        {
            if(!ModelState.IsValid)throw new InvalidOperationException("匯入選取資料格式錯誤，請重新預覽。");
            var result=await service.ImportAsync(batchId,images,includeWarnings,confirmed,UserId,ct);
            TempData["OpeningSuccess"]=$"圖片匯入完成：圖片 {result.Images} 張，Draft 明細 {result.Imported} 筆，Warning {result.Warnings} 筆，人工排除 {result.Excluded} 筆。尚未正式入庫。";
            return RedirectToAction("Details","OpeningBalances",new{id=result.BatchId});
        }
        catch(Exception ex) when(ex is not OperationCanceledException){TempData["OpeningError"]=Error(ex);return PreviewRedirect(batchId,images.Select(x=>x.Id).ToArray());}
    }
}
