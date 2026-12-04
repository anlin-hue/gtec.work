using System.Security.Cryptography;
using System.Text.Json;
using GTec.Domain.Entities;
using GTec.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Products;

public sealed partial class ProductSkuCrudService
{
    public sealed record SkuRenameReview(string? OldName, string NewName, bool WasOverride, string Reason, string Stamp);

    public async Task<SkuRenameReview?> PreviewSkuRenameAsync(int id, EditInput input, CancellationToken ct)
    {
        var sku = await db.LiveProductSkus.AsNoTracking().Include(x => x.Product).SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new InvalidOperationException("品項已變更或不存在。");
        return await PreviewSkuRenameAsync(sku, input, ct);
    }

    private async Task<SkuRenameReview?> PreviewSkuRenameAsync(ProductSku sku, EditInput input, CancellationToken ct)
    {
        if (sku.UpdatedAt != input.ExpectedUpdatedAt)
            throw new InvalidOperationException("資料已更新，請重新載入。");
        var product = sku.Product;
        var stored = await db.ProductAttributeValues.AsNoTracking().Include(x => x.ProductAttribute).ThenInclude(x => x.Unit)
            .Where(x => x.ProductId == product.Id && (x.ProductSkuId == null || x.ProductSkuId == sku.Id)).ToListAsync(ct);
        var oldInputs = stored.Where(x => x.ProductSkuId == sku.Id)
            .Select(x => new AttributeInput(x.ProductAttributeId, x.ValueText, x.ValueNumber, x.ValueBoolean, x.ValueDate)).ToArray();
        var specsChanged = !SpecificationKey(oldInputs).SequenceEqual(SpecificationKey(input.Attributes));
        if (!specsChanged && sku.SkuName == input.Name.Trim()) return null;
        await ValidateSkuAttributeCategoryAsync(product.ProductCategoryId, input.Attributes, ct, oldInputs.Select(x => x.AttributeId).ToArray());
        var values = await DraftValuesAsync(product, sku.Id, input.Attributes, stored.Where(x => x.ProductSkuId == null).ToList(), ct);
        var naming = new ProductSkuNamingService(db);
        var oldSuggested = SkuNameFormatter.Build(await naming.InputFromValuesAsync(product, stored, ct));
        var target = await naming.InputFromValuesAsync(product, values, ct);
        var name = specsChanged ? SkuNameFormatter.Build(target) : RequiredName(input.Name);
        if (SkuNameFormatter.Validate(name, target) is { } error) throw new InvalidOperationException(error);
        await CheckSkuIdentityAsync(product.Id, sku.Id, name, input.Attributes, ct);
        if (name == sku.SkuName) return null;
        var wasOverride = !string.IsNullOrWhiteSpace(sku.SkuName) && sku.SkuName != oldSuggested;
        if (wasOverride && specsChanged)
        {
            // A manual suffix that did not come from the old structured specs must remain represented.
            var generated = oldSuggested.Split(" / ").Skip(1).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var old = (sku.SkuName ?? "").Split(" / ");
            var manual = old.Length > 1 ? old.Skip(1) : old;
            var lost = manual.Where(x => !generated.Contains(x) && !name.Split(" / ").Contains(x, StringComparer.OrdinalIgnoreCase)).ToArray();
            if (lost.Length > 0) throw new InvalidOperationException("無法由規格還原原名稱的重要片段：" + string.Join("、", lost));
        }
        var stamp = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            sku.Id, sku.UpdatedAt, ProductId = product.Id, ProductUpdatedAt = product.UpdatedAt, sku.SkuName,
            Proposed = input with { NamingConfirmation = null }, Name = name,
            Specs = stored.OrderBy(x => x.Id).Select(x => new { x.Id, x.ValueText, x.ValueNumber, x.ValueBoolean, x.ValueDate })
        })));
        return new(sku.SkuName, name, wasOverride, specsChanged ? "規格屬性變更" : "人工調整名稱", stamp);
    }
}
