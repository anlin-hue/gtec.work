using System.Security.Claims;
using GTec.Application.Inventory;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Inventory;
using GTec.Procurix.Web.Areas.Inventory.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
namespace GTec.Procurix.Web.Areas.Inventory.Controllers;

[Area("Inventory"), Authorize(Policy="Inventory.Foundation.Manage"), Route("Inventory/WarehouseBins")]
public sealed class WarehouseBinsController(IWarehouseBinService service, ApplicationDbContext db, IStringLocalizer<InventoryResource> text, ILogger<WarehouseBinsController> logger) : Controller
{
    private string? Actor => User.FindFirstValue(ClaimTypes.NameIdentifier);
    [HttpGet("")] public async Task<IActionResult> Index(string? q, bool retired=false, int page=1, int pageSize=20, string sort="BinCode", bool descending=false, string? binNumber=null, CancellationToken ct=default)
    {
        var keyword = (q ?? "").Trim();
        keyword = keyword[..Math.Min(keyword.Length, 150)];
        if (binNumber != null)
        {
            binNumber = binNumber.Trim();
            try { keyword = binNumber.Length == 0 ? "" : await service.NormalizeCodeNumberAsync(binNumber, ct); }
            catch (InventoryStorageException ex) { return BadRequest(text["Capture.Validation." + ex.Code, ex.Arguments].Value); }
        }
        var result = await service.SearchPageAsync(keyword, retired, page, pageSize, sort, descending, ct,
            exactBinCode: !string.IsNullOrEmpty(binNumber));
        return View(new WarehouseBinListViewModel {
            BaseUrl = "/Inventory/WarehouseBins", Keyword = keyword, BinNumber = binNumber, IncludeRetired = retired,
            Page = result.Page, PageSize = result.PageSize, TotalCount = result.TotalCount,
            Sort = result.Sort, Descending = result.Descending, Items = result.Items
        });
    }
    [HttpGet("Locations")] public async Task<IActionResult> Locations(string? q,CancellationToken ct) => Json(await
        db.WarehouseLocations.AsNoTracking().Where(l=>l.IsActive&&l.LocationType=="Level"&&db.Warehouses.Any(w=>w.Id==l.WarehouseId&&w.IsActive)
            &&(q==null||l.LocationCode.Contains(q)||l.LocationName.Contains(q))).OrderBy(l=>l.LocationCode).Take(200)
            .Select(l=>new {l.Id,code=l.LocationCode,name=l.LocationName}).ToListAsync(ct));
    [HttpGet("History/{id:int}")] public async Task<IActionResult> History(int id,CancellationToken ct) => Json(await service.HistoryAsync(id,ct));
    [HttpPost("Create"),ValidateAntiForgeryToken] public Task<IActionResult> Create([FromBody]CreateWarehouseBinRequest input,CancellationToken ct) => Execute(()=>service.CreateAsync(input,Actor,ct));
    [HttpPost("{actionName}/{id:int}"),ValidateAntiForgeryToken]
    public Task<IActionResult> Change(string actionName,int id,[FromBody]WarehouseBinChange input,CancellationToken ct) => Execute(()=>actionName switch {
        "Edit"=>service.EditAsync(id,input,Actor,ct),"Move"=>service.MoveAsync(id,input,Actor,ct),
        "Retire"=>service.RetireAsync(id,input,Actor,ct),"Reactivate"=>service.ReactivateAsync(id,input,Actor,ct),
        _=>throw new InventoryStorageException("Input")});
    private async Task<IActionResult> Execute(Func<Task<GTec.Domain.Entities.WarehouseBin>> action)
    {
        if(!ModelState.IsValid)return BadRequest(new {code="Input",message=text["Capture.Validation.Input"].Value});
        try { var bin=await action(); return Json(new {bin.Id,version=Convert.ToBase64String(bin.RowVersion)}); }
        catch(InventoryStorageException ex) {return StatusCode(ex.Code=="ConcurrencyConflict"?409:400,new {code=ex.Code,message=text["Capture.Validation."+ex.Code,ex.Arguments].Value});}
        catch(Exception ex) when(ex is not OperationCanceledException) {logger.LogWarning(ex,"Bin operation failed {Trace}",HttpContext.TraceIdentifier);return BadRequest(new {code="OperationFailed",message=text["Capture.Validation.OperationFailed"].Value});}
    }
}
