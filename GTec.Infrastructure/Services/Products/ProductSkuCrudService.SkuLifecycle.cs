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
    public sealed record SkuLifecycleReview(ProductSku Sku, string Stamp, IReadOnlyList<LifecycleCheck> Checks)
    {
        public bool Allowed => Checks.All(x => x.Blocker is null);
    }

    public async Task<SkuLifecycleReview?> ReviewSkuLifecycleAsync(int id, bool restore, CancellationToken ct)
    {
        var sku = await SkuLifecycleQuery().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.IsDeleted == restore, ct);
        return sku is null ? null : await ReviewSkuLifecycleAsync(sku, restore, ct);
    }

    public async Task ChangeSkuLifecycleAsync(int id, bool restore, string expected, string actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await NumberingCommitLock.AcquireAsync(db, "ProductSkuCrud", ct);
        var sku = await SkuLifecycleQuery().SingleOrDefaultAsync(x => x.Id == id && x.IsDeleted == restore, ct)
            ?? throw new InvalidOperationException("品項狀態已變更，請重新整理。");
        var review = await ReviewSkuLifecycleAsync(sku, restore, ct);
        if (!review.Allowed)
            throw new InvalidOperationException(string.Join(" ", review.Checks.Where(x => x.Blocker != null).Select(x => x.Blocker)));
        if (expected != review.Stamp)
            throw new InvalidOperationException("品項或所屬物料已變更，請重新檢查。");

        var correlationId = Guid.NewGuid();
        var before = Snapshot();
        var now = DateTime.UtcNow;
        sku.IsDeleted = !restore;
        sku.DeletedAt = restore ? null : now;
        sku.DeletedBy = restore ? null : actor;
        sku.UpdatedAt = now;
        await AuditAsync(restore ? "Restore" : "SoftDelete", "ProductSku", id, actor, before, Snapshot(), null, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        object Snapshot() => new { CorrelationId = correlationId, sku.Id, sku.ProductId, sku.SkuCode, sku.SkuName,
            sku.IsActive, sku.IsDefault, sku.IsDeleted, sku.DeletedAt, sku.DeletedBy };
    }

    private IQueryable<ProductSku> SkuLifecycleQuery() => db.ProductSkus
        .Include(x => x.BaseUnit).Include(x => x.Product).ThenInclude(x => x.ProductCategory);

    private async Task<SkuLifecycleReview> ReviewSkuLifecycleAsync(ProductSku sku, bool restore, CancellationToken ct)
    {
        var product = sku.Product;
        var checks = (await LifecycleReferencesAsync([sku.Id], ct)).ToList();
        var siblings = await db.ProductSkus.AsNoTracking().Where(x => x.ProductId == sku.ProductId && x.Id != sku.Id)
            .OrderBy(x => x.Id).Select(x => new { x.Id, x.IsDefault, x.IsDeleted, x.IsActive, x.UpdatedAt, x.SkuName }).ToArrayAsync(ct);
        var live = siblings.Where(x => !x.IsDeleted).ToArray();
        checks.Add(new("所屬物料", product.IsDeleted ? "所屬物料已刪除，請使用物料整組復原。" : null));
        var defaultBlock = !restore
            ? sku.IsDefault && live.Length > 0 ? "請先人工指定其他預設品項。" : null
            : sku.IsDefault && live.Any(x => x.IsDefault) ? "原預設品項與目前預設品項衝突。"
            : !sku.IsDefault && !live.Any(x => x.IsDefault) ? "請先復原原預設品項或指定其他預設品項。" : null;
        checks.Add(new("預設品項", defaultBlock));
        var values = await db.ProductAttributeValues.AsNoTracking()
            .Where(x => x.ProductId == product.Id && (x.ProductSkuId == null || x.ProductSkuId == sku.Id))
            .OrderBy(x => x.Id).Select(x => new { x.Id, x.ProductSkuId, x.ProductAttributeId, x.ValueText, x.ValueNumber,
                x.ValueBoolean, x.ValueDate, x.ProductAttribute.IsActive, x.ProductAttribute.DataType }).ToArrayAsync(ct);
        if (restore)
        {
            string? blocker = null;
            try
            {
                await ValidateProductAsync(product, ct);
                await ValidateAttributeIntegrityAsync(product, null, ct);
                await ValidateAttributeIntegrityAsync(product, sku.Id, ct);
                var units = new int?[] { sku.BaseUnitId, sku.PurchaseUnitId, sku.SalesUnitId }.OfType<int>().Distinct().ToArray();
                if (sku.BaseUnitId != product.BaseUnitId || await db.Units.CountAsync(x => units.Contains(x.Id) && x.IsActive, ct) != units.Length)
                    throw new InvalidOperationException("基本、採購或銷售單位不相容。");
                if (string.IsNullOrWhiteSpace(sku.SkuName)) throw new InvalidOperationException("原品項名稱不完整。");
                blocker = SkuNameFormatter.Validate(sku.SkuName, await new ProductSkuNamingService(db).InputAsync(product, sku.Id, ct));
                if (blocker is null)
                    await CheckSkuIdentityAsync(product.Id, sku.Id, sku.SkuName, values.Where(x => x.ProductSkuId == sku.Id)
                        .Select(x => new AttributeInput(x.ProductAttributeId, x.ValueText, x.ValueNumber, x.ValueBoolean, x.ValueDate)).ToArray(), ct, liveOnly: true);
            }
            catch (InvalidOperationException ex) { blocker = ex.Message; }
            checks.Add(new("主檔、規格及命名", blocker));
        }
        var stamp = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            sku.Id, sku.SkuCode, sku.SkuName, sku.ProductId, sku.BaseUnitId, sku.PurchaseUnitId, sku.SalesUnitId,
            sku.IsDefault, sku.IsActive, sku.IsDeleted, sku.DeletedAt, sku.DeletedBy, sku.UpdatedAt,
            ProductUpdatedAt = product.UpdatedAt, ProductDeleted = product.IsDeleted, Siblings = siblings, Values = values, Checks = checks
        })));
        return new(sku, stamp, checks);
    }
}
