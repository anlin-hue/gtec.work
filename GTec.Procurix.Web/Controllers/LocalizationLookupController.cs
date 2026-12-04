using GTec.Application.Localization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GTec.Procurix.Web.Controllers;

[Authorize,Route("Localization/Lookup")]
public sealed class LocalizationLookupController(ILocalizationLookupService lookup) : Controller
{
    [HttpGet("ReceiptSources"),Authorize(Policy="Inventory.Foundation.Manage")]
    public async Task<IActionResult> ReceiptSources(CancellationToken ct) => Json(
        (await lookup.CodeListsAsync(new[] { "INV_RECEIPT_SOURCE_TYPE" },ct)).Where(x=>x.IsActive));
    [HttpGet("Unit/{id:int}"),Authorize(Policy="Masters.Units.View")]
    public async Task<IActionResult> Unit(int id,CancellationToken ct)
    {
        var units=await lookup.UnitsAsync(new[] { id },ct);
        return units.TryGetValue(id,out var unit)?Json(unit):NotFound();
    }
}
