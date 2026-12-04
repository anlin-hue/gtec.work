using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using GTec.Application.Inventory.Lookup;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Inventory.Lookup;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class StockLookupControllerBase(IStockLookupService service, IAuthorizationService authorization) : Controller
{
    protected abstract bool Mobile { get; }
    protected IAuthorizationService LookupAuthorization => authorization;
    private string Root => Mobile ? "/Pwa/StockLookup" : "/Inventory/StockLookup";
    private async Task<IActionResult> Page(string kind, int? id, StockLookupFilter filter, string action = "Search", CancellationToken ct = default)
    {
        var header = id.HasValue ? await service.HeaderAsync(kind, id.Value, ct) : null;
        if (id.HasValue && header == null) return NotFound();
        // OpeningBalances.Trace only requires Foundation.Manage.
        var openingTrace = (await authorization.AuthorizeAsync(User, null, "Inventory.Foundation.Manage")).Succeeded;
        // FormalReceive.Trace additionally checks Capture.Use inside TraceModel.
        var captureTrace = openingTrace && (await authorization.AuthorizeAsync(User, null, "Inventory.Capture.Use")).Succeeded;
        var userKey = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "")));
        return View("~/Views/StockLookup/Index.cshtml", new StockLookupPage(Mobile, kind, id, header,
            await service.OptionsAsync(ct), filter, openingTrace, captureTrace, userKey, Root) { InitialAction = action });
    }
    [HttpGet(""), HttpGet("Index")]
    public virtual async Task<IActionResult> Index([FromQuery] StockLookupFilter filter, CancellationToken ct)
    {
        if (Mobile && !string.IsNullOrWhiteSpace(filter.Q))
        {
            var target = await service.ResolveAsync(filter.Q, ct);
            if (target != null) return LocalRedirect(Root + "/" + target.Kind + "/" + target.Id);
        }
        return await Page("Search", null, filter, ct: ct);
    }
    [HttpGet("Layer/{id:int}")]
    public virtual Task<IActionResult> Layer(int id, [FromQuery] StockLookupFilter filter, CancellationToken ct) => Page("Layer", id, filter, ct: ct);
    [HttpGet("Bin/{id:int}")]
    public virtual Task<IActionResult> Bin(int id, [FromQuery] StockLookupFilter filter, CancellationToken ct) => Page("Bin", id, filter, ct: ct);
    [HttpGet("Item/{id:int}")]
    public virtual Task<IActionResult> Item(int id, [FromQuery] StockLookupFilter filter, CancellationToken ct) => Page("Item", id, filter, ct: ct);
    [HttpGet("Scan")]
    public virtual Task<IActionResult> Scan(CancellationToken ct) => Page("Search", null, new(), "Scan", ct);
    [HttpGet("Recent")]
    public Task<IActionResult> Recent(CancellationToken ct) => Page("Recent", null, new(), "Recent", ct);
    [HttpGet("Resolve")]
    public async Task<IActionResult> Resolve(string? code, CancellationToken ct) => Json(await service.ResolveAsync(code ?? "", ct));
    [HttpGet("Rows")]
    public async Task<IActionResult> Rows(string kind, int? id, string section, [FromQuery] StockLookupFilter filter, CancellationToken ct)
    {
        if (kind is not ("Item" or "Layer" or "Bin" or "Search")) return BadRequest();
        if (section is "Item" or "Layer" or "Bin")
        {
            if (kind == "Layer" && section == "Bin" && id.HasValue)
                return Json(await service.SearchAsync("Bin", filter, id, ct));
            if (kind != "Search") return BadRequest();
            return Json(await service.SearchAsync(section, filter, ct: ct));
        }
        if (!id.HasValue || await service.HeaderAsync(kind, id.Value, ct) == null) return NotFound();
        if (section is "Stock" or "Loose") return Json(await service.LinesAsync(kind, id.Value, filter, section == "Loose", ct));
        if (section == "Transactions") return Json(await service.TransactionsAsync(kind, id.Value, filter, ct));
        if (section == "Movements" && kind == "Bin") return Json(await service.MovementsAsync(id.Value, filter, ct));
        return BadRequest();
    }
    [HttpGet("Label/{kind}/{id:int}")]
    public async Task<IActionResult> Label(string kind, int id, CancellationToken ct)
    {
        if (Mobile || kind is not ("Layer" or "Bin")) return NotFound();
        var header = await service.HeaderAsync(kind, id, ct); if (header == null) return NotFound();
        return View("~/Views/StockLookup/Label.cshtml", header);
    }
}
