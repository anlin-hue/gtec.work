using System.Data;
using GTec.Application.Localization;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Services.Common;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Inventory;

public sealed record MaterialCartRow(int SkuId, string Code, string Name, string? Specification, decimal Quantity,
    string Unit, bool IsActive, long? SkuPhoto, long? ProductPhoto);

public sealed record MaterialCartSetLine(int SkuId, int UnitId, [property: System.Text.Json.Serialization.JsonNumberHandling(System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString)]
    decimal Quantity,
    [property: System.Text.Json.Serialization.JsonNumberHandling(System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString)]
    decimal? ExpectedQuantity);

public sealed class MaterialCartQuantityConflictException(decimal currentQuantity)
    : InvalidOperationException("領料車已在其他頁面更新，請確認目前數量後再儲存。")
{
    public decimal CurrentQuantity { get; } = currentQuantity;
}

public sealed class MaterialRequestCartService(ApplicationDbContext db, ILocalizationLookupService localization)
{
    private const decimal MaxQuantity = 99999999999999.9999m;
    private IQueryable<MaterialRequestCartItem> OwnedItems(string userId)
        => db.Set<MaterialRequestCartItem>().Where(item => db.Set<MaterialRequestCart>()
            .Any(cart => cart.Id == item.CartId && cart.UserId == userId));

    public Task<int> CountAsync(string userId, CancellationToken ct) => OwnedItems(userId).CountAsync(ct);

    public async Task<IReadOnlyList<MaterialCartRow>> ListAsync(string userId, CancellationToken ct)
    {
        var skuPhotos = ItemLookupService.OrderedPhotos(db);
        var productPhotos = ItemLookupService.OrderedProductPhotos(db);
        var rows = await OwnedItems(userId).AsNoTracking().OrderBy(item => item.CreatedAt).ThenBy(item => item.ProductSkuId)
            .Select(item => new { item.ProductSkuId, item.ProductSku.SkuCode, item.ProductSku.Product.ProductName,
                Spec = item.ProductSku.SkuName ?? item.ProductSku.Product.SpecificationSummary,
                item.Quantity, item.UnitId, Active = item.ProductSku.IsActive && item.ProductSku.Product.IsActive,
                SkuPhoto = skuPhotos.Where(p => p.ProductSkuId == item.ProductSkuId).Select(p => (long?)p.Id).FirstOrDefault(),
                ProductPhoto = productPhotos.Where(p => p.ProductId == item.ProductSku.ProductId).Select(p => (long?)p.Id).FirstOrDefault()
            }).ToListAsync(ct);
        var units = await localization.UnitsAsync(rows.Select(x => x.UnitId), ct);
        return rows.Select(x => new MaterialCartRow(x.ProductSkuId, x.SkuCode, x.ProductName, x.Spec, x.Quantity,
            units.GetValueOrDefault(x.UnitId)?.DisplaySymbol ?? "—", x.Active, x.SkuPhoto, x.ProductPhoto)).ToArray();
    }

    public Task<Dictionary<int, decimal>> QuantitiesAsync(string userId, int[] skuIds, CancellationToken ct)
        => OwnedItems(userId).AsNoTracking().Where(item => skuIds.Contains(item.ProductSkuId))
            .ToDictionaryAsync(item => item.ProductSkuId, item => item.Quantity, ct);

    public Task<int> SetBatchAsync(string userId, int productId, IReadOnlyList<MaterialCartSetLine> lines, CancellationToken ct)
        => SetBatchCoreAsync(userId, productId, lines, addMissingOnly: false, ct);

    public Task<int> AddSelectionsAsync(string userId, int productId, IReadOnlyList<int> skuIds, CancellationToken ct)
    {
        if (skuIds.Count is 0 or > 100) throw new InvalidOperationException("請選取一至一百個不同的品項。");
        return SetBatchCoreAsync(userId, productId, skuIds.Select(id => new MaterialCartSetLine(id, 0, 1, null)).ToArray(),
            addMissingOnly: true, ct);
    }

