using GTec.Domain.Entities;
using GTec.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Products;

public sealed partial class ProductSkuCrudService
{
    public async Task<Product> ValidateReceiveProductAsync(EditInput input, CancellationToken ct)
    {
        var product = new Product
        {
            ProductName = RequiredName(input.Name),
            ModelNumber = OptionalDraftText(input.ModelNumber, 100, "ModelNumber"),
            Description = OptionalDraftText(input.Description, 4000, "Description"),
            ProductCategoryId = input.CategoryId,
            ProductTypeId = await db.ProductCategories.Where(x => x.Id == input.CategoryId && x.IsActive)
                .Select(x => x.ProductTypeId).SingleOrDefaultAsync(ct),
            ProductBrandId = input.BrandId,
            BaseUnitId = input.BaseUnitId,
            IsActive = true
        };
        try { await ValidateProductAsync(product, ct); }
        catch (InvalidOperationException ex) when (ex.Message == "分類、類型、品牌或基本單位主檔無效。")
        { throw new ProductSkuValidationException("CategoryId", ex.Message); }
        catch (InvalidOperationException ex) when (ex.Message.StartsWith("產品名稱", StringComparison.Ordinal)
            || ex.Message.StartsWith("名稱不可", StringComparison.Ordinal))
        { throw new ProductSkuValidationException("Name", ex.Message); }
        await DraftValuesAsync(product, null, input.Attributes, [], ct);
        return product;
    }

    public async Task<(string Name, string Suggested)> ValidateReceiveSkuAsync(Product product, EditInput input,
        IReadOnlyList<AttributeInput>? newProductAttributes, CancellationToken ct, bool previewName = false)
    {
        foreach (var unit in new[] { input.PurchaseUnitId, input.SalesUnitId }.Where(x => x.HasValue))
            if (!await db.Units.AnyAsync(x => x.Id == unit && x.IsActive, ct))
                throw new ProductSkuValidationException(unit == input.PurchaseUnitId ? "PurchaseUnitId" : "SalesUnitId", "單位主檔無效。");
        _ = OptionalDraftText(input.ManufacturerPartNumber, 100, "ManufacturerPartNumber");
        var inherited = newProductAttributes != null
            ? await DraftValuesAsync(product, null, newProductAttributes, [], ct)
            : await db.ProductAttributeValues.AsNoTracking().Include(x => x.ProductAttribute).ThenInclude(x => x.Unit)
                .Where(x => x.ProductId == product.Id && x.ProductSkuId == null).ToListAsync(ct);
        var values = await DraftValuesAsync(product, 0, input.Attributes, inherited, ct);
        var naming = await new ProductSkuNamingService(db).InputFromValuesAsync(product, values, ct);
        string suggested;
        try { suggested = SkuNameFormatter.Build(naming); }
        catch (InvalidOperationException ex) { throw new ProductSkuValidationException("Name", ex.Message); }
        var name = RequiredName(previewName && string.IsNullOrWhiteSpace(input.Name) ? suggested : input.Name);
        var error = SkuNameFormatter.Validate(name, naming);
        if (error != null && !previewName) throw new ProductSkuValidationException("Name", error);
        return (name, suggested);
    }

    public Task SaveReceiveAttributesAsync(int productId, int? skuId, IReadOnlyList<AttributeInput> inputs,
        string actor, CancellationToken ct) => SaveAttributesAsync(productId, skuId, inputs, actor, ct);

    public static string? OptionalDraftText(string? value, int maximum, string field)
    {
        value = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (value?.Length > maximum) throw new ProductSkuValidationException(field, $"最多 {maximum} 字。");
        return value;
    }

    private static string RequiredName(string? name) =>
        OptionalDraftText(name, 200, "Name") ?? throw new ProductSkuValidationException("Name", "請填寫名稱。");

    private async Task<List<ProductAttributeValue>> DraftValuesAsync(Product product, int? skuMarker,
        IReadOnlyList<AttributeInput> inputs, List<ProductAttributeValue> inherited, CancellationToken ct)
    {
        if (inputs.Count > 100 || inputs.Select(x => x.AttributeId).Distinct().Count() != inputs.Count)
            throw new ProductSkuValidationException("Attributes", "不可重複加入同一屬性。");
        var required = await db.CategoryAttributes.AsNoTracking().Include(x => x.ProductAttribute)
            .Where(x => x.ProductCategoryId == product.ProductCategoryId && x.IsRequired && x.IsSkuAttribute == skuMarker.HasValue)
            .ToListAsync(ct);
        var ids = inputs.Select(x => x.AttributeId).Concat(inherited.Select(x => x.ProductAttributeId)).Distinct().ToArray();
        var masters = await db.ProductAttributes.AsNoTracking().Include(x => x.Unit)
            .Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var values = new List<ProductAttributeValue>(inherited);
        foreach (var input in inputs)
        {
            if (!masters.TryGetValue(input.AttributeId, out var master) || !master.IsActive)
                throw new ProductSkuValidationException($"Attribute:{input.AttributeId}", "屬性主檔無效。");
            var value = new ProductAttributeValue
            {
                ProductId = product.Id, ProductSkuId = skuMarker, ProductAttributeId = master.Id, ProductAttribute = master
            };
            try { ApplyAttributeInput(value, master, input); }
            catch (InvalidOperationException ex) { throw new ProductSkuValidationException($"Attribute:{input.AttributeId}", ex.Message); }
            values.Add(value);
        }
        try { ValidateAttributeValues(required, values, masters); }
        catch (InvalidOperationException ex) when (ex is not ProductSkuValidationException)
        { throw new ProductSkuValidationException("Attributes", ex.Message); }
        return values;
    }
}

