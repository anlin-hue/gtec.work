using GTec.Application.Inventory.Lookup;
using GTec.Application.Localization;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using GTec.Application.Inventory;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using System.Globalization;
using System.Text.RegularExpressions;

namespace GTec.Infrastructure.Services.Inventory;

// Read-only query core shared by Web and PWA. No ledger/balance/history mutations.
public sealed class StockLookupService(ApplicationDbContext db, IStockLookupAccess access, ILocalizationLookupService lookup, IWarehouseBinService bins) : IStockLookupService
{
    // One SQL-translatable master matching path for suggestions and paged results.
    // Fractions are search equivalents only; persisted attributes/names remain untouched.
    internal static decimal? InchValue(string term)
    {
        var value = Regex.Replace(term.Trim(), @"\s*(?:INCH|in|吋)\s*$", "", RegexOptions.IgnoreCase);
        var fraction = Regex.Match(value, @"^(?:(\d+)[-\s]+)?(\d+)/(\d+)$");
        if (fraction.Success)
        {
            if (!decimal.TryParse(fraction.Groups[1].Success ? fraction.Groups[1].Value : "0", NumberStyles.None, CultureInfo.InvariantCulture, out var whole)
                || !decimal.TryParse(fraction.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var numerator)
                || !decimal.TryParse(fraction.Groups[3].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var denominator)
                || denominator <= 0 || whole > 1000000 || numerator > 1000000) return null;
            return decimal.Round(whole + numerator / denominator, 6);
        }
        var dimensional = value.Contains('.') || !string.Equals(value, term.Trim(), StringComparison.Ordinal);
        return dimensional && decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
            && number is >= 0 and <= 1000000 ? number : null;
    }
    private IQueryable<ProductSku> ItemQuery(string term)
    {
        var inch = InchValue(term);
        // All equivalent dimension inputs use the same INCH predicate. In particular,
        // 1.25 must not additionally match a 1.25 mm² wire merely by SkuName text.
        if (inch.HasValue)
            return db.LiveProductSkus.AsNoTracking().Where(x => db.ProductAttributeValues.Any(a => a.ProductId == x.ProductId
                && (a.ProductSkuId == x.Id || a.ProductSkuId == null) && a.ValueNumber == inch
                && a.ProductAttribute.Unit != null && a.ProductAttribute.Unit.UnitCode == "INCH"));
        return db.LiveProductSkus.AsNoTracking().Where(x => x.SkuCode.Contains(term)
            || (x.SkuName != null && x.SkuName.Contains(term)) || x.Product.ProductName.Contains(term)
            || x.Product.ProductCode.Contains(term) || x.Product.Aliases.Any(a => a.IsActive && a.AliasName.Contains(term))
            || (x.Product.ProductBrand != null && x.Product.ProductBrand.BrandName.Contains(term))
            || (x.Product.SpecificationSummary != null && x.Product.SpecificationSummary.Contains(term))
            || (x.ManufacturerPartNumber != null && x.ManufacturerPartNumber.Contains(term))
            || (x.Product.ManufacturerPartNumber != null && x.Product.ManufacturerPartNumber.Contains(term))
            || db.ProductAttributeValues.Any(a => a.ProductId == x.ProductId && (a.ProductSkuId == x.Id || a.ProductSkuId == null)
                && a.ValueText != null && a.ValueText.Contains(term)));
    }
    private static readonly string SearchWhitespace = new(Enumerable.Range(0, char.MaxValue + 1)
        .Select(code => (char)code).Where(char.IsWhiteSpace).ToArray());
    private static readonly string SearchSpaces = new(' ', SearchWhitespace.Length);
    private const string SearchCollation = "Latin1_General_100_CI_AS";

    private IQueryable<ProductSku> MaterialQuery(string term)
    {
        if (term.Length == 0 || InchValue(term).HasValue)
            return ItemQuery(term);

        var key = new string(term.Where(ch => !char.IsWhiteSpace(ch)).Select(ch => ch is >= '！' and <= '～'
            ? (char)(ch - 0xFEE0) : ch).ToArray());
        return db.LiveProductSkus.AsNoTracking().Where(x =>
            EF.Functions.Collate(ApplicationDbContext.TranslateLookupText(x.SkuCode, SearchWhitespace, SearchSpaces), SearchCollation).Replace(" ", "").Contains(key)
            || (x.SkuName != null && EF.Functions.Collate(ApplicationDbContext.TranslateLookupText(x.SkuName, SearchWhitespace, SearchSpaces), SearchCollation).Replace(" ", "").Contains(key))
            || EF.Functions.Collate(ApplicationDbContext.TranslateLookupText(x.Product.ProductName, SearchWhitespace, SearchSpaces), SearchCollation).Replace(" ", "").Contains(key)
            || EF.Functions.Collate(ApplicationDbContext.TranslateLookupText(x.Product.ProductCode, SearchWhitespace, SearchSpaces), SearchCollation).Replace(" ", "").Contains(key)
            || x.Product.Aliases.Any(a => a.IsActive && EF.Functions.Collate(ApplicationDbContext.TranslateLookupText(a.AliasName, SearchWhitespace, SearchSpaces), SearchCollation).Replace(" ", "").Contains(key))
            || (x.Product.SpecificationSummary != null && EF.Functions.Collate(ApplicationDbContext.TranslateLookupText(x.Product.SpecificationSummary, SearchWhitespace, SearchSpaces), SearchCollation).Replace(" ", "").Contains(key))
            || (x.Product.ProductBrand != null && EF.Functions.Collate(ApplicationDbContext.TranslateLookupText(x.Product.ProductBrand.BrandName, SearchWhitespace, SearchSpaces), SearchCollation).Replace(" ", "").Contains(key))
            || x.Barcode == term
            || (x.ManufacturerPartNumber != null && EF.Functions.Collate(ApplicationDbContext.TranslateLookupText(x.ManufacturerPartNumber, SearchWhitespace, SearchSpaces), SearchCollation).Replace(" ", "").Contains(key))
            || (x.Product.ManufacturerPartNumber != null && EF.Functions.Collate(ApplicationDbContext.TranslateLookupText(x.Product.ManufacturerPartNumber, SearchWhitespace, SearchSpaces), SearchCollation).Replace(" ", "").Contains(key))
            || db.ProductAttributeValues.Any(a => a.ProductId == x.ProductId && (a.ProductSkuId == x.Id || a.ProductSkuId == null)
                && a.ValueText != null && EF.Functions.Collate(ApplicationDbContext.TranslateLookupText(a.ValueText, SearchWhitespace, SearchSpaces), SearchCollation).Replace(" ", "").Contains(key)));
    }

