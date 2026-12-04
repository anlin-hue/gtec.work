using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using GTec.Application.Inventory.Lookup;
using GTec.Procurix.Web.Areas.Pwa.Models;
using GTec.Procurix.Web.Inventory.Lookup;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Pwa.Controllers;

[Area("Pwa"), Authorize(Policy = StockLookupPermissions.Use), Route("Pwa/StockLookup")]
public sealed class StockLookupController(IStockLookupService service, IAuthorizationService authorization, ApplicationDbContext db)
    : StockLookupControllerBase(service, authorization)
{
    protected override bool Mobile => true;

    public override async Task<IActionResult> Index([FromQuery] StockLookupFilter filter, CancellationToken ct)
    {
        var options = await service.OptionsAsync(ct, activeWarehousesOnly: true);
        if (!ModelState.IsValid || !ValidWarehouse(options, filter.WarehouseId)) return BadRequest();
        return View("Unified", new PwaStockLookupViewModel(options.Warehouses, filter.WarehouseId, filter.Q?.Trim(),
            Request.Query["focus"].ToString()));
    }

    public override Task<IActionResult> Scan(CancellationToken ct)
        => Task.FromResult<IActionResult>(LocalRedirect("/Pwa/StockLookup?scan=1"));

    [HttpGet("Overview")]
    public async Task<IActionResult> Overview(int? warehouseId, CancellationToken ct)
    {
        var options = await service.OptionsAsync(ct, activeWarehousesOnly: true);
        if (!ModelState.IsValid || !ValidWarehouse(options, warehouseId)) return BadRequest();
        var summary = await service.WarehouseOverviewAsync(warehouseId, ct);
        return View(new PwaWarehouseOverviewViewModel(options.Warehouses, warehouseId, summary));
    }

    public override Task<IActionResult> Item(int id, [FromQuery] StockLookupFilter filter, CancellationToken ct)
        => Task.FromResult<IActionResult>(RedirectToAction("Item", "Materials", new
        {
            area = "Pwa", id, warehouse = true, warehouseId = filter.WarehouseId
        }));

    [HttpGet("UnifiedRows")]
    public async Task<IActionResult> UnifiedRows(string? q, int? warehouseId, int page = 1, bool resolve = false,
        bool locations = true, bool bins = true, bool items = true, CancellationToken ct = default)
    {
        var options = await service.OptionsAsync(ct, activeWarehousesOnly: true);
        if (!ModelState.IsValid || !ValidWarehouse(options, warehouseId)) return BadRequest();
        if (resolve && page == 1 && !string.IsNullOrWhiteSpace(q))
        {
            var target = await service.ResolvePositionAsync(q, warehouseId, ct);
            if (target != null && (target.Kind == "Bin" ? bins : locations))
                return Json(new { redirect = Url.Action(target.Kind, new { id = target.Id, warehouseId }) });
        }
        var rows = await service.SearchUnifiedAsync(q, warehouseId, page, ct,
            includeLocations: locations, includeBins: bins, includeItems: items);
        return Json(await WithWarehousePhotosAsync(rows, warehouseId, ct));
    }

    public override Task<IActionResult> Layer(int id, [FromQuery] StockLookupFilter filter, CancellationToken ct)
        => Position("Layer", id, filter.WarehouseId, ct);

    public override Task<IActionResult> Bin(int id, [FromQuery] StockLookupFilter filter, CancellationToken ct)
        => Position("Bin", id, filter.WarehouseId, ct);

    private async Task<IActionResult> Position(string kind, int id, int? warehouseId, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        var position = await service.PositionAsync(kind, id, warehouseId, ct);
        return position == null ? NotFound() : View("Position", new PwaStockPositionViewModel(position, warehouseId));
    }

    [HttpGet("PositionRows/{kind}/{id:int}")]
    public async Task<IActionResult> PositionRows(string kind, int id, int? warehouseId, int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return BadRequest();
        var result = await service.PositionMaterialsAsync(kind, id, warehouseId, page, ct);
        if (result == null) return NotFound();
        var scope = warehouseId ?? (await service.PositionAsync(kind, id, warehouseId, ct))?.WarehouseId;
        return Json(await WithWarehousePhotosAsync(result, scope, ct));
    }

    [HttpGet("ResolveScan")]
    public async Task<IActionResult> ResolveScan(string? code, int? warehouseId, CancellationToken ct)
    {
        var options = await service.OptionsAsync(ct, activeWarehousesOnly: true);
        if (!ModelState.IsValid || !ValidWarehouse(options, warehouseId) || code is not { Length: > 0 and <= 200 }) return BadRequest();
        return Json(await service.ResolvePositionAsync(code, warehouseId, ct));
    }

    private async Task<object> WithWarehousePhotosAsync(StockPage<StockLookupResult> page, int? warehouseId, CancellationToken ct)
    {
        var skuIds = page.Items.Where(item => item.Kind == "Item").Select(item => item.Id).ToArray();
        var photos = warehouseId.HasValue && skuIds.Length > 0
            ? await db.Set<WarehouseMaterialPhoto>().AsNoTracking()
                .Where(p => p.WarehouseId == warehouseId && skuIds.Contains(p.ProductSkuId) &&
                    p.IsActive && p.FileMaster.IsActive && p.FileMaster.DeletedAt == null)
                .GroupBy(p => p.ProductSkuId)
                .Select(group => new { Id = group.Key, Photo = group.OrderByDescending(p => p.IsPrimary)
                    .ThenBy(p => p.SortOrder).ThenBy(p => p.Id).Select(p => (long?)p.Id).FirstOrDefault() })
                .ToDictionaryAsync(p => p.Id, p => p.Photo, ct)
            : new Dictionary<int, long?>();
        return new { page.TotalCount, page.Page, page.PageSize, page.HasMore, page.Query,
            Items = page.Items.Select(p => new { p.Kind, p.Id, p.Code, p.Name, p.Summary, p.Quantity, p.Unit,
                MainPhotoId = p.Kind == "Item" ? photos.GetValueOrDefault(p.Id) : null, WarehousePhotoScopeId = warehouseId }) };
    }

    private static bool ValidWarehouse(StockOptions options, int? warehouseId)
        => !warehouseId.HasValue || options.Warehouses.Any(warehouse => warehouse.Id == warehouseId);
}
