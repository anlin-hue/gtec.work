using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Services.Common;
using Microsoft.EntityFrameworkCore;
namespace GTec.Infrastructure.Services.Products;

public static class ProductSkuCodeGenerator
{
    public static async Task<string> NextAsync(ApplicationDbContext db, int productId, CancellationToken ct)
    {
        // Lock ownership lasts through the caller's INSERT + Commit. Include inactive rows; SKUs are disabled, not deleted.
        await NumberingCommitLock.AcquireAsync(db, "ProductSku", ct);
        var product = await db.Products.AsNoTracking().SingleAsync(x => x.Id == productId, ct);
        var codes = await db.ProductSkus.AsNoTracking().Where(x => x.ProductId == productId).Select(x => x.SkuCode).ToListAsync(ct);
        return SkuCodeRules.Next(product.ProductCode, codes);
    }

    public static async Task<string> NextProductCodeAsync(ApplicationDbContext db, int productCategoryId, CancellationToken ct)
    {
        var category=await db.ProductCategories.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==productCategoryId,ct);
        if(category==null)throw new InvalidOperationException("請先選擇品項分類。");
        var prefix=(category.CategoryCode??string.Empty).Trim().ToUpperInvariant();
        if(string.IsNullOrWhiteSpace(prefix))throw new InvalidOperationException("品項分類尚未設定分類代碼。");
        var existing=await db.Products.AsNoTracking().Where(x=>x.ProductCode.StartsWith(prefix+"-"))
            .Select(x=>x.ProductCode).ToListAsync(ct);
        var max=0;
        foreach(var code in existing)
        {
            var tail=code[(prefix.Length+1)..];
            if(int.TryParse(tail,out var n)&&n>max)max=n;
        }
        return $"{prefix}-{checked(max+1):00000}";
    }
}