    private IQueryable<WarehouseLocation> LayerQuery(string term) => db.WarehouseLocations.AsNoTracking()
        .Where(l => l.LocationType == "Level" && (l.LocationCode.Contains(term) || l.LocationName.Contains(term)
            || db.Warehouses.Any(w => w.Id == l.WarehouseId && (w.WarehouseName.Contains(term) || w.WarehouseCode.Contains(term)))
            || db.WarehouseLocations.Any(r => r.Id == l.ParentLocationId && (r.LocationCode.Contains(term) || r.LocationName.Contains(term)
                || db.WarehouseLocations.Any(z => z.Id == r.ParentLocationId && (z.LocationCode.Contains(term) || z.LocationName.Contains(term)))))));
    private IQueryable<WarehouseBin> BinQuery(string term) => db.WarehouseBins.AsNoTracking()
        .Where(b => b.BinCode.Contains(term) || (b.BinName != null && b.BinName.Contains(term))
            || db.WarehouseLocations.Any(l => l.Id == b.CurrentWarehouseLocationId && (l.LocationCode.Contains(term) || l.LocationName.Contains(term)
                || db.Warehouses.Any(w => w.Id == l.WarehouseId && (w.WarehouseName.Contains(term) || w.WarehouseCode.Contains(term))))));
    private async Task<string> BinTermAsync(string term, CancellationToken ct)
    {
        // Use the existing read-only formal INV_BIN normalizer, never allocate a number.
        var number = Regex.Match(term, @"^(?:BIN-)?([0-9]+)$", RegexOptions.IgnoreCase);
        return number.Success ? await bins.NormalizeCodeNumberAsync(number.Groups[1].Value, ct) : term;
    }
    public async Task<IReadOnlyList<StockSuggestion>> SuggestAsync(string kind, StockLookupFilter input, CancellationToken ct = default)
    {
        await access.RequireAsync(ct);
        var f = Normalize(input); var term = f.Q ?? "";
        if (term.Length == 0) return Array.Empty<StockSuggestion>();
        if (kind == "Item") return await ItemQuery(term).OrderBy(x => x.SkuCode).ThenBy(x => x.Id).Take(10)
            .Select(x => new StockSuggestion(x.Id, x.SkuCode, x.Product.ProductName, x.SkuName ?? x.Product.SpecificationSummary,
                x.Product.ProductBrand == null ? null : x.Product.ProductBrand.BrandName)).ToListAsync(ct);
        if (kind == "Layer")
        {
            var q = LayerQuery(term);
            if (f.WarehouseId.HasValue) q = q.Where(x => x.WarehouseId == f.WarehouseId);
            if (f.ZoneId.HasValue) q = q.Where(x => db.WarehouseLocations.Any(r => r.Id == x.ParentLocationId && r.ParentLocationId == f.ZoneId));
            return await q.OrderBy(x => x.LocationCode).ThenBy(x => x.Id).Take(10)
                .Select(x => new StockSuggestion(x.Id, x.LocationCode, x.LocationName,
                    db.WarehouseLocations.Where(r => r.Id == x.ParentLocationId).Select(r => r.LocationName).FirstOrDefault(),
                    db.Warehouses.Where(w => w.Id == x.WarehouseId).Select(w => w.WarehouseName).FirstOrDefault())).ToListAsync(ct);
        }
        if (kind == "Bin")
        {
            term = await BinTermAsync(term, ct);
            var q = BinQuery(term).Where(b => b.Status != "Retired" || b.BinCode == term);
            if (f.WarehouseId.HasValue) q = q.Where(b => db.WarehouseLocations.Any(l => l.Id == b.CurrentWarehouseLocationId && l.WarehouseId == f.WarehouseId));
            if (f.ZoneId.HasValue) q = q.Where(b => db.WarehouseLocations.Any(l => l.Id == b.CurrentWarehouseLocationId && db.WarehouseLocations.Any(r => r.Id == l.ParentLocationId && r.ParentLocationId == f.ZoneId)));
            return await q.OrderBy(x => x.BinCode).ThenBy(x => x.Id).Take(10)
                .Select(x => new StockSuggestion(x.Id, x.BinCode, x.BinName ?? x.BinCode,
                    db.WarehouseLocations.Where(l => l.Id == x.CurrentWarehouseLocationId).Select(l => l.LocationCode).FirstOrDefault(),
                    db.WarehouseLocations.Where(l => l.Id == x.CurrentWarehouseLocationId).Join(db.Warehouses, l => l.WarehouseId, w => w.Id, (l,w) => w.WarehouseName).FirstOrDefault())).ToListAsync(ct);
        }
        throw new ArgumentException("Unknown lookup kind.", nameof(kind));
    }
    private sealed class BalanceRow
    {
        public int SkuId { get; set; }
        public string SkuCode { get; set; } = "";
        public string Name { get; set; } = "";
        public string? Specification { get; set; }
        public int UnitId { get; set; }
        public string Unit { get; set; } = "";
        public int LocationId { get; set; }
        public string? LocationCode { get; set; }
        public int? WarehouseId { get; set; }
        public string? WarehouseName { get; set; }
        public int? ParentId { get; set; }
        public int? ZoneId { get; set; }
        public bool ValidLocation { get; set; }
        public int? BinId { get; set; }
        public string? BinCode { get; set; }
        public string? BinStatus { get; set; }
        public int? CurrentLocationId { get; set; }
        public bool ValidBin { get; set; }
        public string Status { get; set; } = "";
        public decimal Quantity { get; set; }
        public DateTime? LastStockAt { get; set; }
        public bool MissingLot { get; set; }
        public int InventoryLotId { get; set; }
        public string? LotCode { get; set; }
    }
    private static DateTime? Latest(DateTime? a, DateTime? b) => a.HasValue && (!b.HasValue || a >= b) ? a : b;
    private static StockLookupFilter Normalize(StockLookupFilter f) => f with
    {
        Q = (f.Q ?? "").Trim()[..Math.Min((f.Q ?? "").Trim().Length, 200)],
        Page = Math.Clamp(f.Page, 1, 1000000), PageSize = f.PageSize is 20 or 50 or 100 ? f.PageSize : 20,
        Storage = f.Storage is "Loose" or "Bin" ? f.Storage : null,
        Sort = f.Sort is "Name" or "Quantity" or "Updated" ? f.Sort : "Code"
    };
    private IQueryable<BalanceRow> Balances() =>
        from b in db.InventoryBalances.AsNoTracking()
        join sku in db.ProductSkus.AsNoTracking() on b.ProductSkuId equals sku.Id
        join product in db.Products.AsNoTracking() on sku.ProductId equals product.Id
        join unit in db.Units.AsNoTracking() on sku.BaseUnitId equals unit.Id
        join loc in db.WarehouseLocations.AsNoTracking() on b.WarehouseLocationId equals loc.Id into locations
        from loc in locations.DefaultIfEmpty()
        join wh in db.Warehouses.AsNoTracking() on loc.WarehouseId equals wh.Id into warehouses
        from wh in warehouses.DefaultIfEmpty()
        join rack in db.WarehouseLocations.AsNoTracking() on loc.ParentLocationId equals (int?)rack.Id into racks
        from rack in racks.DefaultIfEmpty()
        join bin in db.WarehouseBins.AsNoTracking() on b.BinId equals (int?)bin.Id into bins
        from bin in bins.DefaultIfEmpty()
        join lot in db.InventoryLots.AsNoTracking() on b.InventoryLotId equals lot.Id into lots
        from lot in lots.DefaultIfEmpty()
        select new BalanceRow
        {
            SkuId = sku.Id, SkuCode = sku.SkuCode, Name = product.ProductName,
            Specification = sku.SkuName ?? product.SpecificationSummary, UnitId = unit.Id, Unit = unit.UnitName,
            LocationId = b.WarehouseLocationId, LocationCode = loc == null ? null : loc.LocationCode,
            WarehouseId = loc == null ? null : (int?)loc.WarehouseId, WarehouseName = wh == null ? null : wh.WarehouseName,
            ParentId = loc == null ? null : loc.ParentLocationId,
            ZoneId = rack == null ? null : rack.ParentLocationId,
            ValidLocation = loc != null && loc.LocationType == "Level" && loc.IsActive && wh != null && wh.IsActive,
            BinId = b.BinId, BinCode = bin == null ? null : bin.BinCode,
            BinStatus = bin == null ? null : bin.Status, CurrentLocationId = bin == null ? null : bin.CurrentWarehouseLocationId,
            ValidBin = !b.BinId.HasValue || bin != null,
            Status = b.InventoryStatus, Quantity = b.Quantity,
            LastStockAt = b.UpdatedAt ?? b.CreatedAt,
            InventoryLotId = b.InventoryLotId, LotCode = lot == null ? null : lot.LotCode,
            MissingLot = lot == null || lot.ProductSkuId != b.ProductSkuId
        };
    private static IQueryable<BalanceRow> Filter(IQueryable<BalanceRow> q, StockLookupFilter f)
    {
        if (f.WarehouseId.HasValue) q = q.Where(x => x.WarehouseId == f.WarehouseId);
        if (f.ZoneId.HasValue) q = q.Where(x => x.ZoneId == f.ZoneId);
        if (f.Storage == "Loose") q = q.Where(x => x.BinId == null);
        if (f.Storage == "Bin") q = q.Where(x => x.BinId != null);
        return q;
    }
    public async Task<StockTarget?> ResolveAsync(string code, CancellationToken ct = default)
    {
        await access.RequireAsync(ct); code = code.Trim().ToUpperInvariant();
        if (code.Length is 0 or > 200) return null;
        var loc = await db.WarehouseLocations.AsNoTracking().Where(x => x.LocationCode == code && x.LocationType == "Level")
            .Select(x => new StockTarget("Layer", x.Id, x.LocationCode)).FirstOrDefaultAsync(ct);
        // Exact lookup intentionally includes retired bins and inactive fixed locations.
        return loc ?? await db.WarehouseBins.AsNoTracking().Where(x => x.BinCode == code)
            .Select(x => new StockTarget("Bin", x.Id, x.BinCode)).FirstOrDefaultAsync(ct);
    }
    private IQueryable<WarehouseBin> LookupBins(int? warehouseId)
    {
        var query = db.WarehouseBins.AsNoTracking().Where(bin => bin.IsActive && bin.Status != InventoryCodes.BinStatuses.Retired);
        return warehouseId.HasValue
            ? query.Where(bin => bin.CurrentWarehouseLocation != null && bin.CurrentWarehouseLocation.WarehouseId == warehouseId)
            : query;
    }

