using GTec.Domain.Inventory;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Inventory.Controllers;

public sealed partial class SingleReceiveController
{
    private const int PickerPageSize = 30;
    // Existing Dayuan ground location is stored as a Level. Only its receive display label changes.
    private const string DayuanGroundCode = "WH-DY-D-R01-L01";
    private const string DayuanGroundName = "D 區地面";

    private sealed class ReceiveBinRow
    {
        public int Id { get; init; }
        public string Code { get; init; } = "";
        public string? Name { get; init; }
        public int? LocationId { get; init; }
        public string? LocationCode { get; init; }
        public string? LocationName { get; init; }
        public int? WarehouseId { get; init; }
        public string? WarehouseName { get; init; }
        public string Status { get; init; } = "";
        public bool IsActive { get; init; }
        public bool LocationUsable { get; init; }
        public bool WarehouseUsable { get; init; }
        public bool Selectable => IsActive && Status == InventoryCodes.BinStatuses.Active && LocationUsable && WarehouseUsable;
        public string DisplayLocation => LocationCode == DayuanGroundCode ? DayuanGroundName : LocationName ?? LocationCode ?? "未定位";
        public string DisplayStatus => Status == InventoryCodes.BinStatuses.Retired ? "已退役" :
            !LocationId.HasValue ? "未定位 · 請先至箱子管理指定位置" :
            !IsActive ? "停用" : !Selectable ? "目前位置不可入庫" : "已定位";
    }

    private IQueryable<ReceiveBinRow> BinRows() =>
        from bin in db.WarehouseBins.AsNoTracking()
        join location in db.WarehouseLocations.AsNoTracking() on bin.CurrentWarehouseLocationId equals location.Id into locations
        from location in locations.DefaultIfEmpty()
        join warehouse in db.Warehouses.AsNoTracking() on location.WarehouseId equals warehouse.Id into warehouses
        from warehouse in warehouses.DefaultIfEmpty()
        select new ReceiveBinRow
        {
            Id = bin.Id, Code = bin.BinCode, Name = bin.BinName, LocationId = bin.CurrentWarehouseLocationId,
            LocationCode = location.LocationCode, LocationName = location.LocationName, WarehouseId = (int?)warehouse.Id,
            WarehouseName = warehouse.WarehouseName, Status = bin.Status, IsActive = bin.IsActive,
            LocationUsable = location != null && location.IsActive && location.LocationType == "Level",
            WarehouseUsable = warehouse != null && warehouse.IsActive
        };

