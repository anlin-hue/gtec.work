using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using GTec.Domain.Entities;
using GTec.Domain.Products;
using GTec.Infrastructure.Services.Common;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Products;

public sealed partial class ProductSkuCrudService
{
    public sealed record RenameRow(int Id, string Code, string? OldName, string NewName, bool WasOverride, DateTime? UpdatedAt);
    public sealed record RenamePreview(string ProductCode, string OldName, string NewName, IReadOnlyList<RenameRow> Rows, string Stamp);

    public async Task<RenamePreview?> PreviewProductRenameAsync(int id, EditInput input, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await NumberingCommitLock.AcquireAsync(db, "ProductSkuCrud", ct);
        var product = await db.LiveProducts.AsNoTracking().SingleAsync(x => x.Id == id, ct);
        if (product.UpdatedAt != input.ExpectedUpdatedAt)
            throw new InvalidOperationException("物料已被其他操作更新，請重新載入。");
        return string.Equals(product.ProductName.Trim(), input.Name.Trim(), StringComparison.Ordinal)
            ? null : await BuildRenamePreviewAsync(product, input, ct);
    }

    private async Task<RenamePreview> BuildRenamePreviewAsync(Product product, EditInput input, CancellationToken ct)
    {
        var target = new Product
        {
            Id = product.Id, ProductName = input.Name.Trim(), ModelNumber = input.ModelNumber?.Trim(),
            SpecificationSummary = product.SpecificationSummary, ProductCategoryId = input.CategoryId,
            ProductBrandId = input.BrandId, BaseUnitId = input.BaseUnitId,
            ProductTypeId = await db.ProductCategories.Where(x => x.Id == input.CategoryId && x.IsActive)
                .Select(x => x.ProductTypeId).SingleOrDefaultAsync(ct)
        };
        await ValidateProductAsync(target, ct);
        var children = await db.LiveProductSkus.AsNoTracking().Where(x => x.ProductId == product.Id).OrderBy(x => x.Id).ToListAsync(ct);
        if (product.BaseUnitId != input.BaseUnitId && await HasHistoryAsync(children.Select(x => x.Id).ToArray(), ct))
            throw new InvalidOperationException("產品旗下已有庫存或歷史資料，無法直接修改基本單位。");

        var proposedValues = await DraftValuesAsync(target, null, input.Attributes, [], ct);
        var originalValues = await db.ProductAttributeValues.AsNoTracking().Include(x => x.ProductAttribute).ThenInclude(x => x.Unit)
            .Where(x => x.ProductId == product.Id).ToListAsync(ct);
        var required = await db.CategoryAttributes.AsNoTracking().Include(x => x.ProductAttribute)
            .Where(x => x.ProductCategoryId == target.ProductCategoryId && x.IsSkuAttribute && x.IsRequired).ToListAsync(ct);
        var masters = proposedValues.Concat(originalValues).Select(x => x.ProductAttribute)
            .Concat(required.Select(x => x.ProductAttribute)).DistinctBy(x => x.Id).ToDictionary(x => x.Id);
        var naming = new ProductSkuNamingService(db);
        var rows = new List<RenameRow>();
        var unique = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var child in children)
        {
            try
            {
                var childValues = originalValues.Where(x => x.ProductSkuId == child.Id).ToArray();
                var values = proposedValues.Concat(childValues).ToList();
                ValidateAttributeValues(required, values, masters);
                var generated = SkuNameFormatter.Build(await naming.InputFromValuesAsync(target, values, ct));
                var oldInput = await naming.InputFromValuesAsync(product,
                    originalValues.Where(x => x.ProductSkuId == null || x.ProductSkuId == child.Id), ct);
                string? previousGenerated = null;
                try { previousGenerated = SkuNameFormatter.Build(oldInput); }
                catch (InvalidOperationException) { /* Legacy input can predate the current naming rules. */ }
                var manual = !string.IsNullOrWhiteSpace(child.SkuName) &&
                    !string.Equals(child.SkuName.Trim(), previousGenerated, StringComparison.Ordinal);
                EnsureSpecificationsPreserved(product.ProductName, target.ProductName, child.SkuName, generated);
                if (!unique.TryAdd(generated, child.SkuCode))
                    throw new InvalidOperationException($"新名稱與 {unique[generated]} 重複，請補齊可區別品項的規格。");
                rows.Add(new(child.Id, child.SkuCode, child.SkuName, generated, manual, child.UpdatedAt));
            }
            catch (InvalidOperationException error)
            {
                throw new InvalidOperationException($"品項 {child.SkuCode}（{child.SkuName}）：{error.Message}", error);
            }
        }
        var stamp = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            product.Id, product.UpdatedAt, product.ProductName, Input = input with { NamingConfirmation = null }, Rows = rows,
            Children = children.Select(x => new { x.Id, x.IsActive, x.IsDefault, x.BaseUnitId, x.PurchaseUnitId, x.SalesUnitId,
                x.Barcode, x.ManufacturerPartNumber }),
            Values = originalValues.OrderBy(x => x.Id).Select(x => new { x.Id, x.ProductSkuId, x.ProductAttributeId,
                x.ValueText, x.ValueNumber, x.ValueBoolean, x.ValueDate })
        })));
        return new(product.ProductCode, product.ProductName, target.ProductName, rows, stamp);
    }

    private static void EnsureSpecificationsPreserved(string oldProduct, string newProduct, string? oldSku, string generated)
    {
        if (string.IsNullOrWhiteSpace(oldSku) || oldSku.Trim() == generated) return;
        var oldPrefix = oldProduct.Trim() + " / ";
        var oldName = oldSku.Trim();
        if (oldName == oldProduct.Trim()) return;
        var preserved = generated.Split(" / ").Skip(1).ToArray();
        // Without a persisted naming-source flag, conservatively protect every unrecognized legacy segment.
        var oldSpecs = oldName.StartsWith(oldPrefix, StringComparison.Ordinal)
            ? oldName[oldPrefix.Length..].Split(" / ") : new[] { oldName };
        var missing = oldSpecs.Where(x => !preserved.Contains(x, StringComparer.OrdinalIgnoreCase) &&
            !newProduct.Contains(x, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (missing.Length > 0)
            throw new InvalidOperationException("現有規格無法由結構化欄位完整還原：" + string.Join("、", missing));
    }
}
