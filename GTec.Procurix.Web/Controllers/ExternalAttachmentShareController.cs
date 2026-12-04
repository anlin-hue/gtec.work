using System.Security.Cryptography;
using System.Text;
using GTec.Application.Storage.Interfaces;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;

namespace GTec.Procurix.Web.Controllers;

[AllowAnonymous]
[Route("s")]
public sealed class ExternalAttachmentShareController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IFileStorageAppService _fileStorage;
    private readonly ILogger<ExternalAttachmentShareController> _logger;
    private readonly IConfiguration _configuration;

    public ExternalAttachmentShareController(ApplicationDbContext db, IFileStorageAppService fileStorage, ILogger<ExternalAttachmentShareController> logger, IConfiguration configuration)
    {
        _db = db;
        _fileStorage = fileStorage;
        _logger = logger;
        _configuration = configuration;
    }

    [HttpGet("{token}")]
    public async Task<IActionResult> Index(string token, CancellationToken cancellationToken)
    {
        var canonicalRedirect = RedirectToCanonicalShareHostIfNeeded();
        if (canonicalRedirect != null) return canonicalRedirect;

        var share = await FindValidShareAsync(token, cancellationToken);
        if (share == null) return PublicError("此附件分享連結不存在、已失效或已超過使用限制。", StatusCodes.Status404NotFound);

        var file = share.FileMaster;
        var isPdf = NormalizeExtension(file.FileExtension) == ".pdf";

        var isLineInAppBrowser = IsLineInAppBrowser();

        // 一般瀏覽器、Email 及其他應用程式開啟非 PDF 短連結時，
        // 直接回傳檔案內容，讓系統交由 Word／Excel／WPS 等相容程式處理。
        // 只有 LINE 內建瀏覽器顯示引導頁，避免 LINE 直接攔截並顯示「不支援檔案下載」。
        if (!isPdf && !isLineInAppBrowser)
        {
            return RedirectToAction(nameof(Content), new { token });
        }

        return View(new ExternalAttachmentShareViewModel
        {
            Token = token,
            FileName = SafeDownloadName(string.IsNullOrWhiteSpace(file.DisplayName) ? file.OriginalFileName : file.DisplayName, file.FileExtension),
            Extension = NormalizeExtension(file.FileExtension),
            ContentType = NormalizeContentType(file.ContentType, file.FileExtension),
            FileSizeBytes = file.FileSizeBytes,
            ExpiresAt = share.ExpiresAt,
            IsPdf = isPdf,
            IsLineInAppBrowser = isLineInAppBrowser
        });
    }

    [HttpGet("{token}/content")]
    public async Task<IActionResult> Content(string token, CancellationToken cancellationToken)
    {
        var canonicalRedirect = RedirectToCanonicalShareHostIfNeeded();
        if (canonicalRedirect != null) return canonicalRedirect;

        var share = await FindValidShareAsync(token, cancellationToken);
        if (share == null) return NotFound();
        try
        {
            var result = await _fileStorage.ReadAsync(share.FileMaster.ObjectName, cancellationToken);
            await RegisterAccessAsync(share, cancellationToken);
            Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
            Response.Headers[HeaderNames.CacheControl] = "private, no-store, max-age=0";
            var name = SafeDownloadName(share.FileMaster.OriginalFileName, share.FileMaster.FileExtension);
            var disposition = new ContentDispositionHeaderValue("inline") { FileName = "attachment" + NormalizeExtension(share.FileMaster.FileExtension), FileNameStar = name };
            Response.Headers[HeaderNames.ContentDisposition] = disposition.ToString();
            return new FileStreamResult(result.Content, NormalizeContentType(share.FileMaster.ContentType, share.FileMaster.FileExtension)) { EnableRangeProcessing = true };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "External attachment content failed. ShareId: {ShareId}", share.Id);
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    [HttpGet("{token}/download")]
    public async Task<IActionResult> Download(string token, CancellationToken cancellationToken)
    {
        var canonicalRedirect = RedirectToCanonicalShareHostIfNeeded();
        if (canonicalRedirect != null) return canonicalRedirect;

        var share = await FindValidShareAsync(token, cancellationToken);
        if (share == null) return PublicError("此附件分享連結不存在、已失效或已超過使用限制。", StatusCodes.Status404NotFound);
        try
        {
            var result = await _fileStorage.ReadAsync(share.FileMaster.ObjectName, cancellationToken);
            await RegisterAccessAsync(share, cancellationToken);
            Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
            Response.Headers[HeaderNames.CacheControl] = "private, no-store, max-age=0";
            return File(result.Content, NormalizeContentType(share.FileMaster.ContentType, share.FileMaster.FileExtension), SafeDownloadName(share.FileMaster.OriginalFileName, share.FileMaster.FileExtension), enableRangeProcessing: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "External attachment download failed. ShareId: {ShareId}", share.Id);
            return PublicError("附件暫時無法下載，請稍後再試。", StatusCodes.Status503ServiceUnavailable);
        }
    }

    private bool IsLineInAppBrowser()
    {
        var userAgent = Request.Headers.UserAgent.ToString();
        return !string.IsNullOrWhiteSpace(userAgent)
            && (userAgent.Contains(" Line/", StringComparison.OrdinalIgnoreCase)
                || userAgent.StartsWith("Line/", StringComparison.OrdinalIgnoreCase)
                || userAgent.Contains("LIFF", StringComparison.OrdinalIgnoreCase));
    }

    private IActionResult? RedirectToCanonicalShareHostIfNeeded()
    {
        const string baseUrl = "https://share.gtecsi.com.tw";
        if (string.IsNullOrWhiteSpace(baseUrl) || !Uri.TryCreate(baseUrl, UriKind.Absolute, out var canonicalBase))
        {
            return null;
        }

        if (string.Equals(Request.Host.Host, canonicalBase.Host, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var target = new UriBuilder(canonicalBase)
        {
            Path = Request.Path,
            Query = Request.QueryString.HasValue ? Request.QueryString.Value![1..] : string.Empty
        };
        return RedirectPermanentPreserveMethod(target.Uri.AbsoluteUri);
    }

    private async Task<GTec.Domain.Entities.AttachmentExternalShare?> FindValidShareAsync(string token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 100) return null;
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        var now = DateTime.UtcNow;
        return await _db.AttachmentExternalShares.Include(x => x.FileMaster)
            .FirstOrDefaultAsync(x => x.TokenHash == hash && x.IsEnabled && x.RevokedAt == null && x.ExpiresAt > now
                && (x.MaxAccessCount == null || x.AccessCount < x.MaxAccessCount)
                && x.FileMaster.IsActive && x.FileMaster.IsDownloadable, cancellationToken);
    }

    private async Task RegisterAccessAsync(GTec.Domain.Entities.AttachmentExternalShare share, CancellationToken cancellationToken)
    {
        share.AccessCount += 1;
        share.LastAccessedAt = DateTime.UtcNow;
        share.LastAccessIpAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _db.SaveChangesAsync(cancellationToken);
    }

    private IActionResult PublicError(string message, int statusCode)
    {
        Response.StatusCode = statusCode;
        ViewData["ExternalShareError"] = message;
        return View("Error");
    }

    private static string NormalizeContentType(string? contentType, string? extension)
    {
        var ext = NormalizeExtension(extension);
        return ext switch
        {
            ".pdf" => "application/pdf", ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".gif" => "image/gif", ".webp" => "image/webp",
            ".txt" or ".log" or ".md" => "text/plain; charset=utf-8", ".csv" => "text/csv; charset=utf-8",
            ".doc" => "application/msword", ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xls" => "application/vnd.ms-excel", ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".ppt" => "application/vnd.ms-powerpoint", ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            ".zip" => "application/zip", ".rar" => "application/vnd.rar", ".7z" => "application/x-7z-compressed",
            _ => string.IsNullOrWhiteSpace(contentType) || contentType.Contains("html", StringComparison.OrdinalIgnoreCase) || contentType.Contains("svg", StringComparison.OrdinalIgnoreCase)
                ? "application/octet-stream" : contentType.Split(';', 2)[0].Trim()
        };
    }

    private static string NormalizeExtension(string? extension) => string.IsNullOrWhiteSpace(extension) ? string.Empty : extension.StartsWith('.') ? extension.ToLowerInvariant() : $".{extension.ToLowerInvariant()}";
    private static string SafeDownloadName(string? fileName, string? extension)
    {
        var safe = Path.GetFileName(string.IsNullOrWhiteSpace(fileName) ? "attachment" : fileName).Replace("\r", string.Empty).Replace("\n", string.Empty);
        var ext = NormalizeExtension(extension);
        return string.IsNullOrWhiteSpace(Path.GetExtension(safe)) && !string.IsNullOrWhiteSpace(ext) ? safe + ext : safe;
    }
}
