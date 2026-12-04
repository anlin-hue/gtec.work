using System.Security.Claims;
using GTec.Application.Documents;
using GTec.Application.Documents.Dtos;
using GTec.Procurix.Web.Areas.Pwa.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Pwa.Controllers;

[Area("Pwa")]
[Authorize]
[Route("Pwa/CompanyDocuments")]
public sealed class CompanyDocumentsController : Controller
{
    private const int BatchSize = 12;

    private readonly IInternalDocumentService _documentService;
    private readonly IInternalDocumentCategoryService _categoryService;
    private readonly IAuthorizationService _authorizationService;
    private readonly IInternalDocumentAccessService _access;
    private readonly IInternalDocumentVersionService _versions;

    public CompanyDocumentsController(
        IInternalDocumentService documentService,
        IInternalDocumentCategoryService categoryService,
        IAuthorizationService authorizationService, IInternalDocumentAccessService access, IInternalDocumentVersionService versions)
    {
        _documentService = documentService;
        _categoryService = categoryService;
        _authorizationService = authorizationService; _access=access; _versions=versions;
    }

    [Authorize(Policy = "Documents.Documents.View")]
    [HttpGet("")]
    public async Task<IActionResult> Index(
        int? rootCategoryId,
        int? categoryId,
        string? keyword,
        bool support,
        CancellationToken cancellationToken)
    {
        if (!rootCategoryId.HasValue)
        {
            return await OverviewAsync(cancellationToken);
        }

        var roots = await _categoryService.GetRootNavigationItemsAsync(cancellationToken);
        var root = await ResolveRootAsync(rootCategoryId, cancellationToken);
        if (root == null)
        {
            return View("Empty");
        }

        var categories = await _categoryService.GetOptionsByRootAsync(root.Id, cancellationToken);
        support = support && root.DocumentType == InternalDocumentConstants.Sop;
        if (support || (categoryId.HasValue && categories.All(x => x.Id != categoryId.Value)))
        {
            categoryId = null;
        }

        var result = await LoadDocumentsAsync(root, categoryId, keyword, support, 1, cancellationToken);
        var canDownload = (await _authorizationService.AuthorizeAsync(
            User, resource: null, policyName: "Documents.Documents.Download")).Succeeded;

        return View(new PwaCompanyDocumentsViewModel
        {
            Roots = roots,
            Root = root,
            Categories = categories,
            Documents = result,
            Keyword = keyword?.Trim(),
            CategoryId = categoryId,
            CanDownload = canDownload,
            Support = support
        });
    }

