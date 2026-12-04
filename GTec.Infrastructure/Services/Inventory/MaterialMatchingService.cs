using GTec.Application.Inventory;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace GTec.Infrastructure.Services.Inventory;

public sealed class MaterialMatchingService(ApplicationDbContext db):IMaterialMatchingService
{
    public static string AliasHash(MaterialSource source)=>MaterialText.Hash(source.Sku,source.Name,source.Specification,source.Unit);
    public static string Hash(MaterialSource source)=>MaterialText.Hash(source.Sku,source.Name,source.Specification,source.Unit,source.Brand,source.Model);
    public static string TargetHash(MaterialMaster item)=>MaterialText.Hash(item.Source.Sku,item.Source.Name,item.Source.Specification,item.Source.Unit,item.Source.Brand,item.Source.Model,item.SkuName,item.UnitId.ToString(System.Globalization.CultureInfo.InvariantCulture));
    public async Task<MaterialWorkspace> LoadAsync(int? batchId,CancellationToken ct=default)
    {
        var masters=await db.LiveProductSkus.AsNoTracking().Select(x=>new MaterialMaster{
            Id=x.Id,ProductId=x.ProductId,UnitId=x.BaseUnitId,Code=x.SkuCode,ProductCode=x.Product.ProductCode,Name=x.Product.ProductName,
            SkuName=x.SkuName,Specification=x.Product.SpecificationSummary,Unit=x.BaseUnit.UnitCode,UnitName=x.BaseUnit.UnitName,Symbol=x.BaseUnit.DisplaySymbol,
            Barcode=x.Barcode,ManufacturerPartNumber=x.ManufacturerPartNumber??x.Product.ManufacturerPartNumber,
            Brand=x.Product.ProductBrand==null?null:x.Product.ProductBrand.BrandName,Model=x.Product.ModelNumber,
            Active=x.IsActive&&x.Product.IsActive,StockItem=x.Product.InternalProfile!=null&&x.Product.InternalProfile.IsStockItem,
            Used=db.InventoryTransactions.Any(t=>t.ProductSkuId==x.Id)||db.InventoryBalances.Any(b=>b.ProductSkuId==x.Id)||db.OpeningBalanceItems.Any(i=>i.ProductSkuId==x.Id)
        }).ToListAsync(ct);
        var aliases=await db.ProductSkuSourceAliases.AsNoTracking().Where(x=>x.IsActive).ToListAsync(ct);
        var decisions=await db.OpeningMaterialDecisions.AsNoTracking().Where(x=>x.SourceKind=="Master"||(batchId!=null&&x.OpeningBalanceBatchId==batchId))
            .OrderByDescending(x=>x.Id).ToListAsync(ct);
        return new(masters,aliases,decisions);
    }
    private static bool Same(string? a,string? b)=>MaterialText.Key(a).Length>0&&MaterialText.Key(a)==MaterialText.Key(b);
    public MaterialMatch Match(MaterialWorkspace workspace,MaterialSource source,string kind,string reference,int? currentSkuId=null)
    {
        var result=new MaterialMatch{Fingerprint=Hash(source)};
        var import=kind is "Excel" or "Image" or "Draft";
        var pool=workspace.Masters.Where(x=>!import||(x.Active&&x.StockItem)).ToArray();
        var sourceCode=MaterialText.Key(source.Sku);
        MaterialMaster[] exact=sourceCode.Length==0?[]:pool.Where(x=>MaterialText.Key(x.Code)==sourceCode).ToArray();
        if(exact.Length==0&&sourceCode.Length>0)
        {
            foreach(var matches in new[]{pool.Where(x=>Same(source.Sku,x.ProductCode)).ToArray(),pool.Where(x=>Same(source.Sku,x.Barcode)||Same(source.Sku,x.ManufacturerPartNumber)).ToArray()})
            {if(matches.Length>0){exact=matches;break;}}
        }
        if(exact.Length==1)result.ResolvedSkuId=exact[0].Id;
        if(exact.Length>1){result.Risk="High";result.NeedsReview=true;result.Messages.Add("識別碼／正規化 SKU 對應多筆主檔，屬高風險；請人工選擇，不會自動保留其中一筆。");}
        var candidates=new List<MaterialCandidate>();
        foreach(var item in pool.Where(x=>x.Id!=currentSkuId))
        {
            var reasons=new List<string>();decimal score=0;
            if(exact.Any(x=>x.Id==item.Id)){score=1;reasons.Add("SKU／既有唯一識別碼相符");}
            var name=Math.Max(MaterialText.Similarity(source.Name,item.Name),MaterialText.Similarity(source.Name,item.SkuName));
            var spec=MaterialText.Similarity(source.Specification,item.Specification);
            if(name==1){score=Math.Max(score,spec==1 ? 0.96m : 0.85m);reasons.Add("名稱相符（仍須核對規格／型號）");}
            else if(name>=.9m&&spec>=.85m){score=Math.Max(score,.93m);reasons.Add("名稱與規格高度相似");}
            else if(spec==1&&name>=.45m){score=Math.Max(score,.9m);reasons.Add("規格相符，名稱有差異");}
            else if(name>=.7m){score=Math.Max(score,.7m+.1m*spec);reasons.Add("名稱相近");}
            if(score==0)continue;
            if(Same(source.Unit,item.Unit)||Same(source.Unit,item.UnitName)||Same(source.Unit,item.Symbol))reasons.Add("基本單位相符");
            else if(MaterialText.Key(source.Unit).Length>0)reasons.Add("基本單位不同；不能直接沿用原數量替換 Draft SKU");
            if(Same(source.Brand,item.Brand))reasons.Add("Brand 相符");
            if(Same(source.Model,item.Model))reasons.Add("Model 相符");
            else if(MaterialText.Key(source.Model).Length>0&&MaterialText.Key(item.Model).Length>0)reasons.Add("Model 不同，請特別核對");
            var excluded=workspace.Decisions.Any(d=>d.SourceKind==kind&&d.SourceReference==reference&&d.SourceHash==result.Fingerprint&&
                d.Decision=="NotDuplicate"&&d.MatchedSkuId==item.Id&&d.TargetHash==TargetHash(item));
            if(!excluded)candidates.Add(new(item,score>=.9m?"High":"Possible",score,reasons));
        }
        result.CandidateCount=candidates.Count;
        result.Candidates=candidates.OrderByDescending(x=>x.Score).ThenBy(x=>x.Item.Code).Take(10).ToArray();
        if(result.Risk!="High")result.Risk=result.Candidates.Any(x=>x.Risk=="High"&&x.Item.Id!=result.ResolvedSkuId)?"High":
            result.Candidates.Any(x=>x.Item.Id!=result.ResolvedSkuId)?"Possible":"None";
        var alias=workspace.Aliases.SingleOrDefault(x=>x.SourceHash==AliasHash(source));
        var aliasTarget=alias==null?null:pool.SingleOrDefault(x=>x.Id==alias.ProductSkuId);
        if(aliasTarget!=null)
        {
            if(result.ResolvedSkuId.HasValue&&result.ResolvedSkuId!=aliasTarget.Id){result.NeedsReview=true;result.Messages.Add("人工 Alias 與現有 SKU 識別碼指向不同主檔，請重新確認。");}
            else if(exact.Length<=1){result.ResolvedSkuId=aliasTarget.Id;result.Decision="ConfirmedAlias";result.Messages.Add("沿用已人工確認的精確來源對照。");}
        }
        var resolved=pool.SingleOrDefault(x=>x.Id==result.ResolvedSkuId);
        if(resolved!=null&&result.Decision!="ConfirmedAlias")
        {
            if(MaterialText.Key(source.Name).Length>0&&!Same(source.Name,resolved.Name)&&!Same(source.Name,resolved.SkuName))
            {result.NeedsReview=true;result.Messages.Add("來源品名與指定主檔不一致，請人工核對。");}
            if(MaterialText.Key(source.Specification).Length>0&&!Same(source.Specification,resolved.Specification))
            {result.NeedsReview=true;result.Messages.Add("來源規格與指定主檔不一致，請人工核對。");}
        }
        if(import&&result.Decision!="ConfirmedAlias"&&result.Risk=="High"&&result.Candidates.Any(x=>x.Item.Id!=result.ResolvedSkuId))result.NeedsReview=true;
        var decision=workspace.Decisions.FirstOrDefault(x=>x.SourceKind==kind&&x.SourceReference==reference&&x.SourceHash==result.Fingerprint&&
            x.Decision is "UseExisting" or "KeepCurrent" or "SameMaterial" or "NotDuplicate");
        if(decision?.Decision=="NotDuplicate"&&decision.MatchedSkuId==result.ResolvedSkuId)
        {result.ResolvedSkuId=null;result.NeedsReview=true;result.Messages.Add("已人工排除原對應主檔，請另行指定物料或明確保留目前物料。");}
        if(decision?.MatchedSkuId is int chosen&&decision.Decision!="NotDuplicate")
        {
            var target=pool.SingleOrDefault(x=>x.Id==chosen);
            if(target!=null&&decision.TargetHash==TargetHash(target))
            {result.ResolvedSkuId=chosen;result.NeedsReview=false;result.Decision=decision.Decision;result.Messages.Add("已人工確認對應主檔；其餘數量、單位、Tracking 規則仍須通過既有驗證。");}
            else{result.NeedsReview=true;result.Messages.Add("已確認主檔已變更／停用，需重新確認。");}
        }
        if(import&&!result.ResolvedSkuId.HasValue){result.NeedsReview=true;result.Messages.Add("找不到可直接採用的物料，請檢視候選並人工指定；不會只靠品名自動建檔或指定 SKU。");}
        return result;
    }
}
