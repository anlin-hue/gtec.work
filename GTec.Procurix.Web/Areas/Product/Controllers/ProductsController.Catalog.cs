using System.Globalization;
using GTec.Domain.Entities;
using GTec.Procurix.Web.Areas.Product.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Product.Controllers;

public sealed partial class ProductsController
{
    [HttpGet("{id:int}"), Authorize(Policy = "Product.Products.View")]
    public async Task<IActionResult> Details(int id, int? skuId, string? tab, string? returnUrl, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        var product = await _db.LiveProducts.AsNoTracking().Include(x => x.ProductType).Include(x => x.ProductCategory)
            .Include(x => x.ProductBrand).Include(x => x.BaseUnit).Include(x => x.Skus.Where(sku => !sku.IsDeleted)).ThenInclude(x => x.BaseUnit)
            .SingleOrDefaultAsync(x => x.Id == id, ct);
        if (product == null) return NotFound();
        var sku = product.Skus.SingleOrDefault(x => x.Id == skuId && !x.IsDeleted);
        if (skuId.HasValue && sku == null) return NotFound();

        var photos = sku == null ? [] : await _db.Set<ProductSkuPhoto>().AsNoTracking()
            .Where(x => x.ProductSkuId == sku.Id && x.IsActive && x.FileMaster.IsActive && x.FileMaster.DeletedAt == null)
            .OrderByDescending(x => x.IsPrimary).ThenBy(x => x.SortOrder).ThenBy(x => x.Id).ToListAsync(ct);
        var productPhotos = await ActiveProductImages(id).AsNoTracking()
            .OrderByDescending(x => x.IsPrimary).ThenBy(x => x.SortOrder).ThenBy(x => x.Id)
            .Take(ProductImageLimit).ToListAsync(ct);
        var specs = sku == null ? [] : await ReadCatalogSpecificationsAsync(product.ProductCategoryId, sku, ct);
        return View(new MaterialCatalogDetailViewModel(product, sku, SafeProductListUrl(returnUrl),
            productPhotos, photos, specs));
    }

    private string SafeProductListUrl(string? candidate)
    {
        var listUrl = Url.RouteUrl("ProductIndex")!;
        return Url.IsLocalUrl(candidate) && string.Equals(candidate!.Split('?', '#')[0], listUrl, StringComparison.OrdinalIgnoreCase)
            ? candidate : listUrl;
    }

    private string ProductDetailUrl(int productId, int? skuId, string? requested)
    {
        var path = Url.Action(nameof(Details), new { id = productId })!;
        var values = new Dictionary<string, string?>();
        if (skuId is > 0) values["skuId"] = skuId.Value.ToString(CultureInfo.InvariantCulture);
        if (Url.IsLocalUrl(requested) && string.Equals(requested!.Split('?', '#')[0], path, StringComparison.OrdinalIgnoreCase))
        {
            var start = requested.IndexOf('?');
            if (start >= 0)
            {
                var query = QueryHelpers.ParseQuery(requested[start..].Split('#')[0]);
                if (query.TryGetValue("returnUrl", out var listUrl))
                    values["returnUrl"] = SafeProductListUrl(listUrl.ToString());
            }
        }
        return QueryHelpers.AddQueryString(path, values);
    }

