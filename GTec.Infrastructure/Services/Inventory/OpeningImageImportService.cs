using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using GTec.Application.Inventory;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
namespace GTec.Infrastructure.Services.Inventory;

public sealed class OpeningImageImportService(ApplicationDbContext db,IFileStorageAppService storage,
    IOpeningImageAiRecognizer ai,IOpeningExcelImportService pipeline,IInventoryFoundationService core,
    ILogger<OpeningImageImportService> logger):IOpeningImageImportService
{
    private const int MaximumImageBytes=6*1024*1024;
    private async Task<OpeningBalanceBatch> BatchAsync(int id,bool draft,CancellationToken ct)
    {
        var batch=await db.OpeningBalanceBatches.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct)
            ??throw new InvalidOperationException("找不到盤點批次。");
        if(draft&&batch.Status!="Draft")throw new InvalidOperationException("圖片匯入只允許 Draft；此批次目前為唯讀。");
        if(draft&&!await db.Warehouses.AnyAsync(x=>x.Id==batch.WarehouseId&&x.IsActive,ct))
            throw new InvalidOperationException("批次倉庫未啟用，請先修正倉庫資料。");
        return batch;
    }
    private static int[] Selection(IReadOnlyList<int> ids)
    {
        var values=ids.Distinct().ToArray();
        if(values.Length==0||values.Length>10||values.Any(x=>x<=0))throw new InvalidOperationException("請選擇 1 至 10 張圖片。");
        return values;
    }
    private async Task<List<OpeningBalanceImage>> ImagesAsync(int batchId,IReadOnlyList<int> ids,CancellationToken ct)
    {
        var selection=Selection(ids);
        var rows=await db.OpeningBalanceImages.Where(x=>x.OpeningBalanceBatchId==batchId&&selection.Contains(x.Id)).OrderBy(x=>x.SortOrder).ToListAsync(ct);
        if(rows.Count!=selection.Length)throw new InvalidOperationException("所選圖片不屬於目前批次或已不存在。");
        return rows;
    }
    private static void Version(byte[] current,string provided)
    {
        byte[] expected;
        try{expected=Convert.FromBase64String(provided);}catch(FormatException){throw new InvalidOperationException("版本資料無效，請重新開啟頁面。");}
        if(!current.SequenceEqual(expected))throw new InvalidOperationException("資料已被更新，請重新預覽後再操作。");
    }
    public async Task<OpeningImagePage> ListAsync(int batchId,int page=1,CancellationToken ct=default,string? keyword=null,string? status=null)
    {
        var batch=await BatchAsync(batchId,false,ct);
        keyword=string.IsNullOrWhiteSpace(keyword)?null:keyword.Trim();
        status=OpeningImageStatus.All.Contains(status)?status:null;
        var images=from image in db.OpeningBalanceImages.AsNoTracking()
            join file in db.FileMasters.AsNoTracking() on image.FileMasterId equals file.Id
            where image.OpeningBalanceBatchId==batchId &&
                (keyword==null || file.OriginalFileName.Contains(keyword)) && (status==null || image.Status==status)
            select new {image,file.OriginalFileName};
        var total=await images.CountAsync(ct);
        page=Math.Clamp(page,1,Math.Max(1,(total+19)/20));
        var rows=await (from row in images let image=row.image
            orderby image.SortOrder,image.Id
            select new OpeningImageSummary{Id=image.Id,FileName=row.OriginalFileName,SortOrder=image.SortOrder,UploadedAt=image.CreatedAt,
                UploadedBy=image.CreatedBy,Status=image.Status,Version=Convert.ToBase64String(image.RowVersion),
                CandidateCount=db.OpeningBalanceImageCandidates.Count(x=>x.OpeningBalanceImageId==image.Id),
                ImportedCount=db.OpeningBalanceImageCandidates.Count(x=>x.OpeningBalanceImageId==image.Id&&x.OpeningBalanceItemId!=null),
                Error=image.RecognitionError,Provider=image.Provider,Model=image.Model,ExecutionSummaryJson=image.ExecutionSummaryJson})
            .Skip((page-1)*20).Take(20).ToListAsync(ct);
        var userIds=rows.Select(x=>x.UploadedBy).Where(x=>x!=null).Distinct().ToArray();
        var users=await db.Users.AsNoTracking().Where(x=>userIds.Contains(x.Id)).Select(x=>new{x.Id,x.UserName}).ToDictionaryAsync(x=>x.Id,x=>x.UserName,ct);
        foreach(var row in rows)if(row.UploadedBy!=null&&users.TryGetValue(row.UploadedBy,out var name))row.UploadedBy=name;
        return new(){BatchId=batchId,BatchCode=batch.BatchCode,BatchStatus=batch.Status,Page=page,TotalImages=total,Images=rows,Keyword=keyword,StatusFilter=status,
            Providers=batch.Status=="Draft"?await ai.ProvidersAsync(ct):[]};
    }
    public Task<int> UploadAsync(int batchId,string fileName,Stream content,string userId,CancellationToken ct=default,bool allowDuplicate=false)
        =>UploadCoreAsync(batchId,fileName,content,userId,null,null,null,ct,allowDuplicate);
    public Task<int> UploadCaptureAsync(int batchId,int warehouseId,string clientUploadId,DateTimeOffset capturedAt,string fileName,Stream content,string userId,CancellationToken ct=default)
    {
        if(batchId<=0||warehouseId<=0||capturedAt==default||!Guid.TryParseExact(clientUploadId,"N",out var uploadId))
            throw new InvalidOperationException("拍照上傳識別資料無效，照片仍保留在本機。");
        return UploadCoreAsync(batchId,fileName,content,userId,uploadId.ToString("N"),warehouseId,capturedAt.UtcDateTime,ct);
    }
    private async Task<int> UploadCoreAsync(int batchId,string fileName,Stream content,string userId,string? clientUploadId,int? warehouseId,DateTime? capturedAt,CancellationToken ct,bool allowDuplicate=false)
    {
        fileName=Path.GetFileName((fileName??"").Replace('\\','/'));
        if(fileName.Length==0||fileName.Length>255)throw new InvalidOperationException("圖片檔名須為 1 至 255 字元。");
        var ext=Path.GetExtension(fileName).ToLowerInvariant();
        if(ext is not (".jpg" or ".jpeg" or ".png"))throw new InvalidOperationException("只支援 JPG／JPEG／PNG 圖片。");
        using var buffer=new MemoryStream();var chunk=new byte[81920];int read;
        while((read=await content.ReadAsync(chunk,ct))>0)
        {if(buffer.Length+read>MaximumImageBytes)throw new InvalidOperationException("每張圖片不可超過 6 MB。");await buffer.WriteAsync(chunk.AsMemory(0,read),ct);}
        var bytes=buffer.ToArray();
        var png=bytes.Length>=24&&bytes.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10});
        var jpeg=bytes.Length>=4&&bytes[0]==255&&bytes[1]==216&&bytes[2]==255;
        if((ext==".png"&&!png)||(ext!=".png"&&!jpeg))throw new InvalidOperationException("圖片內容與副檔名不符，請重新另存為 JPG／PNG。");
        buffer.Position=0;FileUploadResultDto? uploaded=null;
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        try
        {
            // Serialize image sort allocation and retry receipts for this batch on SQL Server.
            if(db.Database.IsSqlServer())
            {
                var resource=$"InventoryOpeningImageUpload:{batchId}";
                await db.Database.ExecuteSqlInterpolatedAsync($@"DECLARE @result int;
EXEC @result=sys.sp_getapplock @Resource={resource},@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=15000;
IF @result<0 THROW 51641, 'Opening photo upload is busy; retry with the same client upload ID.', 1;",ct);
            }
            var hash=Convert.ToHexString(SHA256.HashData(bytes));
            if(clientUploadId!=null)
            {
                var existing=await db.OpeningBalanceImages.AsNoTracking().SingleOrDefaultAsync(x=>x.ClientUploadId==clientUploadId,ct);
                if(existing!=null)
                {
                    // A lost response may be retried even after recognition/posting. Never reset its status.
                    var originalBatch=await BatchAsync(batchId,false,ct);
                    if(existing.OpeningBalanceBatchId!=batchId||existing.CreatedBy!=userId||originalBatch.WarehouseId!=warehouseId||existing.ContentSha256!=hash)
                        throw new InvalidOperationException("上傳識別碼與原照片、帳號或批次不符，未新增圖片。");
                    await tx.CommitAsync(ct);return existing.Id;
                }
            }
            var batch=await BatchAsync(batchId,true,ct);
            if(clientUploadId==null && !allowDuplicate && await db.OpeningBalanceSourceDocuments.AnyAsync(
                x=>x.OpeningBalanceBatchId==batchId && x.DeletedAt==null && x.ContentSha256==hash,ct))
                throw new InvalidOperationException("本批次已有內容相同的來源圖片。確認仍要上傳後，請勾選允許重複再送出。");
            if(warehouseId.HasValue&&(batch.WarehouseId!=warehouseId.Value||!await db.Warehouses.AnyAsync(x=>x.Id==warehouseId.Value&&x.IsActive,ct)))
                throw new InvalidOperationException("倉庫已異動或停用，照片未上傳，請確認批次。");
            var order=(await db.OpeningBalanceImages.Where(x=>x.OpeningBalanceBatchId==batchId).Select(x=>(int?)x.SortOrder).MaxAsync(ct)??0)+1;
            uploaded=await storage.UploadAsync(new(){Content=buffer,OriginalFileName=fileName,ContentType=png?"image/png":"image/jpeg",
                FileSizeBytes=bytes.Length,Prefix=$"inventory/opening/{batchId}/images",ModuleCode="INVENTORY",ReferenceType="OPENING_BALANCE_IMAGE",
                ReferenceId=batchId.ToString(),FileCategory="photos",UserId=userId,SortOrder=order,AccessScope="PRIVATE",IsPublic=false},ct);
            var image=new OpeningBalanceImage{OpeningBalanceBatchId=batchId,FileMasterId=uploaded.FileMasterId,SortOrder=order,
                Status=OpeningImageStatus.PendingRecognition,ClientUploadId=clientUploadId,CapturedAt=capturedAt,ContentSha256=hash,CreatedAt=DateTime.UtcNow,CreatedBy=userId};
            db.OpeningBalanceImages.Add(image);
            if(clientUploadId==null)
                db.OpeningBalanceSourceDocuments.Add(new OpeningBalanceSourceDocument
                {
                    OpeningBalanceBatchId=batchId,FileMasterId=uploaded.FileMasterId,ContentSha256=hash,
                    DocumentType="Image",CreatedAt=image.CreatedAt,CreatedBy=userId
                });
            await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return image.Id;
        }
        catch(Exception ex)
        {
            await tx.RollbackAsync(CancellationToken.None);db.ChangeTracker.Clear();
            if(uploaded!=null)
                try{await storage.DeleteAsync(uploaded.ObjectName,userId,CancellationToken.None);}
                catch(Exception cleanup){logger.LogError(cleanup,"Opening image storage compensation failed for {Object}",uploaded.ObjectName);}
            logger.LogError(ex,"Opening image upload failed. Batch {BatchId}",batchId);
            if(ex is OperationCanceledException)throw;
            if(ex is InvalidOperationException&&ex.InnerException is null&&ex.Source=="GTec.Infrastructure")throw;
            throw new InvalidOperationException("圖片保存失敗；請確認批次仍為 Draft 與檔案儲存設定，詳細原因已記錄。");
        }
    }
    public async Task<CloudStorageDownloadResult> ReadImageAsync(int batchId,int imageId,CancellationToken ct=default,
        string? actor=null,string? ipAddress=null,string? userAgent=null)
    {
        await BatchAsync(batchId,false,ct);
        var file=await (from image in db.OpeningBalanceImages.AsNoTracking()
            join f in db.FileMasters.AsNoTracking() on image.FileMasterId equals f.Id
            where image.Id==imageId&&image.OpeningBalanceBatchId==batchId&&f.IsActive
            select f).SingleOrDefaultAsync(ct)??throw new InvalidOperationException("找不到此批次的原始圖片。");
        if(file.FileSizeBytes>MaximumImageBytes)throw new InvalidOperationException("圖片超過本版支援大小。");
        var result=actor is null?await storage.ReadAsync(file.ObjectName,ct):
            await storage.DownloadAsync(file.ObjectName,actor,ipAddress,userAgent,ct);
        result.ContentType=file.ContentType;result.FileName=file.OriginalFileName;return result;
    }
    public async Task<IReadOnlyList<OpeningImageRecognitionResult>> RecognizeAsync(int batchId,IReadOnlyList<int> images,string provider,bool replaceResults,string userId,CancellationToken ct=default)
    {
        var ids=Selection(images);await BatchAsync(batchId,true,ct);
        if(!(await ai.ProvidersAsync(ct)).Any(x=>x.Code==provider))throw new InvalidOperationException("請選擇已啟用且支援圖片輸入的 Provider／Model，並確認 API Key。");
        var result=new List<OpeningImageRecognitionResult>();
        foreach(var id in ids)
        {
            ct.ThrowIfCancellationRequested();string? token=null;
            try
            {
                // Short transaction owns a lease. API calls never hold SQL locks.
                await using(var claim=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct))
                {
                    await BatchAsync(batchId,true,ct);var image=(await ImagesAsync(batchId,[id],ct)).Single();
                    if(!OpeningImageStatus.CanRecognize(image.Status))throw new InvalidOperationException("圖片尚未上傳完成或已匯入，不能執行辨識。");
                    if(image.Status==OpeningImageStatus.Imported)throw new InvalidOperationException("圖片已匯入，不能再次辨識或匯入。");
                    if(image.Status==OpeningImageStatus.Recognizing&&image.RecognitionExpiresAt>DateTime.UtcNow)throw new InvalidOperationException("此圖片正在辨識中，請勿重複送出。");
                    if(await db.OpeningBalanceImageCandidates.AnyAsync(x=>x.OpeningBalanceImageId==id&&x.OpeningBalanceItemId!=null,ct))throw new InvalidOperationException("此圖片已有匯入明細，不能重新辨識。");
                    if(!replaceResults&&await db.OpeningBalanceImageCandidates.AnyAsync(x=>x.OpeningBalanceImageId==id,ct))throw new InvalidOperationException("已有辨識候選；如需取代修正內容，請明確勾選重新辨識。");
                    token=Guid.NewGuid().ToString("N");image.Status=OpeningImageStatus.Recognizing;image.RecognitionToken=token;
                    image.RecognitionExpiresAt=DateTime.UtcNow.AddMinutes(10);image.RecognitionError=null;image.UpdatedAt=DateTime.UtcNow;image.UpdatedBy=userId;
                    await db.SaveChangesAsync(ct);await claim.CommitAsync(ct);
                }
                db.ChangeTracker.Clear();
                var original=await ReadImageAsync(batchId,id,ct);byte[] bytes;
                using(original.Content){bytes=original.Content.ToArray();}
                if(bytes.Length>MaximumImageBytes)throw new InvalidOperationException("圖片超過 6 MB。");
                var recognized=await ai.RecognizeAsync(provider,batchId,id,bytes,original.ContentType,ct);
                if(recognized.Rows.Count is <1 or >200)throw new InvalidOperationException("AI 未產生可用資料或超過每張 200 列限制，請改用較清楚的分頁圖片。");
                await using(var finish=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct))
                {
                    await BatchAsync(batchId,true,ct);var image=(await ImagesAsync(batchId,[id],ct)).Single();
                    if(image.RecognitionToken!=token||image.Status!=OpeningImageStatus.Recognizing)throw new InvalidOperationException("此辨識已被較新的操作取代，結果未套用。");
                    var old=await db.OpeningBalanceImageCandidates.Where(x=>x.OpeningBalanceImageId==id).ToListAsync(ct);
                    if(old.Any(x=>x.OpeningBalanceItemId.HasValue))throw new InvalidOperationException("圖片已匯入，結果未套用。");
                    db.OpeningBalanceImageCandidates.RemoveRange(old);await db.SaveChangesAsync(ct);
                    var position=0;
                    foreach(var source in recognized.Rows)
                    {
                        var candidate=new OpeningBalanceImageCandidate{OpeningBalanceImageId=id,SourceSequence=++position,
                            RecognitionNote=Limit(source.RecognitionNote,1000),Confidence=source.Confidence is >=0 and <=1?source.Confidence:null,
                            RequiresReview=source.RequiresReview,CreatedAt=DateTime.UtcNow,CreatedBy=userId,
                            OriginalValuesJson=image.ClientUploadId is null?JsonSerializer.Serialize(ImageSourceValues(source)):null};
                        Copy(source,candidate);db.OpeningBalanceImageCandidates.Add(candidate);
                    }
                    await db.SaveChangesAsync(ct);
                    image.Provider=recognized.Provider;image.Model=recognized.Model;image.ExecutionSummaryJson=recognized.ExecutionSummaryJson;
                    image.RecognizedAt=DateTime.UtcNow;image.RecognitionToken=null;image.RecognitionExpiresAt=null;
                    image.Status=OpeningImageStatus.Recognized; // Structured candidates now exist; validate before committing.
                    var preview=await EvaluateAsync(batchId,[image],ct);
                    image.Status=preview.Rows.Any(x=>x.Validation.Status=="Error"||x.Candidate.RequiresReview)?OpeningImageStatus.NeedsReview:OpeningImageStatus.Recognized;
                    image.UpdatedAt=DateTime.UtcNow;image.UpdatedBy=userId;await db.SaveChangesAsync(ct);await finish.CommitAsync(ct);
                    result.Add(new(){ImageId=id,Success=true,CandidateCount=recognized.Rows.Count,Status=image.Status,Message="辨識完成，請先 Preview／人工確認。",Execution=JsonSerializer.Deserialize<JsonElement>(recognized.ExecutionSummaryJson)});
                }
            }
            catch(Exception ex)
            {
                logger.LogWarning(ex,"Opening image recognition failed. Batch {BatchId}, image {ImageId}",batchId,id);
                // A failed image does not roll back successful images from this multi-selection.
                db.ChangeTracker.Clear();
                var message=ex is InvalidOperationException&&ex.InnerException is null&&(ex.Source is "GTec.Infrastructure" or "GTec.Procurix.Web")
                    ?ex.Message:"圖片辨識失敗；請查看 AI 用量紀錄或請管理員查詢 Log，再重新辨識。";
                if(token!=null)
                    await db.OpeningBalanceImages.Where(x=>x.Id==id&&x.OpeningBalanceBatchId==batchId&&x.RecognitionToken==token)
                        .ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Status,OpeningImageStatus.NeedsReview).SetProperty(x=>x.RecognitionError,message)
                            .SetProperty(x=>x.RecognitionToken,(string?)null).SetProperty(x=>x.RecognitionExpiresAt,(DateTime?)null)
                            .SetProperty(x=>x.UpdatedAt,(DateTime?)DateTime.UtcNow).SetProperty(x=>x.UpdatedBy,userId),CancellationToken.None);
                if(ex is OperationCanceledException&&ct.IsCancellationRequested)throw;
                result.Add(new(){ImageId=id,Success=false,Message=message,Status=token==null?"Rejected":OpeningImageStatus.NeedsReview});
            }
        }
        return result;
    }
    private static string? Limit(string? value,int max)=>string.IsNullOrWhiteSpace(value)?null:value.Trim().Length<=max?value.Trim():value.Trim()[..max];
    private static void Copy(OpeningImportCandidate source,OpeningBalanceImageCandidate target)
    {
        // Client-supplied identity, recognition metadata and import links are never copied.
        target.Sku=Limit(source.Sku,200);target.ItemName=Limit(source.ItemName,500);target.Specification=Limit(source.Specification,1000);
        target.Warehouse=Limit(source.Warehouse,200);target.Location=Limit(source.Location,200);target.Quantity=Limit(source.Quantity,100);
        target.Unit=Limit(source.Unit,100);target.Cost=Limit(source.Cost,100);target.Lot=Limit(source.Lot,200);target.Serial=Limit(source.Serial,100);target.Remark=Limit(source.Remark,1000);
    }
    private static OpeningImageCandidateEdit Dto(OpeningBalanceImageCandidate row,string fileName)=>new()
    {
        Id=row.Id,RowNumber=row.Id,SourceSequence=row.SourceSequence,SourceImageId=row.OpeningBalanceImageId,SourceImageName=fileName,Version=Convert.ToBase64String(row.RowVersion),
        Sku=row.Sku??"",ItemName=row.ItemName??"",Specification=row.Specification??"",Warehouse=row.Warehouse??"",Location=row.Location??"",
        Quantity=row.Quantity??"",Unit=row.Unit??"",Cost=row.Cost??"",Lot=row.Lot??"",Serial=row.Serial??"",Remark=row.Remark??"",
        RecognitionNote=row.RecognitionNote??"",Confidence=row.Confidence,RequiresReview=row.RequiresReview,IsExcluded=row.IsExcluded
    };
    private async Task<OpeningImagePreview> EvaluateAsync(int batchId,IReadOnlyList<OpeningBalanceImage> images,CancellationToken ct)
    {
        var batch=await BatchAsync(batchId,false,ct);var ids=images.Select(x=>x.Id).ToArray();
        var source=await (from row in db.OpeningBalanceImageCandidates.AsNoTracking()
            join image in db.OpeningBalanceImages.AsNoTracking() on row.OpeningBalanceImageId equals image.Id
            join file in db.FileMasters.AsNoTracking() on image.FileMasterId equals file.Id
            where ids.Contains(image.Id)&&image.OpeningBalanceBatchId==batchId
            orderby image.SortOrder,row.SourceSequence
            select new{Row=row,Name=file.OriginalFileName}).ToListAsync(ct);
        var readOnly=batch.Status!="Draft"||images.Any(x=>!OpeningImageStatus.CanEditCandidates(x.Status));
        var mapped=source.Select(x=>Dto(x.Row,x.Name)).ToArray();
        var active=mapped.Where(x=>!x.IsExcluded).Cast<OpeningImportCandidate>().ToArray();
        var validation=!readOnly&&active.Length>0?await pipeline.PreviewCandidatesAsync(batchId,active,ct):new OpeningExcelPreview();
        var lookup=validation.Rows.ToDictionary(x=>x.RowNumber);
        return new(){BatchId=batchId,BatchCode=batch.BatchCode,ReadOnly=readOnly,
            Images=images.Select(x=>new OpeningImageSelection(x.Id,Convert.ToBase64String(x.RowVersion))).ToArray(),
            Rows=source.Select((x,i)=>new OpeningImagePreviewRow{Candidate=mapped[i],IsReviewed=x.Row.IsReviewed,OpeningBalanceItemId=x.Row.OpeningBalanceItemId,
                Validation=lookup.GetValueOrDefault(x.Row.Id)??new(){RowNumber=x.Row.Id,Status=x.Row.IsExcluded?"Excluded":x.Row.OpeningBalanceItemId.HasValue?"Imported":"ReadOnly"}}).ToArray()};
    }
    public async Task<OpeningImagePreview> PreviewAsync(int batchId,IReadOnlyList<int> images,CancellationToken ct=default)
    {
        await BatchAsync(batchId,false,ct);var selected=await ImagesAsync(batchId,images,ct);
        if(selected.Any(x=>x.Status==OpeningImageStatus.Recognizing&&x.RecognitionExpiresAt>DateTime.UtcNow))throw new InvalidOperationException("圖片正在辨識中，請稍後再預覽。");
        return await EvaluateAsync(batchId,selected,ct);
    }
    public async Task SaveCandidatesAsync(int batchId,IReadOnlyList<OpeningImageCandidateEdit> candidates,string userId,CancellationToken ct=default)
    {
        if(candidates.Count==0||candidates.Count>20||candidates.Select(x=>x.Id).Distinct().Count()!=candidates.Count)throw new InvalidOperationException("每次最多儲存 20 筆不同候選列。");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await BatchAsync(batchId,true,ct);
        var ids=candidates.Select(x=>x.Id).ToArray();
        var rows=await (from row in db.OpeningBalanceImageCandidates
            join image in db.OpeningBalanceImages on row.OpeningBalanceImageId equals image.Id
            where image.OpeningBalanceBatchId==batchId&&ids.Contains(row.Id)
            select new{Row=row,Image=image}).ToListAsync(ct);
        if(rows.Count!=ids.Length)throw new InvalidOperationException("候選列不屬於目前批次。");
        foreach(var input in candidates)
        {
            var found=rows.Single(x=>x.Row.Id==input.Id);
            if(!OpeningImageStatus.CanEditCandidates(found.Image.Status)||found.Row.OpeningBalanceItemId.HasValue)throw new InvalidOperationException("已匯入或正在辨識的資料為唯讀。");
            Version(found.Row.RowVersion,input.Version);ValidateEdit(input);Copy(input,found.Row);
            found.Row.IsExcluded=input.IsExcluded;found.Row.IsReviewed=true;found.Row.UpdatedAt=DateTime.UtcNow;found.Row.UpdatedBy=userId;
        }
        await db.SaveChangesAsync(ct);
        var images=rows.Select(x=>x.Image).DistinctBy(x=>x.Id).ToArray();
        var preview=await EvaluateAsync(batchId,images,ct);
        foreach(var image in images)
        {
            var items=preview.Rows.Where(x=>x.Candidate.SourceImageId==image.Id&&!x.Candidate.IsExcluded).ToArray();
            image.Status=items.Any(x=>!x.IsReviewed||x.Validation.Status=="Error")?OpeningImageStatus.NeedsReview:OpeningImageStatus.Recognized;
            image.UpdatedAt=DateTime.UtcNow;image.UpdatedBy=userId;
        }
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    private static void ValidateEdit(OpeningImportCandidate x)
    {
        var values=new (string? Value,int Max)[]{(x.Sku,200),(x.ItemName,500),(x.Specification,1000),(x.Warehouse,200),(x.Location,200),
            (x.Quantity,100),(x.Unit,100),(x.Cost,100),(x.Lot,200),(x.Serial,100),(x.Remark,1000)};
        if(values.Any(v=>v.Value?.Length>v.Max))throw new InvalidOperationException("修正欄位超過允許長度，請縮短後再儲存。");
    }
    private static OpeningSourceValues ImageSourceValues(OpeningImportCandidate row)
    {
        var values=new Dictionary<string,string?>
        {
            ["Sku"]=row.Sku,["Name"]=row.ItemName,["Specification"]=row.Specification,["Warehouse"]=row.Warehouse,
            ["Location"]=row.Location,["Quantity"]=row.Quantity,["Unit"]=row.Unit,["Cost"]=row.Cost,["Lot"]=row.Lot,
            ["Serial"]=row.Serial,["Remark"]=row.Remark
        };
        return new(values.Values.ToArray(),values);
    }
    public async Task<OpeningImageImportResult> ImportAsync(int batchId,IReadOnlyList<OpeningImageSelection> images,bool includeWarnings,bool confirmed,string userId,CancellationToken ct=default)
    {
        if(!confirmed)throw new InvalidOperationException("請確認已核對原圖與所有候選資料。");
        if(images.Select(x=>x.Id).Distinct().Count()!=images.Count)throw new InvalidOperationException("圖片選取資料重複。");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await BatchAsync(batchId,true,ct);
        var selected=await ImagesAsync(batchId,images.Select(x=>x.Id).ToArray(),ct);
        foreach(var image in selected)
        {
            if(image.Status is not (OpeningImageStatus.Recognized or OpeningImageStatus.NeedsReview))throw new InvalidOperationException("圖片尚未完成辨識、正在處理或已匯入，不能重複匯入。");
            if(image.RecognitionError!=null)throw new InvalidOperationException("此圖片上次辨識失敗，請先成功重新辨識再匯入；既有候選保留供核對。");
            Version(image.RowVersion,images.Single(x=>x.Id==image.Id).Version);
        }
        var preview=await EvaluateAsync(batchId,selected,ct);var included=preview.Rows.Where(x=>!x.Candidate.IsExcluded).ToArray();
        foreach(var image in selected)
            if(!included.Any(x=>x.Candidate.SourceImageId==image.Id))throw new InvalidOperationException("每張選取圖片至少需要一筆未排除的候選資料。");
        if(included.Any(x=>!x.IsReviewed))throw new InvalidOperationException("請先儲存修正並確認每筆候選資料，再匯入 Draft。");
        if(included.Any(x=>x.OpeningBalanceItemId.HasValue||x.Validation.Status=="Error"||x.Validation.Request is null))throw new InvalidOperationException("存在錯誤或已匯入的候選列；請修正或明確排除後重新預覽。");
        if(!includeWarnings&&included.Any(x=>x.Validation.Status=="Warning"))throw new InvalidOperationException("含 Warning（例如成本空白）；確認可接受後請勾選包含 Warning。");
        var fileIds=selected.Select(x=>x.FileMasterId).ToArray();
        var documents=await db.OpeningBalanceSourceDocuments.Where(x=>x.OpeningBalanceBatchId==batchId && x.DeletedAt==null &&
            fileIds.Contains(x.FileMasterId)).ToDictionaryAsync(x=>x.FileMasterId,ct);
        var imagesById=selected.ToDictionary(x=>x.Id);
        // Core owns all draft creation. Posting, ledger and balances are untouched.
        foreach(var row in included)
        {
            var item=await core.CreateItemAsync(row.Validation.Request!,userId,ct);
            var candidate=await db.OpeningBalanceImageCandidates.SingleAsync(x=>x.Id==row.Candidate.Id,ct);
            candidate.OpeningBalanceItemId=item.Id;candidate.UpdatedAt=DateTime.UtcNow;candidate.UpdatedBy=userId;
            if(documents.TryGetValue(imagesById[candidate.OpeningBalanceImageId].FileMasterId,out var document))
                db.OpeningBalanceSourceRows.Add(new OpeningBalanceSourceRow
                {
                    SourceDocumentId=document.Id,OpeningBalanceItemId=item.Id,PageNumber=1,RowNumber=candidate.SourceSequence,
                    OriginalValuesJson=candidate.OriginalValuesJson??"[]"
                });
        }
        foreach(var document in documents.Values)document.ParseStatus="Imported";
        foreach(var image in selected){image.Status=OpeningImageStatus.Imported;image.ImportedAt=DateTime.UtcNow;image.ImportedBy=userId;image.UpdatedAt=DateTime.UtcNow;image.UpdatedBy=userId;}
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return new(batchId,selected.Count,included.Length,preview.Rows.Count-included.Length,included.Count(x=>x.Validation.Status=="Warning"));
    }
}
