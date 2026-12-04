using System.Data;
using System.Text.Json;
using GTec.Application.Inventory;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace GTec.Infrastructure.Services.Inventory;

public sealed class MaterialReviewService(ApplicationDbContext db,IMaterialMatchingService matching,IOpeningExcelImportService excel,IInventoryFoundationService core):IMaterialReviewService
{
    private static string Version(object value)=>MaterialText.Snapshot(JsonSerializer.Serialize(value));
    private static void CheckVersion(string expected,string provided)
    {if(expected!=provided)throw new InvalidOperationException("來源或主檔已更新，請重新比較後再確認。");}
    private static bool SameUnit(MaterialMaster from,MaterialMaster to)=>from.UnitId==to.UnitId;
    private IQueryable<OpeningBalanceBatch> TerminalBatches => db.OpeningBalanceBatches.AsNoTracking()
        .Where(x=>x.Status=="Posted" || x.Status=="Reversed" || x.Status=="Cancelled");

    public Task<bool> IsTerminalBatchSourceAsync(MaterialReviewContext context,CancellationToken ct=default)
    {
        var batches = TerminalBatches;
        return context.Kind switch
        {
            "Draft" => batches.AnyAsync(b=>db.OpeningBalanceItems.Any(i=>i.Id==context.Id && i.OpeningBalanceBatchId==b.Id),ct),
            "Image" => batches.AnyAsync(b=>db.OpeningBalanceImages.Any(image=>image.OpeningBalanceBatchId==b.Id &&
                db.OpeningBalanceImageCandidates.Any(row=>row.Id==context.Id && row.OpeningBalanceImageId==image.Id)),ct),
            "Excel" when !string.IsNullOrEmpty(context.Token) => batches.AnyAsync(b=>db.OpeningBalanceExcelImports
                .Any(session=>session.SessionKey==context.Token && session.OpeningBalanceBatchId==b.Id),ct),
            _ => Task.FromResult(false)
        };
    }

