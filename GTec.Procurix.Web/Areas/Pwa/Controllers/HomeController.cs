using GTec.Application.Common.Models;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Portal.Models;
using GTec.Procurix.Web.Models.Home;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using GTec.Procurix.Web.Common.Security;
using GTec.Procurix.Web.Infrastructure;

namespace GTec.Procurix.Web.Areas.Pwa.Controllers;

[Area("Pwa")]
[Authorize]
public sealed class HomeController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<HomeController> _logger;

    public HomeController(ApplicationDbContext db, ILogger<HomeController> logger)
    {
        _db = db;
        _logger = logger;
    }

    [HttpGet("/Pwa")]
    public IActionResult Landing()
    {
        return View("Install");
    }

    [HttpGet("/Pwa/Documents")]
    public async Task<IActionResult> Documents(
        [FromServices] GTec.Application.Documents.IInternalDocumentCategoryService categories,
        [FromServices] IAuthorizationService authorization, CancellationToken ct)
    {
        var company = (await authorization.AuthorizeAsync(User, null, "Documents.Documents.View")).Succeeded;
        var iso = (await authorization.AuthorizeAsync(User, null, "Iso.Library.View")).Succeeded;
        var sop = company ? (await categories.GetRootNavigationItemsAsync(ct))
            .FirstOrDefault(root => root.DocumentType == GTec.Application.Documents.InternalDocumentConstants.Sop) : null;
        (string Label, string Icon, string? Url)[] entries = [
            ("公司文件", "ki-files", company ? "/Pwa/CompanyDocuments" : null),
            ("ISO 文件", "ki-document", iso ? "/Pwa/Iso?tab=overview" : null),
            ("標準作業程序", "ki-clipboard", sop != null ? $"/Pwa/CompanyDocuments?rootCategoryId={sop.Id}" : null),
            ("收發文管理", "ki-note-2", null)
        ];
        return View(entries);
    }

    [HttpGet("/Pwa/More")]
    public IActionResult More() => View();

    [HttpGet("/Pwa/Home")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var model = new HomeIndexViewModel
        {
            SystemVersion = SystemVersionReader.Read()
        };
        var now = DateTime.UtcNow;

        try
        {
            var heroSlides = await _db.HomeAnnouncements
                .AsNoTracking()
                .Where(x => x.IsActive && x.IsPublished && x.DisplayInHeroSlider)
                .Where(x => x.PublishStartAt == null || x.PublishStartAt <= now)
                .Where(x => x.PublishEndAt == null || x.PublishEndAt >= now)
                .Where(x => x.HeroStartAt == null || x.HeroStartAt <= now)
                .Where(x => x.HeroEndAt == null || x.HeroEndAt >= now)
                .OrderBy(x => x.HeroSortOrder)
                .ThenByDescending(x => x.PublishedAt)
                .ThenByDescending(x => x.Id)
                .Select(x => new HomeHeroSlideViewModel
                {
                    Id = x.Id,
                    AnnouncementCode = x.AnnouncementCode,
                    SmallTitle = x.Subtitle ?? x.CategoryCode,
                    MainTitle = x.Title,
                    BodyText = x.Summary,
                    Point1 = x.Point1,
                    Point2 = x.Point2,
                    Point3 = x.Point3,
                    Point4 = x.Point4,
                    LinkText = x.LinkText,
                    LinkUrl = x.LinkUrl,
                    OpenInNewTab = x.OpenInNewTab,
                    ImagePath = x.ImagePath,
                    ImageDarkPath = x.ImageDarkPath
                })
                .ToListAsync(cancellationToken);

            if (heroSlides.Any())
            {
                model.HeroSlides = heroSlides;
            }

            var latestAnnouncements = await _db.HomeAnnouncements
                .AsNoTracking()
                .Where(x => x.IsActive && x.IsPublished && x.DisplayInNoticeBoard)
                .Where(x => x.PublishStartAt == null || x.PublishStartAt <= now)
                .Where(x => x.PublishEndAt == null || x.PublishEndAt >= now)
                .Where(x => x.NoticeStartAt == null || x.NoticeStartAt <= now)
                .Where(x => x.NoticeEndAt == null || x.NoticeEndAt >= now)
                .OrderByDescending(x => x.IsPinned)
                .ThenBy(x => x.PinnedSortOrder)
                .ThenByDescending(x => x.PublishedAt)
                .ThenByDescending(x => x.Id)
                .Take(5)
                .Select(x => new HomeAnnouncementListItemViewModel
                {
                    Id = x.Id,
                    AnnouncementCode = x.AnnouncementCode,
                    CategoryCode = x.CategoryCode,
                    Title = x.Title,
                    Summary = x.Summary,
                    BadgeText = x.BadgeText,
                    BadgeClass = x.BadgeClass,
                    DisplayInHeroSlider = x.DisplayInHeroSlider,
                    DisplayInNoticeBoard = x.DisplayInNoticeBoard,
                    IsPinned = x.IsPinned,
                    IsActive = x.IsActive,
                    IsPublished = x.IsPublished,
                    HeroSortOrder = x.HeroSortOrder,
                    PinnedSortOrder = x.PinnedSortOrder,
                    NoticeSortOrder = x.NoticeSortOrder,
                    PublishedAt = x.PublishedAt,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .ToListAsync(cancellationToken);

            if (latestAnnouncements.Any())
            {
                var referenceIds = latestAnnouncements.Select(x => x.Id.ToString()).ToList();
                var attachmentCounts = await _db.FileMasters
                    .AsNoTracking()
                    .Where(x => x.IsActive
                        && x.ModuleCode == "HOME"
                        && x.ReferenceType == "HOME_ANNOUNCEMENT"
                        && x.FileCategory == "announcement-attachment"
                        && referenceIds.Contains(x.ReferenceId))
                    .GroupBy(x => x.ReferenceId)
                    .Select(x => new { ReferenceId = x.Key, Count = x.Count() })
                    .ToDictionaryAsync(x => x.ReferenceId, x => x.Count, cancellationToken);

                foreach (var item in latestAnnouncements)
                {
                    item.AttachmentCount = attachmentCounts.TryGetValue(item.Id.ToString(), out var count) ? count : 0;
                }
            }

            model.LatestAnnouncements = latestAnnouncements;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "PWA 首頁公告讀取失敗，改用預設公告內容。");
        }

        return View(model);
    }
    [HttpGet("/Pwa/Announcements")]
    public async Task<IActionResult> Announcements(HomeAnnouncementListFilterViewModel filter, CancellationToken cancellationToken)
    {
        filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
        filter.PageSize = filter.PageSize <= 0 ? 12 : Math.Min(filter.PageSize, 30);

        var now = DateTime.UtcNow;
        var query = _db.HomeAnnouncements
            .AsNoTracking()
            .Where(x => x.IsActive && x.IsPublished)
            .Where(x => x.PublishStartAt == null || x.PublishStartAt <= now)
            .Where(x => x.PublishEndAt == null || x.PublishEndAt >= now);

        if (!string.IsNullOrWhiteSpace(filter.Keyword))
        {
            var keyword = filter.Keyword.Trim();
            query = query.Where(x =>
                x.AnnouncementCode.Contains(keyword) ||
                x.CategoryCode.Contains(keyword) ||
                x.Title.Contains(keyword) ||
                x.Summary.Contains(keyword) ||
                x.Content.Contains(keyword) ||
                (x.Subtitle != null && x.Subtitle.Contains(keyword)));
        }

        if (!string.IsNullOrWhiteSpace(filter.CategoryCode))
        {
            var categoryCode = filter.CategoryCode.Trim().ToUpperInvariant();
            query = query.Where(x => x.CategoryCode == categoryCode);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)filter.PageSize));
        filter.PageIndex = Math.Min(filter.PageIndex, totalPages);

        var items = await query
            .OrderByDescending(x => x.IsPinned)
            .ThenBy(x => x.PinnedSortOrder)
            .ThenByDescending(x => x.PublishedAt)
            .ThenByDescending(x => x.Id)
            .Skip((filter.PageIndex - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(x => new HomeAnnouncementListItemViewModel
            {
                Id = x.Id,
                AnnouncementCode = x.AnnouncementCode,
                CategoryCode = x.CategoryCode,
                Title = x.Title,
                Summary = x.Summary,
                BadgeText = x.BadgeText,
                BadgeClass = x.BadgeClass,
                DisplayInHeroSlider = x.DisplayInHeroSlider,
                DisplayInNoticeBoard = x.DisplayInNoticeBoard,
                IsPinned = x.IsPinned,
                IsActive = x.IsActive,
                IsPublished = x.IsPublished,
                HeroSortOrder = x.HeroSortOrder,
                PinnedSortOrder = x.PinnedSortOrder,
                NoticeSortOrder = x.NoticeSortOrder,
                PublishedAt = x.PublishedAt,
                CreatedAt = x.CreatedAt,
                UpdatedAt = x.UpdatedAt
            })
            .ToListAsync(cancellationToken);

        if (items.Any())
        {
            var referenceIds = items.Select(x => x.Id.ToString()).ToList();
            var attachmentCounts = await _db.FileMasters
                .AsNoTracking()
                .Where(x => x.IsActive
                    && x.ModuleCode == "HOME"
                    && x.ReferenceType == "HOME_ANNOUNCEMENT"
                    && x.FileCategory == "announcement-attachment"
                    && referenceIds.Contains(x.ReferenceId))
                .GroupBy(x => x.ReferenceId)
                .Select(x => new { ReferenceId = x.Key, Count = x.Count() })
                .ToDictionaryAsync(x => x.ReferenceId, x => x.Count, cancellationToken);

            foreach (var item in items)
            {
                item.AttachmentCount = attachmentCounts.TryGetValue(item.Id.ToString(), out var count) ? count : 0;
            }
        }

        ViewBag.Filter = filter;

        return View("Announcements", new PagedResult<HomeAnnouncementListItemViewModel>
        {
            Items = items,
            TotalCount = totalCount,
            PageIndex = filter.PageIndex,
            PageSize = filter.PageSize
        });
    }

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpGet("/Pwa/Announcements/Items")]
    public async Task<IActionResult> AnnouncementItems(HomeAnnouncementListFilterViewModel filter, CancellationToken cancellationToken)
    {
        filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
        filter.PageSize = filter.PageSize <= 0 ? 12 : Math.Min(filter.PageSize, 30);

        var now = DateTime.UtcNow;
        var query = _db.HomeAnnouncements
            .AsNoTracking()
            .Where(x => x.IsActive && x.IsPublished)
            .Where(x => x.PublishStartAt == null || x.PublishStartAt <= now)
            .Where(x => x.PublishEndAt == null || x.PublishEndAt >= now);

        if (!string.IsNullOrWhiteSpace(filter.Keyword))
        {
            var keyword = filter.Keyword.Trim();
            query = query.Where(x =>
                x.AnnouncementCode.Contains(keyword) ||
                x.CategoryCode.Contains(keyword) ||
                x.Title.Contains(keyword) ||
                x.Summary.Contains(keyword) ||
                x.Content.Contains(keyword) ||
                (x.Subtitle != null && x.Subtitle.Contains(keyword)));
        }

        if (!string.IsNullOrWhiteSpace(filter.CategoryCode))
        {
            var categoryCode = filter.CategoryCode.Trim().ToUpperInvariant();
            query = query.Where(x => x.CategoryCode == categoryCode);
        }

        var items = await query
            .OrderByDescending(x => x.IsPinned)
            .ThenBy(x => x.PinnedSortOrder)
            .ThenByDescending(x => x.PublishedAt)
            .ThenByDescending(x => x.Id)
            .Skip((filter.PageIndex - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(x => new HomeAnnouncementListItemViewModel
            {
                Id = x.Id,
                AnnouncementCode = x.AnnouncementCode,
                CategoryCode = x.CategoryCode,
                Title = x.Title,
                Summary = x.Summary,
                BadgeText = x.BadgeText,
                BadgeClass = x.BadgeClass,
                DisplayInHeroSlider = x.DisplayInHeroSlider,
                DisplayInNoticeBoard = x.DisplayInNoticeBoard,
                IsPinned = x.IsPinned,
                IsActive = x.IsActive,
                IsPublished = x.IsPublished,
                HeroSortOrder = x.HeroSortOrder,
                PinnedSortOrder = x.PinnedSortOrder,
                NoticeSortOrder = x.NoticeSortOrder,
                PublishedAt = x.PublishedAt,
                CreatedAt = x.CreatedAt,
                UpdatedAt = x.UpdatedAt
            })
            .ToListAsync(cancellationToken);

        if (items.Any())
        {
            var referenceIds = items.Select(x => x.Id.ToString()).ToList();
            var attachmentCounts = await _db.FileMasters
                .AsNoTracking()
                .Where(x => x.IsActive
                    && x.ModuleCode == "HOME"
                    && x.ReferenceType == "HOME_ANNOUNCEMENT"
                    && x.FileCategory == "announcement-attachment"
                    && referenceIds.Contains(x.ReferenceId))
                .GroupBy(x => x.ReferenceId)
                .Select(x => new { ReferenceId = x.Key, Count = x.Count() })
                .ToDictionaryAsync(x => x.ReferenceId, x => x.Count, cancellationToken);

            foreach (var item in items)
            {
                item.AttachmentCount = attachmentCounts.TryGetValue(item.Id.ToString(), out var count) ? count : 0;
            }
        }

        return PartialView("_AnnouncementCardItems", items);
    }

    [HttpGet("/Pwa/Announcements/{id:int}")]
    public async Task<IActionResult> Announcement(int id, CancellationToken cancellationToken)
    {
        var announcement = await _db.HomeAnnouncements
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id && x.IsActive && x.IsPublished, cancellationToken);

        if (announcement == null)
        {
            return NotFound();
        }

        var attachments = await _db.FileMasters
            .AsNoTracking()
            .Where(x => x.IsActive
                && x.ModuleCode == "HOME"
                && x.ReferenceType == "HOME_ANNOUNCEMENT"
                && x.ReferenceId == id.ToString()
                && x.FileCategory == "announcement-attachment")
            .OrderBy(x => x.OriginalFileName)
            .ThenBy(x => x.Id)
            .Select(x => new HomeAnnouncementAttachmentViewModel
            {
                Id = x.Id,
                FileName = x.OriginalFileName,
                DisplayName = x.DisplayName,
                FileExtension = x.FileExtension,
                FileSizeBytes = x.FileSizeBytes,
                DownloadCount = x.DownloadCount,
                CreatedAt = x.CreatedAt
            })
            .ToListAsync(cancellationToken);

        var model = new HomeAnnouncementDetailsViewModel
        {
            Id = announcement.Id,
            AnnouncementCode = announcement.AnnouncementCode,
            CategoryCode = announcement.CategoryCode,
            Title = announcement.Title,
            Subtitle = announcement.Subtitle,
            Summary = announcement.Summary,
            Content = AnnouncementHtmlSanitizer.SanitizeForDisplay(announcement.Content),
            Point1 = announcement.Point1,
            Point2 = announcement.Point2,
            Point3 = announcement.Point3,
            Point4 = announcement.Point4,
            ImagePath = announcement.ImagePath,
            ImageDarkPath = announcement.ImageDarkPath,
            IconClass = announcement.IconClass,
            IconToneClass = announcement.IconToneClass,
            BadgeText = announcement.BadgeText,
            BadgeClass = announcement.BadgeClass,
            LinkText = announcement.LinkText,
            LinkUrl = announcement.LinkUrl,
            OpenInNewTab = announcement.OpenInNewTab,
            DisplayInHeroSlider = announcement.DisplayInHeroSlider,
            HeroSortOrder = announcement.HeroSortOrder,
            HeroStartAt = announcement.HeroStartAt,
            HeroEndAt = announcement.HeroEndAt,
            DisplayInNoticeBoard = announcement.DisplayInNoticeBoard,
            IsPinned = announcement.IsPinned,
            PinnedSortOrder = announcement.PinnedSortOrder,
            PinnedUntil = announcement.PinnedUntil,
            NoticeSortOrder = announcement.NoticeSortOrder,
            NoticeStartAt = announcement.NoticeStartAt,
            NoticeEndAt = announcement.NoticeEndAt,
            IsActive = announcement.IsActive,
            IsPublished = announcement.IsPublished,
            PublishedAt = announcement.PublishedAt,
            PublishStartAt = announcement.PublishStartAt,
            PublishEndAt = announcement.PublishEndAt,
            CreatedAt = announcement.CreatedAt,
            UpdatedAt = announcement.UpdatedAt,
            UpdatedById = announcement.UpdatedById,
            AttachmentCount = attachments.Count,
            Attachments = attachments
        };

        return View("Announcement", model);
    }

}