using GTec.Application.Iso;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Iso.Controllers
{
    [Area("Iso")]
    [Authorize(Policy = "Iso.RecordDocuments.View")]
    //[Authorize]
    [Route("Iso/[controller]/[action]")]
    public class RecordDashboardController : Controller
    {
        private readonly IIsoRecordDashboardService _dashboardService;

        public RecordDashboardController(IIsoRecordDashboardService dashboardService)
        {
            _dashboardService = dashboardService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var model = await _dashboardService.GetDashboardAsync(cancellationToken);
            return View(model);
        }
    }
}