    private async Task<IReadOnlyList<CatalogSpecGroup>> ReadCatalogSpecificationsAsync(int categoryId, ProductSku sku, CancellationToken ct)
    {
        var groups = new List<CatalogSpecGroup>();
        var attributes = await _db.ProductAttributeValues.AsNoTracking()
            .Where(x => x.ProductId == sku.ProductId && (x.ProductSkuId == null || x.ProductSkuId == sku.Id) && x.ProductAttribute.IsActive)
            .OrderBy(x => _db.CategoryAttributes.Where(c => c.ProductCategoryId == categoryId && c.ProductAttributeId == x.ProductAttributeId)
                .Select(c => (int?)c.SortOrder).FirstOrDefault() ?? x.ProductAttribute.SortOrder)
            .ThenBy(x => x.ProductAttributeId).ThenByDescending(x => x.ProductSkuId)
            .Select(x => new
            {
                x.ProductAttributeId, x.ProductAttribute.AttributeName, x.ValueText, x.ValueNumber, x.ValueBoolean, x.ValueDate,
                Unit = x.ProductAttribute.Unit == null ? null : x.ProductAttribute.Unit.DisplaySymbol ?? x.ProductAttribute.Unit.UnitName
            }).ToListAsync(ct);
        var values = attributes.GroupBy(x => x.ProductAttributeId).Select(g => g.First())
            .Select(x => new CatalogSpec(x.AttributeName, Value(x.ValueText, x.ValueNumber, x.ValueBoolean, x.ValueDate), x.Unit))
            .Where(x => x.Value.Length > 0).ToArray();
        if (values.Length > 0) groups.Add(new("規格屬性", values));

        if (await _db.ProductSpecElectricals.AsNoTracking().SingleOrDefaultAsync(x => x.ProductSkuId == sku.Id, ct) is { } electricals)
            Add("電氣", ("尺寸", electricals.Size), ("類型", electricals.Type), ("材質", electricals.MaterialComposition), ("特性", electricals.Feature), ("規格", electricals.Spec));
        if (await _db.ProductSpecPlasticPipes.AsNoTracking().SingleOrDefaultAsync(x => x.ProductSkuId == sku.Id, ct) is { } plasticPipes)
            Add("塑膠管", ("公稱管徑", plasticPipes.NominalDiameter), ("外徑", plasticPipes.OuterDiameter), ("厚度", plasticPipes.Thickness), ("長度", plasticPipes.Length), ("管型", plasticPipes.PipeType), ("顏色", plasticPipes.Color));
        if (await _db.ProductSpecMetalPipes.AsNoTracking().SingleOrDefaultAsync(x => x.ProductSkuId == sku.Id, ct) is { } metalPipes)
            Add("金屬管", ("尺寸 A", metalPipes.SizeA), ("尺寸 B", metalPipes.SizeB), ("外徑", metalPipes.OuterDiameter), ("厚度", metalPipes.Thickness), ("管厚等級", metalPipes.Schedule), ("長度", metalPipes.Length), ("材質等級", metalPipes.Grade), ("表面處理", metalPipes.SurfaceTreatment));
        if (await _db.ProductSpecValves.AsNoTracking().SingleOrDefaultAsync(x => x.ProductSkuId == sku.Id, ct) is { } valves)
            Add("閥件", ("尺寸", valves.Size), ("閥體材質", valves.BodyMaterial), ("壓力等級", valves.PressureRating), ("連接方式", valves.ConnectionType), ("型號", valves.ModelNumber), ("閥型", valves.ValveType), ("適用流體", valves.ApplicableFluid));
        if (await _db.ProductSpecFittings.AsNoTracking().SingleOrDefaultAsync(x => x.ProductSkuId == sku.Id, ct) is { } fittings)
            Add("管件", ("尺寸 1", fittings.Size1), ("尺寸 2", fittings.Size2), ("尺寸 3", fittings.Size3), ("類型", fittings.Type), ("材質", fittings.MaterialComposition), ("連接方式", fittings.ConnectionMethod), ("等級", fittings.Rating), ("角度", fittings.Angle));
        if (await _db.ProductSpecFlanges.AsNoTracking().SingleOrDefaultAsync(x => x.ProductSkuId == sku.Id, ct) is { } flanges)
            Add("法蘭", ("尺寸", flanges.Size), ("標準", flanges.Standard), ("等級", flanges.Rating), ("類型", flanges.Type), ("材質", flanges.MaterialComposition));
        if (await _db.ProductSpecFasteners.AsNoTracking().SingleOrDefaultAsync(x => x.ProductSkuId == sku.Id, ct) is { } fasteners)
            Add("緊固件", ("類型", fasteners.Type), ("尺寸", fasteners.Size), ("長度", fasteners.Length), ("材質", fasteners.MaterialComposition));
        if (await _db.ProductSpecAuxiliaries.AsNoTracking().SingleOrDefaultAsync(x => x.ProductSkuId == sku.Id, ct) is { } auxiliaries)
            Add("輔材", ("類型", auxiliaries.Type), ("容量", auxiliaries.Capacity), ("顏色", auxiliaries.Color));

        return groups;

        void Add(string title, params (string Label, object? Value)[] fields)
        {
            var rows = fields.Select(field => new CatalogSpec(field.Label, Convert.ToString(field.Value, CultureInfo.CurrentCulture)?.Trim() ?? ""))
                .Where(row => row.Value.Length > 0).ToArray();
            if (rows.Length > 0) groups.Add(new(title, rows));
        }

        static string Value(string? text, decimal? number, bool? flag, DateTime? date) =>
            !string.IsNullOrWhiteSpace(text) ? text.Trim()
            : number?.ToString("0.######", CultureInfo.CurrentCulture)
                ?? (flag.HasValue ? (flag.Value ? "是" : "否") : date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) ?? "";
    }
}
