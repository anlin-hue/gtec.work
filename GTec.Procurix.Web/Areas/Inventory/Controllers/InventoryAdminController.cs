using System.Security.Claims;
using GTec.Application.Inventory;
using GTec.Application.Inventory.Lookup;
using GTec.Procurix.Web.Areas.Pwa.Models;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Services.Inventory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Inventory.Controllers;

[Area("Inventory"), Route("Inventory/InventoryAdmin/[action]")]
[Authorize(Policy = ReadPolicy), AutoValidateAntiforgeryToken, SkipStatusCodePages]
public sealed class InventoryAdminController(ApplicationDbContext db, InventoryAdminService service,
    IAuthorizationService authorization, IWarehouseMaterialPhotoService photos) : Controller
{
    internal const string AdministratorRole = "SYSTEM_ADMINISTRATOR";
    public const string ReadPolicy = "Inventory.StockLookup.Use";

    public sealed class BalanceRow
    {
        public int Id { get; init; }
        public int SkuId { get; init; }
        public required string SkuCode { get; init; }
        public string? SkuName { get; init; }
        public required string Product { get; init; }
        public int WarehouseId { get; init; }
        public required string Warehouse { get; init; }
        public int LocationId { get; init; }
        public required string Location { get; init; }
        public int? BinId { get; init; }
        public string? Bin { get; init; }
        public decimal Quantity { get; init; }
        public required string Unit { get; init; }
        public required string Status { get; init; }
        public required string Lot { get; init; }
        public required string SourceType { get; init; }
        public string? Source { get; init; }
        public required byte[] Version { get; init; }
    }
    public sealed record Option(int Id, string Label);
    public sealed record Filters(string? Keyword, int? WarehouseId, int? LocationId, int? BinId, int? SkuId = null);
    public sealed record Listing(IReadOnlyList<BalanceRow> Rows, Filters Filter, int Page, int TotalPages, bool CanReceive, bool CanManage,
        IReadOnlyList<Option> Warehouses, IReadOnlyList<Option> Locations, IReadOnlyList<Option> Bins);
    public sealed record Maintenance(BalanceRow Row, bool Remove, IReadOnlyList<Option> Warehouses,
        IReadOnlyList<Option> Locations, IReadOnlyList<Option> Bins);

    private IQueryable<BalanceRow> Rows =>
        from balance in db.InventoryBalances.AsNoTracking()
        join sku in db.ProductSkus on balance.ProductSkuId equals sku.Id
        join location in db.WarehouseLocations on balance.WarehouseLocationId equals location.Id
        join warehouse in db.Warehouses on location.WarehouseId equals warehouse.Id
        join lot in db.InventoryLots on balance.InventoryLotId equals lot.Id
        join container in db.WarehouseBins on balance.BinId equals (int?)container.Id into containers
        from bin in containers.DefaultIfEmpty()
        select new BalanceRow
        {
            Id = balance.Id,
            SkuId = sku.Id,
            SkuCode = sku.SkuCode,
            SkuName = sku.SkuName,
            Product = sku.Product.ProductName,
            WarehouseId = warehouse.Id,
            Warehouse = warehouse.WarehouseName,
            LocationId = location.Id,
            Location = location.LocationCode + " / " + location.LocationName,
            BinId = balance.BinId,
            Bin = bin == null ? null : bin.BinCode,
            Quantity = balance.Quantity,
            Unit = sku.BaseUnit.UnitName,
            Status = balance.InventoryStatus,
            Lot = lot.LotCode,
            SourceType = lot.SourceType,
            Source = lot.SourceReference,
            Version = balance.RowVersion,
        };

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] Filters filter, int page, CancellationToken ct)
    {
        var rows = Rows.Where(x => x.Quantity != 0);
        var term = filter.Keyword?.Trim();
        if (!string.IsNullOrEmpty(term))
            rows = rows.Where(x => x.SkuCode.Contains(term) || x.Product.Contains(term) || (x.SkuName != null && x.SkuName.Contains(term)));
        if (filter.SkuId.HasValue) rows = rows.Where(x => x.SkuId == filter.SkuId);
        if (filter.WarehouseId.HasValue) rows = rows.Where(x => x.WarehouseId == filter.WarehouseId);
        if (filter.LocationId.HasValue) rows = rows.Where(x => x.LocationId == filter.LocationId);
        if (filter.BinId.HasValue) rows = rows.Where(x => x.BinId == filter.BinId);
        const int pageSize = 20;
        var pages = Math.Max(1, (int)Math.Ceiling(await rows.CountAsync(ct) / (double)pageSize));
        page = Math.Clamp(page, 1, pages);
        return View(new Listing(await rows.OrderBy(x => x.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct),
            filter, page, pages, (await authorization.AuthorizeAsync(User, SingleReceiveService.Policy)).Succeeded,
            await CanManageAsync(),
            await Warehouses(false, ct), await Locations(filter.WarehouseId, false, ct), await Bins(filter.LocationId, false, ct)));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var row = await Rows.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row == null) return NotFound();
        var canManage = await CanManageAsync();
        ViewData["CanManage"] = canManage;
        if (await db.Warehouses.AnyAsync(w => w.Id == row.WarehouseId && w.IsActive, ct))
        {
            var photoRows = await photos.ListAsync(row.WarehouseId, row.SkuId, ct);
            var canManagePhotos = (await authorization.AuthorizeAsync(User, WarehouseMaterialPhotoPermissions.Manage)).Succeeded
                && await db.LiveProductSkus.AnyAsync(s => s.Id == row.SkuId && s.IsActive && s.Product.IsActive, ct);
            ViewData["PhotoGallery"] = new WarehousePhotoGallery(row.SkuId, row.WarehouseId, canManagePhotos,
                [new(new StockOption(row.WarehouseId, "", row.Warehouse), photoRows)]);
        }
        if (canManage)
        {
            var key = id.ToString();
            ViewData["History"] = await db.AuditLogs.AsNoTracking()
                .Where(x => x.TargetType == nameof(InventoryBalance) && x.TargetId == key
                    && (x.Action == "Inventory.AdminCorrect" || x.Action == "Inventory.AdminRemove"))
                .OrderByDescending(x => x.Id).Take(20).ToListAsync(ct);
        }
        return View(row);
    }

    [HttpGet("{id:int}"), Authorize(Policy = InventoryAdminService.Permission, Roles = AdministratorRole)]
    public Task<IActionResult> Edit(int id, int? warehouseId, int? locationId, CancellationToken ct) =>
        FormAsync(id, false, warehouseId, locationId, ct);

    [HttpGet("{id:int}"), Authorize(Policy = InventoryAdminService.Permission, Roles = AdministratorRole)]
    public Task<IActionResult> Delete(int id, CancellationToken ct) => FormAsync(id, true, null, null, ct);

    [HttpPost("{id:int}"), ActionName("Edit"), Authorize(Policy = InventoryAdminService.Permission, Roles = AdministratorRole)]
    public Task<IActionResult> SaveEdit(int id, InventoryAdminService.Correction input, CancellationToken ct) =>
        SaveAsync(id, input, false, ct);

    [HttpPost("{id:int}"), HttpDelete("{id:int}"), ActionName("Delete"), Authorize(Policy = InventoryAdminService.Permission, Roles = AdministratorRole)]
    public Task<IActionResult> SaveDelete(int id, InventoryAdminService.Correction input, CancellationToken ct) =>
        SaveAsync(id, input, true, ct);

    private async Task<IActionResult> FormAsync(int id, bool remove, int? warehouseId, int? locationId, CancellationToken ct)
    {
        var row = await Rows.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row == null) return NotFound();
        if (!remove)
        {
            warehouseId ??= row.WarehouseId;
            locationId ??= warehouseId == row.WarehouseId ? row.LocationId : null;
            ViewData["WarehouseId"] = warehouseId;
            ViewData["LocationId"] = locationId;
        }
        return View("Maintenance", new Maintenance(row, remove, await Warehouses(true, ct),
            await Locations(warehouseId, true, ct), await Bins(locationId, true, ct)));
    }

    private async Task<IActionResult> SaveAsync(int id, InventoryAdminService.Correction input, bool remove, CancellationToken ct)
    {
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor == null) return Forbid();
        if (!ModelState.IsValid) return BadRequest("庫存明細格式不正確。");
        try
        {
            var targetId = await service.CorrectAsync(id, input, remove, actor, ct);
            TempData["InventoryAdminResult"] = remove ? "已移除有效庫存並保留交易歷史。" : "庫存更正已入帳。";
            return RedirectToAction(nameof(Details), new { id = targetId });
        }
        catch (InvalidOperationException ex)
        {
            TempData["InventoryAdminError"] = ex.Message;
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["InventoryAdminError"] = "庫存明細已變更，請重新確認。";
        }
        catch (SqlException ex) when (ex.Number == 1205)
        {
            TempData["InventoryAdminError"] = "另一筆庫存操作正在處理，請重新確認。";
        }
        return RedirectToAction(remove ? nameof(Delete) : nameof(Edit), new { id });
    }

    private async Task<bool> CanManageAsync() => User.IsInRole(AdministratorRole)
        && (await authorization.AuthorizeAsync(User, InventoryAdminService.Permission)).Succeeded;

    private Task<List<Option>> Warehouses(bool active, CancellationToken ct) => db.Warehouses.AsNoTracking()
        .Where(x => !active || x.IsActive).OrderBy(x => x.WarehouseCode).Select(x => new Option(x.Id, x.WarehouseName)).ToListAsync(ct);
    private Task<List<Option>> Locations(int? warehouse, bool active, CancellationToken ct) => db.WarehouseLocations.AsNoTracking()
        .Where(x => x.LocationType == "Level" && (!active || x.IsActive) && (!warehouse.HasValue || x.WarehouseId == warehouse))
        .OrderBy(x => x.LocationCode).Select(x => new Option(x.Id, x.LocationCode + " / " + x.LocationName)).ToListAsync(ct);
    private Task<List<Option>> Bins(int? location, bool active, CancellationToken ct) => db.WarehouseBins.AsNoTracking()
        .Where(x => (!active || (x.IsActive && x.Status == "Active" && location.HasValue))
            && (!location.HasValue || x.CurrentWarehouseLocationId == location))
        .OrderBy(x => x.BinCode).Select(x => new Option(x.Id, x.BinCode)).ToListAsync(ct);
}
