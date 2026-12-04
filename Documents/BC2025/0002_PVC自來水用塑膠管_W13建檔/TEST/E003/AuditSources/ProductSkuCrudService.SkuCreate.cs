using System.Data;
using System.Globalization;
using System.Text;
using GTec.Domain.Entities;
using GTec.Domain.Products;
using GTec.Infrastructure.Services.Common;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Products;

public sealed partial class ProductSkuCrudService
{
    public sealed record SkuCreateInput(string? Name, bool AutoGenerate, string? Barcode, string? PartNumber,
        int? PurchaseUnitId, int? SalesUnitId, IReadOnlyList<AttributeInput> Attributes);
    public sealed record SkuCreateReview(string Name, string Suggested, string? Duplicate, bool Similar);

    public async Task<SkuCreateReview> ReviewSkuCreateAsync(int productId, SkuCreateInput input, CancellationToken ct)
    {
        var product = await db.LiveProducts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == productId && x.IsActive, ct)
            ?? throw new InvalidOperationException("請選擇啟用中的物料。");
        return await ReviewSkuCreateAsync(product, input, ct);
    }

    private async Task<SkuCreateReview> ReviewSkuCreateAsync(Product product, SkuCreateInput input, CancellationToken ct)
    {
        await ValidateProductAsync(product, ct);
        await ValidateSkuAttributeCategoryAsync(product.ProductCategoryId, input.Attributes, ct);
        var edit = new EditInput(input.AutoGenerate ? "" : input.Name ?? "", null, null, input.PartNumber,
            product.ProductCategoryId, product.ProductBrandId, product.BaseUnitId, input.PurchaseUnitId, input.SalesUnitId, null, input.Attributes);
        var result = await ValidateReceiveSkuAsync(product, edit, null, ct, previewName: true);
        var name = input.AutoGenerate ? result.Suggested : RequiredName(input.Name);
        var naming = new ProductSkuNamingService(db);
        var inherited = await db.ProductAttributeValues.AsNoTracking().Include(x => x.ProductAttribute).ThenInclude(x => x.Unit)
            .Where(x => x.ProductId == product.Id && x.ProductSkuId == null).ToListAsync(ct);
        var values = await naming.InputFromValuesAsync(product, await DraftValuesAsync(product, 0, input.Attributes, inherited, ct), ct);
        var error = SkuNameFormatter.Validate(name, values);
        if (error != null) throw new ProductSkuValidationException("Name", error);
        var partNumber = OptionalDraftText(input.PartNumber, 100, "ManufacturerPartNumber");
        var identity = await FindSkuIdentityAsync(product.Id, null, name, input.Attributes, ct, partNumber: partNumber, compareEmptySpecification: true);
        return new(name, result.Suggested, identity.Duplicate, identity.Similar);
    }

    public async Task<int> CreateSkuAsync(int productId, SkuCreateInput input,
        Func<int, CancellationToken, Task> attachPhotos, string actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await NumberingCommitLock.AcquireAsync(db, "ProductSkuCrud", ct);
        var product = await db.LiveProducts.SingleOrDefaultAsync(x => x.Id == productId && x.IsActive, ct)
            ?? throw new InvalidOperationException("請選擇啟用中的物料。");
        var review = await ReviewSkuCreateAsync(product, input, ct);
        if (review.Duplicate != null) throw new InvalidOperationException(review.Duplicate);
        var barcode = OptionalDraftText(input.Barcode, 100, "Barcode");
        if (barcode != null && await db.ProductSkus.AnyAsync(x => x.Barcode == barcode, ct))
            throw new InvalidOperationException("條碼已被其他品項使用。");
        var children = await db.LiveProductSkus.Where(x => x.ProductId == productId).Select(x => x.IsDefault).ToListAsync(ct);
        if (children.Count > 0 && children.Count(x => x) != 1)
            throw new InvalidOperationException("物料缺少唯一預設品項，請先人工修正。");
        var sku = new ProductSku
        {
            ProductId = product.Id, BaseUnitId = product.BaseUnitId, SkuName = review.Name,
            SkuCode = await ProductSkuCodeGenerator.NextAsync(db, product.Id, ct), Barcode = barcode,
            ManufacturerPartNumber = OptionalDraftText(input.PartNumber, 100, "ManufacturerPartNumber"),
            PurchaseUnitId = input.PurchaseUnitId, SalesUnitId = input.SalesUnitId, IsActive = true,
            IsDefault = children.Count == 0, CreatedAt = DateTime.UtcNow
        };
        db.ProductSkus.Add(sku);
        await db.SaveChangesAsync(ct);
        await SaveAttributesAsync(product.Id, sku.Id, input.Attributes, actor, ct);
        await attachPhotos(sku.Id, ct);
        await AuditAsync("Create", "ProductSku", sku.Id, actor, null,
            new { sku.ProductId, sku.SkuCode, sku.SkuName, sku.IsDefault, sku.IsActive }, null, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return sku.Id;
    }

    private async Task ValidateSkuAttributeCategoryAsync(int categoryId, IReadOnlyList<AttributeInput> attributes, CancellationToken ct, int[]? grandfathered = null)
    {
        var ids = attributes.Select(x => x.AttributeId).Distinct().Except(grandfathered ?? []).ToArray();
        if (await db.CategoryAttributes.CountAsync(x => x.ProductCategoryId == categoryId && x.IsSkuAttribute
            && x.ProductAttribute.IsActive && ids.Contains(x.ProductAttributeId), ct) != ids.Length)
            throw new InvalidOperationException("包含不適用於此分類品項的規格屬性。");
    }

    private async Task CheckSkuIdentityAsync(int productId, int? skuId, string name, IReadOnlyList<AttributeInput> values,
        CancellationToken ct, bool liveOnly = false)
    {
        var result = await FindSkuIdentityAsync(productId, skuId, name, values, ct, liveOnly);
        if (result.Duplicate != null) throw new InvalidOperationException(result.Duplicate);
    }

    private async Task<(string? Duplicate, bool Similar)> FindSkuIdentityAsync(int productId, int? skuId, string name,
        IReadOnlyList<AttributeInput> values, CancellationToken ct, bool liveOnly = false, string? partNumber = null, bool compareEmptySpecification = false)
    {
        var candidates = await db.ProductSkus.AsNoTracking().Where(x => x.ProductId == productId && x.Id != skuId && (!liveOnly || !x.IsDeleted))
            .Select(x => new { x.Id, x.SkuCode, x.SkuName, x.IsDeleted, x.ManufacturerPartNumber, Values = x.AttributeValues.Select(a =>
                new AttributeInput(a.ProductAttributeId, a.ValueText, a.ValueNumber, a.ValueBoolean, a.ValueDate)).ToList() }).ToListAsync(ct);
        var key = SpecificationKey(values);
        var normalized = NormalizeSkuPart(name);
        var similar = false;
        foreach (var candidate in candidates)
        {
            var stored = SpecificationKey(candidate.Values);
            var sameSpecification = key.SequenceEqual(stored) && (key.Length > 0 ||
                compareEmptySpecification && NormalizeSkuPart(partNumber) == NormalizeSkuPart(candidate.ManufacturerPartNumber));
            if (NormalizeSkuPart(candidate.SkuName) == normalized || sameSpecification)
                return ($"與既有品項 {candidate.SkuCode} 的名稱或完整規格重複。{(candidate.IsDeleted ? "此品項已刪除，可由管理者檢查復原。" : "")}", false);
            similar |= key.Intersect(stored).Any();
        }
        return (null, similar);
    }

    private static string NormalizeSkuPart(string? value) =>
        string.Join(' ', (value ?? "").Normalize(NormalizationForm.FormKC).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

    private static string[] SpecificationKey(IEnumerable<AttributeInput> values) => values
        .Where(x => !string.IsNullOrWhiteSpace(x.Text) || x.Number.HasValue || x.Boolean.HasValue || x.Date.HasValue)
        .OrderBy(x => x.AttributeId).Select(x => FormattableString.Invariant(
            $"{x.AttributeId}|{NormalizeSkuPart(x.Text)}|{x.Number?.ToString("G29", CultureInfo.InvariantCulture)}|{x.Boolean}|{x.Date:yyyy-MM-dd}")).ToArray();
}
