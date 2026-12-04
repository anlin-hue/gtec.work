using System.Globalization;
using System.Security.Claims;
using GTec.Application.Inventory;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Inventory.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Inventory.Controllers;
[Area("Inventory")]
[Route("Inventory/Foundation/[action]")]
[Authorize(Policy="Inventory.Foundation.Manage")]
public sealed class FoundationController(IInventoryFoundationService service, ApplicationDbContext db, IInventoryTestOperationService testOperations,
    Microsoft.Extensions.Options.IOptionsSnapshot<InventoryPolicyOptions> policyOptions) : Controller
{
    [HttpGet, HttpGet("~/Inventory/Foundation")]
    public async Task<IActionResult> Index(string mode="Warehouse", int page=1, string? q=null, int pageSize=20, string sort="Code", bool descending=false, int? warehouseId=null, string? locationType=null, string? status=null, CancellationToken ct=default)
    {
        if (mode is not ("Warehouse" or "Location")) return BadRequest();
        pageSize = pageSize is 20 or 50 or 100 ? pageSize : 20;
        var keyword = (q ?? "").Trim();
        keyword = keyword[..Math.Min(keyword.Length, 150)];
        var allowed = mode == "Location" ? new[] { "Code", "Name", "Warehouse", "LevelType", "Status" } : new[] { "Code", "Name", "Status" };
        sort = allowed.Contains(sort) ? sort : "Code";
        warehouseId = mode == "Location" && warehouseId is > 0 ? warehouseId : null;
        locationType = mode == "Location" && locationType is ("Zone" or "Rack" or "Level") ? locationType : null;
        status = mode == "Location" && status is ("Active" or "Inactive") ? status : null;
        var model = new InventoryFoundationListViewModel { Mode = mode, Keyword = keyword, PageSize = pageSize, Sort = sort, Descending = descending,
            WarehouseId = warehouseId, LocationType = locationType, Status = status };
        if (mode == "Warehouse")
        {
            var query = db.Warehouses.AsNoTracking().Where(x => keyword == "" || x.WarehouseCode.Contains(keyword) || x.WarehouseName.Contains(keyword));
            model.TotalCount = await query.CountAsync(ct);
            model.Page = Math.Clamp(page, 1, model.PageCount);
            var ordered = sort switch {
                "Name" => descending ? query.OrderByDescending(x => x.WarehouseName) : query.OrderBy(x => x.WarehouseName),
                "Status" => descending ? query.OrderByDescending(x => x.IsActive) : query.OrderBy(x => x.IsActive),
                _ => descending ? query.OrderByDescending(x => x.WarehouseCode) : query.OrderBy(x => x.WarehouseCode)
            };
            model.Warehouses = await ordered.ThenBy(x => x.Id).Skip((model.Page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        }
        else
        {
            model.FilterWarehouses = await db.Warehouses.AsNoTracking().OrderBy(x => x.WarehouseCode).ThenBy(x => x.Id).ToListAsync(ct);
            var query = from location in db.WarehouseLocations.AsNoTracking()
                        join warehouse in db.Warehouses.AsNoTracking() on location.WarehouseId equals warehouse.Id
                        join parent in db.WarehouseLocations.AsNoTracking() on location.ParentLocationId equals (int?)parent.Id into parents
                        from parent in parents.DefaultIfEmpty()
                        where (keyword == "" || location.LocationCode.Contains(keyword) || location.LocationName.Contains(keyword))
                            && (!warehouseId.HasValue || location.WarehouseId == warehouseId)
                            && (locationType == null || location.LocationType == locationType)
                            && (status == null || location.IsActive == (status == "Active"))
                        select new { location.Id, warehouse.WarehouseCode, location.LocationCode,
                            location.LocationName, location.LocationType, ParentCode = parent == null ? null : parent.LocationCode, location.IsActive };
            model.TotalCount = await query.CountAsync(ct);
            model.Page = Math.Clamp(page, 1, model.PageCount);
            var ordered = sort switch {
                "Name" => descending ? query.OrderByDescending(x => x.LocationName) : query.OrderBy(x => x.LocationName),
                "Warehouse" => descending ? query.OrderByDescending(x => x.WarehouseCode) : query.OrderBy(x => x.WarehouseCode),
                "LevelType" => descending ? query.OrderByDescending(x => x.LocationType) : query.OrderBy(x => x.LocationType),
                "Status" => descending ? query.OrderByDescending(x => x.IsActive) : query.OrderBy(x => x.IsActive),
                _ => descending ? query.OrderByDescending(x => x.LocationCode) : query.OrderBy(x => x.LocationCode)
            };
            model.Locations = await ordered.ThenBy(x => x.Id).Skip((model.Page - 1) * pageSize).Take(pageSize)
                .Select(x => new InventoryFoundationLocationRow(x.Id, x.WarehouseCode, x.LocationCode,
                    x.LocationName, x.LocationType, x.ParentCode, x.IsActive)).ToListAsync(ct);
        }
        return View(model);
    }
    [HttpGet] public IActionResult Create(string mode="Warehouse")
    {
        ViewData["TestOperationsEnabled"]=testOperations.IsEnabled;
        return mode is "Warehouse" or "Location" or "Batch" ? View(new InventoryFoundationViewModel { Mode=mode }) : BadRequest();
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(InventoryFoundationViewModel model,CancellationToken ct)
    {
        ViewData["TestOperationsEnabled"]=testOperations.IsEnabled;
        if(model.Mode is not ("Warehouse" or "Location" or "Batch"))return BadRequest();
        if(!ModelState.IsValid)return View(model);
        var userId=User.FindFirstValue(ClaimTypes.NameIdentifier);
        try
        {
            string message;
            if(model.Mode=="Warehouse")
            {
                var row=await service.CreateWarehouseAsync(new(model.WarehouseCode??"",model.WarehouseName??""),userId,ct);
                message=$"倉庫已建立：{row.WarehouseCode}（ID：{row.Id}）。";
            }
            else if(model.Mode=="Location")
            {
                var row=await service.CreateLocationAsync(new(model.WarehouseId,model.ParentLocationId,model.LocationType,model.SegmentCode??"",model.LocationName??""),userId,ct);
                message=$"儲位已建立：{row.LocationCode}（ID：{row.Id}）。";
            }
            else
            {
                if(!DateTime.TryParseExact(model.OpeningDate,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date))
                    throw new InvalidOperationException("請輸入有效開帳日期（yyyy-MM-dd）。");
                var row=await service.CreateBatchAsync(new(model.WarehouseId,model.BatchCode??"",model.BatchName??"",model.BatchType,date),userId,ct);
                message=$"開帳批次已建立：{row.BatchCode}（ID：{row.Id}），狀態：Draft。";
            }
            TempData["InventorySuccess"]=message;
            return RedirectToAction(nameof(Create),new { mode=model.Mode });
        }
        catch(InvalidOperationException ex) { ModelState.AddModelError("",ex.Message); }
        catch(DbUpdateException) { ModelState.AddModelError("",HttpContext.RequestServices.GetRequiredService<GTec.Procurix.Web.Localization.ILocalizedMessages>().Text("Error.SaveFailed")); }
        return View(model);
    }
    [HttpGet]
    public async Task<IActionResult> Diagnostics(CancellationToken ct) => Json(new {
        Version="643",
        InventoryPolicy=new { policyOptions.Value.RequireInitialOpening, TestOperationsEnabled=testOperations.IsEnabled },
        Warehouses=await db.Warehouses.AsNoTracking().OrderBy(x=>x.Id).Select(x=>new {x.Id,x.WarehouseCode,x.WarehouseName,HasInitialOpening=db.OpeningBalanceBatches.Any(b=>b.WarehouseId==x.Id && b.BatchType==GTec.Domain.Inventory.InventoryCodes.Initial && b.Status=="Posted")}).Take(100).ToListAsync(ct),
        Locations=await db.WarehouseLocations.AsNoTracking().OrderBy(x=>x.Id).Select(x=>new {x.Id,x.WarehouseId,x.ParentLocationId,x.LocationType,x.LocationCode}).Take(200).ToListAsync(ct),
        Balances=await db.InventoryBalances.AsNoTracking().OrderByDescending(x=>x.Id).Select(x=>new { x.Id,x.ProductSkuId,x.WarehouseLocationId,x.BinId,LocationCode=db.WarehouseLocations.Where(l=>l.Id==x.WarehouseLocationId).Select(l=>l.LocationCode).FirstOrDefault(),BinCode=db.WarehouseBins.Where(b=>b.Id==x.BinId).Select(b=>b.BinCode).FirstOrDefault(),x.InventoryLotId,x.InventoryStatus,x.Quantity }).Take(200).ToListAsync(ct),
        Transactions=await db.InventoryTransactions.AsNoTracking().OrderByDescending(x=>x.Id).Select(x=>new { x.Id,x.ProductSkuId,x.InventoryLotId,x.WarehouseLocationId,x.BinId,LocationCode=db.WarehouseLocations.Where(l=>l.Id==x.WarehouseLocationId).Select(l=>l.LocationCode).FirstOrDefault(),BinCode=db.WarehouseBins.Where(b=>b.Id==x.BinId).Select(b=>b.BinCode).FirstOrDefault(),x.InventoryStatus,x.TransactionType,x.Quantity,x.OpeningBalanceBatchId,x.Remarks }).Take(200).ToListAsync(ct),
        Batches=await db.OpeningBalanceBatches.AsNoTracking().OrderByDescending(x=>x.Id).Select(x=>new {x.Id,x.WarehouseId,x.BatchCode,x.BatchType,x.Status}).Take(100).ToListAsync(ct)
    });

    [HttpGet]
    public async Task<IActionResult> Test(string operation="Receive", CancellationToken ct=default)
    {
        if (!testOperations.IsEnabled) return NotFound();
        if (operation is not ("Receive" or "Issue")) return BadRequest();
        var model = new InventoryTestOperationViewModel { Operation=operation };
        await PopulateTestAsync(model,ct); return View(model);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Test(InventoryTestOperationViewModel model, CancellationToken ct)
    {
        if (!testOperations.IsEnabled) return NotFound();
        if (model.Operation is not ("Receive" or "Issue")) return BadRequest();
        if (ModelState.IsValid)
        {
            try
            {
                var userId=User.FindFirstValue(ClaimTypes.NameIdentifier);
                var result=model.Operation=="Receive"
                    ? await testOperations.ReceiveAsync(new(model.ProductSkuId,model.WarehouseLocationId,model.InventoryStatus,model.Quantity,model.UnitCost,model.SerialNumber,model.Reason),userId,ct)
                    : await testOperations.IssueAsync(new(model.InventoryBalanceId,model.Quantity,model.Reason),userId,ct);
                TempData["InventorySuccess"]=$"測試異動已儲存：Transaction {result.TransactionId} / Balance {result.BalanceId} / Lot {result.LotId}。";
                TempData["InventoryWarning"]=result.Warning;
                return RedirectToAction(nameof(Test),new { operation=model.Operation });
            }
            catch(InvalidOperationException ex) { ModelState.AddModelError("",ex.Message); }
            catch(DbUpdateException) { ModelState.AddModelError("","儲存失敗；請確認關聯、唯一代碼及庫存是否已被其他操作更新。"); }
        }
        await PopulateTestAsync(model,ct); return View(model);
    }
    private async Task PopulateTestAsync(InventoryTestOperationViewModel model,CancellationToken ct)
    {
        model.RequireInitialOpening=policyOptions.Value.RequireInitialOpening;
        model.Skus=await db.LiveProductSkus.AsNoTracking().Where(x=>x.IsActive && x.Product.IsActive && x.Product.InternalProfile!=null && x.Product.InternalProfile.IsStockItem)
            .OrderBy(x=>x.Id).Take(200).Select(x=>new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem(x.SkuCode+" / "+x.Product.ProductName,x.Id.ToString())).ToListAsync(ct);
        model.Locations=await (from l in db.WarehouseLocations.AsNoTracking() join w in db.Warehouses on l.WarehouseId equals w.Id
            where l.IsActive && w.IsActive && l.LocationType=="Level" orderby l.Id
            select new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem(l.LocationCode,l.Id.ToString())).Take(200).ToListAsync(ct);
        model.Balances=await (from b in db.InventoryBalances.AsNoTracking() join lot in db.InventoryLots on b.InventoryLotId equals lot.Id
            where lot.SourceType=="DevelopmentTest" && b.InventoryStatus=="Available" && b.Quantity>0 orderby b.Id descending
            select new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem("Balance "+b.Id+" / "+lot.LotCode+" / Qty "+b.Quantity,b.Id.ToString())).Take(200).ToListAsync(ct);
    }
}