    private sealed class PositionRow
    {
        public int Id { get; init; }
        public string Code { get; init; } = "";
        public string Name { get; init; } = "";
        public int? WarehouseId { get; init; }
        public string? WarehouseName { get; init; }
        public string? LocationCode { get; init; }
    }

    private IQueryable<PositionRow> PositionQuery(string kind, int? warehouseId)
    {
        if (kind == "Layer")
            return from location in db.WarehouseLocations.AsNoTracking()
                   join warehouse in db.Warehouses.AsNoTracking() on location.WarehouseId equals warehouse.Id
                   where location.LocationType == "Level" && location.IsActive && warehouse.IsActive
                       && (!warehouseId.HasValue || warehouse.Id == warehouseId)
                   select new PositionRow
                   {
                       Id = location.Id, Code = location.LocationCode, Name = location.LocationName,
                       WarehouseId = warehouse.Id, WarehouseName = warehouse.WarehouseName
                   };

        return from bin in LookupBins(warehouseId)
               join location in db.WarehouseLocations.AsNoTracking() on bin.CurrentWarehouseLocationId equals (int?)location.Id into locations
               from location in locations.DefaultIfEmpty()
               join warehouse in db.Warehouses.AsNoTracking() on location.WarehouseId equals warehouse.Id into warehouses
               from warehouse in warehouses.DefaultIfEmpty()
               where bin.CurrentWarehouseLocationId == null || (location != null && location.IsActive && warehouse != null && warehouse.IsActive)
               select new PositionRow
               {
                   Id = bin.Id, Code = bin.BinCode, Name = bin.BinName ?? bin.BinCode,
                   WarehouseId = warehouse == null ? null : warehouse.Id,
                   WarehouseName = warehouse == null ? null : warehouse.WarehouseName,
                   LocationCode = location == null ? null : location.LocationCode
               };
    }

    public async Task<StockPosition?> PositionAsync(string kind, int id, int? warehouseId, CancellationToken ct = default)
    {
        await access.RequireAsync(ct);
        return kind is "Layer" or "Bin"
            ? await PositionQuery(kind, warehouseId).Where(row => row.Id == id)
                .Select(row => new StockPosition(kind, row.Id, row.Code, row.Name, row.WarehouseId, row.WarehouseName, row.LocationCode))
                .SingleOrDefaultAsync(ct)
            : null;
    }

    public async Task<StockTarget?> ResolvePositionAsync(string code, int? warehouseId, CancellationToken ct = default)
    {
        await access.RequireAsync(ct);
        code = string.Concat(code.Trim().Select(ch => ch is >= '！' and <= '～' ? (char)(ch - 0xFEE0) : ch)).ToUpperInvariant();
        if (code.Length is 0 or > 200) return null;
        var layer = await PositionQuery("Layer", warehouseId).Where(row => row.Code == code)
            .Select(row => new StockTarget("Layer", row.Id, row.Code)).FirstOrDefaultAsync(ct);
        return layer ?? await PositionQuery("Bin", warehouseId).Where(row => row.Code == code)
            .Select(row => new StockTarget("Bin", row.Id, row.Code)).FirstOrDefaultAsync(ct);
    }

