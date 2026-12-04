using System.Globalization;
using GTec.Domain.Entities;
using GTec.Domain.Products;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Products;

/// <summary>Request-scoped adapter. No seed, background, startup or bulk rewrite registration.</summary>
public sealed class ProductSkuNamingService(ApplicationDbContext db)
{
    public async Task<SkuNameFormatter.Input> InputAsync(Product product, int? skuId, CancellationToken ct)
    {
        var values = await db.ProductAttributeValues.AsNoTracking().Include(x=>x.ProductAttribute).ThenInclude(x=>x.Unit)
            .Where(x=>(x.ProductId==product.Id && x.ProductSkuId==null) || (skuId!=null && x.ProductSkuId==skuId))
            .ToListAsync(ct);
        return await InputFromValuesAsync(product, values, ct);
    }

    internal async Task<SkuNameFormatter.Input> InputFromValuesAsync(Product product, IEnumerable<ProductAttributeValue> values, CancellationToken ct)
    {
        // SKU-level values override product-level values for the same attribute, including an explicitly empty value.
        var attributes = values.GroupBy(x=>x.ProductAttributeId).Select(g=>g.OrderByDescending(x=>x.ProductSkuId.HasValue).ThenByDescending(x=>x.Id).First())
            .Where(x=>x.ProductAttribute.IsActive).Select(x=>new SkuNameFormatter.Attribute(x.ProductAttribute.AttributeName,
                Display(x),x.ProductAttribute.SortOrder,x.ProductAttribute.AttributeCode,x.ProductAttribute.DataType)).ToArray();
        var category=await db.ProductCategories.AsNoTracking().Where(x=>x.Id==product.ProductCategoryId).Select(x=>x.CategoryCode+" "+x.CategoryName).FirstOrDefaultAsync(ct);
        var type=await db.ProductTypes.AsNoTracking().Where(x=>x.Id==product.ProductTypeId).Select(x=>x.TypeCode+" "+x.TypeName).FirstOrDefaultAsync(ct);
        var brand=await db.ProductBrands.AsNoTracking().Where(x=>x.Id==product.ProductBrandId).Select(x=>x.BrandName).FirstOrDefaultAsync(ct);
        // A tightly recognized equipment specification may also come from the existing summary field.
        // Free-form notes, locations, packaging and transaction text are never parsed into names.
        var summary=product.SpecificationSummary?.Trim();
        if(!attributes.Any(x=>x.Name is "核心規格" or "電壓" or "額定電壓" or "馬力" or "功率" or "額定功率") &&
            !string.IsNullOrWhiteSpace(summary) && System.Text.RegularExpressions.Regex.IsMatch(summary,@"^(?:\d+(?:\.\d+)?\s*HP|(?:AC|DC)?\d+(?:V)?(?:/\d+)?V)$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            attributes=[..attributes,new SkuNameFormatter.Attribute("核心規格",summary)];
        return new(product.ProductName,attributes,product.ModelNumber,category,type,brand);
    }
    private static string? Display(ProductAttributeValue value)
    {
        var raw=value.ValueText?.Trim();
        if(string.IsNullOrWhiteSpace(raw) && value.ValueNumber.HasValue)raw=value.ValueNumber.Value.ToString("0.################",CultureInfo.InvariantCulture);
        if(string.IsNullOrWhiteSpace(raw))return null; // Boolean / dates do not become speculative engineering specifications.
        var unit=value.ProductAttribute.Unit?.DisplaySymbol ?? value.ProductAttribute.Unit?.UnitCode;
        if(value.ProductAttribute.AttributeName is "芯數" or "對數" or "孔數" or "層數")unit=null;
        if(value.ProductAttribute.AttributeName=="馬力" && string.IsNullOrWhiteSpace(unit))unit="HP";
        if(!string.IsNullOrWhiteSpace(unit) && System.Text.RegularExpressions.Regex.IsMatch(raw,@"^\d+(?:\.\d+)?$"))raw+=" "+unit;
        return raw;
    }
    public async Task<string> ResolveAsync(Product product,int? skuId,string? submitted,bool regenerate,CancellationToken ct)
    {
        var input=await InputAsync(product,skuId,ct);
        var name=regenerate || string.IsNullOrWhiteSpace(submitted) ? SkuNameFormatter.Build(input) : submitted.Trim();
        var error=SkuNameFormatter.Validate(name,input);
        if(error!=null)throw new InvalidOperationException(error);
        if(await db.ProductSkus.AsNoTracking().AnyAsync(x=>x.ProductId==product.Id && x.Id!=skuId && x.SkuName==name,ct))
            throw new InvalidOperationException("同一產品已有相同 SKU 名稱。請補入具有選型意義的穩定規格，再重新產生或輸入名稱；不可附加 SkuCode。");
        return name;
    }
    public async Task ValidateProductAsync(Product product,CancellationToken ct)
    {
        var brand=await db.ProductBrands.AsNoTracking().Where(x=>x.Id==product.ProductBrandId).Select(x=>x.BrandName).FirstOrDefaultAsync(ct);
        var error=SkuNameFormatter.ValidateProductName(product.ProductName,brand);
        if(error!=null)throw new InvalidOperationException(error);
    }
}
