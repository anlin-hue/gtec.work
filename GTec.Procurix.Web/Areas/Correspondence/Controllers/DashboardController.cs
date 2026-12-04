using GTec.Procurix.Web.Models.DocumentDashboards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Correspondence.Controllers;
[Area("Correspondence")]
[Authorize]
[Route("Correspondence/[controller]/[action]")]
public sealed class DashboardController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        // 651 has navigation only: no correspondence data source or formal workflow exists.
        // Do not fabricate aggregates, search results or links to unimplemented business actions.
        return View(new ModuleDashboardViewModel
        {
            Module = "Correspondence", TitleKey = "Dashboard.CorrespondenceTitle", EmptyKey = "Dashboard.Empty.Correspondence",
            UnavailableKey = "Dashboard.CorrespondenceUnavailable", LandingUrl = Url.Action(nameof(Index))!
        });
    }
}
