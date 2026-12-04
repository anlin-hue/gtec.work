using System.Security.Claims;
using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Application.Storage.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Iso.Controllers
{
    [Area("Iso")]
    [Authorize]
    //[Authorize]
    [Route("Iso/[controller]/[action]")]
    public class FormDownloadsController : Controller
    {
        private readonly IIsoFormDownloadService _formDownloadService;
        private readonly IFileStorageAppService _fileStorageAppService;

        public FormDownloadsController(
            IIsoFormDownloadService formDownloadService,
            IFileStorageAppService fileStorageAppService)
        {
            _formDownloadService = formDownloadService;
            _fileStorageAppService = fileStorageAppService;
        }

        [HttpGet]
        [Authorize(Policy = "Iso.Library.View")]
        public async Task<IActionResult> Index(IsoFormDownloadListFilterDto filter, CancellationToken cancellationToken)
        {
            var result = await _formDownloadService.GetPagedListAsync(filter, cancellationToken);
            ViewBag.Filter = filter;
            ViewBag.Categories = await _formDownloadService.GetCategoryOptionsAsync(cancellationToken);
            ViewBag.FileExtensions = await _formDownloadService.GetFileExtensionOptionsAsync(cancellationToken);
            return View(result);
        }

        [HttpGet("{documentVersionId:int}")]
        [Authorize(Policy = "Iso.Library.Download")]
        public async Task<IActionResult> Download(int documentVersionId, CancellationToken cancellationToken)
        {
            var file = await _formDownloadService.GetDownloadFileAsync(documentVersionId, cancellationToken);
            if (file == null)
            {
                TempData["IsoFormDownloadError"] = "此標準表單尚未設定可下載的目前有效檔案。";
                return RedirectToAction(nameof(Index), new { key = "iso_04" });
            }

            try
            {
                var result = await _fileStorageAppService.DownloadAsync(
                    file.ObjectName,
                    GetCurrentUserId(),
                    HttpContext.Connection.RemoteIpAddress?.ToString(),
                    Request.Headers.UserAgent.ToString(),
                    cancellationToken);

                await _formDownloadService.WriteDownloadLogAsync(
                    file,
                    GetCurrentUserId(),
                    HttpContext.Connection.RemoteIpAddress?.ToString(),
                    Request.Headers.UserAgent.ToString(),
                    cancellationToken);

                if (!string.IsNullOrWhiteSpace(file.DownloadFileName))
                {
                    result.FileName = file.DownloadFileName;
                }

                return File(result.Content, result.ContentType, result.FileName);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Index), new { key = "iso_04" });
            }
        }

        private string? GetCurrentUserId()
        {
            return User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        }
    }
}
