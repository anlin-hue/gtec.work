using System.Security.Claims;
using GTec.Procurix.Web.Infrastructure.Mvc;
using GTec.Procurix.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace GTec.Procurix.Web.Controllers;

[Authorize]
[Route("PdfViewer")]
public sealed class PdfViewerController : Controller
{
    private readonly PdfPreviewStore _store;
    private readonly ILogger<PdfViewerController> _logger;

    public PdfViewerController(PdfPreviewStore store, ILogger<PdfViewerController> logger)
    {
        _store = store;
        _logger = logger;
    }

    [HttpGet("{token}")]
    public async Task<IActionResult> Index(string token, CancellationToken cancellationToken)
    {
        SetPrivateHeaders();
        try
        {
            var entry = await GetAuthorizedEntryAsync(token, cancellationToken);
            if (entry == null) return NotFound();
            return View(new PdfViewerViewModel
            {
                Token = token,
                FileName = entry.FileName,
                ContentUrl = Url.Action(nameof(Content), new { token })!,
                DownloadUrl = Url.Action(nameof(Download), new { token })!
            });
        }
        catch (Exception ex)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Unavailable(ex);
        }
    }

    [HttpGet("{token}/content")]
    public Task<IActionResult> Content(string token, CancellationToken cancellationToken)
        => ServeAsync(token, download: false, cancellationToken);

    [HttpGet("{token}/download")]
    public Task<IActionResult> Download(string token, CancellationToken cancellationToken)
        => ServeAsync(token, download: true, cancellationToken);

    private async Task<IActionResult> ServeAsync(string token, bool download, CancellationToken cancellationToken)
    {
        SetPrivateHeaders();
        try
        {
            var entry = await GetAuthorizedEntryAsync(token, cancellationToken);
            if (entry == null) return NotFound();
            var stream = await _store.OpenAsync(entry, cancellationToken);
            if (stream == null) return NotFound();
            return download
                ? File(stream, "application/pdf", entry.FileName, enableRangeProcessing: true)
                : File(stream, "application/pdf", enableRangeProcessing: true);
        }
        catch (Exception ex)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Unavailable(ex);
        }
    }

    private Task<PdfPreviewEntry?> GetAuthorizedEntryAsync(string token, CancellationToken cancellationToken)
        => _store.GetAuthorizedAsync(token, User.FindFirstValue(ClaimTypes.NameIdentifier), cancellationToken);

    private void SetPrivateHeaders()
    {
        Response.Headers[HeaderNames.CacheControl] = "private, no-store, max-age=0";
        Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
    }

    private IActionResult Unavailable(Exception error)
    {
        _logger.LogError(error, "PDF preview shared storage or metadata is temporarily unavailable.");
        return StatusCode(StatusCodes.Status503ServiceUnavailable, "PDF 預覽暫時無法讀取，請稍後重試。");
    }
}
