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
    public sealed record LifecycleCheck(string Label, string? Blocker = null);
    public sealed record LifecycleReview(Product Product, int SkuCount, string Stamp, IReadOnlyList<LifecycleCheck> Checks)
    {
        public bool Allowed => Checks.All(x => x.Blocker is null);
    }

    public async Task<LifecycleReview?> ReviewLifecycleAsync(int id, bool restore, CancellationToken ct)
    {
        var product = await LifecycleProducts().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.IsDeleted == restore, ct);
        return product is null ? null : await ReviewLifecycleAsync(product, restore, ct);
    }

    public async Task ChangeLifecycleAsync(int id, bool restore, string expectedStamp, string actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await NumberingCommitLock.AcquireAsync(db, "ProductSkuCrud", ct);
        var product = await LifecycleProducts().SingleOrDefaultAsync(x => x.Id == id && x.IsDeleted == restore, ct)
            ?? throw new InvalidOperationException("物料狀態已變更，請重新整理。");
        var review = await ReviewLifecycleAsync(product, restore, ct);
        if (!review.Allowed)
            throw new InvalidOperationException(string.Join(" ", review.Checks.Where(x => x.Blocker != null).Select(x => x.Blocker)));
        if (!string.Equals(expectedStamp, review.Stamp, StringComparison.Ordinal))
            throw new InvalidOperationException("物料、品項或規格已變更，請重新檢查後再確認。");

        var correlationId = Guid.NewGuid();
        var before = Snapshot(product, correlationId);
        var now = DateTime.UtcNow;
        // The deletion metadata identifies the group. Never reuse an earlier individual deletion stamp.
        var latest = product.Skus.Where(x => x.IsDeleted).Select(x => x.DeletedAt).Max();
        if (!restore && latest >= now) now = latest.Value.AddTicks(1);
        var beforeDeletedAt = product.DeletedAt;
        var beforeDeletedBy = product.DeletedBy;
        product.IsDeleted = !restore;
        product.DeletedAt = restore ? null : now;
        product.DeletedBy = restore ? null : actor;
        product.UpdatedAt = now;
        product.UpdatedBy = actor;
        foreach (var sku in product.Skus.Where(x => restore ? InDeletionGroup(x, beforeDeletedAt, beforeDeletedBy) : !x.IsDeleted))
        {
            sku.IsDeleted = !restore;
            sku.DeletedAt = product.DeletedAt;
            sku.DeletedBy = product.DeletedBy;
            sku.UpdatedAt = now;
        }
        await AuditAsync(restore ? "Restore" : "SoftDelete", "Product", id, actor, before,
            Snapshot(product, correlationId), "已完成整組物料與品項狀態異動", ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private static bool InDeletionGroup(ProductSku sku, DateTime? at, string? actor) =>
        sku.IsDeleted && sku.DeletedAt == at && sku.DeletedBy == actor;

    private async Task<IReadOnlyList<LifecycleCheck>> LifecycleReferencesAsync(int[] ids, CancellationToken ct)
    {
        var checks = new List<LifecycleCheck>();
        void Add(string label, bool blocked, string reason) => checks.Add(new(label, blocked ? reason : null));
        Add("非零庫存", await HasStockAsync(ids, ct), "旗下品項仍有非零庫存明細。");
        Add("歷史庫存與批號", await db.InventoryTransactions.AnyAsync(x => ids.Contains(x.ProductSkuId), ct)
            || await db.InventoryLots.AnyAsync(x => ids.Contains(x.ProductSkuId), ct)
            || await db.InventoryBalances.AnyAsync(x => ids.Contains(x.ProductSkuId), ct), "旗下品項已有庫存流水、批號或庫存餘額紀錄。");
        Add("期初與入庫草稿／紀錄", await db.OpeningBalanceItems.AnyAsync(x => x.ProductSkuId.HasValue && ids.Contains(x.ProductSkuId.Value), ct),
            "旗下品項已被期初或入庫明細引用。");
        Add("Capture 草稿與匯入", await db.InventoryCaptureDrafts.AnyAsync(x => x.ItemId.HasValue && ids.Contains(x.ItemId.Value), ct)
            || await db.CaptureImportRows.AnyAsync(x => x.ItemId.HasValue && ids.Contains(x.ItemId.Value), ct), "旗下品項已被 Capture 草稿或匯入引用。");
        Add("請購", await db.PurchaseRequestItems.AnyAsync(x => x.ProductSkuId.HasValue && ids.Contains(x.ProductSkuId.Value), ct),
            "旗下品項已被請購單引用，含取消及歷史單據。");
        Add("採購與收料／驗收", await db.PurchaseOrderItems.AnyAsync(x => x.ProductSkuId.HasValue && ids.Contains(x.ProductSkuId.Value), ct),
            "旗下品項已被採購單引用，含收料、驗收及歷史單據。");
        Add("領料車與物料比對", await db.Set<MaterialRequestCartItem>().AnyAsync(x => ids.Contains(x.ProductSkuId), ct)
            || await db.OpeningMaterialDecisions.AnyAsync(x => (x.SourceSkuId.HasValue && ids.Contains(x.SourceSkuId.Value))
                || (x.MatchedSkuId.HasValue && ids.Contains(x.MatchedSkuId.Value)), ct), "旗下品項已被領料車或物料比對紀錄引用。");

        return checks;
    }

    private IQueryable<Product> LifecycleProducts() => db.Products
        .Include(x => x.ProductCategory).Include(x => x.ProductBrand).Include(x => x.BaseUnit).Include(x => x.Skus);

    private static object Snapshot(Product product, Guid correlationId) => new
    {
        CorrelationId = correlationId, product.Id, product.ProductCode, product.IsActive, product.IsDeleted, product.DeletedAt, product.DeletedBy,
        Skus = product.Skus.OrderBy(x => x.Id).Select(x => new { x.Id, x.SkuCode, x.IsActive, x.IsDeleted, x.DeletedAt, x.DeletedBy }).ToArray()
    };

    private async Task<LifecycleReview> ReviewLifecycleAsync(Product product, bool restore, CancellationToken ct)
    {
        var skus = product.Skus.OrderBy(x => x.Id).ToArray();
        var ids = skus.Select(x => x.Id).ToArray();
        var checks = new List<LifecycleCheck>();
        void Check(string label, bool blocked, string reason) => checks.Add(new(label, blocked ? reason : null));

        Check("整組刪除狀態", product.IsDeleted && skus.Any(x => !x.IsDeleted || (x.DeletedAt > product.DeletedAt || (x.DeletedAt == product.DeletedAt && x.DeletedBy != product.DeletedBy))),
            "旗下品項的刪除狀態與物料不一致。");
        checks.AddRange(await LifecycleReferencesAsync(ids, ct));

        var attributes = await db.ProductAttributeValues.AsNoTracking().Where(x => x.ProductId == product.Id
                || (x.ProductSkuId.HasValue && ids.Contains(x.ProductSkuId.Value)))
            .OrderBy(x => x.Id).Select(x => new
            {
                x.Id, x.ProductId, x.ProductSkuId, x.ProductAttributeId, x.ValueText, x.ValueNumber, x.ValueBoolean, x.ValueDate,
                x.ProductAttribute.IsActive, x.ProductAttribute.DataType, x.ProductAttribute.AttributeName
            }).ToArrayAsync(ct);
        var rules = await db.CategoryAttributes.AsNoTracking().Where(x => x.ProductCategoryId == product.ProductCategoryId)
            .OrderBy(x => x.ProductAttributeId).Select(x => new { x.ProductAttributeId, x.IsRequired, x.IsSkuAttribute }).ToArrayAsync(ct);
        if (restore)
        {
            var group = skus.Where(x => InDeletionGroup(x, product.DeletedAt, product.DeletedBy)).ToArray();
            var groupIds = group.Select(x => x.Id).ToArray();
            await ValidateRestoreCheckAsync("物料名稱、分類、品牌及單位", () => ValidateProductAsync(product, ct));
            var duplicate = await db.Products.AnyAsync(x => x.Id != product.Id &&
                (x.ProductCode == product.ProductCode || (!x.IsDeleted && x.ProductName.Trim() == product.ProductName.Trim()
                    && x.ProductCategoryId == product.ProductCategoryId && x.ProductBrandId == product.ProductBrandId
                    && (x.ModelNumber ?? "").Trim() == (product.ModelNumber ?? "").Trim())), ct);
            Check("物料識別唯一性", duplicate, "物料代碼或完整物料識別已被其他物料使用。");
            Check("預設品項", group.Length > 0 && group.Count(x => x.IsDefault) != 1, "物料必須有且僅有一個預設品項。");
            Check("規格參照", attributes.Any(x => x.ProductId != product.Id || (x.ProductSkuId.HasValue && !ids.Contains(x.ProductSkuId.Value))),
                "規格關聯指向不同物料或品項。");
            await ValidateRestoreCheckAsync("物料與品項規格／命名", async () =>
            {
                await ValidateAttributeIntegrityAsync(product, null, ct);
                var naming = new ProductSkuNamingService(db);
                var unitIds = group.SelectMany(x => new int?[] { x.BaseUnitId, x.PurchaseUnitId, x.SalesUnitId }).OfType<int>().Distinct().ToArray();
                if (await db.Units.CountAsync(x => unitIds.Contains(x.Id) && x.IsActive, ct) != unitIds.Length
                    || group.Any(x => x.BaseUnitId != product.BaseUnitId))
                    throw new InvalidOperationException("旗下品項的單位無效或與物料基本單位不同。");
                if (await db.ProductSkus.Where(x => groupIds.Contains(x.Id)).GroupBy(x => x.SkuName).AnyAsync(g => g.Count() > 1, ct))
                    throw new InvalidOperationException("旗下品項名稱重複。");
                foreach (var sku in group)
                {
                    await ValidateAttributeIntegrityAsync(product, sku.Id, ct);
                    if (string.IsNullOrWhiteSpace(sku.SkuName))
                        throw new InvalidOperationException($"{sku.SkuCode} 缺少品項名稱。");
                    var error = SkuNameFormatter.Validate(sku.SkuName, await naming.InputAsync(product, sku.Id, ct));
                    if (error != null) throw new InvalidOperationException($"{sku.SkuCode}：{error}");
                }
            });
        }

        var stamp = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            product.Id, product.ProductCode, product.ProductName, product.ModelNumber, product.UpdatedAt, product.IsDeleted, product.IsActive,
            product.ProductTypeId, product.ProductCategoryId, product.ProductBrandId, product.BaseUnitId, product.DeletedAt, product.DeletedBy,
            Skus = skus.Select(x => new { x.Id, x.SkuCode, x.SkuName, x.UpdatedAt, x.IsDeleted, x.IsActive, x.IsDefault, x.BaseUnitId, x.PurchaseUnitId, x.SalesUnitId, x.DeletedAt, x.DeletedBy }),
            Attributes = attributes, Rules = rules, Checks = checks
        })));
        return new(product, skus.Length, stamp, checks);

        async Task ValidateRestoreCheckAsync(string label, Func<Task> validate)
        {
            try { await validate(); checks.Add(new(label)); }
            catch (InvalidOperationException ex) { checks.Add(new(label, ex.Message)); }
        }
    }
}