    public async Task<StockPage<StockLookupResult>?> PositionMaterialsAsync(string kind, int id, int? warehouseId, int page, CancellationToken ct = default)
    {
        if (await PositionAsync(kind, id, warehouseId, ct) == null) return null;
        var filter = Normalize(new StockLookupFilter(WarehouseId: warehouseId, Page: page));
        var balances = Filter(Balances(), filter).Where(row => row.ValidLocation && row.Quantity != 0);
        balances = kind == "Layer" ? balances.Where(row => row.LocationId == id) : balances.Where(row => row.BinId == id);
        var groups = balances.GroupBy(row => new { row.SkuId, row.SkuCode, row.Name, row.Specification })
            .Select(group => new { group.Key, Quantity = group.Sum(row => row.Quantity) });
        var count = await groups.CountAsync(ct);
        var rows = await groups.OrderBy(row => row.Key.SkuCode).ThenBy(row => row.Key.SkuId)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);
        var items = rows.Select(row => new StockLookupResult("Item", row.Key.SkuId, row.Key.SkuCode,
            row.Key.Name, row.Key.Specification, Quantity: row.Quantity)).ToArray();
        return new(await AddMaterialMediaAsync(items, ct), count, filter.Page, filter.PageSize);
    }

    public async Task<StockWarehouseOverview> WarehouseOverviewAsync(int? warehouseId, CancellationToken ct = default)
    {
        await access.RequireAsync(ct);
        var positive = Filter(Balances(), new StockLookupFilter(WarehouseId: warehouseId))
            .Where(row => row.Quantity > 0 && row.WarehouseId != null);
        var skuCount = await positive.Select(row => row.SkuId).Distinct().CountAsync(ct);
        var locationCount = await positive.Select(row => row.LocationId).Distinct().CountAsync(ct);
        var binCount = await LookupBins(warehouseId).CountAsync(ct);
        return new(skuCount, locationCount, binCount);
    }

    public async Task<StockPage<StockLookupResult>> SearchUnifiedAsync(string? input, int? warehouseId, int page,
        CancellationToken ct = default, bool materialsOnly = false, bool includeLocations = true, bool includeBins = true, bool includeItems = true)
    {
        var canReadStock = await access.RequireMaterialAsync(warehouse: !materialsOnly, ct);
        var filter = Normalize(new StockLookupFilter(input, WarehouseId: warehouseId, Page: page));
        includeLocations &= canReadStock;
        includeBins &= canReadStock;
        if (!includeLocations && !includeBins && !includeItems)
            return new([], 0, filter.Page, filter.PageSize);
        var term = filter.Q ?? "";
        var binTerm = term;
        try
        {
            binTerm = await BinTermAsync(term, ct);
        }
        catch (InventoryStorageException ex) when (ex.Code == "Input")
        {
            // The unified search still supports literal codes when numbering is unavailable.
        }
        var items = MaterialQuery(term).Where(item => includeItems && item.IsActive && item.Product.IsActive);

        var allowedLayers = PositionQuery("Layer", warehouseId);
        var layers = LayerQuery(term).Where(layer => allowedLayers.Any(position => position.Id == layer.Id));
        var allowedBins = PositionQuery("Bin", warehouseId);
        var containers = BinQuery(binTerm).Where(bin => allowedBins.Any(visible => visible.Id == bin.Id));

        var products = db.LiveProducts.AsNoTracking().Where(product => includeItems && product.IsActive &&
            (term == "" || items.Any(item => item.ProductId == product.Id)
                || product.ProductName.Contains(term) || product.ProductCode.Contains(term)
                || (product.ProductCategory != null && product.ProductCategory.CategoryName.Contains(term))
                || (product.ProductBrand != null && product.ProductBrand.BrandName.Contains(term))
                || (product.ModelNumber != null && product.ModelNumber.Contains(term))
                || (product.SpecificationSummary != null && product.SpecificationSummary.Contains(term))
                || product.Aliases.Any(alias => alias.IsActive && alias.AliasName.Contains(term))));
        var normalizedSkuTerm = new string(term.Where(ch => !char.IsWhiteSpace(ch))
            .Select(ch => ch is >= '！' and <= '～' ? (char)(ch - 0xFEE0) : ch).ToArray());
        var skuMatches = InchValue(term).HasValue ? items : items.Where(sku =>
            EF.Functions.Collate(ApplicationDbContext.TranslateLookupText(sku.SkuCode, SearchWhitespace, SearchSpaces), SearchCollation)
                .Replace(" ", "").Contains(normalizedSkuTerm)
            || (sku.SkuName != null && EF.Functions.Collate(ApplicationDbContext.TranslateLookupText(sku.SkuName, SearchWhitespace, SearchSpaces), SearchCollation)
                .Replace(" ", "").Contains(normalizedSkuTerm))
            || (sku.ManufacturerPartNumber != null && sku.ManufacturerPartNumber.Contains(term))
            || sku.Barcode == term
            || db.ProductAttributeValues.Any(attribute => attribute.ProductSkuId == sku.Id && attribute.ValueText != null &&
                EF.Functions.Collate(ApplicationDbContext.TranslateLookupText(attribute.ValueText, SearchWhitespace, SearchSpaces), SearchCollation)
                    .Replace(" ", "").Contains(normalizedSkuTerm)));
        var matches = items.Where(_ => !materialsOnly).Select(item => new { Kind = "Item", item.Id, Code = item.SkuCode,
            Name = item.Product.ProductName, Summary = item.SkuName ?? item.Product.SpecificationSummary, Exact = term != "" && item.SkuCode == term });
        if (materialsOnly)
            matches = products.Select(product => new { Kind = "Product", product.Id, Code = product.ProductCode,
                Name = product.ProductName, Summary = product.SpecificationSummary,
                Exact = term != "" && (product.ProductCode == term || items.Any(item => item.ProductId == product.Id && item.SkuCode == term)) });
        if (includeLocations)
            matches = matches.Concat(layers.Select(layer => new { Kind = "Layer", layer.Id, Code = layer.LocationCode,
                Name = layer.LocationName, Summary = db.Warehouses.Where(w => w.Id == layer.WarehouseId).Select(w => w.WarehouseName).FirstOrDefault(),
                Exact = term != "" && layer.LocationCode == term }));
        if (includeBins)
            matches = matches.Concat(containers.Select(bin => new { Kind = "Bin", bin.Id, Code = bin.BinCode, Name = bin.BinName ?? bin.BinCode,
                Summary = bin.CurrentWarehouseLocation == null ? null : bin.CurrentWarehouseLocation.LocationCode,
                Exact = binTerm != "" && bin.BinCode == binTerm }));

        var count = await matches.CountAsync(ct);
        var rows = await matches.OrderByDescending(row => row.Exact).ThenBy(row => row.Code).ThenBy(row => row.Kind).ThenBy(row => row.Id)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);
        var skuIds = rows.Where(row => row.Kind == "Item").Select(row => row.Id).ToArray();
        var totals = canReadStock && skuIds.Length != 0
            ? await Filter(Balances(), filter).Where(b => b.WarehouseId.HasValue && skuIds.Contains(b.SkuId))
                .GroupBy(b => b.SkuId).Select(g => new { Id = g.Key, Quantity = g.Sum(b => b.Quantity) })
                .ToDictionaryAsync(row => row.Id, row => row.Quantity, ct)
            : new Dictionary<int, decimal>();
        var results = rows.Select(row => new StockLookupResult(row.Kind, row.Id, row.Code, row.Name, row.Summary,
            Quantity: row.Kind == "Item" && canReadStock ? totals.GetValueOrDefault(row.Id) : null)).ToArray();
        if (materialsOnly)
        {
            var ids = rows.Where(x => x.Kind == "Product").Select(x => x.Id).ToArray();
            var media = ItemLookupService.OrderedProductPhotos(db);
            var details = await products.Where(product => ids.Contains(product.Id)).Select(product => new
            {
                product.Id, Brand = product.ProductBrand == null ? null : product.ProductBrand.BrandName, product.ModelNumber,
                Count = db.LiveProductSkus.Count(sku => sku.ProductId == product.Id),
                Photo = media.Where(photo => photo.ProductId == product.Id).Select(photo => (long?)photo.Id).FirstOrDefault(),
                Match = skuMatches.Where(sku => term != "" && sku.ProductId == product.Id)
                    .OrderByDescending(sku => sku.SkuCode == term).ThenBy(sku => sku.Id)
                    .Select(sku => new { sku.Id, sku.SkuCode, sku.SkuName }).FirstOrDefault()
            }).ToDictionaryAsync(x => x.Id, ct);
            return new(results.Select(row => details.TryGetValue(row.Id, out var detail) && row.Kind == "Product"
                ? row with { ProductPhotoId = detail.Photo, SkuCount = detail.Count, MatchedSkuId = detail.Match?.Id,
                    Summary = string.Join(" · ", new[] { detail.Brand, detail.ModelNumber, detail.Match?.SkuCode, detail.Match?.SkuName }
                        .Where(value => !string.IsNullOrWhiteSpace(value))) }
                : row).ToArray(), count, filter.Page, filter.PageSize);
        }
        return new(await AddMaterialMediaAsync(results, ct), count, filter.Page, filter.PageSize);
    }

    private async Task<IReadOnlyList<StockLookupResult>> AddMaterialMediaAsync(StockLookupResult[] rows, CancellationToken ct)
    {
        var ids = rows.Where(row => row.Kind == "Item").Select(row => row.Id).ToArray();
        if (ids.Length == 0) return rows;

        var photos = ItemLookupService.OrderedPhotos(db);
        var productPhotos = ItemLookupService.OrderedProductPhotos(db);
        var skus = await db.LiveProductSkus.AsNoTracking().Where(sku => ids.Contains(sku.Id))
            .Select(sku => new
            {
                sku.Id, sku.BaseUnitId,
                Photo = photos.Where(photo => photo.ProductSkuId == sku.Id).Select(photo => (long?)photo.Id).FirstOrDefault(),
                ProductPhoto = productPhotos.Where(photo => photo.ProductId == sku.ProductId).Select(photo => (long?)photo.Id).FirstOrDefault()
            }).ToDictionaryAsync(sku => sku.Id, ct);
        var units = await lookup.UnitsAsync(skus.Values.Select(sku => sku.BaseUnitId), ct);
        return rows.Select(row => row.Kind == "Item" && skus.TryGetValue(row.Id, out var sku)
            ? row with { MainPhotoId = sku.Photo, ProductPhotoId = sku.ProductPhoto, Unit = units.GetValueOrDefault(sku.BaseUnitId)?.DisplaySymbol }
            : row).ToArray();
    }

    public async Task<StockOptions> OptionsAsync(CancellationToken ct = default, bool activeWarehousesOnly = false)
    {
        await access.RequireAsync(ct);
        return new(await db.Warehouses.AsNoTracking().Where(x => !activeWarehousesOnly || x.IsActive).OrderBy(x => x.WarehouseCode)
            .Select(x => new StockOption(x.Id, x.WarehouseCode, x.WarehouseName, null)).ToListAsync(ct),
            await db.WarehouseLocations.AsNoTracking().Where(x => x.LocationType == "Zone").OrderBy(x => x.LocationCode)
            .Select(x => new StockOption(x.Id, x.LocationCode, x.LocationName, x.WarehouseId)).ToListAsync(ct));
    }
    public async Task<StockHeader?> HeaderAsync(string kind, int id, CancellationToken ct = default)
    {
        await access.RequireAsync(ct);
        string code, name; string? spec = null, status = null; int? locationId = null;
        int? baseUnitId = null;
        DateTime? moved = null; var warnings = new List<string>();
        if (kind == "Item")
        {
            var sku = await db.LiveProductSkus.AsNoTracking().Include(x => x.Product).SingleOrDefaultAsync(x => x.Id == id, ct);
            if (sku == null) return null;
            baseUnitId = sku.BaseUnitId; code = sku.SkuCode; name = sku.Product.ProductName; spec = sku.SkuName ?? sku.Product.SpecificationSummary;
            if (!sku.IsActive || !sku.Product.IsActive) warnings.Add("InactiveItem");
        }
        else if (kind == "Bin")
        {
            var bin = await db.WarehouseBins.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
            if (bin == null) return null;
            code = bin.BinCode; name = bin.BinName ?? bin.BinCode; status = bin.Status; locationId = bin.CurrentWarehouseLocationId;
            moved = await db.WarehouseBinMovements.AsNoTracking().Where(x => x.BinId == id).MaxAsync(x => (DateTime?)x.MovedAt, ct);
            if (!locationId.HasValue) warnings.Add("Unassigned");
        }
        else if (kind == "Layer")
        {
            var loc = await db.WarehouseLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.LocationType == "Level", ct);
            if (loc == null) return null;
            code = loc.LocationCode; name = loc.LocationName; locationId = id;
        }
        else return null;
        string? locationCode = null, warehouse = null, zone = null, rack = null, level = null;
        if (locationId.HasValue)
        {
            var loc = await db.WarehouseLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == locationId, ct);
            var seen = new HashSet<int>(); var valid = loc != null && loc.LocationType == "Level" && loc.IsActive;
            var wh = loc == null ? null : await db.Warehouses.AsNoTracking().SingleOrDefaultAsync(x => x.Id == loc.WarehouseId, ct);
            warehouse = wh == null ? null : wh.WarehouseCode + " / " + wh.WarehouseName;
            valid &= wh != null && wh.IsActive;
            locationCode = loc?.LocationCode;
            var whId = loc?.WarehouseId;
            for (var depth = 0; loc != null && depth < 4; depth++)
            {
                valid &= loc.IsActive;
                if (!seen.Add(loc.Id) || loc.WarehouseId != whId) { valid = false; break; }
                if (loc.LocationType == "Level") level = loc.SegmentCode + " / " + loc.LocationName;
                else if (loc.LocationType == "Rack") rack = loc.SegmentCode + " / " + loc.LocationName;
                else if (loc.LocationType == "Zone") zone = loc.SegmentCode + " / " + loc.LocationName;
                else valid = false;
                loc = loc.ParentLocationId.HasValue ? await db.WarehouseLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == loc.ParentLocationId, ct) : null;
            }
            if (!valid || loc != null || zone == null || rack == null || level == null) warnings.Add("InvalidLocation");
        }
        var balance = kind == "Item" ? Balances().Where(x => x.SkuId == id) : kind == "Bin" ? Balances().Where(x => x.BinId == id) : Balances().Where(x => x.LocationId == id);
        // SQL-side warning flags, no unbounded loading of lots/balances for a header.
        if (await balance.AnyAsync(x => !x.ValidLocation, ct)) warnings.Add("InvalidLocation");
        if (await balance.AnyAsync(x => !x.ValidBin, ct)) warnings.Add("MissingBin");
        if (await balance.AnyAsync(x => x.BinId.HasValue && x.CurrentLocationId != x.LocationId, ct)) warnings.Add("BinLocationMismatch");
        if (await balance.AnyAsync(x => x.BinStatus == "InTransit" && x.Quantity != 0, ct)) warnings.Add("InTransitStock");
        if (await balance.AnyAsync(x => x.BinStatus == "Retired", ct)) warnings.Add("RetiredStock");
        if (await balance.AnyAsync(x => x.Quantity < 0, ct)) warnings.Add("NegativeStock");
        if (await balance.AnyAsync(x => x.MissingLot, ct)) warnings.Add("InvalidLot");
        var transactions = db.InventoryTransactions.AsNoTracking();
        transactions = kind == "Item" ? transactions.Where(x => x.ProductSkuId == id) : kind == "Bin" ? transactions.Where(x => x.BinId == id) : transactions.Where(x => x.WarehouseLocationId == id);
        var transactionAt = await transactions.MaxAsync(x => (DateTime?)x.OccurredAt, ct);
        var balanceAt = await balance.MaxAsync(x => x.LastStockAt, ct);
        var last = transactionAt.HasValue && (!balanceAt.HasValue || transactionAt >= balanceAt) ? transactionAt : balanceAt;
        var totals = kind == "Item" ? await balance.GroupBy(x => new { x.Status, x.UnitId, x.Unit })
            .Select(g => new { g.Key.Status, g.Key.UnitId, g.Key.Unit, Quantity = g.Sum(x => x.Quantity) }).ToListAsync(ct) : null;
        var units = await lookup.UnitsAsync(baseUnitId.HasValue ? new[] { baseUnitId.Value } : Array.Empty<int>(), ct);
        return new StockHeader(kind, id, code, name, spec, status, locationId, locationCode, warehouse, zone, rack, level, last, moved, warnings.Distinct().ToArray())
        {
            HasStock = await balance.AnyAsync(x => x.Quantity != 0, ct),
            BaseUnit = baseUnitId.HasValue && units.TryGetValue(baseUnitId.Value, out var u) ? u.DisplaySymbol : null,
            Totals = totals?.Select(x => new StockTotal(x.Status, units.TryGetValue(x.UnitId, out var display) ? display.DisplaySymbol : x.Unit, x.Quantity, x.UnitId)).ToArray() ?? Array.Empty<StockTotal>()
        };
    }
    public async Task<StockPage<StockLine>> LinesAsync(string kind, int id, StockLookupFilter input, bool looseOnly = false, CancellationToken ct = default)
    {
        await access.RequireAsync(ct); var f = Normalize(input); var q = Filter(Balances(), f);
        q = kind == "Item" ? q.Where(x => x.SkuId == id) : kind == "Bin" ? q.Where(x => x.BinId == id) : q.Where(x => x.LocationId == id);
        if (looseOnly) q = q.Where(x => x.BinId == null);
        var groups = q.GroupBy(x => new { x.SkuId, x.SkuCode, x.Name, x.Specification, x.UnitId, x.Unit, x.LocationId, x.LocationCode, x.WarehouseName, x.BinId, x.BinCode, x.Status,
            LotId = kind == "Item" ? (int?)x.InventoryLotId : null, LotCode = kind == "Item" ? x.LotCode : null })
            .Select(g => new { g.Key, Quantity = g.Sum(x => x.Quantity), LastStockAt = g.Max(x => x.LastStockAt),
                InvalidLocation = g.Max(x => !x.ValidLocation ? 1 : 0) == 1, MissingBin = g.Max(x => !x.ValidBin ? 1 : 0) == 1,
                Mismatch = g.Max(x => x.BinId.HasValue && x.CurrentLocationId != x.LocationId ? 1 : 0) == 1,
                Transit = g.Max(x => x.BinStatus == "InTransit" && x.Quantity != 0 ? 1 : 0) == 1, Retired = g.Max(x => x.BinStatus == "Retired" ? 1 : 0) == 1,
                Negative = g.Max(x => x.Quantity < 0 ? 1 : 0) == 1, Lot = g.Max(x => x.MissingLot ? 1 : 0) == 1 });
        if (!f.IncludeZero) groups = groups.Where(x => x.Quantity != 0 || x.Negative || x.Mismatch || x.Retired || x.Transit || x.InvalidLocation || x.MissingBin || x.Lot);
        var count = await groups.CountAsync(ct);
        var ordered = f.Sort == "Name" ? groups.OrderBy(x => x.Key.Name) : f.Sort == "Quantity" ? groups.OrderByDescending(x => x.Quantity) : f.Sort == "Updated" ? groups.OrderByDescending(x => x.LastStockAt) : groups.OrderBy(x => x.Key.SkuCode);
        var rows = await ordered.ThenBy(x => x.Key.SkuId).ThenBy(x => x.Key.LocationId).ThenBy(x => x.Key.BinId).ThenBy(x => x.Key.Status).ThenBy(x => x.Key.LotId)
            .Skip((f.Page - 1) * f.PageSize).Take(f.PageSize).ToListAsync(ct);
        var units = await lookup.UnitsAsync(rows.Select(x => x.Key.UnitId), ct);
        var skuIds = rows.Select(x => x.Key.SkuId).Distinct().ToArray();
        var locationIds = rows.Select(x => x.Key.LocationId).Distinct().ToArray();
        var times = await db.InventoryTransactions.AsNoTracking().Where(x => skuIds.Contains(x.ProductSkuId) && locationIds.Contains(x.WarehouseLocationId))
            .GroupBy(x => new { x.ProductSkuId, x.WarehouseLocationId, x.BinId, x.InventoryStatus,
                LotId = kind == "Item" ? (int?)x.InventoryLotId : null })
            .Select(g => new { g.Key, Last = g.Max(x => (DateTime?)x.OccurredAt) }).ToListAsync(ct);
        return new(rows.Select(x => new StockLine(x.Key.SkuId, x.Key.SkuCode, x.Key.Name, x.Key.Specification, units.TryGetValue(x.Key.UnitId, out var unit) ? unit.DisplaySymbol : x.Key.Unit, x.Key.UnitId, x.Key.LocationId,
            x.Key.LocationCode, x.Key.BinId, x.Key.BinCode, x.Key.Status, x.Quantity,
            Latest(x.LastStockAt, times.FirstOrDefault(t => t.Key.ProductSkuId == x.Key.SkuId && t.Key.WarehouseLocationId == x.Key.LocationId && t.Key.BinId == x.Key.BinId && t.Key.InventoryStatus == x.Key.Status && t.Key.LotId == x.Key.LotId)?.Last),
            new[] { x.InvalidLocation ? "InvalidLocation" : null, x.MissingBin ? "MissingBin" : null, x.Mismatch ? "BinLocationMismatch" : null,
                x.Transit ? "InTransitStock" : null, x.Retired ? "RetiredStock" : null, x.Negative ? "NegativeStock" : null, x.Lot ? "InvalidLot" : null }
                .Where(v => v != null).Select(v => v!).ToArray()) { WarehouseName = x.Key.WarehouseName, LotCode = x.Key.LotCode }).ToArray(), count, f.Page, f.PageSize);
    }
    public Task<StockPage<StockCard>> SearchAsync(string kind, StockLookupFilter input, int? layerId = null, CancellationToken ct = default)
        => SearchCoreAsync(kind, input, layerId, null, ct);
    // Desktop selection uses an official ID; the existing bulk summary is shared unchanged.
    public Task<StockPage<StockCard>> SearchSelectedAsync(string kind, int selectedId, StockLookupFilter input, CancellationToken ct = default)
        => SearchCoreAsync(kind, input with { Q = null }, null, selectedId, ct);
    private async Task<StockPage<StockCard>> SearchCoreAsync(string kind, StockLookupFilter input, int? layerId, int? selectedId, CancellationToken ct)
    {
        await access.RequireAsync(ct); var f = Normalize(input);
        if (kind == "Bin") f = f with { Q = await BinTermAsync(f.Q ?? "", ct) };
        var term = f.Q ?? "";
        if (kind == "Bin" && !layerId.HasValue && !selectedId.HasValue && Regex.IsMatch(term, @"^BIN-[0-9]+$"))
            selectedId = await db.WarehouseBins.Where(x => x.BinCode == term).Select(x => (int?)x.Id).SingleOrDefaultAsync(ct);
        var layerBinDetail = kind == "Bin" && layerId.HasValue;
        var exactBin = kind == "Bin" && selectedId.HasValue;
        // Explicit master lookup must not require a posted Balance. Filters still
        // scope formal summaries; Level/Bin master location filters remain below.
        var explicitSearch = term.Length > 0 || selectedId.HasValue;
        var balance = Filter(Balances(), f);
        // Retired containers remain hidden in generic searches, but visible from their Layer.
        if (!layerBinDetail && !exactBin) balance = balance.Where(x => x.BinStatus != "Retired" || x.BinId == null);
        var visible = f.IncludeZero ? balance : balance.Where(x => x.Quantity != 0);
        int count; List<StockCard> cards;
        if (kind == "Item")
        {
            var q = ItemQuery(term);
            if (selectedId.HasValue) q = q.Where(x => x.Id == selectedId.Value);
            if (!explicitSearch && (!f.IncludeZero || f.WarehouseId.HasValue || f.ZoneId.HasValue || f.Storage != null))
                q = q.Where(x => visible.Any(b => b.SkuId == x.Id));
            count = await q.CountAsync(ct);
            var ordered = f.Sort == "Name" ? q.OrderBy(x => x.Product.ProductName) : q.OrderBy(x => x.SkuCode);
            // Quantity sorting never compares incompatible status/unit totals on item cards.
            var rows = await ordered.ThenBy(x => x.Id).Skip((f.Page - 1) * f.PageSize).Take(f.PageSize)
                .Select(x => new { x.Id, x.SkuCode, x.Product.ProductName, Specification = x.SkuName ?? x.Product.SpecificationSummary }).ToListAsync(ct);
            cards = rows.Select(x => new StockCard("Item", x.Id, x.SkuCode, x.ProductName, x.Specification, null, 0, 1, Array.Empty<StockTotal>(), Array.Empty<string>())).ToList();
        }
        else if (kind == "Layer")
        {
            var q = LayerQuery(term);
            if (selectedId.HasValue) q = q.Where(x => x.Id == selectedId.Value);
            if (f.WarehouseId.HasValue) q = q.Where(x => x.WarehouseId == f.WarehouseId);
            if (f.ZoneId.HasValue) q = q.Where(x => db.WarehouseLocations.Any(r => r.Id == x.ParentLocationId && r.ParentLocationId == f.ZoneId));
            if (!explicitSearch && (!f.IncludeZero || f.Storage != null)) q = q.Where(x => visible.Any(b => b.LocationId == x.Id));
            count = await q.CountAsync(ct);
            var ordered = f.Sort == "Name" ? q.OrderBy(x => x.LocationName) : q.OrderBy(x => x.LocationCode);
            var rows = await ordered.ThenBy(x => x.Id).Skip((f.Page - 1) * f.PageSize).Take(f.PageSize).ToListAsync(ct);
            cards = rows.Select(x => new StockCard("Layer", x.Id, x.LocationCode, x.LocationName, null, null, 1, 0, Array.Empty<StockTotal>(), Array.Empty<string>())).ToList();
        }
        else if (kind == "Bin")
        {
            var q = BinQuery(term);
            if (selectedId.HasValue) q = q.Where(x => x.Id == selectedId.Value);
            if (!layerBinDetail && !exactBin) q = q.Where(x => x.Status != "Retired");
            if (layerId.HasValue) q = q.Where(x => x.CurrentWarehouseLocationId == layerId || db.InventoryBalances.Any(b => b.BinId == x.Id && b.WarehouseLocationId == layerId));
            if (f.WarehouseId.HasValue) q = q.Where(x => db.WarehouseLocations.Any(l => l.Id == x.CurrentWarehouseLocationId && l.WarehouseId == f.WarehouseId));
            if (f.ZoneId.HasValue) q = q.Where(x => db.WarehouseLocations.Any(l => l.Id == x.CurrentWarehouseLocationId && db.WarehouseLocations.Any(r => r.Id == l.ParentLocationId && r.ParentLocationId == f.ZoneId)));
            if (f.Storage == "Loose") q = q.Where(x => false);
            // Layer detail and explicit master lookup include empty bins.
            if (!explicitSearch && !f.IncludeZero && !layerId.HasValue) q = q.Where(x => visible.Any(b => b.BinId == x.Id));
            count = await q.CountAsync(ct);
            var ordered = f.Sort == "Name" ? q.OrderBy(x => x.BinName) : q.OrderBy(x => x.BinCode);
            var rows = await ordered.ThenBy(x => x.Id).Skip((f.Page - 1) * f.PageSize).Take(f.PageSize).ToListAsync(ct);
            cards = rows.Select(x => new StockCard("Bin", x.Id, x.BinCode, x.BinName ?? x.BinCode, null, x.Status, 0, 0, Array.Empty<StockTotal>(), Array.Empty<string>())).ToList();
        }
        else throw new ArgumentException("Unknown lookup kind.", nameof(kind));
        var ids = cards.Select(x => x.Id).ToArray();
        var summary = kind == "Item" ? balance.Where(x => ids.Contains(x.SkuId)) : kind == "Bin" ? balance.Where(x => x.BinId.HasValue && ids.Contains(x.BinId.Value)) : balance.Where(x => ids.Contains(x.LocationId));
        var totals = await summary.GroupBy(x => new { Id = kind == "Item" ? x.SkuId : kind == "Bin" ? x.BinId!.Value : x.LocationId, x.SkuId, x.Status, x.UnitId, x.Unit })
            .Select(g => new { g.Key.Id, g.Key.Status, g.Key.UnitId, g.Key.Unit, Quantity = g.Sum(x => x.Quantity),
                Invalid = g.Max(x => !x.ValidLocation ? 1 : 0) == 1, Mismatch = g.Max(x => x.BinId.HasValue && x.CurrentLocationId != x.LocationId ? 1 : 0) == 1,
                Negative = g.Max(x => x.Quantity < 0 ? 1 : 0) == 1, Transit = g.Max(x => x.BinStatus == "InTransit" && x.Quantity != 0 ? 1 : 0) == 1,
                Lot = g.Max(x => x.MissingLot ? 1 : 0) == 1, Bin = g.Max(x => !x.ValidBin ? 1 : 0) == 1 }).ToListAsync(ct);
        var counted = f.IncludeZero ? summary : summary.Where(x => x.Quantity != 0);
        var counts = await counted.Select(x => new { Id = kind == "Item" ? x.SkuId : kind == "Bin" ? x.BinId!.Value : x.LocationId, x.SkuId, x.LocationId, x.BinId })
            .Distinct().GroupBy(x => x.Id).Select(g => new { Id = g.Key, Positions = g.Count(), Items = g.Select(x => x.SkuId).Distinct().Count() }).ToListAsync(ct);
        // Use raw Balance existence so a retired zero-balance anomaly is not lost to summary filters.
        var retiredBalanceIds = layerBinDetail || exactBin
            ? await db.InventoryBalances.AsNoTracking().Where(x => x.BinId.HasValue && ids.Contains(x.BinId.Value))
                .Select(x => x.BinId!.Value).Distinct().ToListAsync(ct)
            : new List<int>();
        var displayUnits = await lookup.UnitsAsync(totals.Select(x => x.UnitId), ct);
        cards = cards.Select(c =>
        {
            var t = totals.Where(x => x.Id == c.Id).ToList(); var n = counts.FirstOrDefault(x => x.Id == c.Id);
            return c with { Totals = kind != "Item" ? Array.Empty<StockTotal>() : t.Where(x => f.IncludeZero || x.Quantity != 0 || x.Negative).Select(x => new StockTotal(x.Status, displayUnits.TryGetValue(x.UnitId, out var u) ? u.DisplaySymbol : x.Unit, x.Quantity, x.UnitId)).ToArray(),
                HasStock = t.Any(x => x.Quantity != 0),
                PositionCount = n?.Positions ?? 0, ItemCount = n?.Items ?? 0,
                Warnings = new[] { c.Status == "Retired" && retiredBalanceIds.Contains(c.Id) ? "RetiredStock" : null, t.Any(x => x.Invalid) ? "InvalidLocation" : null, t.Any(x => x.Mismatch) ? "BinLocationMismatch" : null,
                    t.Any(x => x.Negative) ? "NegativeStock" : null, t.Any(x => x.Transit) ? "InTransitStock" : null,
                    t.Any(x => x.Lot) ? "InvalidLot" : null, t.Any(x => x.Bin) ? "MissingBin" : null }.Where(x => x != null).Select(x => x!).ToArray() };
        }).ToList();
        return new(cards, count, f.Page, f.PageSize) { Query = f.Q };
    }
    public async Task<StockPage<StockTransactionSummary>> TransactionsAsync(string kind, int id, StockLookupFilter input, CancellationToken ct = default)
    {
        await access.RequireAsync(ct); var f = Normalize(input);
        var q = db.InventoryTransactions.AsNoTracking();
        q = kind == "Item" ? q.Where(x => x.ProductSkuId == id) : kind == "Bin" ? q.Where(x => x.BinId == id) : q.Where(x => x.WarehouseLocationId == id);
        if (f.WarehouseId.HasValue) q = q.Where(x => db.WarehouseLocations.Any(l => l.Id == x.WarehouseLocationId && l.WarehouseId == f.WarehouseId));
        if (f.ZoneId.HasValue) q = q.Where(x => db.WarehouseLocations.Any(l => l.Id == x.WarehouseLocationId && db.WarehouseLocations.Any(r => r.Id == l.ParentLocationId && r.ParentLocationId == f.ZoneId)));
        if (f.Storage == "Loose") q = q.Where(x => x.BinId == null);
        if (f.Storage == "Bin") q = q.Where(x => x.BinId != null);
        var count = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id).Skip((f.Page - 1) * f.PageSize).Take(f.PageSize)
            .Select(x => new StockTransactionSummary(x.Id, x.ProductSkuId, x.TransactionType, x.InventoryStatus, x.Quantity,
                db.Units.Where(u => u.Id == db.ProductSkus.Where(s => s.Id == x.ProductSkuId).Select(s => s.BaseUnitId).First()).Select(u => u.UnitName).First(),
                db.ProductSkus.Where(s => s.Id == x.ProductSkuId).Select(s => s.BaseUnitId).First(),
                x.OccurredAt, x.WarehouseLocationId, db.WarehouseLocations.Where(l => l.Id == x.WarehouseLocationId).Select(l => l.LocationCode).FirstOrDefault(),
                x.BinId, db.WarehouseBins.Where(b => b.Id == x.BinId).Select(b => b.BinCode).FirstOrDefault(),
                db.InventoryLots.Where(l => l.Id == x.InventoryLotId).Select(l => l.LotCode).FirstOrDefault(),
                db.CaptureDraftFormalReceiveLinks.Where(l => l.InventoryTransactionId == x.Id).Select(l => l.SourceType).FirstOrDefault() ??
                    db.InventoryLots.Where(l => l.Id == x.InventoryLotId).Select(l => l.SourceType).FirstOrDefault(),
                db.InventoryLots.Where(l => l.Id == x.InventoryLotId).Select(l => l.SourceReference).FirstOrDefault(),
                db.OpeningBalanceBatches.Where(b => b.Id == x.OpeningBalanceBatchId).Select(b => b.BatchCode).FirstOrDefault(),
                x.OpeningBalanceItemId, db.CaptureDraftFormalReceiveLinks.Any(l => l.InventoryTransactionId == x.Id))).ToListAsync(ct);
        // Deliberately excludes costs, remarks, actors, photo/file keys, AI/provider/model data.
        var units = await lookup.UnitsAsync(rows.Select(x => x.UnitId), ct);
        return new(rows.Select(x => x with { Unit = units.TryGetValue(x.UnitId, out var u) ? u.DisplaySymbol : x.Unit }).ToArray(), count, f.Page, f.PageSize);
    }
    public async Task<StockPage<StockMovementSummary>> MovementsAsync(int binId, StockLookupFilter input, CancellationToken ct = default)
    {
        await access.RequireAsync(ct); var f = Normalize(input); var q = db.WarehouseBinMovements.AsNoTracking().Where(x => x.BinId == binId);
        var count = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(x => x.MovedAt).ThenByDescending(x => x.Id).Skip((f.Page - 1) * f.PageSize).Take(f.PageSize)
            .Select(x => new StockMovementSummary(x.Id, x.MovedAt,
                db.WarehouseLocations.Where(l => l.Id == x.FromWarehouseLocationId).Select(l => l.LocationCode).FirstOrDefault(),
                db.WarehouseLocations.Where(l => l.Id == x.ToWarehouseLocationId).Select(l => l.LocationCode).FirstOrDefault(), x.Reason)).ToListAsync(ct);
        return new(rows, count, f.Page, f.PageSize);
    }
}
