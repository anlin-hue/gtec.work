using GTec.Application.Inventory;
using GTec.Application.Inventory.Lookup;
using GTec.Procurix.Web.Areas.Pwa.Models;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Services.Inventory;
using GTec.Procurix.Web.Inventory.Lookup;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace GTec.Procurix.Web.Areas.Inventory.Controllers;
[Area("Inventory"), Authorize(Policy = StockLookupPermissions.Use), Route("Inventory/StockLookup")]
public sealed class StockLookupController(IStockLookupService service, IAuthorizationService authorization, ApplicationDbContext db, IItemLookupService items, IWarehouseMaterialPhotoService photos)
    : StockLookupControllerBase(service, authorization)
{
    protected override bool Mobile => false;

    public override async Task<IActionResult> Item(int id, [FromQuery] StockLookupFilter filter, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        var warehouseId = filter.WarehouseId;
        var warehouseRows = await db.Warehouses.AsNoTracking().OrderBy(w => w.WarehouseCode)
            .Select(w => new { Option = new StockOption(w.Id, w.WarehouseCode, w.WarehouseName), w.IsActive }).ToListAsync(ct);
        var warehouses = warehouseRows.Select(w => w.Option).ToArray();
        if (warehouseId.HasValue && !warehouses.Any(w => w.Id == warehouseId)) return BadRequest();
        var item = await items.DetailAsync(id, warehouseId, ct);
        if (item == null) return NotFound();
        var canManagePhotos = item.IsActive &&
            (await LookupAuthorization.AuthorizeAsync(User, WarehouseMaterialPhotoPermissions.Manage)).Succeeded;
        var groups = new List<WarehousePhotoGroup>();
        foreach (var warehouse in warehouseRows.Where(w => w.IsActive).Select(w => w.Option)
                     .Where(w => !warehouseId.HasValue || w.Id == warehouseId))
        {
            var rows = await photos.ListAsync(warehouse.Id, id, ct);
            if (rows.Count > 0 || warehouseId.HasValue || canManagePhotos) groups.Add(new(warehouse, rows));
        }
        var gallery = new WarehousePhotoGallery(id, warehouseId, canManagePhotos, groups);
        var returnUrl = Request.Query["returnUrl"].ToString();
        // Restrict the return target to this list, even for authenticated crafted URLs.
        var validReturn = Url.IsLocalUrl(returnUrl) && (returnUrl == "/Inventory/StockLookup" || returnUrl.StartsWith("/Inventory/StockLookup?", StringComparison.Ordinal));
        return View("~/Views/StockLookup/Item.cshtml", new ItemDetailPage(item, await items.OptionsAsync(id, ct, warehouseId),
            validReturn ? returnUrl : "/Inventory/StockLookup?tab=item", warehouses, gallery));
    }

    [HttpGet("ItemRows/{id:int}")]
    public async Task<IActionResult> ItemRows(int id, string section, [FromQuery] ItemTableFilter filter, CancellationToken ct)
    {
        if (!ModelState.IsValid || id <= 0) return BadRequest();
        return section switch {
            "stock" => Json(await items.StockAsync(id, filter with { SplitLots = true }, ct)),
            "transaction" => Json(await TransactionRows(id, filter, ct)),
            _ => BadRequest()
        };
    }

    private async Task<StockPage<ItemTransactionRow>> TransactionRows(int id, ItemTableFilter filter, CancellationToken ct)
    {
        var canView = (await LookupAuthorization.AuthorizeAsync(User, "Inventory.Foundation.Manage")).Succeeded;
        var page = await items.TransactionsAsync(id, filter with { IncludeSourceDocument = canView }, ct);
        return page with
        {
            Items = page.Items.Select(row => row with
            {
                SourceUrl = row.SourceDocument switch
                {
                    { IsReceive: true } source => Url.Action("Details", "FormalReceive", new { area = "Inventory", id = source.BatchId }),
                    { } source => Url.Action("Trace", "OpeningBalances", new { area = "Inventory", itemId = source.ItemId }),
                    _ => null
                },
                SourceDocument = null
            }).ToArray()
        };
    }

    [HttpGet("Photo/{skuId:int}/{photoId:long}")]
    public async Task<IActionResult> Photo(int skuId, long photoId, CancellationToken ct)
    {
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        var file = await items.ReadPhotoAsync(skuId, photoId, ct);
        return file == null ? NotFound() : File(file.Content, file.ContentType, enableRangeProcessing: false);
    }

    [HttpGet("DesktopRows")]
    public async Task<IActionResult> DesktopRows(string section, int? selectedId, [FromQuery] StockLookupFilter filter, CancellationToken ct)
    {
        if (section is not ("Item" or "Layer" or "Bin")) return BadRequest();
        if (selectedId.HasValue && selectedId.Value <= 0) return BadRequest();
        if (!ModelState.IsValid) return BadRequest();
        if (ct.IsCancellationRequested && HttpContext.RequestAborted.IsCancellationRequested) return StatusCode(499);
        try
        {
            if (section == "Item")
            {
                var query = Request.Query;
                int? brand = int.TryParse(query["BrandId"], out var brandId) ? brandId : null;
                bool? hasInventory = bool.TryParse(query["HasInventory"], out var has) ? has : null;
                bool? active = bool.TryParse(query["IsActive"], out var enabled) ? enabled : null;
                return Json(await items.ListAsync(new ItemListFilter(filter.Q, brand, filter.WarehouseId,
                    query["InventoryStatus"], hasInventory, active, query["Sort"].FirstOrDefault() ?? "Name", filter.Page, filter.PageSize, selectedId), ct));
            }
            return Json(selectedId.HasValue
                ? await service.SearchSelectedAsync(section, selectedId.Value, filter, ct)
                : await service.SearchAsync(section, filter, ct: ct));
        }
        // Only a canceled HTTP request is expected here. Other cancellation failures propagate.
        catch (OperationCanceledException) when (ct.IsCancellationRequested && HttpContext.RequestAborted.IsCancellationRequested)
        {
            return StatusCode(499);
        }
        catch (GTec.Application.Inventory.InventoryStorageException) { return BadRequest(); }
    }

    // Small master-data suggestions, without querying balances or sensitive source data.
    [HttpGet("Suggestions")]
    public async Task<IActionResult> Suggestions(string kind, string? q, int? warehouseId, int? zoneId, CancellationToken ct)
    {
        var term = (q ?? "").Trim();
        if (kind is not ("Item" or "Layer" or "Bin") || term.Length > 200) return BadRequest();
        if (ct.IsCancellationRequested && HttpContext.RequestAborted.IsCancellationRequested) return StatusCode(499);
        try { return Json(await service.SuggestAsync(kind, new StockLookupFilter(term, warehouseId, zoneId), ct)); }
        // Only a canceled HTTP request is expected here. Other cancellation failures propagate.
        catch (OperationCanceledException) when (ct.IsCancellationRequested && HttpContext.RequestAborted.IsCancellationRequested)
        {
            return StatusCode(499);
        }
        catch (GTec.Application.Inventory.InventoryStorageException) { return BadRequest(); }
    }

    [HttpGet("Layers")]
    public async Task<IActionResult> Layers(int warehouseId, int zoneId, CancellationToken ct)
    {
        if (warehouseId <= 0 || zoneId <= 0) return BadRequest();
        if (!await db.WarehouseLocations.AsNoTracking().AnyAsync(x => x.Id == zoneId && x.WarehouseId == warehouseId && x.LocationType == "Zone", ct)) return BadRequest();
        return Json(await (from level in db.WarehouseLocations.AsNoTracking()
            join rack in db.WarehouseLocations.AsNoTracking() on level.ParentLocationId equals (int?)rack.Id
            where level.WarehouseId == warehouseId && level.LocationType == "Level" && rack.LocationType == "Rack" && rack.ParentLocationId == zoneId
            orderby level.LocationCode, level.Id
            select new { level.Id, Code = level.LocationCode, Name = rack.LocationName + " / " + level.LocationName }).ToListAsync(ct));
    }
}
