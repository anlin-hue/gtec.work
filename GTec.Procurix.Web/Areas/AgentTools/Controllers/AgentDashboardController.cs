using GTec.Application.AgentTools;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.AgentTools.Controllers;

[Area("AgentTools")]
[Authorize(Policy = VendorDiscoveryConstants.Permission)]
public sealed class AgentDashboardController(IVendorDiscoveryService service) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewBag.Enabled = (await service.GetSettingsAsync(cancellationToken)).Enabled;
        return View();
    }
}