    [HttpGet]
    public Task<IActionResult> BinPlacement(int id, CancellationToken ct) => RunAsync(async () =>
    {
        var row = await BinRows().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row is null || !row.Selectable)
            return BadRequest(new { field = "BinId", message = row?.DisplayStatus ?? "找不到箱子，請重新選取。" });
        return Json(new { row.Code, row.WarehouseId, row.WarehouseName, row.LocationId,
            locationName = row.DisplayLocation });
    });

    private sealed record PickerRow(int Cursor, string Id, string Text, string? Code = null, string? Meta = null,
        bool Selectable = true, string? Brand = null, string? Unit = null, string? Specification = null, string? Status = null);

    [HttpGet("{kind}")]
    public Task<IActionResult> Picker(string kind, string? keyword, int after, int? warehouseId,
        int? baseUnitId, CancellationToken ct) => RunAsync(async () =>
    {
        var term = keyword?.Trim() ?? "";
        if (term.Length > 200 || after < 0) return BadRequest();
        if (kind == "bin")
        {
            var bins = await BinRows().Where(x => x.Id > after && (term == "" || x.Code.Contains(term) ||
                (x.Name != null && x.Name.Contains(term)) || (x.LocationCode != null && x.LocationCode.Contains(term)) ||
                (x.LocationName != null && x.LocationName.Contains(term)) ||
                (x.WarehouseName != null && x.WarehouseName.Contains(term)) ||
                (x.LocationCode == DayuanGroundCode && DayuanGroundName.Contains(term))))
                .OrderBy(x => x.Id).Take(PickerPageSize + 1).ToListAsync(ct);
            return Json(new
            {
                items = bins.Take(PickerPageSize).Select(x => new PickerRow(x.Id, x.Id.ToString(), x.Code, null,
                    string.Join(" / ", new[] { x.Name, x.WarehouseName, x.DisplayLocation }.Where(v => !string.IsNullOrWhiteSpace(v))),
                    x.Selectable, Status: x.DisplayStatus)),
                next = bins.Count > PickerPageSize ? bins[PickerPageSize - 1].Id : (int?)null
            });
        }

        var query = kind switch
        {
            "sku" => db.LiveProductSkus.AsNoTracking().Where(x => x.Product.IsActive &&
                x.Product.InternalProfile != null && x.Product.InternalProfile.IsStockItem && x.BaseUnit.IsActive &&
                (term == "" || x.SkuCode.Contains(term) || (x.SkuName != null && x.SkuName.Contains(term)) ||
                    x.Product.ProductName.Contains(term) || x.Product.ProductCode.Contains(term) ||
                    x.Product.Aliases.Any(a => a.IsActive && a.AliasName.Contains(term)) ||
                    (x.Product.ProductBrand != null && x.Product.ProductBrand.BrandName.Contains(term)) ||
                    (x.Product.SpecificationSummary != null && x.Product.SpecificationSummary.Contains(term)) ||
                    (x.ManufacturerPartNumber != null && x.ManufacturerPartNumber.Contains(term)) ||
                    (x.Product.ManufacturerPartNumber != null && x.Product.ManufacturerPartNumber.Contains(term)) ||
                    db.ProductAttributeValues.Any(a => a.ProductId == x.ProductId && a.ProductAttribute.IsActive &&
                        (a.ProductSkuId == x.Id || a.ProductSkuId == null) && a.ValueText != null && a.ValueText.Contains(term))))
                .Where(x => x.Id > after).OrderBy(x => x.Id)
                .Select(x => new PickerRow(x.Id, x.Id.ToString(), x.SkuName ?? x.Product.ProductName, x.SkuCode,
                    x.Product.ProductName + " / " + x.Product.ProductCode, x.IsActive,
                    x.Product.ProductBrand == null ? null : x.Product.ProductBrand.BrandName, x.BaseUnit.UnitName,
                    x.Product.SpecificationSummary, x.IsActive ? "啟用" : "停用")),
            "product" => service.ReceivableProducts.Where(x => term == "" || x.ProductName.Contains(term) ||
                x.ProductCode.Contains(term) || x.Aliases.Any(a => a.IsActive && a.AliasName.Contains(term)))
                .Where(x => x.Id > after).OrderBy(x => x.Id)
                .Select(x => new PickerRow(x.Id, x.Id.ToString(), x.ProductName, x.ProductCode, x.BaseUnit.UnitName, true, null, null, null, null)),
            "warehouse" => db.Warehouses.AsNoTracking().Where(x => x.IsActive &&
                (term == "" || x.WarehouseName.Contains(term) || x.WarehouseCode.Contains(term)))
                .Where(x => x.Id > after).OrderBy(x => x.Id)
                .Select(x => new PickerRow(x.Id, x.Id.ToString(), x.WarehouseName, x.WarehouseCode, null, true, null, null, null, null)),
            "location" => (from l in db.WarehouseLocations.AsNoTracking()
                join w in db.Warehouses.AsNoTracking() on l.WarehouseId equals w.Id
                where l.Id > after && w.Id == warehouseId && w.IsActive && l.IsActive && l.LocationType == "Level" &&
                    (term == "" || l.LocationName.Contains(term) || l.LocationCode.Contains(term) || w.WarehouseName.Contains(term) ||
                        (l.LocationCode == DayuanGroundCode && DayuanGroundName.Contains(term)))
                orderby l.Id
                select new PickerRow(l.Id, l.Id.ToString(), l.LocationCode == DayuanGroundCode ? DayuanGroundName : l.LocationName, l.LocationCode, w.WarehouseName, true, null, null, null, null)),
            "unit" or "receive-unit" => db.Units.AsNoTracking().Where(x => x.IsActive &&
                (kind == "unit" || x.Id == baseUnitId) &&
                (term == "" || x.UnitName.Contains(term) || x.UnitCode.Contains(term) ||
                    (x.DisplaySymbol != null && x.DisplaySymbol.Contains(term))))
                .Where(x => x.Id > after).OrderBy(x => x.Id)
                .Select(x => new PickerRow(x.Id, x.Id.ToString(), x.UnitName, x.UnitCode, x.DisplaySymbol, true, null, null, null, null)),
            "source" => db.CommonCodes.AsNoTracking().Where(x => x.CodeType == InventoryCodes.ReceiptSourceCodeType &&
                x.IsActive && InventoryCodes.BatchTypes.Contains(x.Code) &&
                (term == "" || x.Name.Contains(term) || x.Code.Contains(term)))
                .Where(x => x.Id > after).OrderBy(x => x.Id)
                .Select(x => new PickerRow(x.Id, x.Code, x.Name, x.Code, null, true, null, null, null, null)),
            "category" => db.ProductCategories.AsNoTracking().Where(x => x.IsActive &&
                (term == "" || x.CategoryName.Contains(term) || x.CategoryCode.Contains(term)))
                .Where(x => x.Id > after).OrderBy(x => x.Id)
                .Select(x => new PickerRow(x.Id, x.Id.ToString(), x.CategoryName, x.CategoryCode, null, true, null, null, null, null)),
            "brand" => db.ProductBrands.AsNoTracking().Where(x => x.IsActive && (term == "" || x.BrandName.Contains(term)))
                .Where(x => x.Id > after).OrderBy(x => x.Id)
                .Select(x => new PickerRow(x.Id, x.Id.ToString(), x.BrandName, null, null, true, null, null, null, null)),
            "attribute" => db.ProductAttributes.AsNoTracking().Where(x => x.IsActive && (term == "" || x.AttributeName.Contains(term)))
                .Where(x => x.Id > after).OrderBy(x => x.Id)
                .Select(x => new PickerRow(x.Id, x.Id.ToString(), x.AttributeName, null, null, true, null, null, null, null)),
            _ => null
        };
        if (query == null) return NotFound();

        var rows = await query.Take(PickerPageSize + 1).ToListAsync(ct);
        var next = rows.Count > PickerPageSize ? rows[PickerPageSize - 1].Cursor : (int?)null;
        if (next.HasValue) rows.RemoveAt(PickerPageSize);
        if (kind == "sku" && rows.Count != 0) await AddPickerSpecificationsAsync(rows, ct);
        return Json(new { items = rows, next });
    });

    private async Task AddPickerSpecificationsAsync(List<PickerRow> rows, CancellationToken ct)
    {
        var ids = rows.Select(row => row.Cursor).ToArray();
        var attributes = await (from sku in db.LiveProductSkus.AsNoTracking()
            join value in db.ProductAttributeValues.AsNoTracking() on sku.ProductId equals value.ProductId
            where ids.Contains(sku.Id) && (value.ProductSkuId == null || value.ProductSkuId == sku.Id) && value.ProductAttribute.IsActive
            orderby value.ProductAttribute.SortOrder, value.ProductAttributeId
            select new { sku.Id, value.ProductAttributeId, value.ProductSkuId, value.ProductAttribute.AttributeName,
                value.ValueText, value.ValueNumber, value.ValueBoolean, value.ValueDate }).ToListAsync(ct);
        var bySku = attributes.ToLookup(x => x.Id);
        for (var i = 0; i < rows.Count; i++)
        {
            var specs = bySku[rows[i].Cursor].GroupBy(x => x.ProductAttributeId)
                .Select(g => g.OrderByDescending(x => x.ProductSkuId.HasValue).First()).Take(3)
                .Select(x => $"{x.AttributeName}：{x.ValueText ?? x.ValueNumber?.ToString("0.####") ??
                    (x.ValueBoolean is { } b ? (b ? "是" : "否") : x.ValueDate?.ToString("yyyy-MM-dd"))}");
            var specification = string.Join("、", specs);
            if (specification.Length > 0) rows[i] = rows[i] with { Specification = specification };
        }
    }
}