    private async Task<int> SetBatchCoreAsync(string userId, int productId, IReadOnlyList<MaterialCartSetLine> lines,
        bool addMissingOnly, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(userId)) throw new UnauthorizedAccessException();
        if (productId <= 0 || lines.Count is 0 or > 100 || lines.Any(line => line == null) ||
            lines.Select(line => line.SkuId).Distinct().Count() != lines.Count)
            throw new InvalidOperationException("請選取一至一百個不同的品項。");
        if (lines.Any(line => !ValidQuantity(line.Quantity)))
            throw new InvalidOperationException("請輸入正數，最多四位小數，且不得超過數量上限。");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await NumberingCommitLock.AcquireAsync(db, "MaterialRequestCart." + userId, ct);
        var skuIds = lines.Select(line => line.SkuId).ToArray();
        var units = await db.LiveProductSkus.Where(sku => skuIds.Contains(sku.Id) && sku.ProductId == productId
                && sku.IsActive && sku.Product.IsActive && sku.BaseUnit.IsActive)
            .ToDictionaryAsync(sku => sku.Id, sku => sku.BaseUnitId, ct);
        var current = await OwnedItems(userId).Where(item => skuIds.Contains(item.ProductSkuId))
            .ToDictionaryAsync(item => item.ProductSkuId, ct);
        foreach (var line in lines)
        {
            if (!units.TryGetValue(line.SkuId, out var unit))
                throw new InvalidOperationException("有品項已停用、不存在或基本單位已變更，請重新查閱。");
            if (addMissingOnly) continue;
            current.TryGetValue(line.SkuId, out var stored);
            if (line.UnitId != unit || (stored != null && stored.UnitId != unit))
                throw new InvalidOperationException("有品項已停用、不存在或基本單位已變更，請重新查閱。");
            if (stored?.Quantity != line.ExpectedQuantity && stored?.Quantity != line.Quantity)
                throw new InvalidOperationException("領料車已在其他頁面變更，請重新載入已保存數量後再提交。");
        }

        var carts = db.Set<MaterialRequestCart>();
        var cart = await carts.SingleOrDefaultAsync(row => row.UserId == userId, ct);
        var now = DateTime.UtcNow;
        if (cart == null)
        {
            cart = new MaterialRequestCart { UserId = userId, CreatedAt = now, UpdatedAt = now };
            carts.Add(cart);
            await db.SaveChangesAsync(ct);
        }
        foreach (var line in lines)
        {
            var exists = current.TryGetValue(line.SkuId, out var item);
            if (exists && addMissingOnly) continue;
            if (item == null)
            {
                item = new MaterialRequestCartItem
                {
                    CartId = cart.Id, ProductSkuId = line.SkuId, UnitId = units[line.SkuId], CreatedAt = now
                };
                db.Set<MaterialRequestCartItem>().Add(item);
            }
            if (item.Quantity != line.Quantity)
            {
                item.Quantity = line.Quantity;
                item.UpdatedAt = now;
                cart.UpdatedAt = now;
            }
        }
        await db.SaveChangesAsync(ct);
        var count = await CountAsync(userId, ct);
        await tx.CommitAsync(ct);
        return count;
    }

    private static bool ValidQuantity(decimal quantity) =>
        quantity > 0 && quantity <= MaxQuantity && decimal.Round(quantity, 4) == quantity;

    public async Task<int> ChangeAsync(string userId, int skuId, string action, decimal quantity, CancellationToken ct,
        decimal? expectedQuantity = null)
    {
        if (string.IsNullOrEmpty(userId)) throw new UnauthorizedAccessException();
        if (action is not ("add" or "update" or "remove")) throw new InvalidOperationException("不支援此領料車操作。");
        if (action != "remove" && !ValidQuantity(quantity))
            throw new InvalidOperationException("請輸入正數，最多四位小數。");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await NumberingCommitLock.AcquireAsync(db, "MaterialRequestCart." + userId, ct);
        var carts = db.Set<MaterialRequestCart>();
        var cart = await carts.SingleOrDefaultAsync(x => x.UserId == userId, ct);
        var now = DateTime.UtcNow;
        if (cart == null && action == "add")
        {
            cart = new MaterialRequestCart { UserId = userId, CreatedAt = now, UpdatedAt = now };
            carts.Add(cart);
            await db.SaveChangesAsync(ct);
        }
        if (cart == null) throw new InvalidOperationException("找不到領料車明細。");
        var items = db.Set<MaterialRequestCartItem>();
        var item = await items.SingleOrDefaultAsync(x => x.CartId == cart.Id && x.ProductSkuId == skuId, ct);
        if (action == "add")
        {
            var unit = await db.LiveProductSkus.Where(sku => sku.Id == skuId && sku.IsActive && sku.Product.IsActive)
                .Select(sku => (int?)sku.BaseUnitId).SingleOrDefaultAsync(ct);
            if (!unit.HasValue) throw new InvalidOperationException("此品項已停用或不存在。");
            if (item == null)
            {
                item = new MaterialRequestCartItem { CartId = cart.Id, ProductSkuId = skuId, UnitId = unit.Value, CreatedAt = now };
                items.Add(item);
            }
            if (item.UnitId != unit.Value) throw new InvalidOperationException("品項單位已變更，請先移除此明細。");
            quantity += item.Quantity;
            if (quantity > MaxQuantity) throw new InvalidOperationException("累加數量超過上限。");
        }
        if (item == null) throw new InvalidOperationException("找不到領料車明細。");
        if (action == "update" && expectedQuantity.HasValue &&
            item.Quantity != expectedQuantity.Value && item.Quantity != quantity)
            throw new MaterialCartQuantityConflictException(item.Quantity);
        if (action == "remove") items.Remove(item);
        else { item.Quantity = quantity; item.UpdatedAt = now; }
        cart.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        var count = await items.CountAsync(x => x.CartId == cart.Id, ct);
        await tx.CommitAsync(ct);
        return count;
    }
}
