using System.Security.Claims;
using GTec.Procurix.Web.Infrastructure.DocumentDashboards;
using GTec.Procurix.Web.Models.DocumentDashboards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Iso.Controllers;
[Area("Iso")]
[Authorize]
[Route("Iso/[controller]/[action]")]
public sealed class DashboardController(ModuleDashboardQuery query, IAuthorizationService authorization) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(IsoDashboardFilter filter, CancellationToken cancellationToken)
    {
        var library = (await authorization.AuthorizeAsync(User, null, "Iso.Library.View")).Succeeded;
        var manage = (await authorization.AuthorizeAsync(User, null, "Iso.Documents.View")).Succeeded;
        var records = (await authorization.AuthorizeAsync(User, null, "Iso.RecordDocuments.View")).Succeeded;
        if (!library && !records && !manage) return Forbid();
        var model = await query.IsoAsync(filter, Url.Action(nameof(Index))!, library, manage, records, User.FindFirstValue(ClaimTypes.NameIdentifier), cancellationToken);
        foreach (var row in model.Rows)
        {
            var controller = row.Kind == "IsoRecord" ? "RecordDocuments" : row.Kind == "IsoForm" ? "Forms" : "Documents";
            row.DetailUrl = Url.Action("Details", controller, new { area = "Iso", id = row.Id, returnUrl = model.Url() });
        }
        return View(model);
    }
}
