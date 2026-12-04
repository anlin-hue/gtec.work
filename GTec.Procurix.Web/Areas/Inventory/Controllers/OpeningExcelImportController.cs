using GTec.Procurix.Web.Infrastructure.Mvc;
using GTec.Procurix.Web.Areas.Inventory.Models;
using System.Security.Claims;
using GTec.Application.Inventory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Services.Inventory;
namespace GTec.Procurix.Web.Areas.Inventory.Controllers;

[Area("Inventory"),Authorize(Policy="Inventory.Foundation.Manage"),Route("Inventory/OpeningExcelImport/[action]")]
public sealed class OpeningExcelImportController(IOpeningExcelImportService service,ILogger<OpeningExcelImportController> logger,IExcelCollectionDeleteService deletion,IAuthorizationService authorization,
    ApplicationDbContext db,OpeningSourceDeletionService sources):Controller
{
    [HttpGet] public async Task<IActionResult> Index(string? keyword,int page=1,int size=20,CancellationToken ct=default)
    {
        ViewBag.Keyword=keyword;
        var model=await service.CollectionsAsync(keyword,page,size,ct);
        var canDelete=(await authorization.AuthorizeAsync(User,"Inventory.ExcelCollection.Delete")).Succeeded;
        ViewData["ExcelCollectionDeletePermission"]=canDelete;
        var eligible=new HashSet<int>();
        if(canDelete) foreach(var row in model.Rows)
        {
            try { if((await deletion.PreviewAsync(row.Id,ct)).CanDelete) eligible.Add(row.Id); }
            catch(ExcelCollectionDeleteConflict) { /* Removed concurrently: never offer Delete. */ }
        }
        ViewData["ExcelCollectionDeletableIds"]=eligible;
        return View(model);
    }
    [HttpPost,ValidateAntiForgeryToken,RequestSizeLimit(11*1024*1024),RequestFormLimits(MultipartBodyLengthLimit=11*1024*1024)]
    public async Task<IActionResult> Collect(IFormFile? file,CancellationToken ct)
    {
        var requestClock=System.Diagnostics.Stopwatch.StartNew();
        var traceId=HttpContext.TraceIdentifier;
        var activityId=System.Diagnostics.Activity.Current?.TraceId.ToString();
        logger.LogInformation("ExcelCollection Stage=RequestReceived ElapsedMs=0 TraceId={TraceId} ActivityId={ActivityId}",traceId,activityId);
        Response.OnCompleted(()=>
        {
            logger.LogInformation("ExcelCollection Stage=ResponseReturned ElapsedMs={ElapsedMs} TraceId={TraceId} ActivityId={ActivityId}",
                requestClock.Elapsed.TotalMilliseconds,traceId,activityId);
            return Task.CompletedTask;
        });
        if(Request.Form.Files.Count!=1)ModelState.AddModelError("file","一次只允許上傳一個 .xlsx 檔案。");
        else if(file is null||file.Length==0)ModelState.AddModelError("file","請選擇 .xlsx 檔案。");
        else if(file.Length>10*1024*1024||!string.Equals(Path.GetExtension(file.FileName),".xlsx",StringComparison.OrdinalIgnoreCase))ModelState.AddModelError("file","只支援單一 .xlsx，最大 10 MB。");
        else if(Path.GetFileName(file.FileName.Replace('\\','/')).Length>200)ModelState.AddModelError("file","檔名不可超過 200 字元。");
        if(!ModelState.IsValid)return UnprocessableEntity(new{fieldErrors=new{file=ModelState["file"]!.Errors[0].ErrorMessage}});
        try
        {
            await using var stream=file!.OpenReadStream();
            var id=await service.CollectAsync(file.FileName,stream,UserId,ct);
            TempData["ExcelCollectionToast"]="Excel 收集完成；請查看資料列與驗證結果。";
            return Json(new{redirect=Url.Action(nameof(SessionDetails),new{id})+"#collection-result"});
        }
        catch(Exception ex) when(ex is not OperationCanceledException){return this.TechnicalError(ex);}
    }
    [HttpGet] public IActionResult Template()
    {
        try{return File(service.CollectionTemplate(),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","661_Excel資料收集空白範本.xlsx");}
        catch(Exception ex) when(ex is not OperationCanceledException){return this.TechnicalError(ex);}
    }
    [HttpGet] public async Task<IActionResult> SessionDetails(int id,int page=1,int size=20,string? status=null,CancellationToken ct=default)
    {
        try
        {
            var model=await service.CollectionAsync(id,ct);size=new[]{10,20,50,100}.Contains(size)?size:20;
            var rows=model.Data.Rows.Where(x=>status is not ("Success" or "Warning" or "Error")||x.ValidationStatus==status).ToList();
            page=Math.Clamp(page,1,Math.Max(1,(int)Math.Ceiling(rows.Count/(double)size)));
            ViewBag.Rows=rows.Skip((page-1)*size).Take(size).ToArray();ViewBag.RowTotal=rows.Count;ViewBag.Page=page;ViewBag.Size=size;ViewBag.Status=status;
            var canDelete=(await authorization.AuthorizeAsync(User,"Inventory.ExcelCollection.Delete")).Succeeded;
            ViewData["ExcelCollectionDeletePermission"]=canDelete;
            if(canDelete && (await deletion.PreviewAsync(id,ct)).CanDelete) ViewData["ExcelCollectionDeleteId"]=id;
            return View(model);
        }
        catch(KeyNotFoundException){return NotFound();}
    }
    [HttpGet] public async Task<IActionResult> Original(int id,CancellationToken ct)
    {
        try{var result=await service.CollectionOriginalAsync(id,UserId,ct);return File(result.Content,result.ContentType,result.FileName);}
        catch(Exception ex) when(ex is not OperationCanceledException){return this.TechnicalError(ex);}
    }
    [HttpGet] public async Task<IActionResult> Errors(int id,CancellationToken ct)
    {
        try{return File(await service.CollectionErrorsAsync(id,ct),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",$"661_Excel錯誤資料_{id}.xlsx");}
        catch(Exception ex) when(ex is not OperationCanceledException){return this.TechnicalError(ex);}
    }
    [HttpGet,Authorize(Policy="Inventory.ExcelCollection.Delete")]
    public async Task<IActionResult> DeletePreview(int id,CancellationToken ct)
    {
        Response.Headers.CacheControl="no-store";
        try { return Json(await deletion.PreviewAsync(id,ct)); }
        catch(ExcelCollectionDeleteConflict ex) { return Conflict(new {canDelete=false,reason=ex.Message}); }
        catch(Exception ex) when(ex is not OperationCanceledException) { return this.TechnicalError(ex); }
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy="Inventory.ExcelCollection.Delete")]
    public async Task<IActionResult> DeleteSession(int id,string version,CancellationToken ct)
    {
        try
        {
            await deletion.DeleteAsync(id,version,UserId,HttpContext.TraceIdentifier,ct);
            TempData["ExcelCollectionToast"]="Session 已刪除。";
            return Json(new {redirect=Url.Action(nameof(Index))+"#excel-session-list"});
        }
        catch(ExcelCollectionDeleteConflict ex) { return Conflict(new {canDelete=false,reason=ex.Message}); }
        catch(Exception ex) when(ex is not OperationCanceledException) { return this.TechnicalError(ex); }
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy="Inventory.ExcelCollection.Delete")]
    public async Task<IActionResult> RetryDeleteCleanup(int auditId,CancellationToken ct)
    {
        try { var cleared=await deletion.RetryCleanupAsync(auditId,UserId,HttpContext.TraceIdentifier,ct);return Json(new {success=true,cleanupSucceeded=cleared}); }
        catch(ExcelCollectionDeleteConflict ex) { return Conflict(new {reason=ex.Message}); }
        catch(Exception ex) when(ex is not OperationCanceledException) { return this.TechnicalError(ex); }
    }
    private string UserId=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new InvalidOperationException("請重新登入。");
    private string Error(Exception ex)
    {
        logger.LogWarning(ex,"Opening Excel import failed for {UserId}",User.FindFirstValue(ClaimTypes.NameIdentifier));
        return OpeningPresentation.Error(ex,"匯入處理失敗，請返回批次確認狀態；詳細原因已記錄供管理員查詢。");
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy=OpeningBatchPermissions.Edit),RequestSizeLimit(11*1024*1024),RequestFormLimits(MultipartBodyLengthLimit=11*1024*1024)]
    public async Task<IActionResult> Upload(int batchId,IFormFile? file,bool allowDuplicate,CancellationToken ct,string? provider=null)
    {
        try
        {
            if(file is null||file.Length==0)throw new InvalidOperationException("請選擇 .xlsx 或 .pdf 檔案。");
            if(file.Length>10*1024*1024)throw new InvalidOperationException("檔案不可超過 10 MB。");
            await using var stream=file.OpenReadStream();
            var token=Path.GetExtension(file.FileName).Equals(".pdf",StringComparison.OrdinalIgnoreCase)
                ?await service.UploadPdfAsync(batchId,file.FileName,stream,UserId,provider,ct,allowDuplicate)
                :await service.UploadAsync(batchId,file.FileName,stream,UserId,ct,allowDuplicate);
            return RedirectToAction(nameof(Mapping),new{token});
        }
        catch(Exception ex) when(ex is not OperationCanceledException){TempData["OpeningError"]=Error(ex);return RedirectToAction("Details","OpeningBalances",new{id=batchId});}
    }
    [HttpGet,Authorize(Policy=OpeningBatchPermissions.Edit)]public async Task<IActionResult> Mapping(string token,CancellationToken ct)
    {
        try{return View(await service.SessionAsync(token,UserId,ct));}
        catch(Exception ex) when(ex is not OperationCanceledException){TempData["OpeningError"]=Error(ex);return RedirectToAction("Index","OpeningBalances");}
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy=OpeningBatchPermissions.Edit)]public async Task<IActionResult> RetrySource(int batchId,int documentId,string? provider,CancellationToken ct)
    {
        try
        {
            var token=await service.ParseSourceAsync(batchId,documentId,UserId,ct,provider);
            return RedirectToAction(nameof(Mapping),new{token});
        }
        catch(Exception ex) when(ex is not OperationCanceledException){TempData["OpeningError"]=Error(ex);}
        return RedirectToAction("Details","OpeningBalances",new{id=batchId});
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy=OpeningBatchPermissions.Edit)]public async Task<IActionResult> CancelSourceParse(int batchId,int documentId,CancellationToken ct)
    {
        try{await service.CancelSourceParseAsync(batchId,documentId,ct);TempData["OpeningSuccess"]="已取消解析，原始文件仍保留。";}
        catch(Exception ex) when(ex is not OperationCanceledException){TempData["OpeningError"]=Error(ex);}
        return RedirectToAction("Details","OpeningBalances",new{id=batchId});
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy=OpeningBatchPermissions.Edit)]public async Task<IActionResult> Configure(string token,string sheetName,int headerRow,CancellationToken ct)
    {
        try{await service.ConfigureAsync(token,sheetName,headerRow,UserId,ct);}
        catch(Exception ex) when(ex is not OperationCanceledException){TempData["OpeningError"]=Error(ex);}
        return RedirectToAction(nameof(Mapping),new{token});
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy=OpeningBatchPermissions.Edit)]public async Task<IActionResult> SelectWorksheets(string token,string[] worksheets,CancellationToken ct)
    {
        try{await service.SelectWorksheetsAsync(token,worksheets,UserId,ct);}
        catch(Exception ex) when(ex is not OperationCanceledException){TempData["OpeningError"]=Error(ex);}
        return RedirectToAction(nameof(Mapping),new{token});
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy=OpeningBatchPermissions.Edit)]public async Task<IActionResult> Map(string token,List<OpeningExcelMap> mapping,CancellationToken ct)
    {
        try{await service.PreviewAsync(token,mapping,UserId,ct);return RedirectToAction(nameof(Preview),new{token});}
        catch(Exception ex) when(ex is not OperationCanceledException){TempData["OpeningError"]=Error(ex);return RedirectToAction(nameof(Mapping),new{token});}
    }
    [HttpGet,Authorize(Policy=OpeningBatchPermissions.Edit)]public async Task<IActionResult> Preview(string token,int page=1,CancellationToken ct=default)
    {
        try
        {
            var model=await service.PreviewAsync(token,null,UserId,ct);
            var current=model.Session;
            if(current.SourceDocumentId.HasValue && (await authorization.AuthorizeAsync(User,OpeningBatchPermissions.Delete)).Succeeded)
            {
                var sheet=current.PageNumber.HasValue?null:current.SheetName;
                var options=await (from source in db.OpeningBalanceSourceDocuments.AsNoTracking()
                    join file in db.FileMasters.AsNoTracking() on source.FileMasterId equals file.Id
                    where source.OpeningBalanceBatchId==current.BatchId && source.Id!=current.SourceDocumentId && source.DeletedAt==null &&
                        source.DocumentType==current.DocumentType && db.OpeningBalanceSourceRows.Any(x=>x.SourceDocumentId==source.Id &&
                            x.PageNumber==current.PageNumber && x.WorksheetName==sheet)
                    orderby source.Id descending
                    select new {source.Id,file.OriginalFileName}).Take(50).ToListAsync(ct);
                var list=new List<OpeningReplacementOption>();
                foreach(var option in options)
                {
                    var (_,version)=await sources.PreviewAsync(option.Id,ct);
                    list.Add(new(option.Id,option.OriginalFileName,version));
                }
                ViewData["OpeningReplacementOptions"]=list;
            }
            ViewBag.Page=Math.Clamp(page,1,Math.Max(1,(int)Math.Ceiling(model.Rows.Count/50d)));return View(model);
        }
        catch(Exception ex) when(ex is not OperationCanceledException){TempData["OpeningError"]=Error(ex);return RedirectToAction(nameof(Mapping),new{token});}
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy=OpeningBatchPermissions.Edit)]public async Task<IActionResult> Confirm(string token,int revision,bool includeWarnings,CancellationToken ct,string? replaceSource=null)
    {
        try
        {
            int? documentId=null;
            string? version=null;
            if(!string.IsNullOrWhiteSpace(replaceSource))
            {
                if(!(await authorization.AuthorizeAsync(User,OpeningBatchPermissions.Delete)).Succeeded)return Forbid();
                var parts=replaceSource.Split(':',2);
                if(parts.Length!=2 || !int.TryParse(parts[0],out var parsed))throw new InvalidOperationException("取代來源識別無效。");
                documentId=parsed;
                version=parts[1];
            }
            var session=await service.SessionAsync(token,UserId,ct);
            var result=await service.ConfirmAsync(token,revision,includeWarnings,UserId,ct,documentId,version);
            TempData["OpeningSuccess"]=$"已建立 {result.Imported} 筆草稿，包含 {result.Warnings} 筆警告及 {result.Errors} 筆待補正資料。請核對明細後再放行。";
            if(session.OtherWorksheets.FirstOrDefault() is { } next)
                return RedirectToAction(nameof(Mapping),new{token=next.Token});
            return RedirectToAction("Details","OpeningBalances",new{id=result.BatchId});
        }
        catch(Exception ex) when(ex is not OperationCanceledException){TempData["OpeningError"]=Error(ex);return RedirectToAction(nameof(Preview),new{token});}
    }
}
