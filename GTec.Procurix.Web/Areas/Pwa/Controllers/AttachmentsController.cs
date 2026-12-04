using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using GTec.Application.Storage.Interfaces;
using GTec.Application.Documents;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Pwa.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using Microsoft.AspNetCore.WebUtilities;

namespace GTec.Procurix.Web.Areas.Pwa.Controllers;

[Area("Pwa")]
[Authorize]
[Route("Pwa/Attachments")]
public sealed class AttachmentsController : Controller
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".avif" };

    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    { ".txt", ".csv", ".log", ".md" };

    private readonly ApplicationDbContext _db;
    private readonly IFileStorageAppService _fileStorage;
    private readonly ILogger<AttachmentsController> _logger;
    private readonly IConfiguration _configuration;
    private readonly IAuthorizationService _authorizationService;
    private readonly IInternalDocumentAccessService _internalDocumentAccessService;

    public AttachmentsController(
        ApplicationDbContext db,
        IFileStorageAppService fileStorage,
        ILogger<AttachmentsController> logger,
        IConfiguration configuration,
        IAuthorizationService authorizationService,
        IInternalDocumentAccessService internalDocumentAccessService)
    {
        _db = db;
        _fileStorage = fileStorage;
        _logger = logger;
        _configuration = configuration;
        _authorizationService = authorizationService;
        _internalDocumentAccessService = internalDocumentAccessService;
    }

    [HttpGet("{id:int}/Info")]
    public async Task<IActionResult> Info(int id, CancellationToken cancellationToken)
    {
        var file = await FindAuthorizedFileAsync(id, cancellationToken);
        if (file == null)
        {
            return NotFound(new { message = "找不到附件，或您沒有存取權限。" });
        }

        return Json(BuildInfo(file));
    }

    [HttpGet("{id:int}/Download")]
    public async Task<IActionResult> Download(int id, CancellationToken cancellationToken)
    {
        var file = await FindAuthorizedFileAsync(id, cancellationToken);
        if (file == null)
        {
            return NotFoundView("找不到附件，或您沒有存取權限。");
        }

        try
        {
            var result = await _fileStorage.DownloadAsync(
                file.ObjectName,
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                Request.Headers.UserAgent.ToString(),
                cancellationToken);

            Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
            Response.Headers[HeaderNames.CacheControl] = "private, no-store, max-age=0";
            return new FileStreamResult(result.Content, NormalizeContentType(file.ContentType, file.FileExtension))
            {
                FileDownloadName = SafeDownloadName(file.OriginalFileName, file.FileExtension),
                EnableRangeProcessing = true
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status408RequestTimeout);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "PWA attachment download failed. FileMasterId: {FileMasterId}", id);
            return ErrorView("附件下載失敗，請確認網路連線後再試一次。");
        }
    }

    [HttpGet("{id:int}/Content")]
    public async Task<IActionResult> Content(int id, CancellationToken cancellationToken)
    {
        var file = await FindAuthorizedFileAsync(id, cancellationToken);
        if (file == null)
        {
            return NotFound();
        }

        try
        {
            var result = await _fileStorage.ReadAsync(file.ObjectName, cancellationToken);
            var contentType = NormalizeContentType(file.ContentType, file.FileExtension);
            Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
            Response.Headers[HeaderNames.CacheControl] = "private, no-store, max-age=0";

            // HTML / SVG are never eligible for inline preview. For safe binary/text
            // formats use RFC 5987 filename*=UTF-8 so Chinese names do not produce
            // an invalid Content-Disposition header in iOS or Chromium PDF viewers.
            var safeName = SafeDownloadName(file.OriginalFileName, file.FileExtension);
            var disposition = new ContentDispositionHeaderValue("inline")
            {
                FileName = "attachment" + NormalizeExtension(file.FileExtension),
                FileNameStar = safeName
            };
            Response.Headers[HeaderNames.ContentDisposition] = disposition.ToString();

            return new FileStreamResult(result.Content, contentType)
            {
                EnableRangeProcessing = true
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "PWA attachment preview content failed. FileMasterId: {FileMasterId}", id);
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    [HttpGet("{id:int}/Preview")]
    public async Task<IActionResult> Preview(int id, string? returnUrl, CancellationToken cancellationToken)
    {
        var file = await FindAuthorizedFileAsync(id, cancellationToken);
        if (file == null)
        {
            return NotFoundView("找不到附件，或您沒有存取權限。");
        }

        var model = BuildInfo(file);
        ViewData["ReturnUrl"] = IsLocalPwaUrl(returnUrl) ? returnUrl : Url.Action("Index", "Home", new { area = "Pwa" });
        return View(model);
    }


    [HttpPost("{id:int}/ExternalShare")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateExternalShare(int id, CancellationToken cancellationToken)
    {
        var file = await FindAuthorizedFileAsync(id, cancellationToken);
        if (file == null)
        {
            return NotFound(new { message = "找不到附件，或您沒有存取權限。" });
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(16));
        var tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        var expiresAt = DateTime.UtcNow.AddDays(7);

        _db.AttachmentExternalShares.Add(new GTec.Domain.Entities.AttachmentExternalShare
        {
            FileMasterId = file.Id,
            TokenHash = tokenHash,
            CreatedByUserId = userId,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = expiresAt,
            IsEnabled = true,
            AccessCount = 0
        });
        await _db.SaveChangesAsync(cancellationToken);

        const string externalBaseUrl = "https://share.gtecsi.com.tw";
        var relativeSharePath = Url.Action(
            action: "Index",
            controller: "ExternalAttachmentShare",
            values: new { token }) ?? $"/s/{Uri.EscapeDataString(token)}";
        var shareUrl = $"{externalBaseUrl}{relativeSharePath}";

        return Json(new CreateExternalAttachmentShareResponse
        {
            FileName = string.IsNullOrWhiteSpace(file.DisplayName) ? file.OriginalFileName : file.DisplayName!,
            ShareUrl = shareUrl ?? string.Empty,
            ExpiresAt = expiresAt
        });
    }

    [HttpGet("{id:int}/AutoShareTest")]
    public async Task<IActionResult> AutoShareTest(int id, string? returnUrl, CancellationToken cancellationToken)
    {
        var file = await FindAuthorizedFileAsync(id, cancellationToken);
        if (file == null)
        {
            return NotFoundView("找不到附件，或您沒有存取權限。");
        }

        var model = BuildInfo(file);
        ViewData["ReturnUrl"] = IsLocalPwaUrl(returnUrl) ? returnUrl : Url.Action("Preview", "Attachments", new { area = "Pwa", id });
        return View(model);
    }

    private async Task<GTec.Domain.Entities.FileMaster?> FindAuthorizedFileAsync(int id, CancellationToken cancellationToken)
    {
        var file = await _db.FileMasters
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id && x.IsActive && x.IsDownloadable, cancellationToken);
        if (file == null)
        {
            return null;
        }

        var isPublishedAnnouncement = file.ModuleCode == "HOME"
            && file.ReferenceType == "HOME_ANNOUNCEMENT"
            && file.FileCategory == "announcement-attachment"
            && await _db.HomeAnnouncements.AsNoTracking()
                .AnyAsync(a => a.Id.ToString() == file.ReferenceId && a.IsActive && a.IsPublished, cancellationToken);
        if (isPublishedAnnouncement)
        {
            return file;
        }

        var canDownloadInternalDocuments = (await _authorizationService.AuthorizeAsync(
            User, resource: null, policyName: "Documents.Documents.Download")).Succeeded;
        if (canDownloadInternalDocuments)
        {
            var internalDocumentId = await _db.InternalDocumentVersions.AsNoTracking()
                .Where(v => v.FileMasterId == id
                    && v.DeletedAt == null
                    && v.Document.DeletedAt == null
                    && v.Document.IsActive
                    && v.Document.Status == "Published"
                    && (v.Document.CurrentVersionId == v.Id
                        || (v.Document.DocumentType == InternalDocumentConstants.SopSupport && v.Status == "Published")))
                .Select(v => (int?)v.DocumentId)
                .FirstOrDefaultAsync(cancellationToken);

            if (internalDocumentId.HasValue
                && (await _authorizationService.AuthorizeAsync(User, null, "Documents.Documents.View")).Succeeded
                && await _internalDocumentAccessService.CanViewAsync(internalDocumentId.Value, User.FindFirstValue(ClaimTypes.NameIdentifier), cancellationToken)
                && await _internalDocumentAccessService.CanDownloadAsync(
                    internalDocumentId.Value,
                    User.FindFirstValue(ClaimTypes.NameIdentifier),
                    cancellationToken))
            {
                return file;
            }
        }

        var canDownloadIsoLibrary = (await _authorizationService.AuthorizeAsync(
            User, resource: null, policyName: "Iso.Library.Download")).Succeeded;
        if (canDownloadIsoLibrary)
        {
            var isIsoLibraryFile = await _db.IsoDocumentVersions.AsNoTracking()
                .AnyAsync(v => v.FileMasterId == id
                    && v.DeletedAt == null
                    && v.Status == "Published"
                    && v.Document.IsActive
                    && v.Document.Status == "Published", cancellationToken);
            if (isIsoLibraryFile)
            {
                return file;
            }
        }

        var canViewIsoRecords = (await _authorizationService.AuthorizeAsync(
            User, resource: null, policyName: "Iso.RecordDocuments.View")).Succeeded;
        if (canViewIsoRecords)
        {
            var isIsoRecordFile = await _db.IsoRecordDocumentVersions.AsNoTracking()
                .AnyAsync(v => v.FileMasterId == id
                    && v.DeletedAt == null
                    && v.RecordDocument.IsActive, cancellationToken);
            if (isIsoRecordFile)
            {
                return file;
            }
        }

        return null;
    }

    private PwaAttachmentInfoViewModel BuildInfo(GTec.Domain.Entities.FileMaster file)
    {
        var kind = GetPreviewKind(file.FileExtension, file.ContentType);
        return new PwaAttachmentInfoViewModel
        {
            Id = file.Id,
            FileName = string.IsNullOrWhiteSpace(file.DisplayName) ? file.OriginalFileName : file.DisplayName!,
            Extension = NormalizeExtension(file.FileExtension),
            ContentType = NormalizeContentType(file.ContentType, file.FileExtension),
            FileSizeBytes = file.FileSizeBytes,
            UpdatedAt = file.UpdatedAt ?? file.CreatedAt,
            CanPreview = kind != "none",
            PreviewKind = kind,
            DownloadUrl = Url.Action(nameof(Download), new { id = file.Id })!,
            PreviewUrl = Url.Action(nameof(Preview), new { id = file.Id })!,
            OpenUrl = Url.Action(nameof(Download), new { id = file.Id })!
        };
    }

    private static string GetPreviewKind(string? extension, string? contentType)
    {
        var ext = NormalizeExtension(extension);
        if (ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase) || contentType?.Equals("application/pdf", StringComparison.OrdinalIgnoreCase) == true) return "pdf";
        if (ImageExtensions.Contains(ext) && !ext.Equals(".svg", StringComparison.OrdinalIgnoreCase)) return "image";
        if (TextExtensions.Contains(ext) && !string.Equals(contentType, "text/html", StringComparison.OrdinalIgnoreCase)) return "text";
        return "none";
    }

    private static string NormalizeContentType(string? contentType, string? extension)
    {
        var ext = NormalizeExtension(extension);
        return ext switch
        {
            ".pdf" => "application/pdf",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".bmp" => "image/bmp",
            ".avif" => "image/avif",
            ".txt" or ".log" or ".md" => "text/plain; charset=utf-8",
            ".csv" => "text/csv; charset=utf-8",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xls" => "application/vnd.ms-excel",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".ppt" => "application/vnd.ms-powerpoint",
            ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            ".zip" => "application/zip",
            ".rar" => "application/vnd.rar",
            ".7z" => "application/x-7z-compressed",
            _ => string.IsNullOrWhiteSpace(contentType)
                 || contentType.Contains("html", StringComparison.OrdinalIgnoreCase)
                 || contentType.Contains("svg", StringComparison.OrdinalIgnoreCase)
                    ? "application/octet-stream"
                    : contentType.Split(';', 2)[0].Trim()
        };
    }

    private static string NormalizeExtension(string? extension)
    {
        if (string.IsNullOrWhiteSpace(extension)) return string.Empty;
        return extension.StartsWith('.') ? extension.ToLowerInvariant() : $".{extension.ToLowerInvariant()}";
    }

    private static string SafeDownloadName(string? fileName, string? extension)
    {
        var safe = Path.GetFileName(string.IsNullOrWhiteSpace(fileName) ? "attachment" : fileName)
            .Replace("\r", string.Empty).Replace("\n", string.Empty);
        var ext = NormalizeExtension(extension);
        return string.IsNullOrWhiteSpace(Path.GetExtension(safe)) && !string.IsNullOrWhiteSpace(ext) ? safe + ext : safe;
    }

    private bool IsLocalPwaUrl(string? returnUrl) => !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl) && returnUrl.StartsWith("/Pwa", StringComparison.OrdinalIgnoreCase);

    private IActionResult NotFoundView(string message)
    {
        Response.StatusCode = StatusCodes.Status404NotFound;
        ViewData["AttachmentError"] = message;
        return View("Error");
    }

    private IActionResult ErrorView(string message)
    {
        Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        ViewData["AttachmentError"] = message;
        return View("Error");
    }
}