    private static MaterialSource? OriginalSnapshot(string? json)
    {
        if(string.IsNullOrWhiteSpace(json) || !json.TrimStart().StartsWith('{'))return null;
        try
        {
            var mapped=JsonSerializer.Deserialize<OpeningSourceValues>(json)?.Mapped;
            if(mapped is null)return null;
            string? Value(string key)=>mapped.GetValueOrDefault(key);
            return new(Value("Sku"),Value("Name"),Value("Specification"),Value("Unit"),Value("Brand"),Value("Model"));
        }
        catch(JsonException){return null;}
    }
    public async Task<MaterialListPage> ListAsync(string? keyword,int page,bool onlySuspected,CancellationToken ct=default)
    {
        var workspace=await matching.LoadAsync(null,ct);var key=MaterialText.Key(keyword);
        var items=workspace.Masters.Where(x=>key.Length==0||new[]{x.Code,x.Name,x.SkuName,x.Specification,x.Model}.Any(v=>MaterialText.Key(v).Contains(key))).OrderBy(x=>x.Code).ToArray();
        // Match each displayed SKU only, unless a suspected-only filter explicitly requires all filtered candidates.
        if(onlySuspected)
        {
            var rows=items.Select(x=>new MaterialListRow(x,matching.Match(workspace,x.Source,"Master",x.Id.ToString(),x.Id))).Where(x=>x.Match.Risk!="None").ToArray();
            page=Math.Clamp(page,1,Math.Max(1,(rows.Length+19)/20));return new(rows.Skip((page-1)*20).Take(20).ToArray(),rows.Length,page,keyword);
        }
        page=Math.Clamp(page,1,Math.Max(1,(items.Length+19)/20));
        return new(items.Skip((page-1)*20).Take(20).Select(x=>new MaterialListRow(x,matching.Match(workspace,x.Source,"Master",x.Id.ToString(),x.Id))).ToArray(),items.Length,page,keyword);
    }
    public async Task<MaterialReviewPage> ReviewAsync(MaterialReviewContext context,string userId,string? search=null,CancellationToken ct=default)
    {
        MaterialSource source;string reference,version;int? batchId=null,current=null;bool readOnly=false;
        IReadOnlyList<MaterialCleanupChange> changes=[];
        MaterialSource? originalSource=null;
        var originalSourceLabel="未記錄";
        if(context.Kind=="Excel")
        {
            var historical=await db.OpeningBalanceExcelImports.AsNoTracking().SingleOrDefaultAsync(x=>
                x.SessionKey==context.Token && x.CreatedBy==userId &&
                TerminalBatches.Any(batch=>batch.Id==x.OpeningBalanceBatchId),ct);
            if(historical is not null)
            {
                var saved=await (from row in db.OpeningBalanceSourceRows.AsNoTracking()
                    join document in db.OpeningBalanceSourceDocuments on row.SourceDocumentId equals document.Id
                    join item in db.OpeningBalanceItems on row.OpeningBalanceItemId equals item.Id
                    where document.Id==historical.SourceDocumentId && document.OpeningBalanceBatchId==historical.OpeningBalanceBatchId &&
                        item.OpeningBalanceBatchId==historical.OpeningBalanceBatchId && row.RowNumber==context.RowNumber &&
                        (document.DocumentType=="Excel" || row.WorksheetName!=null) && row.WorksheetName==historical.WorksheetName
                    select new {row.OriginalValuesJson,document.DocumentType,item.ProductSkuId}).Take(2).ToListAsync(ct);
                var entry=saved.Count==1?saved[0]:null;
                originalSource=OriginalSnapshot(entry?.OriginalValuesJson);
                originalSourceLabel=entry?.DocumentType??"Excel／文件匯入";
                source=originalSource??new(null,null,null,null);
                reference=$"{historical.Id}:{MaterialText.Snapshot(historical.WorksheetName??"")[..16]}:{context.RowNumber}";
                batchId=historical.OpeningBalanceBatchId;
                current=entry?.ProductSkuId;
                version=Version(new{source,historical.Revision,reference});
            }
            else
            {
                var preview=await excel.PreviewAsync(context.Token??"",null,userId,ct);
                var row=preview.Rows.SingleOrDefault(x=>x.RowNumber==context.RowNumber)??throw new InvalidOperationException("找不到目前 Worksheet 的來源列。");
                source=row.MaterialSource??throw new InvalidOperationException("請先完成 Mapping。");reference=row.MaterialReference;batchId=preview.Session.BatchId;
                current=row.MatchedSkuId;version=Version(new{source,preview.Session.Revision,reference});
                originalSource=source;originalSourceLabel=preview.Session.DocumentType;
            }
        }
        else if(context.Kind=="Image")
        {
            var row=await db.OpeningBalanceImageCandidates.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==context.Id,ct)??throw new InvalidOperationException("找不到圖片候選。");
            var image=await db.OpeningBalanceImages.AsNoTracking().SingleAsync(x=>x.Id==row.OpeningBalanceImageId,ct);
            batchId=image.OpeningBalanceBatchId;
            var batch=await db.OpeningBalanceBatches.AsNoTracking().SingleAsync(x=>x.Id==batchId,ct);
            source=new(row.Sku,row.ItemName,row.Specification,row.Unit);reference=row.Id.ToString();
            originalSource=OriginalSnapshot(row.OriginalValuesJson);
            originalSourceLabel=image.ClientUploadId is null?"圖片辨識":"PWA 圖片";
            readOnly=batch.Status!="Draft"||!GTec.Domain.Inventory.OpeningImageStatus.CanEditCandidates(image.Status)||row.OpeningBalanceItemId!=null;
            version=Version(new{CandidateVersion=row.RowVersion,ImageVersion=image.RowVersion,BatchVersion=batch.RowVersion,source});
            changes=[new("Sku",row.Sku,MaterialText.Clean(row.Sku).ToUpperInvariant()),new("ItemName",row.ItemName,MaterialText.Optional(row.ItemName)),
                new("Specification",row.Specification,MaterialText.Optional(row.Specification)),new("Unit",row.Unit,MaterialText.Optional(row.Unit))];
        }
        else if(context.Kind=="Draft")
        {
            var item=await db.OpeningBalanceItems.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==context.Id,ct)??throw new InvalidOperationException("找不到盤點明細。");
            var batch=await db.OpeningBalanceBatches.AsNoTracking().SingleAsync(x=>x.Id==item.OpeningBalanceBatchId,ct);
            batchId=batch.Id;current=item.ProductSkuId;reference=item.Id.ToString();readOnly=batch.Status!="Draft"||item.Status is not ("Draft" or "PendingReview" or "Confirmed");
            var catalog=await matching.LoadAsync(batchId,ct);var sku=catalog.Masters.SingleOrDefault(x=>x.Id==current);
            source=sku?.Source??new(null,null,null,null);version=Version(new{ItemVersion=item.RowVersion,BatchVersion=batch.RowVersion,source});
            var imageSource=await (from candidate in db.OpeningBalanceImageCandidates.AsNoTracking()
                join image in db.OpeningBalanceImages on candidate.OpeningBalanceImageId equals image.Id
                where candidate.OpeningBalanceItemId==item.Id && image.OpeningBalanceBatchId==batch.Id
                orderby candidate.Id
                select new {candidate.OriginalValuesJson,image.ClientUploadId}).FirstOrDefaultAsync(ct);
            var documentSource=await (from row in db.OpeningBalanceSourceRows.AsNoTracking()
                join document in db.OpeningBalanceSourceDocuments on row.SourceDocumentId equals document.Id
                where row.OpeningBalanceItemId==item.Id && document.OpeningBalanceBatchId==batch.Id
                select new {row.OriginalValuesJson,document.DocumentType}).SingleOrDefaultAsync(ct);
            if(imageSource is not null)
            {
                originalSourceLabel=imageSource.ClientUploadId is null?"圖片辨識":"PWA 圖片";
                originalSource=OriginalSnapshot(imageSource.OriginalValuesJson);
            }
            else if(documentSource is not null)
            {
                originalSourceLabel=documentSource.DocumentType;
                originalSource=OriginalSnapshot(documentSource.OriginalValuesJson);
            }
            else if(await db.CaptureDraftFormalReceiveLinks.AsNoTracking().AnyAsync(x=>x.OpeningBalanceItemId==item.Id,ct))
                originalSourceLabel="Capture";
            else if(item.SourceDescription?.StartsWith("Excel Import #",StringComparison.Ordinal)==true)
                originalSourceLabel="Excel";
            else if(string.IsNullOrWhiteSpace(item.SourceDescription))
                originalSourceLabel="手動建立／既有明細";
            changes=[new("SerialNumber",item.SerialNumber,MaterialText.Optional(item.SerialNumber)),new("SourceDescription",item.SourceDescription,MaterialText.Optional(item.SourceDescription))];
        }
        else if(context.Kind=="Master")
        {
            var sku=await db.ProductSkus.AsNoTracking().Include(x=>x.Product).Include(x=>x.BaseUnit).Include(x=>x.Product.ProductBrand)
                .SingleOrDefaultAsync(x=>x.Id==context.Id,ct)??throw new InvalidOperationException("找不到 SKU 主檔。");
            source=new(sku.SkuCode,sku.Product.ProductName,sku.Product.SpecificationSummary,sku.BaseUnit.UnitCode,sku.Product.ProductBrand?.BrandName,sku.Product.ModelNumber);
            reference=sku.Id.ToString();current=sku.Id;version=Version(new{source,sku.SkuName,sku.ProductId,sku.BaseUnitId,sku.UpdatedAt,ProductUpdatedAt=sku.Product.UpdatedAt});
            changes=[new("SkuName",sku.SkuName,MaterialText.Optional(sku.SkuName)),
                new("ProductName",sku.Product.ProductName,MaterialText.Clean(sku.Product.ProductName)),new("SpecificationSummary",sku.Product.SpecificationSummary,MaterialText.Optional(sku.Product.SpecificationSummary)),
                new("ModelNumber",sku.Product.ModelNumber,MaterialText.Optional(sku.Product.ModelNumber))];
        }
        else throw new InvalidOperationException("不支援此來源類型。");
        var workspace=await matching.LoadAsync(batchId,ct);var match=matching.Match(workspace,source,context.Kind,reference,current);
        var key=MaterialText.Key(search);var targets=key.Length==0?match.Candidates.Select(x=>x.Item).ToArray():
            workspace.Masters.Where(x=>x.Active&&(MaterialText.Key(x.Code).Contains(key)||MaterialText.Key(x.Name).Contains(key)||MaterialText.Key(x.Specification).Contains(key))).Take(20).ToArray();
        if((current??match.ResolvedSkuId) is int existingId&&workspace.Masters.SingleOrDefault(x=>x.Id==existingId) is MaterialMaster original)
            targets=targets.Append(original).DistinctBy(x=>x.Id).ToArray();
        var terminal=batchId.HasValue && await TerminalBatches.AnyAsync(x=>x.Id==batchId.Value,ct);
        return new(){Context=context,Source=source,OriginalSource=originalSource,OriginalSourceLabel=originalSourceLabel,
            CurrentSku=workspace.Masters.SingleOrDefault(x=>x.Id==current),Reference=reference,Version=version,BatchId=batchId,
            CurrentSkuId=current,ReadOnly=readOnly||terminal,TerminalBatch=terminal,Match=match,
            SearchResults=targets,History=workspace.Decisions.Where(x=>x.SourceKind==context.Kind&&x.SourceReference==reference).Take(20).ToArray(),
            Cleanup=changes.Where(x=>x.Before!=x.After).ToArray()};
    }
    private void Record(MaterialReviewPage page,string decision,int? target,string? targetHash,string userId,object? extra=null)
    {
        db.OpeningMaterialDecisions.Add(new(){OpeningBalanceBatchId=page.BatchId,SourceSkuId=page.CurrentSkuId,MatchedSkuId=target,
            SourceKind=page.Context.Kind,SourceReference=page.Reference,SourceHash=MaterialMatchingService.Hash(page.Source),TargetHash=targetHash,
            SourceJson=JsonSerializer.Serialize(new{Source=page.Source,Details=extra}),Decision=decision,CreatedAt=DateTime.UtcNow,CreatedBy=userId});
    }
    public async Task DecideAsync(MaterialReviewContext context,string version,string decision,int? targetSkuId,string targetHash,bool saveAlias,string userId,CancellationToken ct=default)
    {
        if(decision is not ("UseExisting" or "KeepCurrent" or "SameMaterial" or "NotDuplicate"))throw new InvalidOperationException("請選擇有效的人工判斷。");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        if(await IsTerminalBatchSourceAsync(context,ct))throw new InvalidOperationException("已終結批次僅供查閱，不能新增或修改物料判斷。");
        var page=await ReviewAsync(context,userId,null,ct);CheckVersion(page.Version,version);
        if(page.ReadOnly&&context.Kind=="Image")throw new InvalidOperationException("圖片已處理／正在辨識，請到已匯入的 Draft 明細或 Posted 追溯頁記錄問題。");
        if(decision=="KeepCurrent")
        {var retained=page.CurrentSkuId??page.Match.ResolvedSkuId;if(targetSkuId!=retained)throw new InvalidOperationException("保留目前物料時，請選擇目前已對應的 SKU。");targetSkuId=retained;}
        var workspace=await matching.LoadAsync(page.BatchId,ct);
        var target=workspace.Masters.SingleOrDefault(x=>x.Id==targetSkuId)??throw new InvalidOperationException("請選擇明確的主檔；沒有 SKU 的來源不能直接保留為正式物料。");
        if(MaterialMatchingService.TargetHash(target)!=targetHash)throw new InvalidOperationException("指定主檔已更新，請重新比較後再確認。");
        if(saveAlias&&MaterialText.Key(page.Source.Sku).Length==0&&MaterialText.Key(page.Source.Name).Length==0)throw new InvalidOperationException("來源至少需要 SKU 或品名才能建立可重用 Alias。");
        if(!page.ReadOnly&&(context.Kind!="Master"||saveAlias)&&(!target.Active||((context.Kind is "Excel" or "Image" or "Draft")&&!target.StockItem)))throw new InvalidOperationException("目標主檔未啟用或不是庫存物料。");
        if(saveAlias&&(page.ReadOnly||decision is not ("UseExisting" or "SameMaterial")))throw new InvalidOperationException("只有可編輯來源的指定物料／同一物料確認可建立 Alias。");
        if(!page.ReadOnly&&context.Kind=="Draft"&&(decision is "UseExisting" or "SameMaterial"))
        {
            var item=await db.OpeningBalanceItems.AsNoTracking().SingleAsync(x=>x.Id==context.Id,ct);
            if(item.ProductSkuId.HasValue)
            {var old=workspace.Masters.Single(x=>x.Id==item.ProductSkuId);if(!SameUnit(old,target))throw new InvalidOperationException("新舊 SKU 基本單位不同，本版不能保留原數量直接替換；請回既有明細頁人工處理。");}
            if(item.InventoryLotId.HasValue&&!await db.InventoryLots.AnyAsync(x=>x.Id==item.InventoryLotId&&x.ProductSkuId==target.Id,ct))throw new InvalidOperationException("既有 Lot 屬於其他 SKU，不能直接替換。");
            var request=new CreateOpeningItemRequest(item.OpeningBalanceBatchId,target.Id,item.WarehouseLocationId,item.AvailableQuantity,item.PendingInspectionQuantity,
                item.DamagedQuantity,item.ScrapQuantity,item.UnitCost,item.SerialNumber,item.SourceDescription);
            if(item.ProductSkuId!=target.Id){await core.ValidateDraftItemAsync(request,ct);await core.UpdateItemAsync(item.Id,request,item.RowVersion,userId,ct);}
        }
        if(saveAlias)
        {
            var hash=MaterialMatchingService.AliasHash(page.Source);
            var alias=await db.ProductSkuSourceAliases.SingleOrDefaultAsync(x=>x.SourceHash==hash,ct);
            if(alias!=null&&alias.IsActive&&alias.ProductSkuId!=target.Id)throw new InvalidOperationException("此精確來源已對照到另一主檔，請先停用舊 Alias 並人工檢查；本版不自動覆寫對照。");
            if(alias==null)db.ProductSkuSourceAliases.Add(new(){SourceHash=hash,SourceJson=JsonSerializer.Serialize(page.Source),ProductSkuId=target.Id,IsActive=true,CreatedAt=DateTime.UtcNow,CreatedBy=userId});
            else{alias.ProductSkuId=target.Id;alias.IsActive=true;alias.UpdatedAt=DateTime.UtcNow;alias.UpdatedBy=userId;}
        }
        Record(page,decision,target.Id,MaterialMatchingService.TargetHash(target),userId,new{Alias=saveAlias,RecordOnly=page.ReadOnly});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task CleanupAsync(MaterialReviewContext context,string version,bool confirmed,string userId,CancellationToken ct=default)
    {
        if(!confirmed)throw new InvalidOperationException("請確認本次顯示的格式清理差異。");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        if(await IsTerminalBatchSourceAsync(context,ct))throw new InvalidOperationException("已終結批次僅供查閱，不能修改物料資料。");
        if(context.Kind=="Master")await GTec.Infrastructure.Services.Common.NumberingCommitLock.AcquireAsync(db,"ProductSku",ct);
        var page=await ReviewAsync(context,userId,null,ct);CheckVersion(page.Version,version);
        if(page.ReadOnly)throw new InvalidOperationException("已完成來源只能記錄，不可清理或修改。");
        if(page.Cleanup.Count==0)throw new InvalidOperationException("沒有需要套用的格式清理。");
        if(context.Kind=="Master")
        {
            var sku=await db.LiveProductSkus.Include(x=>x.Product).SingleAsync(x=>x.Id==context.Id,ct);
            var code=sku.SkuCode;
            _=SkuCodeRules.Sequence(sku.Product.ProductCode,code);
            var workspace=await matching.LoadAsync(null,ct);
            if(workspace.Masters.Any(x=>x.Id!=sku.Id&&MaterialText.Key(x.Code)==code))throw new InvalidOperationException("清理後 SKU 與其他主檔衝突，請先人工處理高風險候選。");
            if((code.Length is <1 or >80)||(MaterialText.Clean(sku.Product.ProductName).Length is <1 or >200)||MaterialText.Clean(sku.SkuName).Length>200||MaterialText.Clean(sku.Product.SpecificationSummary).Length>1000||MaterialText.Clean(sku.Product.ModelNumber).Length>100)throw new InvalidOperationException("清理後的 SKU／品名長度不符合主檔規則。");
            var naming=new GTec.Infrastructure.Services.Products.ProductSkuNamingService(db);
            await naming.ValidateProductAsync(sku.Product,ct);
            var cleanedName=await naming.ResolveAsync(sku.Product,sku.Id,MaterialText.Optional(sku.SkuName),false,ct);
            sku.SkuName=cleanedName;sku.Product.ProductName=MaterialText.Clean(sku.Product.ProductName);
            sku.Product.SpecificationSummary=MaterialText.Optional(sku.Product.SpecificationSummary);sku.Product.ModelNumber=MaterialText.Optional(sku.Product.ModelNumber);
            sku.UpdatedAt=DateTime.UtcNow;sku.Product.UpdatedAt=DateTime.UtcNow;sku.Product.UpdatedBy=userId;
        }
        else if(context.Kind=="Image")
        {
            var candidate=await db.OpeningBalanceImageCandidates.SingleAsync(x=>x.Id==context.Id,ct);
            candidate.Sku=MaterialText.Optional(candidate.Sku)?.ToUpperInvariant();candidate.ItemName=MaterialText.Optional(candidate.ItemName);
            candidate.Specification=MaterialText.Optional(candidate.Specification);candidate.Unit=MaterialText.Optional(candidate.Unit);
            candidate.IsReviewed=false;candidate.UpdatedAt=DateTime.UtcNow;candidate.UpdatedBy=userId;
            var image=await db.OpeningBalanceImages.SingleAsync(x=>x.Id==candidate.OpeningBalanceImageId,ct);image.Status=OpeningImageStatus.NeedsReview;
            image.UpdatedAt=DateTime.UtcNow;image.UpdatedBy=userId;
        }
        else if(context.Kind=="Draft")
        {
            var item=await db.OpeningBalanceItems.AsNoTracking().SingleAsync(x=>x.Id==context.Id,ct);
            var request=new CreateOpeningItemRequest(item.OpeningBalanceBatchId,item.ProductSkuId,item.WarehouseLocationId,item.AvailableQuantity,item.PendingInspectionQuantity,
                item.DamagedQuantity,item.ScrapQuantity,item.UnitCost,MaterialText.Optional(item.SerialNumber),MaterialText.Optional(item.SourceDescription));
            await core.UpdateItemAsync(item.Id,request,item.RowVersion,userId,ct);
        }
        else throw new InvalidOperationException("Excel 來源保留原始值；請使用 Mapping／人工物料對照，不會改寫原檔。");
        Record(page,"Cleanup",page.CurrentSkuId,null,userId,page.Cleanup);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task<IReadOnlyList<ProductSkuSourceAlias>> AliasesAsync(int page,CancellationToken ct=default)=>
        await db.ProductSkuSourceAliases.AsNoTracking().OrderByDescending(x=>x.Id).Skip((Math.Max(1,page)-1)*20).Take(20).ToListAsync(ct);
    public async Task SetAliasActiveAsync(int id,string version,bool active,string userId,CancellationToken ct=default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var alias=await db.ProductSkuSourceAliases.SingleAsync(x=>x.Id==id,ct);
        byte[] bytes;try{bytes=Convert.FromBase64String(version);}catch(FormatException){throw new InvalidOperationException("Alias 版本無效。");}
        if(!alias.RowVersion.SequenceEqual(bytes))throw new InvalidOperationException("Alias 已更新，請重新查閱。");
        alias.IsActive=active;alias.UpdatedAt=DateTime.UtcNow;alias.UpdatedBy=userId;
        db.OpeningMaterialDecisions.Add(new(){SourceKind="Master",SourceReference=$"Alias:{id}",SourceHash=alias.SourceHash,MatchedSkuId=alias.ProductSkuId,
            SourceJson=alias.SourceJson,Decision=active?"AliasEnabled":"AliasDisabled",CreatedAt=DateTime.UtcNow,CreatedBy=userId});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
}
