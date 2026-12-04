using Microsoft.Extensions.Localization;
using GTec.Procurix.Web.Inventory;
using System.Globalization;
using System.Security.Claims;
using GTec.Application.Inventory;
using GTec.Application.Inventory.Capture;
using GTec.Domain.Inventory;
using GTec.Application.Storage.Interfaces;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Services.Inventory;
using GTec.Procurix.Web.Areas.Inventory.Models;
using GTec.Procurix.Web.Infrastructure.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
namespace GTec.Procurix.Web.Areas.Inventory.Controllers;
[Area("Inventory"),Authorize(Policy="Inventory.Foundation.Manage"),Route("Inventory/OpeningBalances/[action]")]
public sealed class OpeningBalancesController(IInventoryFoundationService service,IInventoryOpeningQueryService query,ApplicationDbContext db,IMaterialMatchingService matching,ILogger<OpeningBalancesController> logger,IStringLocalizer<InventoryResource> text,IFileStorageAppService files,OpeningSourceDeletionService sourceDeletion,IAuthorizationService authorization):Controller
{
    private string? UserId=>User.FindFirstValue(ClaimTypes.NameIdentifier);
    private async Task<bool> CanAsync(string permission)=>(await authorization.AuthorizeAsync(User,permission)).Succeeded;
    private static DateTime Date(string date)=>DateTime.TryParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var value)?value:throw new InvalidOperationException("請選擇有效入庫日期。");
    private static byte[] Version(string value)
    {
        try{return Convert.FromBase64String(value);}catch(FormatException){throw new InvalidOperationException("資料版本不正確，請重新開啟頁面。");}
    }
    private bool BusinessError(Exception ex)
    {
        logger.LogWarning(ex,"Opening balance request failed for {UserId}",UserId);
        switch(ex)
        {
            case DbUpdateConcurrencyException:ModelState.AddModelError("","資料已更新，請重新開啟頁面再操作。");return true;
            case DbUpdateException:ModelState.AddModelError("","儲存失敗，整筆交易已回復；請檢查重複編號、序號及關聯資料。");return true;
            case SqlException:ModelState.AddModelError("","資料庫暫忙或交易失敗，整筆已回復；請重新查閱批次狀態。");return true;
            case InventoryStorageException storageError:ModelState.AddModelError("",text["Capture.Validation."+storageError.Code,storageError.Arguments].Value);return true;
            case InvalidOperationException:ModelState.AddModelError("",OpeningPresentation.Error(ex,"資料檢查未完成，請返回批次重新檢查；詳細原因已記錄。"));return true;
            case OperationCanceledException:return false;
            default:ModelState.AddModelError("","操作失敗，請重新查閱批次狀態；詳細原因已記錄供管理員查詢。");return true;
        }
    }
    [HttpGet, HttpGet("/Inventory/OpeningBalances")]public async Task<IActionResult> Index(OpeningBatchFilter filter,CancellationToken ct)
    {
        ViewBag.Filter=filter;ViewBag.WarehouseText=await db.Warehouses.Where(x=>x.Id==filter.WarehouseId).Select(x=>x.WarehouseCode+" / "+x.WarehouseName).FirstOrDefaultAsync(ct)??"";
        ViewData["OpeningCanCreate"]=await CanAsync(OpeningBatchPermissions.Create);
        ViewData["OpeningCanDelete"]=await CanAsync(OpeningBatchPermissions.Delete);
        ViewData["OpeningCanEdit"]=await CanAsync(OpeningBatchPermissions.Edit);
        ViewBag.ArchivedCleanup=await (from source in db.OpeningBalanceSourceDocuments.AsNoTracking()
            join file in db.FileMasters.AsNoTracking() on source.FileMasterId equals file.Id
            where source.RemovedBatchId.HasValue && source.CleanupPending
            orderby source.Id
            select new OpeningArchivedCleanup(source.RemovedBatchId!.Value,source.Id,file.OriginalFileName)).Take(50).ToListAsync(ct);
        return View(await query.BatchesAsync(filter,ct));
    }
    [HttpGet]public async Task<IActionResult> Details(int id,[FromServices] IOpeningImageAiRecognizer ai,int pageIndex=1,int pageSize=20,CancellationToken ct=default,string? itemFilter=null,int? itemId=null)
    {
        // Discard legacy report payloads on requests small enough to reach MVC.
        // A request already rejected with HTTP 431 requires browser cookie cleanup once.
        TempData.Remove("OpeningValidation");
        var row=await query.DetailAsync(id,pageIndex,pageSize,ct,itemFilter);
        if(row is null)return NotFound();
        if(itemId is > 0 && await db.OpeningBalanceItems.AsNoTracking().AnyAsync(i=>i.Id==itemId && i.OpeningBalanceBatchId==id,ct))
            ViewData["OpeningSelectedItemId"]=itemId;
        row.CanEdit=await CanAsync(OpeningBatchPermissions.Edit);
        row.CanConfirm=await CanAsync(OpeningBatchPermissions.Confirm);
        row.CanPost=await CanAsync(OpeningBatchPermissions.Post);
        row.CanDelete=await CanAsync(OpeningBatchPermissions.Delete);
        if(row.Batch.Status is "Posted" or "Reversed")
        {
            var targetId=id.ToString(CultureInfo.InvariantCulture);
            row.AuditHistory=await db.AuditLogs.AsNoTracking()
                .Where(x=>x.TargetType=="OpeningBalanceBatch" && x.TargetId==targetId &&
                    (x.Action=="Inventory.OpeningPosted" || x.Action=="Inventory.OpeningReversed"))
                .OrderByDescending(x=>x.Id).Select(x=>new OpeningBatchAuditSummary(x.Action,x.ActorUserName,x.OccurredAt,x.Summary)).ToListAsync(ct);
        }
        if(row.Batch.Status=="Draft")
        {
            if(row.CanEdit)row.DocumentVisionProviders=await ai.ProvidersAsync(ct);
            if(row.CanDelete)row.DeleteVersion=await sourceDeletion.BatchVersionAsync(row.Batch,ct);
        }
        var actor=UserId;
        var now=DateTime.UtcNow;
        row.SourceDocuments=await (from source in db.OpeningBalanceSourceDocuments.AsNoTracking()
            join file in db.FileMasters.AsNoTracking() on source.FileMasterId equals file.Id
            where source.OpeningBalanceBatchId==id && (source.DeletedAt==null && file.IsActive || source.CleanupPending)
            orderby source.Id
            select new OpeningSourceDocumentSummary(source.Id,file.OriginalFileName,source.DocumentType,source.CreatedAt,
                db.OpeningBalanceSourceRows.Count(x=>x.SourceDocumentId==source.Id),source.CleanupPending,source.ParseStatus,source.ParseError,
                db.OpeningBalanceExcelImports.Where(x=>x.SourceDocumentId==source.Id && x.CreatedBy==actor && x.Status!="Completed" && x.ExpiresAt>now)
                    .OrderBy(x=>x.Id).Select(x=>x.SessionKey).FirstOrDefault(),
                db.OpeningBalanceImages.Where(x=>x.FileMasterId==file.Id && x.OpeningBalanceBatchId==id)
                    .Select(x=>(int?)x.Id).FirstOrDefault())).ToListAsync(ct);
        return View(row);
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy=OpeningBatchPermissions.Post)]
    public async Task<IActionResult> Reverse(int id,string reason,CancellationToken ct)
    {
        try
        {
            await service.ReverseAsync(id,reason,UserId,ct);
            TempData["OpeningSuccess"]="已完成沖銷，原始收據、交易與文件均保留。";
        }
        catch(Exception ex) when(BusinessError(ex)){TempData["OpeningError"]=ModelState[string.Empty]?.Errors.FirstOrDefault()?.ErrorMessage;}
        return RedirectToAction(nameof(Details),new{id});
    }
    [HttpGet]public async Task<IActionResult> PreviewSourcePdf(int batchId,int documentId,[FromServices] PdfPreviewStore preview,CancellationToken ct)
    {
        var objectName=await (from source in db.OpeningBalanceSourceDocuments.AsNoTracking()
            join file in db.FileMasters.AsNoTracking() on source.FileMasterId equals file.Id
            where source.Id==documentId && source.OpeningBalanceBatchId==batchId && source.DocumentType=="PDF" &&
                source.DeletedAt==null && file.IsActive
            select file.ObjectName).SingleOrDefaultAsync(ct);
        if(objectName is null)return NotFound();
        try
        {
            var result=await files.DownloadAsync(objectName,UserId,HttpContext.Connection.RemoteIpAddress?.ToString(),Request.Headers.UserAgent.ToString(),ct);
            var token=await preview.SaveAsync(File(result.Content,"application/pdf",result.FileName),UserId,ct);
            return RedirectToAction("Index","PdfViewer",new{area="",token});
        }
        catch(InvalidOperationException ex)
        {
            logger.LogWarning(ex,"Opening source PDF {DocumentId} could not be previewed",documentId);
            return NotFound("無法預覽來源 PDF。");
        }
    }
    [HttpGet]public async Task<IActionResult> SourceDocument(int batchId,int documentId,CancellationToken ct)
    {
        var objectName=await (from source in db.OpeningBalanceSourceDocuments.AsNoTracking()
            join file in db.FileMasters.AsNoTracking() on source.FileMasterId equals file.Id
            where source.Id==documentId && source.OpeningBalanceBatchId==batchId && source.DeletedAt==null && file.IsActive
            select file.ObjectName).SingleOrDefaultAsync(ct);
        if(objectName is null)return NotFound();
        Response.Headers.CacheControl="no-store";
        try
        {
            var fileResult=await files.DownloadAsync(objectName,UserId,HttpContext.Connection.RemoteIpAddress?.ToString(),Request.Headers.UserAgent.ToString(),ct);
            return File(fileResult.Content,fileResult.ContentType,fileResult.FileName);
        }
        catch(InvalidOperationException ex)
        {
            logger.LogWarning(ex,"Opening source document {DocumentId} could not be opened",documentId);
            return NotFound("無法讀取來源文件。");
        }
    }
    [HttpGet]public async Task<IActionResult> PreviewSourceExcel(int batchId,int documentId,string? worksheet,int page,int? rowNumber,
        [FromServices] IOpeningExcelImportService imports,CancellationToken ct)
    {
        var objectName=await (from source in db.OpeningBalanceSourceDocuments.AsNoTracking()
            join file in db.FileMasters.AsNoTracking() on source.FileMasterId equals file.Id
            where source.Id==documentId && source.OpeningBalanceBatchId==batchId && source.DocumentType=="Excel" &&
                source.DeletedAt==null && file.IsActive
            select file.ObjectName).SingleOrDefaultAsync(ct);
        if(objectName is null)return NotFound();
        Response.Headers.CacheControl="no-store";
        try
        {
            var file=await files.DownloadAsync(objectName,UserId,HttpContext.Connection.RemoteIpAddress?.ToString(),Request.Headers.UserAgent.ToString(),ct);
            await using var content=file.Content;
            return View(await imports.OriginalWorksheetAsync(content,batchId,documentId,worksheet,page,rowNumber,ct));
        }
        catch(InvalidOperationException ex)
        {
            logger.LogWarning(ex,"Opening source workbook {DocumentId} could not be previewed",documentId);
            return NotFound("無法預覽來源 Excel。");
        }
    }
    [HttpGet,Authorize(Policy=OpeningBatchPermissions.Delete)]public async Task<IActionResult> ConfirmSourceDeletion(int batchId,int documentId,CancellationToken ct)
    {
        var source=await (from document in db.OpeningBalanceSourceDocuments.AsNoTracking()
            join batch in db.OpeningBalanceBatches.AsNoTracking() on document.OpeningBalanceBatchId equals batch.Id
            join file in db.FileMasters.AsNoTracking() on document.FileMasterId equals file.Id
            where batch.Id==batchId && batch.Status=="Draft" && document.Id==documentId && document.DeletedAt==null
            select new OpeningSourceDeletionModel(batchId,documentId,file.OriginalFileName)).SingleOrDefaultAsync(ct);
        if(source is null)return NotFound();
        (source.DraftIds,source.Version)=await sourceDeletion.PreviewAsync(documentId,ct);
        return View(source);
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy=OpeningBatchPermissions.Delete)]public async Task<IActionResult> DeleteSource(int batchId,int documentId,string version,CancellationToken ct)
    {
        try
        {
            var done=await sourceDeletion.DeleteAsync(batchId,documentId,version,UserId,ct);
            TempData[done?"OpeningSuccess":"OpeningError"]=done?"已移除來源及關聯草稿。":"已移除關聯草稿，實體檔案待重試清理。";
        }
        catch(Exception ex) when(BusinessError(ex)){TempData["OpeningError"]=ModelState[string.Empty]?.Errors.FirstOrDefault()?.ErrorMessage;}
        return RedirectToAction(nameof(Details),new{id=batchId});
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy=OpeningBatchPermissions.Delete)]public async Task<IActionResult> RetrySourceCleanup(int batchId,int documentId,CancellationToken ct)
    {
        try
        {
            var done=await sourceDeletion.RetryAsync(batchId,documentId,UserId,ct);
            TempData[done?"OpeningSuccess":"OpeningError"]=done?"來源檔案已清理。":"檔案仍待清理，請稍後重試。";
        }
        catch(Exception ex) when(BusinessError(ex)){TempData["OpeningError"]=ModelState[string.Empty]?.Errors.FirstOrDefault()?.ErrorMessage;}
        return await db.OpeningBalanceBatches.AnyAsync(x=>x.Id==batchId,ct)
            ?RedirectToAction(nameof(Details),new{id=batchId})
            :RedirectToAction(nameof(Index));
    }
    [HttpGet]public async Task<IActionResult> Edit(int? id,CancellationToken ct)
    {
        if(!await CanAsync(id.HasValue?OpeningBatchPermissions.Edit:OpeningBatchPermissions.Create))return Forbid();
        var model=new OpeningBatchEditModel {IsCreatePage=!id.HasValue,Date=TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,TimeZoneInfo.FindSystemTimeZoneById("Asia/Taipei")).ToString("yyyy-MM-dd")};
        if(id.HasValue)
        {
            var b=await db.OpeningBalanceBatches.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);if(b is null)return NotFound();
            if(b.Status!="Draft")return RedirectToAction(nameof(Details),new {id});
            model=new() {Id=b.Id,Code=b.BatchCode,Name=b.BatchName,WarehouseId=b.WarehouseId,Type=b.BatchType,Date=b.OpeningDate.ToString("yyyy-MM-dd"),Remarks=b.Remarks,Version=Convert.ToBase64String(b.RowVersion)};
        }
        model.IsCreatePage=model.Id==0;
        model.NameCustomized=model.Id>0;model.NextStep="basic";
        if(model.Id==0)model.Name=await DefaultBatchName(model,ct);
        ViewBag.BatchStatus=model.Id==0?"Draft":await db.OpeningBalanceBatches.Where(x=>x.Id==model.Id).Select(x=>x.Status).FirstOrDefaultAsync(ct);
        await HeaderLabel(model,ct);return View(model);
    }
    [HttpPost,ValidateAntiForgeryToken]public async Task<IActionResult> Edit(OpeningBatchEditModel model,CancellationToken ct)
    {
        if(!await CanAsync(model.Id==0?OpeningBatchPermissions.Create:OpeningBatchPermissions.Edit))return Forbid();
        if(model.Id==0)
        {
            model.IsCreatePage=true;
            // Client code is preview-only; never accept a posted batch number.
            model.Code="";ModelState.Remove(nameof(model.Code));
            ModelState.Remove(nameof(model.Version));
            if(!model.NameCustomized){model.Name=await DefaultBatchName(model,ct);ModelState.Remove(nameof(model.Name));}
        }
        if(!DateTime.TryParseExact(model.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))
            ModelState.AddModelError(nameof(model.Date),"請選擇有效入庫日期。");
        if(!await db.Warehouses.AnyAsync(x=>x.Id==model.WarehouseId&&x.IsActive,ct))ModelState.AddModelError(nameof(model.WarehouseId),"請選擇啟用的倉庫。");
        if(!await db.CommonCodes.AnyAsync(x=>x.CodeType==GTec.Domain.Inventory.InventoryCodes.ReceiptSourceCodeType&&x.Code==model.Type&&x.IsActive,ct))ModelState.AddModelError(nameof(model.Type),"請選擇啟用的入庫來源。");
        if(model.Id>0)
        {
            var existing=await db.OpeningBalanceBatches.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==model.Id,ct);
            if(existing is null)return NotFound();
            if(model.IsCreatePage&&!existing.BatchCode.StartsWith("RCV-",StringComparison.Ordinal))model.IsCreatePage=false;
            if(model.IsCreatePage||existing.BatchCode.StartsWith("RCV-",StringComparison.Ordinal)){model.Code=existing.BatchCode;ModelState.Remove(nameof(model.Code));}
            if(string.IsNullOrWhiteSpace(model.Code))ModelState.AddModelError(nameof(model.Code),"請填寫批次編號。");
            var status=existing.Status;
            if(status is null)return NotFound();
            if(status!="Draft"){TempData["OpeningError"]="此批次目前為唯讀；請先撤回確認。";return RedirectToAction(nameof(Details),new{id=model.Id});}
        }
        if(ModelState.IsValid)
        {
            try
            {
                var request=new CreateOpeningBatchRequest(model.WarehouseId,model.Code,model.Name,model.Type,Date(model.Date),model.Remarks,AutoNumber:model.Id==0,AutoName:model.Id==0&&!model.NameCustomized);
                var id=model.Id;
                if(id==0)id=(await service.CreateBatchAsync(request,UserId,ct)).Id;
                else await service.UpdateBatchAsync(id,request,Version(model.Version),UserId,ct);
                TempData["OpeningSuccess"]="批次入庫已儲存，尚未入庫。";
                return RedirectToAction(nameof(Details),new {id});
            }
            catch(Exception ex) when(BusinessError(ex)){}
        }
        ViewBag.BatchStatus=model.Id==0?"Draft":await db.OpeningBalanceBatches.AsNoTracking().Where(x=>x.Id==model.Id).Select(x=>x.Status).FirstOrDefaultAsync(ct);
        if(model.Id>0&&(string?)ViewBag.BatchStatus!="Draft")return RedirectToAction(nameof(Details),new{id=model.Id});
        FormOperationToast();
        model.NextStep="basic";ModelState.Remove(nameof(model.NextStep));
        await HeaderLabel(model,ct);return View(model);
    }
    private async Task<string> DefaultBatchName(OpeningBatchEditModel model,CancellationToken ct)
    {
        var source=await db.CommonCodes.AsNoTracking().Where(x=>x.CodeType==GTec.Domain.Inventory.InventoryCodes.ReceiptSourceCodeType&&x.Code==model.Type&&x.IsActive).Select(x=>x.Name).FirstOrDefaultAsync(ct)??"一般入庫";
        if(model.WarehouseId>0&&DateTime.TryParseExact(model.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date))
        {
            try{return(await service.PreviewBatchAsync(new(model.WarehouseId,"","",model.Type,date),ct)).Name;}
            catch(InvalidOperationException) { }
        }
        return source+"－"+(DateTime.TryParseExact(model.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day)?day.ToString("yyyy/MM/dd"):model.Date);
    }
    [HttpGet]public async Task<IActionResult> BatchPreview(int warehouseId,string type,string date,CancellationToken ct)
    {
        if(!DateTime.TryParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day))return BadRequest();
        try
        {
            var preview=await service.PreviewBatchAsync(new(warehouseId,"","",type,day),ct);
            var warehouseText=await db.Warehouses.AsNoTracking().Where(x=>x.Id==warehouseId).Select(x=>x.WarehouseCode+" / "+x.WarehouseName).SingleAsync(ct);
            return Json(new{preview.Code,preview.Name,WarehouseText=warehouseText});
        }
        catch(InvalidOperationException){return BadRequest();}
    }
    private void FormOperationToast()
    {
        if(ModelState.TryGetValue("",out var state)&&state.Errors.Count>0)
        {
            TempData["OpeningError"]=string.Join(" ",state.Errors.Select(x=>x.ErrorMessage));ModelState.Remove("");
        }
    }
    [HttpGet]public async Task<IActionResult> Download(int id,CancellationToken ct)
    {
        try
        {
            var detail=await query.DetailAsync(id,1,100,ct);if(detail is null)return NotFound();
            using var book=new ClosedXML.Excel.XLWorkbook();var sheet=book.Worksheets.Add("入庫明細");
            var headers=new[]{"Batch No.","批次名稱","SKU","品名","規格","儲位","箱號","Lot","Serial","可用","待驗","損壞","報廢","Qty","Unit","Cost","狀態","驗證","檢查原因","備註"};
            for(var col=0;col<headers.Length;col++)sheet.Cell(1,col+1).Value=headers[col];
            var line=2;
            for(var page=1;page<=Math.Max(1,detail.Items.TotalPages);page++)
            {
                ct.ThrowIfCancellationRequested();
                var current=page==1?detail:await query.DetailAsync(id,page,100,ct);if(current is null)return NotFound();
                foreach(var row in current.Items.Items)
                {
                    var item=row.Item;string[] textValues={detail.Batch.BatchCode,detail.Batch.BatchName,row.Sku??"",row.Product??"",row.Specification??"",row.Location??"",row.Bin??"",row.Lot??"",item.SerialNumber??""};
                    for(var col=0;col<textValues.Length;col++)sheet.Cell(line,col+1).Value=textValues[col];
                    sheet.Cell(line,10).Value=item.AvailableQuantity;sheet.Cell(line,11).Value=item.PendingInspectionQuantity;
                    sheet.Cell(line,12).Value=item.DamagedQuantity;sheet.Cell(line,13).Value=item.ScrapQuantity;sheet.Cell(line,14).Value=item.CountedQuantity;
                    sheet.Cell(line,15).Value=row.Unit??"";if(item.UnitCost.HasValue)sheet.Cell(line,16).Value=item.UnitCost.Value;
                    sheet.Cell(line,17).Value=item.Status;sheet.Cell(line,18).Value=item.ValidationStatus;
                    sheet.Cell(line,19).Value=item.ValidationMessage??"";sheet.Cell(line,20).Value=item.SourceDescription??"";line++;
                }
            }
            sheet.Row(1).Style.Font.Bold=true;sheet.SheetView.FreezeRows(1);sheet.Columns().Width=20;
            using var stream=new MemoryStream();book.SaveAs(stream);
            return File(stream.ToArray(),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",$"{detail.Batch.BatchCode}_明細.xlsx");
        }
        catch(Exception ex) when(ex is not OperationCanceledException&&BusinessError(ex))
        {FormOperationToast();return RedirectToAction(nameof(Details),new{id});}
    }
    [HttpGet,Authorize(Policy=OpeningBatchPermissions.Edit)]public async Task<IActionResult> Item(int batchId,int? id,CancellationToken ct)
    {
        var batch=await db.OpeningBalanceBatches.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==batchId,ct);if(batch is null)return NotFound();
        if(batch.Status!="Draft")return RedirectToAction(nameof(Details),new {id=batchId});
        var model=new OpeningItemEditModel {BatchId=batchId};
        if(id.HasValue)
        {
            var i=await db.OpeningBalanceItems.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id && x.OpeningBalanceBatchId==batchId,ct);if(i is null)return NotFound();
            if(i.Status is not ("Draft" or "PendingReview" or "Confirmed"))return RedirectToAction(nameof(Details),new {id=batchId});
            model=new() {Id=i.Id,BatchId=batchId,ProductSkuId=i.ProductSkuId,LocationId=i.WarehouseLocationId,BinId=i.BinId,Available=i.AvailableQuantity,PendingInspection=i.PendingInspectionQuantity,Damaged=i.DamagedQuantity,Scrap=i.ScrapQuantity,UnitCost=i.UnitCost,SerialNumber=i.SerialNumber,Remark=i.SourceDescription,Version=Convert.ToBase64String(i.RowVersion)};
        }
        ViewData["OpeningCanViewProducts"]=await CanAsync("Product.Products.View");
        await ItemLabels(model,ct);return View(model);
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy=OpeningBatchPermissions.Edit)]public async Task<IActionResult> Item(OpeningItemEditModel model,CancellationToken ct)
    {
        var status=await db.OpeningBalanceBatches.Where(x=>x.Id==model.BatchId).Select(x=>x.Status).SingleOrDefaultAsync(ct);
        if(status is null)return NotFound();
        if(status!="Draft"){TempData["OpeningError"]="此批次目前為唯讀；請先撤回確認。";return RedirectToAction(nameof(Details),new{id=model.BatchId});}
        if(model.Id==0)ModelState.Remove(nameof(model.Version));
        if(ModelState.IsValid)
        {
            try
            {
                var r=new CreateOpeningItemRequest(model.BatchId,model.ProductSkuId,model.LocationId,model.Available,model.PendingInspection,model.Damaged,model.Scrap,model.UnitCost,model.SerialNumber,model.Remark,model.BinId);
                if(model.Id==0)await service.CreateItemAsync(r,UserId,ct);else await service.UpdateItemAsync(model.Id,r,Version(model.Version),UserId,ct);
                TempData["OpeningSuccess"]="入庫明細已儲存，尚未寫入正式庫存。";return RedirectToAction(nameof(Details),new {id=model.BatchId});
            }
            catch(Exception ex) when(BusinessError(ex)){}
        }
        var currentStatus=await db.OpeningBalanceBatches.AsNoTracking().Where(x=>x.Id==model.BatchId).Select(x=>x.Status).SingleOrDefaultAsync(ct);
        if(currentStatus!="Draft")return RedirectToAction(nameof(Details),new{id=model.BatchId});
        FormOperationToast();
        ViewData["OpeningCanViewProducts"]=await CanAsync("Product.Products.View");
        await ItemLabels(model,ct);return View(model);
    }
    [HttpPost,ValidateAntiForgeryToken]public async Task<IActionResult> Action(int id,string command,int? itemId,string? version,CancellationToken ct)
    {
        var permission=command switch
        {
            "Post"=>OpeningBatchPermissions.Post,
            "Cancel" or "DeleteItem" or "DeleteBatch"=>OpeningBatchPermissions.Delete,
            _=>OpeningBatchPermissions.Confirm
        };
        if(!await CanAsync(permission))
            return StatusCode(StatusCodes.Status403Forbidden,new {message="沒有執行此批次操作的權限。"});
        try
        {
            switch(command)
            {
                case "Check":
                    TempData.Remove("OpeningValidation");
                    var report=await service.CheckBatchAsync(id,UserId,ct);
                    TempData["OpeningSuccess"]=report.IsValid?"檢查完成：可確認入庫，成本未知僅為警告。":"檢查完成：有阻擋項目，請依明細訊息修正。";
                    if(report.IsValid && await db.OpeningBalanceItems.AnyAsync(x=>x.OpeningBalanceBatchId==id && x.Status=="PendingReview",ct))
                        TempData["OpeningSuccess"]="檢查完成：無阻擋驗證，但仍有待人工確認明細；請逐筆核對後確認。成本未知僅為警告。";
                    // Only the short message crosses the redirect. DetailAsync reads persisted
                    // batch counts and paged ValidationMessage values from the database.
                    break;
                case "Review":await service.SetBatchStatusAsync(id,"Reviewing",UserId,ct);TempData["OpeningSuccess"]="批次已進入審核中，尚未正式入庫。";break;
                case "ConfirmItem":
                    if(!itemId.HasValue || !await db.OpeningBalanceItems.AnyAsync(x=>x.Id==itemId && x.OpeningBalanceBatchId==id,ct))return NotFound();
                    await service.ConfirmItemsAsync(id,new Dictionary<int,byte[]>{{itemId.Value,Version(version??"")}},UserId,ct);
                    TempData["OpeningSuccess"]=$"明細 {itemId.Value} 已確認，尚未正式入庫。";break;
                case "Prepare":await service.PrepareBatchAsync(id,UserId,ct);TempData["OpeningSuccess"]="明細已確認，批次為待正式入庫；尚未寫入正式庫存。";break;
                case "Reopen":await service.ReopenBatchAsync(id,UserId,ct);TempData["OpeningSuccess"]="已撤回確認，請重新檢查明細。";break;
                case "Post":
                    await service.PostAsync(id,Version(version??""),UserId,ct);
                    TempData["OpeningSuccess"]="批次已成功正式入庫。";
                    try
                    {
                        var result=await query.DetailAsync(id,ct:ct);
                        if(result is not null)TempData["OpeningSuccess"]=$"{result.Batch.BatchCode} 成功正式入庫；Ledger {result.LedgerCount} 筆、Balance {result.BalanceCount} 筆；完成時間 {result.Batch.PostedAt:yyyy/MM/dd HH:mm:ss} UTC。";
                    }
                    catch(Exception ex)
                    {
                        logger.LogWarning(ex,"Posted batch {BatchId}; result summary unavailable",id);
                        TempData["OpeningSuccess"]="批次已成功正式入庫；結果資訊暫時無法讀取，請重新開啟批次查看。";
                    }
                    break;
                case "Cancel":await service.SetBatchStatusAsync(id,"Cancelled",UserId,ct);TempData["OpeningSuccess"]="批次已取消，沒有新增正式庫存。";break;
                case "DeleteItem":
                    if(!itemId.HasValue || !await db.OpeningBalanceItems.AnyAsync(x=>x.Id==itemId && x.OpeningBalanceBatchId==id,ct))return NotFound();
                    await service.DeleteItemAsync(itemId.Value,Version(version??""),ct);TempData["OpeningSuccess"]="草稿明細已刪除。";break;
                case "DeleteBatch":
                    var cleaned=await sourceDeletion.DeleteBatchAsync(id,version??"",UserId,ct);
                    TempData[cleaned?"OpeningSuccess":"OpeningError"]=cleaned?"草稿批次及專屬來源已刪除。":"草稿批次已刪除，部分檔案待重試清理。";
                    return RedirectToAction(nameof(Index));
            default:return BadRequest();
            }
        }
        catch(Exception ex) when(BusinessError(ex))
        {TempData["OpeningError"]=string.Join(" ",ModelState.Values.SelectMany(x=>x.Errors).Select(x=>x.ErrorMessage));}
        return RedirectToAction(nameof(Details),new {id});
    }
    [HttpPost,ValidateAntiForgeryToken]public async Task<IActionResult> BatchDraftAction(int id,string command,string[] selectedRows,
        int? locationId,int? binId,bool reviewed,CancellationToken ct)
    {
        if(!await CanAsync(command=="placement"?OpeningBatchPermissions.Edit:OpeningBatchPermissions.Confirm))return Forbid();
        try
        {
            var versions=new Dictionary<int,byte[]>();
            foreach(var selection in selectedRows)
            {
                var parts=selection.Split(':',2);
                if(parts.Length!=2 || !int.TryParse(parts[0],out var itemId) || !versions.TryAdd(itemId,Version(parts[1])))
                    throw new InvalidOperationException("選取明細的版本無效，請重新開啟批次。");
            }
            switch(command)
            {
                case "confirm" when reviewed:
                    await service.ConfirmItemsAsync(id,versions,UserId,ct);
                    TempData["OpeningSuccess"]=$"已確認 {versions.Count} 筆草稿。";
                    break;
                case "confirm":
                    throw new InvalidOperationException("請先核對所選明細再確認。");
                case "placement" when locationId.HasValue:
                    await service.AssignPlacementAsync(id,versions,locationId.Value,binId,UserId,ct);
                    TempData["OpeningSuccess"]=$"已更新 {versions.Count} 筆草稿的位置，請重新確認。";
                    break;
                case "placement":
                    throw new InvalidOperationException("請選擇入庫位置。");
                default:return BadRequest();
            }
        }
        catch(Exception ex) when(BusinessError(ex)){TempData["OpeningError"]=ModelState[string.Empty]?.Errors.FirstOrDefault()?.ErrorMessage;}
        return RedirectToAction(nameof(Details),new{id});
    }
    [HttpPost,ValidateAntiForgeryToken,Authorize(Policy=OpeningBatchPermissions.Confirm)]
    public async Task<IActionResult> DraftDisposition(int id,int itemId,string version,bool exclude,string reason,CancellationToken ct)
    {
        try
        {
            await service.SetItemExcludedAsync(id,itemId,Version(version),exclude,reason,UserId,ct);
            TempData["OpeningSuccess"]=exclude?"明細已排除，來源仍保留。":"明細已恢復為待確認。";
        }
        catch(Exception ex) when(BusinessError(ex)){TempData["OpeningError"]=ModelState[string.Empty]?.Errors.FirstOrDefault()?.ErrorMessage;}
        return RedirectToAction(nameof(Details),new{id});
    }
    [HttpGet("/Inventory/OpeningBalances/Lookup/{kind}/{batchId:int?}")]
    public async Task<IActionResult> Lookup(string kind,string? keyword,int? batchId,CancellationToken ct,int? locationId=null)
    {
        var k=(keyword??"").Trim();IQueryable<PickerRow> q;
        var warehouse=await db.OpeningBalanceBatches.Where(x=>x.Id==batchId).Select(x=>(int?)x.WarehouseId).FirstOrDefaultAsync(ct);
        switch(kind)
        {
            case "Warehouse":q=db.Warehouses.AsNoTracking().Where(x=>x.IsActive && (x.WarehouseCode.Contains(k)||x.WarehouseName.Contains(k))).Select(x=>new PickerRow {Id=x.Id,Code=x.WarehouseCode,Text=x.WarehouseName});break;
            case "Sku":q=db.LiveProductSkus.AsNoTracking().Where(s=>s.IsActive && s.Product.IsActive && s.Product.InternalProfile!=null && s.Product.InternalProfile.IsStockItem && (s.SkuCode.Contains(k)||s.Product.ProductName.Contains(k))).Select(s=>new PickerRow {Id=s.Id,Code=s.SkuCode,Text=s.Product.ProductName,Meta=s.SkuName??s.Product.SpecificationSummary});break;
            case "Location":q=from l in db.WarehouseLocations.AsNoTracking() join w in db.Warehouses on l.WarehouseId equals w.Id where warehouse.HasValue && l.WarehouseId==warehouse && w.IsActive && l.IsActive && l.LocationType=="Level" && (l.LocationCode.Contains(k)||l.LocationName.Contains(k)) select new PickerRow {Id=l.Id,Code=l.LocationCode,Text=l.LocationName,Meta=w.WarehouseName};break;
            case "Bin":q=db.WarehouseBins.AsNoTracking().Where(b=>b.IsActive&&b.Status=="Active"&&b.CurrentWarehouseLocationId==locationId&&db.WarehouseLocations.Any(l=>l.Id==locationId&&l.WarehouseId==warehouse&&l.IsActive&&l.LocationType=="Level")&&(b.BinCode.Contains(k)||(b.BinName!=null&&b.BinName.Contains(k)))).Select(b=>new PickerRow {Id=b.Id,Code=b.BinCode,Text=b.BinName??b.BinCode});break;
            default:return BadRequest();
        }
        return Json(await q.OrderBy(x=>x.Id).Take(30).ToListAsync(ct));
    }
    [HttpGet]public async Task<IActionResult> Trace(int itemId,[FromServices] ICaptureAccessService captureAccess,CancellationToken ct)
    {
        var i=await db.OpeningBalanceItems.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==itemId,ct);if(i is null)return NotFound();
        var b=await db.OpeningBalanceBatches.AsNoTracking().SingleAsync(x=>x.Id==i.OpeningBalanceBatchId,ct);
        var sku=await db.ProductSkus.Include(x=>x.Product).Include(x=>x.BaseUnit).AsNoTracking().SingleOrDefaultAsync(x=>x.Id==i.ProductSkuId,ct);
        var model=new OpeningTraceModel {Batch=b,Warehouse=await db.Warehouses.Where(x=>x.Id==b.WarehouseId).Select(x=>x.WarehouseCode+" / "+x.WarehouseName).SingleAsync(ct),
            Row=new() {Item=i,Sku=sku?.SkuCode,Product=sku?.Product.ProductName,Unit=sku?.BaseUnit.UnitCode,Bin=await db.WarehouseBins.Where(x=>x.Id==i.BinId).Select(x=>x.BinCode).FirstOrDefaultAsync(ct),Location=await db.WarehouseLocations.Where(x=>x.Id==i.WarehouseLocationId).Select(x=>x.LocationCode).FirstOrDefaultAsync(ct),Lot=await db.InventoryLots.Where(x=>x.Id==i.InventoryLotId).Select(x=>x.LotCode).FirstOrDefaultAsync(ct)},
            Ledger=await db.InventoryTransactions.AsNoTracking().Where(x=>x.OpeningBalanceItemId==itemId).OrderBy(x=>x.Id).ToListAsync(ct),
            Balances=i.InventoryLotId.HasValue?await db.InventoryBalances.AsNoTracking().Where(x=>x.InventoryLotId==i.InventoryLotId && x.ProductSkuId==i.ProductSkuId && x.BinId==i.BinId).OrderBy(x=>x.InventoryStatus).ToListAsync(ct):[]};
        model.ImageSources=await (from candidate in db.OpeningBalanceImageCandidates.AsNoTracking()
            join image in db.OpeningBalanceImages.AsNoTracking() on candidate.OpeningBalanceImageId equals image.Id
            join file in db.FileMasters.AsNoTracking() on image.FileMasterId equals file.Id
            where candidate.OpeningBalanceItemId==itemId&&image.OpeningBalanceBatchId==b.Id
            orderby image.SortOrder,candidate.SourceSequence
            select new OpeningTraceImage {ImageId=image.Id,CandidateId=candidate.Id,Sequence=candidate.SourceSequence,
                FileName=file.OriginalFileName,Status=image.Status,Pwa=image.ClientUploadId!=null,
                CapturedAt=image.CapturedAt,UploadedAt=image.CreatedAt,UploadedBy=image.CreatedBy}).ToListAsync(ct);
        model.SourceRow=await db.OpeningBalanceSourceRows.AsNoTracking().SingleOrDefaultAsync(x=>x.OpeningBalanceItemId==itemId,ct);
        model.Row.Specification=sku?.SkuName??sku?.Product.SpecificationSummary;
        var originals=model.Ledger.Where(x=>x.OpeningBalanceBatchId==b.Id && x.InventoryLotId==i.InventoryLotId &&
            x.ReversalOfTransactionId==null && x.TransactionType is ("OpeningBalance" or "Receive")).ToArray();
        model.FormalSourceType=originals.Select(x=>x.TransactionType).Distinct().Take(2).ToArray() is [var sourceType]
            ?sourceType:null;
        var receiptIds=originals.Where(x=>x.TransactionType=="Receive").Select(x=>x.Id).ToArray();
        model.CanViewCapture=receiptIds.Length>0 &&
            await db.CaptureDraftFormalReceiveLinks.AsNoTracking().AnyAsync(x=>x.OpeningBalanceItemId==itemId &&
                x.InventoryTransactionId.HasValue && receiptIds.Contains(x.InventoryTransactionId.Value),ct) &&
            await captureAccess.HasAsync(UserId??"",CapturePermissions.Use,ct);
        if(model.SourceRow is { } trackedSource)
        {
            var document=await (from source in db.OpeningBalanceSourceDocuments.AsNoTracking()
                join file in db.FileMasters.AsNoTracking() on source.FileMasterId equals file.Id into files
                from file in files.DefaultIfEmpty()
                where source.Id==trackedSource.SourceDocumentId && source.OpeningBalanceBatchId==b.Id
                select new { source.DocumentType, FileName=file==null?null:file.OriginalFileName }).SingleOrDefaultAsync(ct);
            model.SourceDocumentType=document?.DocumentType;
            model.SourceDocumentFileName=document?.FileName;
        }
        // Historic Excel imports retained the session identifier in the source description.
        var excel=System.Text.RegularExpressions.Regex.Match(i.SourceDescription??"",@"^Excel Import #(\d+) \|");
        if(excel.Success&&int.TryParse(excel.Groups[1].Value,out var sessionId))
            model.ExcelSource=await db.OpeningBalanceExcelImports.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==sessionId&&x.OpeningBalanceBatchId==b.Id,ct);
        return View(model);
    }
    [HttpGet]public async Task<IActionResult> SkuContext(int id,CancellationToken ct)
    {
        var workspace=await matching.LoadAsync(null,ct);var row=workspace.Masters.SingleOrDefault(x=>x.Id==id);
        if(row is null||!row.Active||!row.StockItem)return NotFound();
        var match=matching.Match(workspace,row.Source,"Master",row.Id.ToString(),row.Id);
        var specification=await db.ProductSkus.AsNoTracking().Where(x=>x.Id==id).Select(x=>x.SkuName??x.Product.SpecificationSummary).SingleAsync(ct);
        return Json(new {Unit=row.Unit+" / "+row.UnitName,Spec=specification,
            Matching=GTec.Domain.Inventory.MaterialText.RiskText(match.Risk),CandidateCount=match.CandidateCount,
            ReviewUrl=Url.Action("Review","MaterialReview",new{kind="Master",id=row.Id})});
    }
    private async Task HeaderLabel(OpeningBatchEditModel m,CancellationToken ct)=>m.WarehouseText=await db.Warehouses.Where(x=>x.Id==m.WarehouseId).Select(x=>x.WarehouseCode+" / "+x.WarehouseName).FirstOrDefaultAsync(ct)??"";
    private async Task ItemLabels(OpeningItemEditModel m,CancellationToken ct)
    {
        var b=await db.OpeningBalanceBatches.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==m.BatchId,ct);m.BatchCode=b?.BatchCode??"";if(b is null)return;
        m.WarehouseId=b.WarehouseId;
        m.WarehouseText=await db.Warehouses.Where(x=>x.Id==b!.WarehouseId).Select(x=>x.WarehouseCode+" / "+x.WarehouseName).FirstOrDefaultAsync(ct)??"";
        var sku=await db.ProductSkus.Include(x=>x.Product).Include(x=>x.BaseUnit).AsNoTracking().SingleOrDefaultAsync(x=>x.Id==m.ProductSkuId,ct);
        m.SkuText=sku is null?"":sku.SkuCode+" / "+sku.Product.ProductName;m.UnitText=sku?.BaseUnit.UnitCode??"";m.Specification=sku?.SkuName??sku?.Product.SpecificationSummary??"";
        m.BinText=await db.WarehouseBins.Where(x=>x.Id==m.BinId).Select(x=>x.BinCode).FirstOrDefaultAsync(ct)??"";
        m.LocationText=await db.WarehouseLocations.Where(x=>x.Id==m.LocationId).Select(x=>x.LocationCode=="WH-DY-D-R01-L01"?"D 區地面":x.LocationName).FirstOrDefaultAsync(ct)??"";
    }
    private sealed class PickerRow {public int Id {get;set;}public string Code {get;set;}="";public string Text {get;set;}="";public string? Meta {get;set;}}
}
