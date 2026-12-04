using System.IO;
using System.Net.Mime;
using System.Security.Claims;
using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Procurix.Web.Areas.Pwa.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace GTec.Procurix.Web.Areas.Pwa.Controllers;

[Area("Pwa")]
[Authorize]
public sealed class IsoController : Controller
{
    private const int BatchSize = 12;

    private readonly IIsoDashboardService _dashboardService;
    private readonly IIsoDocumentService _documentService;
    private readonly IIsoDocumentVersionService _documentVersionService;
    private readonly IIsoFormDownloadService _formDownloadService;
    private readonly IIsoRecordDocumentService _recordDocumentService;
    private readonly IIsoRecordDocumentDownloadService _recordDownloadService;
    private readonly IAuthorizationService _authorizationService;
    private readonly IFileStorageAppService _fileStorageAppService;

    public IsoController(
        IIsoDashboardService dashboardService,
        IIsoDocumentService documentService,
        IIsoDocumentVersionService documentVersionService,
        IIsoFormDownloadService formDownloadService,
        IIsoRecordDocumentService recordDocumentService,
        IIsoRecordDocumentDownloadService recordDownloadService,
        IAuthorizationService authorizationService,
        IFileStorageAppService fileStorageAppService)
    {
        _dashboardService = dashboardService;
        _documentService = documentService;
        _documentVersionService = documentVersionService;
        _formDownloadService = formDownloadService;
        _recordDocumentService = recordDocumentService;
        _recordDownloadService = recordDownloadService;
        _authorizationService = authorizationService;
        _fileStorageAppService = fileStorageAppService;
    }

