using GTec.Application.Inventory.Lookup;
using GTec.Application.Localization;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace GTec.Infrastructure.Services.Inventory;

// Desktop-only read model: the existing PWA/Location/Bin query contract stays unchanged.
public sealed class ItemLookupService(ApplicationDbContext db, IStockLookupAccess access,
    ILocalizationLookupService labels, IFileStorageAppService files) : IItemLookupService
{
    private IQueryable<ProductSkuPhoto> Photos() => OrderedPhotos(db);

    internal static IQueryable<ProductSkuPhoto> OrderedPhotos(ApplicationDbContext db) => db.Set<ProductSkuPhoto>().AsNoTracking()
        .Where(x => x.IsActive && x.FileMaster.IsActive && x.FileMaster.DeletedAt == null)
        .OrderByDescending(x => x.IsPrimary).ThenBy(x => x.SortOrder).ThenBy(x => x.Id);
    internal static IQueryable<ProductMedia> OrderedProductPhotos(ApplicationDbContext db) => db.ProductMedia.AsNoTracking()
        .Where(photo => photo.IsActive && photo.MediaType == "IMAGE" && photo.FileMaster.IsActive && photo.FileMaster.DeletedAt == null
            && photo.FileMaster.FileSizeBytes > 0 && photo.FileMaster.FileSizeBytes <= 20 * 1024 * 1024
            && (photo.FileMaster.ContentType == "image/jpeg" || photo.FileMaster.ContentType == "image/png"
                || photo.FileMaster.ContentType == "image/webp" || photo.FileMaster.ContentType == "image/gif"))
        .OrderByDescending(photo => photo.IsPrimary).ThenBy(photo => photo.SortOrder).ThenBy(photo => photo.Id);

    private static int Size(int value) => value is 20 or 50 or 100 ? value : 20;
    private static int Page(int value) => Math.Clamp(value, 1, 1000000);
    private static string Term(string? value) => (value ?? "").Trim()[..Math.Min((value ?? "").Trim().Length, 200)];
    private static string DisplayUnit(IReadOnlyDictionary<int, LocalizedUnit> units, int id)
    {
        var symbol = units.GetValueOrDefault(id)?.DisplaySymbol;
        return string.IsNullOrWhiteSpace(symbol) ? "單位未設定" : symbol;
    }
    public async Task<StockPage<StockCard>> ListAsync(ItemListFilter f, CancellationToken ct = default)
    {
        await access.RequireAsync(ct);
        var term = Term(f.Q);
        var q = db.LiveProductSkus.AsNoTracking().Where(x => x.Product.ProductName.Contains(term)
            || (x.SkuName != null && x.SkuName.Contains(term)) || x.SkuCode.Contains(term)
            || x.Product.ProductCode.Contains(term) || (x.Product.ProductBrand != null && x.Product.ProductBrand.BrandName.Contains(term)));
        if (f.SelectedId.HasValue) q = q.Where(x => x.Id == f.SelectedId);
        if (f.BrandId.HasValue) q = q.Where(x => x.Product.ProductBrandId == f.BrandId);
        if (f.IsActive.HasValue) q = q.Where(x => x.IsActive == f.IsActive);
        var balances = StockInScope(f.WarehouseId);
        var matchingBalances = string.IsNullOrEmpty(f.InventoryStatus)
            ? balances
            : balances.Where(x => x.InventoryStatus == f.InventoryStatus);
        if (f.HasInventory.HasValue) q = f.HasInventory.Value
            ? q.Where(x => matchingBalances.Any(b => b.ProductSkuId == x.Id && b.Quantity != 0))
            : q.Where(x => !matchingBalances.Any(b => b.ProductSkuId == x.Id && b.Quantity != 0));
        else if (f.WarehouseId.HasValue || !string.IsNullOrEmpty(f.InventoryStatus))
            q = q.Where(x => matchingBalances.Any(b => b.ProductSkuId == x.Id));
        var count = await q.CountAsync(ct);
        var ordered = f.Sort switch { "Code" => q.OrderBy(x => x.SkuCode), "CodeDesc" => q.OrderByDescending(x => x.SkuCode),
            "NameDesc" => q.OrderByDescending(x => x.Product.ProductName), _ => q.OrderBy(x => x.Product.ProductName) };
        var photos = Photos();
        var page = Page(f.Page); var size = Size(f.PageSize);
        var rows = await ordered.ThenBy(x => x.Id).Skip((page - 1) * size).Take(size)
            .Select(x => new { x.Id, x.SkuCode, x.SkuName, x.Product.ProductName, x.Product.SpecificationSummary, x.IsActive, x.BaseUnitId,
                Photo = photos.Where(p => p.ProductSkuId == x.Id).Select(p => (long?)p.Id).FirstOrDefault(),
                Quantity = balances.Where(b => b.ProductSkuId == x.Id && b.InventoryStatus == "Available").Sum(b => (decimal?)b.Quantity) ?? 0,
                Positions = balances.Where(b => b.ProductSkuId == x.Id && b.Quantity != 0).Select(b => new { b.WarehouseLocationId, b.BinId }).Distinct().Count(),
                Negative = balances.Any(b => b.ProductSkuId == x.Id && b.Quantity < 0) }).ToListAsync(ct);
        var units = await labels.UnitsAsync(rows.Select(x => x.BaseUnitId), ct);
        return new(rows.Select(x => new StockCard("Item", x.Id, x.SkuCode, x.ProductName, SpecificationSummary(x.ProductName, x.SkuName ?? x.SpecificationSummary), null, x.Positions, 1,
            [new StockTotal("Available", DisplayUnit(units, x.BaseUnitId), x.Quantity, x.BaseUnitId)],
            x.Negative ? ["NegativeStock"] : []) { IsActive = x.IsActive, MainPhotoId = x.Photo, HasStock = x.Positions > 0 }).ToArray(), count, page, size);
    }
    private static string? SpecificationSummary(string name, string? specification) =>
        string.IsNullOrWhiteSpace(specification) || string.Equals(name, specification, StringComparison.OrdinalIgnoreCase)
            ? null
            : string.Join(" / ", specification.Split(" / ", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Where(part => !name.Contains(part, StringComparison.OrdinalIgnoreCase)));

    private IQueryable<InventoryBalance> StockInScope(int? warehouseId) =>
        db.InventoryBalances.AsNoTracking().Where(balance => db.WarehouseLocations.Any(location =>
            location.Id == balance.WarehouseLocationId
            && (!warehouseId.HasValue || location.WarehouseId == warehouseId)
            && db.Warehouses.Any(warehouse => warehouse.Id == location.WarehouseId)));

    public async Task<ItemInfo?> DetailAsync(int id, int? warehouseId, CancellationToken ct = default)
    {
        await access.RequireAsync(ct);
        return await DetailCoreAsync(id, true, warehouseId, false, ct);
    }

    public async Task<ItemInfo?> MaterialDetailAsync(int id, bool warehouse, int? warehouseId, CancellationToken ct = default)
    {
        var canReadStock = await access.RequireMaterialAsync(warehouse, ct);
        return await DetailCoreAsync(id, canReadStock, warehouseId, true, ct, requireActive: !warehouse);
    }

    private async Task<ItemInfo?> DetailCoreAsync(int id, bool canReadStock, int? warehouseId, bool material, CancellationToken ct, bool requireActive = false)
    {
        var sku = await (material ? db.LiveProductSkus : db.ProductSkus).AsNoTracking()
            .Where(x => x.Id == id && (!requireActive || (x.IsActive && x.Product.IsActive))).Select(x => new {
            x.Id, x.ProductId, x.SkuCode, x.SkuName, x.IsActive, ProductActive = x.Product.IsActive,
            IsDeleted = x.IsDeleted || x.Product.IsDeleted, x.BaseUnitId, x.Product.ProductName,
            x.Product.ModelNumber, x.Product.ProductCode, x.Product.ProductCategoryId, Category = x.Product.ProductCategory.CategoryName,
            Brand = x.Product.ProductBrand == null ? null : x.Product.ProductBrand.BrandName }).SingleOrDefaultAsync(ct);
        if (sku == null) return null;
        var units = await labels.UnitsAsync([sku.BaseUnitId], ct);
        decimal? quantity = null;
        decimal? available = null;
        if (canReadStock)
        {
            var balances = db.InventoryBalances.Where(x => x.ProductSkuId == id);
            if (material)
            {
                if (warehouseId.HasValue)
                    balances = balances.Where(x => db.WarehouseLocations.Any(location => location.Id == x.WarehouseLocationId
                        && location.WarehouseId == warehouseId));
                quantity = await balances.SumAsync(x => x.Quantity, ct);
            }
            else
            {
                var totals = await StockInScope(warehouseId).Where(x => x.ProductSkuId == id)
                    .GroupBy(x => x.ProductSkuId).Select(g => new
                    {
                        Ledger = g.Sum(x => x.Quantity),
                        Available = g.Where(x => x.InventoryStatus == "Available").Sum(x => x.Quantity)
                    }).SingleOrDefaultAsync(ct);
                quantity = totals?.Ledger ?? 0;
                available = totals?.Available ?? 0;
            }
        }
        var photos = await Photos().Where(x => x.ProductSkuId == id).Take(SkuPhotoRules.MaxActive)
            .Select(x => new ItemPhoto(x.Id, x.PhotoType, x.Caption)).ToListAsync(ct);
        var attributes = await db.ProductAttributeValues.AsNoTracking()
            .Where(x => x.ProductId == sku.ProductId && (x.ProductSkuId == id || x.ProductSkuId == null))
            .OrderBy(x => db.CategoryAttributes.Where(c => c.ProductCategoryId == sku.ProductCategoryId && c.ProductAttributeId == x.ProductAttributeId)
                .Select(c => (int?)c.SortOrder).FirstOrDefault() ?? x.ProductAttribute.SortOrder).ThenBy(x => x.ProductAttributeId).ThenByDescending(x => x.ProductSkuId)
            .Select(x => new { x.ProductAttributeId, x.ProductAttribute.AttributeName, x.ValueText, x.ValueNumber, x.ValueBoolean, x.ValueDate,
                Unit = x.ProductAttribute.Unit == null ? null : x.ProductAttribute.Unit.DisplaySymbol }).ToListAsync(ct);
        var spec = attributes.GroupBy(x => x.ProductAttributeId).Select(g => g.First()).Select(x => new ItemAttribute(x.AttributeName,
            !string.IsNullOrWhiteSpace(x.ValueText) ? x.ValueText : x.ValueNumber?.ToString("0.######", CultureInfo.InvariantCulture)
                ?? x.ValueBoolean?.ToString() ?? x.ValueDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "", x.Unit) { BooleanValue = !material ? x.ValueBoolean : null })
            .Where(x => !string.IsNullOrWhiteSpace(x.Value)).ToArray();
        var productPhotoId = material
            ? await OrderedProductPhotos(db).Where(photo => photo.ProductId == sku.ProductId).Select(photo => (long?)photo.Id).FirstOrDefaultAsync(ct)
            : null;
        return new(sku.Id, sku.ProductId, sku.SkuCode, sku.ProductName, sku.SkuName, sku.IsActive && (material || sku.ProductActive) && !sku.IsDeleted, sku.ModelNumber,
            sku.ProductCode, sku.Category, sku.Brand, DisplayUnit(units, sku.BaseUnitId), quantity, photos, spec) { ProductPhotoId = productPhotoId, AvailableQuantity = available };
    }
    public async Task<ItemFilterOptions> OptionsAsync(int? skuId = null, CancellationToken ct = default, int? warehouseId = null)
    {
        await access.RequireAsync(ct);
        var statuses = await labels.CodeListsAsync(["INV_INVENTORY_STATUS"], ct);
        var locations = db.WarehouseLocations.AsNoTracking().Where(x => x.LocationType == "Level");
        var bins = db.WarehouseBins.AsNoTracking();
        var scopedTransactions = db.InventoryTransactions.AsNoTracking();
        var scopedBalances = db.InventoryBalances.AsNoTracking();
        if (warehouseId.HasValue)
        {
            var warehouseLocations = db.WarehouseLocations.Where(x => x.WarehouseId == warehouseId).Select(x => x.Id);
            locations = locations.Where(x => x.WarehouseId == warehouseId);
            scopedTransactions = scopedTransactions.Where(x => warehouseLocations.Contains(x.WarehouseLocationId));
            scopedBalances = scopedBalances.Where(x => warehouseLocations.Contains(x.WarehouseLocationId));
        }
        if (skuId.HasValue)
        {
            locations = locations.Where(l => db.InventoryBalances.Any(b => b.ProductSkuId == skuId && b.WarehouseLocationId == l.Id)
                || db.InventoryTransactions.Any(t => t.ProductSkuId == skuId && t.WarehouseLocationId == l.Id));
            bins = bins.Where(l => scopedBalances.Any(b => b.ProductSkuId == skuId && b.BinId == l.Id)
                || scopedTransactions.Any(t => t.ProductSkuId == skuId && t.BinId == l.Id));
        }
        return new(await db.ProductBrands.AsNoTracking().OrderBy(x => x.BrandName).Select(x => new StockOption(x.Id, "", x.BrandName)).ToListAsync(ct),
            await db.Warehouses.AsNoTracking().OrderBy(x => x.WarehouseCode).Select(x => new StockOption(x.Id, x.WarehouseCode, x.WarehouseName)).ToListAsync(ct),
            skuId.HasValue ? await locations.OrderBy(x => x.LocationCode).Select(x => new StockOption(x.Id, x.LocationCode, x.LocationName, x.WarehouseId)).ToListAsync(ct) : [],
            skuId.HasValue ? await bins.OrderBy(x => x.BinCode).Select(x => new StockOption(x.Id, x.BinCode, x.BinName ?? x.BinCode)).ToListAsync(ct) : [],
            statuses.Select(x => x.Code).Distinct().ToArray(),
            skuId.HasValue ? await scopedTransactions.Where(x => x.ProductSkuId == skuId).Select(x => x.TransactionType).Distinct().OrderBy(x => x).ToListAsync(ct) : [])
            { StatusNames = statuses.ToDictionary(x => x.Code, x => x.Name) };
    }
    public async Task<StockPage<ItemStockRow>> StockAsync(int id, ItemTableFilter f, CancellationToken ct = default)
    {
        await access.RequireAsync(ct);
        var term = Term(f.Q);
        var q = from b in db.InventoryBalances.AsNoTracking()
                join l in db.WarehouseLocations on b.WarehouseLocationId equals l.Id
                join w in db.Warehouses on l.WarehouseId equals w.Id
                join s in db.ProductSkus on b.ProductSkuId equals s.Id
                join bin in db.WarehouseBins on b.BinId equals (int?)bin.Id into binRows
                from bin in binRows.DefaultIfEmpty()
                join lot in db.InventoryLots on b.InventoryLotId equals lot.Id into lots
                from lot in lots.DefaultIfEmpty()
                where b.ProductSkuId == id
                select new { b, l, w, s.BaseUnitId, BinCode = bin == null ? null : bin.BinCode, BinName = bin == null ? null : bin.BinName,
                    BinUnlocated = f.SplitLots && bin != null && bin.CurrentWarehouseLocationId == null,
                    LotId = f.SplitLots ? (int?)b.InventoryLotId : null, LotCode = f.SplitLots && lot != null ? lot.LotCode : null };
        if (term.Length > 0) q = q.Where(x => x.l.LocationCode.Contains(term) || x.l.LocationName.Contains(term)
            || x.w.WarehouseName.Contains(term) || x.w.WarehouseCode.Contains(term)
            || (x.BinCode != null && x.BinCode.Contains(term)) || (x.BinName != null && x.BinName.Contains(term)));
        if (f.WarehouseId.HasValue) q = q.Where(x => x.w.Id == f.WarehouseId);
        if (f.LocationId.HasValue) q = q.Where(x => x.l.Id == f.LocationId);
        if (f.BinId.HasValue) q = q.Where(x => x.b.BinId == f.BinId);
        if (!string.IsNullOrEmpty(f.Status)) q = q.Where(x => x.b.InventoryStatus == f.Status);
        var groups = q.GroupBy(x => new { x.w.WarehouseCode, x.w.WarehouseName, LocationId = x.l.Id, x.l.LocationCode,
            x.l.LocationName, x.b.BinId, x.BinCode, x.BinUnlocated, x.LotId, x.LotCode, x.b.InventoryStatus, x.BaseUnitId })
            .Select(g => new { g.Key, Quantity = g.Sum(x => x.b.Quantity), Updated = g.Max(x => x.b.UpdatedAt ?? x.b.CreatedAt) });
        var count = await groups.CountAsync(ct);
        var sorted = f.Sort switch { "Location" => groups.OrderBy(x => x.Key.LocationCode), "LocationDesc" => groups.OrderByDescending(x => x.Key.LocationCode),
            "Quantity" => groups.OrderBy(x => x.Quantity), "QuantityDesc" => groups.OrderByDescending(x => x.Quantity),
            "UpdatedAsc" => groups.OrderBy(x => x.Updated), _ => groups.OrderByDescending(x => x.Updated) };
        var page = Page(f.Page); var size = Size(f.PageSize);
        var rows = await sorted.ThenBy(x => x.Key.LocationId).ThenBy(x => x.Key.BinId).ThenBy(x => x.Key.InventoryStatus).ThenBy(x => x.Key.LotId)
            .Skip((page - 1) * size).Take(size).ToListAsync(ct);
        var units = await labels.UnitsAsync(rows.Select(x => x.Key.BaseUnitId), ct);
        var locationIds = rows.Where(x => !x.Key.BinUnlocated).Select(x => x.Key.LocationId).Distinct().ToArray();
        var lookupLocations = f.SplitLots
            ? await db.WarehouseLocations.AsNoTracking().Where(x => locationIds.Contains(x.Id) && x.LocationType == "Level")
                .ToDictionaryAsync(x => x.Id, x => x.WarehouseId, ct)
            : new Dictionary<int, int>();
        return new(rows.Select(x => new ItemStockRow(x.Key.LocationId, x.Key.WarehouseCode + " / " + x.Key.WarehouseName,
            x.Key.LocationCode + " / " + x.Key.LocationName, x.Key.BinId, x.Key.BinCode, x.Key.InventoryStatus,
            x.Quantity, DisplayUnit(units, x.Key.BaseUnitId), x.Updated) {
                LotCode = x.Key.LotCode,
                BinUnlocated = x.Key.BinUnlocated,
                LocationWarehouseId = lookupLocations.TryGetValue(x.Key.LocationId, out var locationWarehouseId) ? locationWarehouseId : null,
                LocationCode = lookupLocations.ContainsKey(x.Key.LocationId) ? x.Key.LocationCode : null
            }).ToArray(), count, page, size);
    }
    public async Task<StockPage<ItemTransactionRow>> TransactionsAsync(int id, ItemTableFilter f, CancellationToken ct = default)
    {
        await access.RequireAsync(ct);
        var term = Term(f.Q);
        var q = from t in db.InventoryTransactions.AsNoTracking()
                join l in db.WarehouseLocations on t.WarehouseLocationId equals l.Id
                join w in db.Warehouses on l.WarehouseId equals w.Id
                join s in db.ProductSkus on t.ProductSkuId equals s.Id
                join lot in db.InventoryLots on t.InventoryLotId equals lot.Id
                join bin in db.WarehouseBins on t.BinId equals (int?)bin.Id into binRows
                from bin in binRows.DefaultIfEmpty()
                join user in db.Users on t.CreatedBy equals user.Id into users
                from user in users.DefaultIfEmpty()
                where t.ProductSkuId == id
                select new { t, l, w, s.BaseUnitId, BinCode = bin == null ? null : bin.BinCode,
                    Source = lot.SourceType, Reference = lot.SourceReference, Creator = user == null ? t.CreatedBy : user.UserName };
        if (term.Length > 0) q = q.Where(x => x.Reference != null && x.Reference.Contains(term)
            || db.OpeningBalanceBatches.Any(b => b.Id == x.t.OpeningBalanceBatchId && b.BatchCode.Contains(term)));
        if (f.WarehouseId.HasValue) q = q.Where(x => x.w.Id == f.WarehouseId);
        if (f.LocationId.HasValue) q = q.Where(x => x.l.Id == f.LocationId);
        if (f.BinId.HasValue) q = q.Where(x => x.t.BinId == f.BinId);
        if (!string.IsNullOrEmpty(f.Type)) q = q.Where(x => x.t.TransactionType == f.Type);
        if (f.From.HasValue) q = q.Where(x => x.t.OccurredAt >= f.From.Value.Date);
        if (f.To.HasValue && f.To.Value.Date < DateTime.MaxValue.Date) { var end = f.To.Value.Date.AddDays(1); q = q.Where(x => x.t.OccurredAt < end); }
        var count = await q.CountAsync(ct);
        var sorted = f.Sort switch { "DateAsc" => q.OrderBy(x => x.t.OccurredAt), "Quantity" => q.OrderBy(x => x.t.Quantity),
            "QuantityDesc" => q.OrderByDescending(x => x.t.Quantity), "Type" => q.OrderBy(x => x.t.TransactionType), _ => q.OrderByDescending(x => x.t.OccurredAt) };
        var page = Page(f.Page); var size = Size(f.PageSize);
        var rows = await sorted.ThenByDescending(x => x.t.Id).Skip((page - 1) * size).Take(size)
            .Select(x => new { x.t.Id, x.t.OccurredAt, x.t.TransactionType, x.w.WarehouseCode, x.w.WarehouseName,
                x.l.LocationCode, x.l.LocationName, x.BinCode, x.t.Quantity, x.BaseUnitId,
                Reference = x.Reference ?? db.OpeningBalanceBatches.Where(b => b.Id == x.t.OpeningBalanceBatchId).Select(b => b.BatchCode).FirstOrDefault(), x.Creator, x.Source }).ToListAsync(ct);
        var units = await labels.UnitsAsync(rows.Select(x => x.BaseUnitId), ct);
        var sourceDocuments = f.IncludeSourceDocument
            ? await FindSourceDocumentsAsync(rows.Select(x => x.Id).ToArray(), ct)
            : new Dictionary<int, ItemSourceDocument>();
        return new(rows.Select(x => new ItemTransactionRow(x.Id, x.OccurredAt, x.TransactionType, x.WarehouseCode + " / " + x.WarehouseName,
            x.LocationCode + " / " + x.LocationName, x.BinCode, x.Quantity, DisplayUnit(units, x.BaseUnitId), x.Reference, x.Creator) { Source = x.Source, SourceDocument = sourceDocuments.GetValueOrDefault(x.Id) }).ToArray(), count, page, size);
    }
    private async Task<Dictionary<int, ItemSourceDocument>> FindSourceDocumentsAsync(int[] ids, CancellationToken ct)
    {
        if (ids.Length == 0) return [];
        return await (from transaction in db.InventoryTransactions.AsNoTracking()
                      join item in db.OpeningBalanceItems.AsNoTracking() on transaction.OpeningBalanceItemId equals (int?)item.Id
                      join batch in db.OpeningBalanceBatches.AsNoTracking() on transaction.OpeningBalanceBatchId equals (int?)batch.Id
                      where ids.Contains(transaction.Id) && transaction.OpeningBalanceItemId != null
                          && item.OpeningBalanceBatchId == batch.Id && item.ProductSkuId == transaction.ProductSkuId
                          && item.InventoryLotId == transaction.InventoryLotId && item.Status == "Posted"
                          && (batch.Status == "Posted" || batch.Status == "Reversed")
                          && (transaction.TransactionType == "OpeningBalance" || transaction.TransactionType == "Receive")
                      select new { transaction.Id, Document = new ItemSourceDocument(batch.Id, item.Id, transaction.TransactionType == "Receive") })
            .ToDictionaryAsync(x => x.Id, x => x.Document, ct);
    }

    public async Task<CloudStorageDownloadResult?> ReadPhotoAsync(int skuId, long photoId, CancellationToken ct = default)
    {
        await access.RequireAsync(ct);
        return await ReadPhotoCoreAsync(skuId, photoId, false, ct);
    }

    public async Task<CloudStorageDownloadResult?> ReadMaterialPhotoAsync(int skuId, long photoId, bool warehouse, CancellationToken ct = default)
    {
        await access.RequireMaterialAsync(warehouse, ct);
        return await ReadPhotoCoreAsync(skuId, photoId, !warehouse, ct);
    }

    private async Task<CloudStorageDownloadResult?> ReadPhotoCoreAsync(int skuId, long photoId, bool material, CancellationToken ct)
    {
        var file = await Photos().Where(x => x.ProductSkuId == skuId && x.Id == photoId && db.LiveProductSkus.Any(s => s.Id == skuId)
                && (!material || (x.ProductSku.IsActive && x.ProductSku.Product.IsActive)))
            .Select(x => new { x.FileMaster.ObjectName, x.FileMaster.ContentType, x.FileMaster.FileSizeBytes, x.FileMaster.FileExtension }).SingleOrDefaultAsync(ct);
        if (file == null) return null;
        // Only safe raster formats may be served inline through this route.
        try { SkuPhotoRules.Validate(file.FileExtension, file.ContentType, file.FileSizeBytes, 0, false, false, null, null); }
        catch (ArgumentException) { return null; }
        var content = await files.TryReadAsync(file.ObjectName, ct);
        if (content != null) content.ContentType = file.ContentType;
        return content;
    }

    public async Task<CloudStorageDownloadResult?> ReadMaterialProductPhotoAsync(int skuId, long photoId, bool warehouse, CancellationToken ct = default)
    {
        await access.RequireMaterialAsync(warehouse, ct);
        var file = await OrderedProductPhotos(db).Where(photo => photo.Id == photoId && db.LiveProductSkus.Any(sku =>
                sku.Id == skuId && (warehouse || (sku.IsActive && sku.Product.IsActive)) && sku.ProductId == photo.ProductId))
            .Select(photo => new { photo.FileMaster.ObjectName, photo.FileMaster.ContentType }).SingleOrDefaultAsync(ct);
        if (file == null) return null;
        var content = await files.TryReadAsync(file.ObjectName, ct);
        if (content != null) content.ContentType = file.ContentType;
        return content;
    }

    // Validation foundation only: no upload, association write, edit or delete endpoint in R05.
    // Future writers must call this inside their transaction; DB guards remain authoritative for concurrency.
    public async Task ValidatePhotoAsync(SkuPhotoValidation input, CancellationToken ct = default)
    {
        await access.RequireAsync(ct);
        if (!await db.LiveProductSkus.AnyAsync(x => x.Id == input.ProductSkuId, ct))
            throw new ArgumentException("Unknown SKU.");
        if (input.ExistingPhotoId.HasValue && !await db.Set<ProductSkuPhoto>().AnyAsync(
            x => x.Id == input.ExistingPhotoId && x.ProductSkuId == input.ProductSkuId, ct))
            throw new ArgumentException("Photo does not belong to this SKU.");
        var file = await db.FileMasters.AsNoTracking().Where(x => x.Id == input.FileMasterId && x.IsActive && x.DeletedAt == null)
            .Select(x => new { x.FileExtension, x.ContentType, x.FileSizeBytes }).SingleOrDefaultAsync(ct)
            ?? throw new ArgumentException("Unknown or inactive file.");
        var active = db.Set<ProductSkuPhoto>().Where(x => x.ProductSkuId == input.ProductSkuId && x.IsActive
            && (!input.ExistingPhotoId.HasValue || x.Id != input.ExistingPhotoId));
        var count = await active.CountAsync(ct);
        var primary = input.IsPrimary && await active.AnyAsync(x => x.IsPrimary, ct);
        SkuPhotoRules.Validate(file.FileExtension, file.ContentType, file.FileSizeBytes, count,
            input.IsPrimary, primary, input.PhotoType, input.Caption);
    }
}