    [Authorize(Policy = "Documents.Documents.View")]
    [HttpGet("Items")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Items(
        int rootCategoryId,
        int? categoryId,
        string? keyword,
        bool support = false,
        int pageIndex = 1,
        CancellationToken cancellationToken = default)
    {
        var root = await _categoryService.GetRootNavigationItemAsync(rootCategoryId, cancellationToken);
        if (root == null)
        {
            return NotFound();
        }

        var categories = await _categoryService.GetOptionsByRootAsync(root.Id, cancellationToken);
        support = support && root.DocumentType == InternalDocumentConstants.Sop;
        if (support || (categoryId.HasValue && categories.All(x => x.Id != categoryId.Value)))
        {
            categoryId = null;
        }

        var result = await LoadDocumentsAsync(root, categoryId, keyword, support, Math.Max(1, pageIndex), cancellationToken);
        var canDownload = (await _authorizationService.AuthorizeAsync(
            User, resource: null, policyName: "Documents.Documents.Download")).Succeeded;

        ViewData["CanDownload"] = canDownload;
        ViewData["ReturnUrl"] = Url.Action(nameof(Index), "CompanyDocuments", new
        {
            area = "Pwa",
            rootCategoryId = root.Id,
            categoryId,
            keyword,
            support = support ? true : (bool?)null
        }) ?? "/Pwa/CompanyDocuments";

        Response.Headers["X-PWA-Has-More"] = (result.PageIndex * result.PageSize < result.TotalCount).ToString().ToLowerInvariant();
        if (!support && root.DocumentType is not (InternalDocumentConstants.Sop or InternalDocumentConstants.SopSupport))
            Response.Headers["X-PWA-Total-Count"] = result.TotalCount.ToString();
        return PartialView("_DocumentItems", result.Items.ToList());
    }

    [Authorize(Policy = "Documents.Documents.View")]
    [HttpGet("Details/{id:int}")]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var doc = await _documentService.GetByIdAsync(id, cancellationToken);
        if (doc == null || !IsPublished(doc)) return NotFound();
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!await _access.CanViewAsync(id, userId, cancellationToken)) return Forbid();
        await CheckParentAsync(doc, userId, cancellationToken);
        ViewData["PwaSopDocument"] = doc.DocumentType is InternalDocumentConstants.Sop or InternalDocumentConstants.SopSupport;
        if (doc.DocumentType == InternalDocumentConstants.Sop)
            ViewBag.SopSupportDocuments = await LoadSupportsAsync(id, userId, cancellationToken);
        ViewBag.CurrentFile = await _versions.GetCurrentDownloadFileAsync(id, cancellationToken);
        ViewBag.CanDownload = (await _authorizationService.AuthorizeAsync(User, null, "Documents.Documents.Download")).Succeeded
            && await _access.CanDownloadAsync(id, userId, cancellationToken);
        return View(doc);
    }

    private static bool IsPublished(InternalDocumentListItemDto item) => item.IsActive && item.Status == "Published";

    private async Task CheckParentAsync(InternalDocumentListItemDto item, string? userId, CancellationToken ct)
    {
        if (item.ParentInternalDocumentId is not int parentId) return;
        var parent = await _documentService.GetByIdAsync(parentId, ct);
        item.ParentCanView = parent != null && IsPublished(parent) && await _access.CanViewAsync(parentId, userId, ct);
        if (item.ParentCanView) return;
        item.ParentInternalDocumentCode = null;
        item.ParentInternalDocumentName = null;
        item.ParentCurrentVersionNo = null;
        item.ApplicableParentVersionNo = null;
        item.ParentLifecycle = null;
    }

    private async Task<IReadOnlyList<InternalDocumentListItemDto>> LoadSupportsAsync(int parentId, string? userId, CancellationToken ct)
        => (await _documentService.GetSopSupportDocumentsAsync(parentId, userId, ct)).Where(IsPublished).ToArray();

    private async Task<GTec.Application.Common.Models.PagedResult<InternalDocumentListItemDto>> LoadDocumentsAsync(
        InternalDocumentRootNavigationDto root, int? categoryId, string? keyword, bool support, int page, CancellationToken ct)
    {
        var result = await _documentService.GetPagedListAsync(BuildFilter(root, categoryId, keyword, page, support), ct);
        if (!support && root.DocumentType is not (InternalDocumentConstants.Sop or InternalDocumentConstants.SopSupport)) return result;

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var visible = new List<InternalDocumentListItemDto>();
        foreach (var item in result.Items)
        {
            if (!IsPublished(item) || !await _access.CanViewAsync(item.Id, userId, ct)) continue;
            if (item.DocumentType == InternalDocumentConstants.Sop)
                item.SopSupports = await LoadSupportsAsync(item.Id, userId, ct);
            else
                await CheckParentAsync(item, userId, ct);
            item.SupportCanDownload = await _access.CanDownloadAsync(item.Id, userId, ct);
            visible.Add(item);
        }
        return new() { Items = visible, PageIndex = result.PageIndex, PageSize = result.PageSize, TotalCount = result.TotalCount };
    }

    private async Task<IActionResult> OverviewAsync(CancellationToken cancellationToken)
    {
        var roots = await _categoryService.GetRootNavigationItemsAsync(cancellationToken);
        if (roots.Count == 0)
        {
            return View("Empty");
        }

        var summaries = new List<PwaCompanyDocumentRootSummaryViewModel>(roots.Count);
        var totalPublishedDocuments = 0;
        var totalCategoryCount = 0;

        foreach (var root in roots)
        {
            var categories = await _categoryService.GetOptionsByRootAsync(root.Id, cancellationToken);
            var documents = await _documentService.GetPagedListAsync(new InternalDocumentListFilterDto
            {
                RootCategoryId = root.Id,
                DocumentType = root.DocumentType,
                Status = "Published",
                IsActive = true,
                PageIndex = 1,
                PageSize = 1,
                SortField = "SortOrder",
                SortDirection = "asc"
            }, cancellationToken);

            totalPublishedDocuments += documents.TotalCount;
            totalCategoryCount += categories.Count;
            summaries.Add(new PwaCompanyDocumentRootSummaryViewModel
            {
                Root = root,
                PublishedDocumentCount = documents.TotalCount,
                CategoryCount = categories.Count
            });
        }

        return View("Overview", new PwaCompanyDocumentsOverviewViewModel
        {
            TotalPublishedDocuments = totalPublishedDocuments,
            RootCategoryCount = roots.Count,
            TotalCategoryCount = totalCategoryCount,
            Roots = summaries
        });
    }

    private async Task<InternalDocumentRootNavigationDto?> ResolveRootAsync(
        int? rootCategoryId,
        CancellationToken cancellationToken)
    {
        if (rootCategoryId.HasValue)
        {
            var selected = await _categoryService.GetRootNavigationItemAsync(rootCategoryId.Value, cancellationToken);
            if (selected != null)
            {
                return selected;
            }
        }

        return (await _categoryService.GetRootNavigationItemsAsync(cancellationToken)).FirstOrDefault();
    }

    private static InternalDocumentListFilterDto BuildFilter(
        InternalDocumentRootNavigationDto root,
        int? categoryId,
        string? keyword,
        int pageIndex,
        bool support)
        => new()
        {
            RootCategoryId = support ? null : root.Id,
            DocumentType = support ? InternalDocumentConstants.SopSupport : root.DocumentType,
            CategoryId = categoryId,
            Keyword = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim(),
            Status = "Published",
            IsActive = true,
            PageIndex = pageIndex,
            PageSize = BatchSize,
            SortField = "SortOrder",
            SortDirection = "asc"
        };
}