    [HttpGet("/Pwa/Iso")]
    public async Task<IActionResult> Index(string? tab = null, CancellationToken cancellationToken = default)
    {
        var canViewLibrary = await HasPolicyAsync("Iso.Library.View");
        var canViewRecords = await HasPolicyAsync("Iso.RecordDocuments.View");
        if (!canViewLibrary && !canViewRecords)
        {
            return Forbid();
        }

        var canManageIsoDocuments = await HasPolicyAsync("Iso.Documents.View");
        var dashboard = canViewLibrary
            ? await _dashboardService.GetDashboardAsync(publishedOnly: !canManageIsoDocuments, cancellationToken: cancellationToken)
            : new IsoDashboardDto();

        return View(new PwaIsoCenterViewModel
        {
            CanViewLibrary = canViewLibrary,
            CanViewRecords = canViewRecords,
            CanDownloadLibrary = await HasPolicyAsync("Iso.Library.Download"),
            CanManageIsoDocuments = canManageIsoDocuments,
            Summary = dashboard.Summary,
            InitialTab = ResolveInitialTab(tab, canViewLibrary, canViewRecords)
        });
    }

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpGet("/Pwa/Iso/Documents/Items")]
    public async Task<IActionResult> DocumentItems(string? keyword, int page = 1, CancellationToken cancellationToken = default)
    {
        if (!await HasPolicyAsync("Iso.Library.View"))
        {
            return Forbid();
        }

        page = Math.Max(1, page);
        var result = await _documentService.GetPagedListAsync(new IsoDocumentListFilterDto
        {
            Keyword = keyword,
            Status = "Published",
            IsActive = true,
            PageIndex = page,
            PageSize = BatchSize,
            SortField = "DocumentCode",
            SortDirection = "asc"
        }, cancellationToken);

        ViewBag.CanDownload = await HasPolicyAsync("Iso.Library.Download");
        return PartialView("_DocumentItems", result);
    }

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpGet("/Pwa/Iso/Forms/Items")]
    public async Task<IActionResult> FormItems(string? keyword, int page = 1, CancellationToken cancellationToken = default)
    {
        if (!await HasPolicyAsync("Iso.Library.View"))
        {
            return Forbid();
        }

        page = Math.Max(1, page);
        var result = await _formDownloadService.GetPagedListAsync(new IsoFormDownloadListFilterDto
        {
            Keyword = keyword,
            PageIndex = page,
            PageSize = BatchSize,
            SortField = "DocumentCode",
            SortDirection = "asc"
        }, cancellationToken);

        ViewBag.CanDownload = await HasPolicyAsync("Iso.Library.Download");
        return PartialView("_FormItems", result);
    }

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpGet("/Pwa/Iso/Records/Items")]
    public async Task<IActionResult> RecordItems(string? keyword, int page = 1, CancellationToken cancellationToken = default)
    {
        if (!await HasPolicyAsync("Iso.RecordDocuments.View"))
        {
            return Forbid();
        }

        page = Math.Max(1, page);
        var result = await _recordDocumentService.GetPagedListAsync(new IsoRecordDocumentListFilterDto
        {
            Keyword = keyword,
            IsActive = true,
            PageIndex = page,
            PageSize = BatchSize,
            SortField = "RecordDate",
            SortDirection = "desc"
        }, User.FindFirstValue(ClaimTypes.NameIdentifier), cancellationToken);

        return PartialView("_RecordItems", result);
    }

    // Compatibility routes: ISO files must never stream directly from this controller.
    // Every entry point is redirected into the shared PWA attachment viewer.
    [HttpGet("/Pwa/Iso/Documents/{id:int}/OpenLatest")]
    public async Task<IActionResult> OpenLatestDocument(int id, CancellationToken cancellationToken = default)
    {
        if (!await HasPolicyAsync("Iso.Library.Download"))
        {
            return Forbid();
        }

        var file = await _documentVersionService.GetCurrentDownloadFileAsync(id, cancellationToken);
        return file == null
            ? NotFound()
            : RedirectToPwaAttachmentPreview(file.FileMasterId);
    }

    [HttpGet("/Pwa/Iso/Forms/{id:int}/OpenLatest")]
    public async Task<IActionResult> OpenLatestForm(int id, CancellationToken cancellationToken = default)
    {
        if (!await HasPolicyAsync("Iso.Library.Download"))
        {
            return Forbid();
        }

        var file = await _documentVersionService.GetCurrentDownloadFileAsync(id, cancellationToken);
        return file == null
            ? NotFound()
            : RedirectToPwaAttachmentPreview(file.FileMasterId);
    }

    [HttpGet("/Pwa/Iso/Records/{id:int}/OpenLatest")]
    public async Task<IActionResult> OpenLatestRecord(int id, CancellationToken cancellationToken = default)
    {
        if (!await HasPolicyAsync("Iso.RecordDocuments.View"))
        {
            return Forbid();
        }

        var file = await _recordDownloadService.DownloadAsync(
            id,
            null,
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString(),
            cancellationToken);

        await file.File.Content.DisposeAsync();
        return RedirectToPwaAttachmentPreview(file.FileMasterId);
    }

    private IActionResult RedirectToPwaAttachmentPreview(int fileMasterId)
    {
        return Redirect($"/Pwa/Attachments/{fileMasterId}/Preview?returnUrl={Uri.EscapeDataString("/Pwa/Iso")}");
    }

    private static string ResolveInitialTab(string? tab, bool canViewLibrary, bool canViewRecords)
    {
        var normalized = tab?.Trim().ToLowerInvariant();

        return normalized switch
        {
            "documents" when canViewLibrary => "documents",
            "forms" when canViewLibrary => "forms",
            "records" when canViewRecords => "records",
            _ => "overview"
        };
    }

    private async Task<bool> HasPolicyAsync(string policy)
    {
        return (await _authorizationService.AuthorizeAsync(User, resource: null, policyName: policy)).Succeeded;
    }

    private IActionResult BuildOpenFileResult(Stream content, string? downloadFileName, string? contentType)
    {
        var extension = NormalizeExtension(Path.GetExtension(downloadFileName));
        var normalizedContentType = NormalizeContentType(contentType, extension);
        var safeName = SafeDownloadName(downloadFileName, extension);

        Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
        Response.Headers[HeaderNames.CacheControl] = "private, no-store, max-age=0";

        if (string.Equals(extension, ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            var disposition = new ContentDispositionHeaderValue("inline")
            {
                FileName = "preview.pdf",
                FileNameStar = safeName
            };

            Response.Headers[HeaderNames.ContentDisposition] = disposition.ToString();
            return new FileStreamResult(content, normalizedContentType)
            {
                EnableRangeProcessing = true
            };
        }

        return new FileStreamResult(content, normalizedContentType)
        {
            FileDownloadName = safeName,
            EnableRangeProcessing = true
        };
    }

    private static string NormalizeContentType(string? contentType, string? extension)
    {
        var ext = NormalizeExtension(extension);
        return ext switch
        {
            ".pdf" => MediaTypeNames.Application.Pdf,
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
                ? MediaTypeNames.Application.Octet
                : contentType.Split(';', 2)[0].Trim()
        };
    }

    private static string NormalizeExtension(string? extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
        {
            return string.Empty;
        }

        var ext = extension.Trim();
        return ext.StartsWith('.') ? ext.ToLowerInvariant() : $".{ext.ToLowerInvariant()}";
    }

    private static string SafeDownloadName(string? fileName, string? extension)
    {
        var ext = NormalizeExtension(extension);
        var fallback = string.IsNullOrWhiteSpace(ext) ? "file" : $"file{ext}";
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return fallback;
        }

        var name = Path.GetFileName(fileName.Trim());
        if (string.IsNullOrWhiteSpace(name))
        {
            return fallback;
        }

        if (!string.IsNullOrWhiteSpace(ext) && !name.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
        {
            name += ext;
        }

        return name;
    }
}
