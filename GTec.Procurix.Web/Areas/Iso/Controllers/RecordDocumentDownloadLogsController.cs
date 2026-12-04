using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace GTec.Procurix.Web.Areas.Iso.Controllers
{
    [Area("Iso")]
    [Authorize(Policy = "Iso.RecordDocuments.View")]
    //[Authorize]
    [Route("Iso/[controller]/[action]")]
    public class RecordDocumentDownloadLogsController : Controller
    {
        private readonly IIsoRecordDocumentDownloadLogService _downloadLogService;

        public RecordDocumentDownloadLogsController(IIsoRecordDocumentDownloadLogService downloadLogService)
        {
            _downloadLogService = downloadLogService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(IsoRecordDocumentDownloadLogListFilterDto filter, CancellationToken cancellationToken)
        {
            var result = await _downloadLogService.GetPagedListAsync(filter, GetCurrentUserId(), cancellationToken);
            ViewBag.Filter = filter;
            return View(result);
        }

        private string? GetCurrentUserId()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier);
        }
    }
}
