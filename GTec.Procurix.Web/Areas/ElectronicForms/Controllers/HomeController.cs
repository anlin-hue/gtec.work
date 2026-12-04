using GTec.Procurix.Web.Infrastructure.DocumentDashboards;
using GTec.Procurix.Web.Models.DocumentDashboards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.ElectronicForms.Controllers;
[Area("ElectronicForms")]
[Authorize]
public sealed class HomeController(ModuleDashboardQuery query) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(FormDashboardFilter filter, CancellationToken cancellationToken)
    {
        var model = await query.FormsAsync(filter, Url.Action(nameof(Index))!, cancellationToken);
        foreach (var row in model.Rows)
            row.DetailUrl = Url.Action("Details", "PaymentRequests", new { area = "ElectronicForms", id = row.Id, returnUrl = model.Url() });
        return View(model);
    }
}
