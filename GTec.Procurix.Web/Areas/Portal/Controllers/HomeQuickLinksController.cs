using GTec.Application.Common.Models;
using GTec.Application.Storage;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Portal.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.RegularExpressions;

namespace GTec.Procurix.Web.Areas.Portal.Controllers
{
    [Area("Portal")]
    [Authorize]
    [Route("Portal/[controller]/[action]")]
    public class HomeQuickLinksController : Controller
    {
        private const int MaxUploadBytes = 50 * 1024 * 1024;

        private readonly ApplicationDbContext _db;
        private readonly IFileStorageAppService _fileStorageAppService;
        private readonly StorageOptions _storageOptions;

        public HomeQuickLinksController(
            ApplicationDbContext db,
            IFileStorageAppService fileStorageAppService,
            IOptions<StorageOptions> storageOptions)
        {
            _db = db;
            _fileStorageAppService = fileStorageAppService;
            _storageOptions = storageOptions.Value;
        }

        [Authorize(Policy = "Portal.HomeQuickLinks.View")]
        [HttpGet]
        public async Task<IActionResult> Index(HomeQuickLinkListFilterViewModel filter, CancellationToken cancellationToken)
        {
            await EnsureDefaultHomeQuickLinksAsync(cancellationToken);

            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : Math.Min(filter.PageSize, 100);

            var query = _db.HomeQuickLinks
                .AsNoTracking()
                .Include(x => x.FileMaster)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.LinkCode.Contains(keyword) ||
                    x.Title.Contains(keyword) ||
                    (x.Subtitle != null && x.Subtitle.Contains(keyword)) ||
                    (x.Url != null && x.Url.Contains(keyword)) ||
                    (x.Description != null && x.Description.Contains(keyword)) ||
                    (x.FileMaster != null && x.FileMaster.OriginalFileName.Contains(keyword)));
            }

            if (!string.IsNullOrWhiteSpace(filter.DisplayArea))
            {
                var displayArea = filter.DisplayArea.Trim().ToUpperInvariant();
                query = query.Where(x => x.DisplayArea == displayArea);
            }

            if (filter.IsActive.HasValue)
            {
                query = query.Where(x => x.IsActive == filter.IsActive.Value);
            }

            var totalCount = await query.CountAsync(cancellationToken);
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)filter.PageSize));
            filter.PageIndex = Math.Min(filter.PageIndex, totalPages);

            var items = await query
                .OrderBy(x => x.DisplayArea)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.LinkCode)
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new HomeQuickLinkListItemViewModel
                {
                    Id = x.Id,
                    LinkCode = x.LinkCode,
                    Title = x.Title,
                    Subtitle = x.Subtitle,
                    DisplayArea = x.DisplayArea,
                    LinkType = x.LinkType,
                    Url = x.Url,
                    FileMasterId = x.FileMasterId,
                    FileDisplayName = x.FileMaster == null ? null : (string.IsNullOrWhiteSpace(x.FileMaster.DisplayName) ? x.FileMaster.OriginalFileName : x.FileMaster.DisplayName),
                    ObjectName = x.FileMaster == null ? null : x.FileMaster.ObjectName,
                    IconClass = x.IconClass,
                    IconToneClass = x.IconToneClass,
                    OpenInNewTab = x.OpenInNewTab,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive,
                    DownloadCount = x.FileMaster == null ? 0 : x.FileMaster.DownloadCount,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .ToListAsync(cancellationToken);

            ViewBag.Filter = filter;

            return View(new PagedResult<HomeQuickLinkListItemViewModel>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            });
        }

        [Authorize(Policy = "Portal.HomeQuickLinks.Create")]
        [HttpGet]
        public IActionResult Create()
        {
            return View(new HomeQuickLinkEditViewModel
            {
                LinkCode = string.Empty,
                Title = string.Empty,
                Subtitle = string.Empty,
                DisplayArea = "HOME_RIGHT",
                LinkType = HomeQuickLinkTypes.Url,
                Url = string.Empty,
                IconClass = "ki-filled ki-document",
                IconToneClass = "text-primary",
                OpenInNewTab = false,
                SortOrder = 100,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            });
        }

        [Authorize(Policy = "Portal.HomeQuickLinks.Create")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(MaxUploadBytes)]
        public async Task<IActionResult> Create(HomeQuickLinkEditViewModel model, CancellationToken cancellationToken)
        {
            NormalizeEditModel(model, isCreate: true);
            ValidateLinkTarget(model, requireExistingFile: false);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var exists = await _db.HomeQuickLinks.AnyAsync(x => x.LinkCode == model.LinkCode, cancellationToken);
            if (exists)
            {
                ModelState.AddModelError(nameof(model.LinkCode), "連結代碼已存在，請使用其他代碼。");
                return View(model);
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            int? fileMasterId = null;

            if (model.LinkType == HomeQuickLinkTypes.File && model.UploadFile != null)
            {
                fileMasterId = await UploadHomeQuickLinkFileAsync(model, userId, cancellationToken);
            }

            var quickLink = new HomeQuickLink
            {
                LinkCode = model.LinkCode,
                Title = model.Title.Trim(),
                Subtitle = TrimOrNull(model.Subtitle),
                DisplayArea = model.DisplayArea,
                LinkType = model.LinkType,
                Url = model.LinkType == HomeQuickLinkTypes.Url ? TrimOrNull(model.Url) : null,
                FileMasterId = fileMasterId,
                IconClass = model.IconClass.Trim(),
                IconToneClass = model.IconToneClass.Trim(),
                Description = TrimOrNull(model.Description),
                OpenInNewTab = model.OpenInNewTab,
                SortOrder = model.SortOrder,
                IsActive = model.IsActive,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = null,
                UpdatedById = userId
            };

            _db.HomeQuickLinks.Add(quickLink);
            await _db.SaveChangesAsync(cancellationToken);

            TempData["HomeQuickLinkSuccess"] = "資源下載已新增。";
            return RedirectToAction(nameof(Details), new { id = quickLink.Id, key = "portal_03" });
        }

        [Authorize(Policy = "Portal.HomeQuickLinks.View")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            await EnsureDefaultHomeQuickLinksAsync(cancellationToken);

            var quickLink = await _db.HomeQuickLinks
                .AsNoTracking()
                .Include(x => x.FileMaster)
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

            if (quickLink == null)
            {
                TempData["HomeQuickLinkError"] = "找不到指定的資源下載資料。";
                return RedirectToAction(nameof(Index), new { key = "portal_03" });
            }

            return View(ToDetailsViewModel(quickLink));
        }

        [Authorize(Policy = "Portal.HomeQuickLinks.Edit")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            await EnsureDefaultHomeQuickLinksAsync(cancellationToken);

            var quickLink = await _db.HomeQuickLinks
                .AsNoTracking()
                .Include(x => x.FileMaster)
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

            if (quickLink == null)
            {
                TempData["HomeQuickLinkError"] = "找不到指定的資源下載資料。";
                return RedirectToAction(nameof(Index), new { key = "portal_03" });
            }

            return View(ToEditViewModel(quickLink));
        }

        [Authorize(Policy = "Portal.HomeQuickLinks.Edit")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(MaxUploadBytes)]
        public async Task<IActionResult> Edit(int id, HomeQuickLinkEditViewModel model, CancellationToken cancellationToken)
        {
            if (id != model.Id)
            {
                return BadRequest();
            }

            var quickLink = await _db.HomeQuickLinks
                .Include(x => x.FileMaster)
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

            if (quickLink == null)
            {
                TempData["HomeQuickLinkError"] = "找不到指定的資源下載資料。";
                return RedirectToAction(nameof(Index), new { key = "portal_03" });
            }

            model.LinkCode = quickLink.LinkCode;
            model.FileMasterId = quickLink.FileMasterId;
            model.CurrentFileName = quickLink.FileMaster == null ? null : (string.IsNullOrWhiteSpace(quickLink.FileMaster.DisplayName) ? quickLink.FileMaster.OriginalFileName : quickLink.FileMaster.DisplayName);
            model.CurrentObjectName = quickLink.FileMaster?.ObjectName;
            model.CreatedAt = quickLink.CreatedAt;
            model.UpdatedAt = quickLink.UpdatedAt;

            NormalizeEditModel(model, isCreate: false);
            ValidateLinkTarget(model, requireExistingFile: quickLink.FileMasterId.HasValue);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            int? fileMasterId = quickLink.FileMasterId;

            if (model.LinkType == HomeQuickLinkTypes.File && model.UploadFile != null)
            {
                fileMasterId = await UploadHomeQuickLinkFileAsync(model, userId, cancellationToken);
            }

            quickLink.Title = model.Title.Trim();
            quickLink.Subtitle = TrimOrNull(model.Subtitle);
            quickLink.DisplayArea = model.DisplayArea;
            quickLink.LinkType = model.LinkType;
            quickLink.Url = model.LinkType == HomeQuickLinkTypes.Url ? TrimOrNull(model.Url) : null;
            quickLink.FileMasterId = model.LinkType == HomeQuickLinkTypes.File ? fileMasterId : null;
            quickLink.IconClass = model.IconClass.Trim();
            quickLink.IconToneClass = model.IconToneClass.Trim();
            quickLink.Description = TrimOrNull(model.Description);
            quickLink.OpenInNewTab = model.OpenInNewTab;
            quickLink.SortOrder = model.SortOrder;
            quickLink.IsActive = model.IsActive;
            quickLink.UpdatedAt = DateTime.UtcNow;
            quickLink.UpdatedById = userId;

            await _db.SaveChangesAsync(cancellationToken);

            TempData["HomeQuickLinkSuccess"] = "資源下載已更新。";
            return RedirectToAction(nameof(Details), new { id = quickLink.Id, key = "portal_03" });
        }

        [Authorize(Policy = "Portal.HomeQuickLinks.Delete")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var quickLink = await _db.HomeQuickLinks
                .AsNoTracking()
                .Include(x => x.FileMaster)
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

            if (quickLink == null)
            {
                TempData["HomeQuickLinkError"] = "找不到指定的資源下載資料。";
                return RedirectToAction(nameof(Index), new { key = "portal_03" });
            }

            return View(ToDetailsViewModel(quickLink));
        }

        [Authorize(Policy = "Portal.HomeQuickLinks.Delete")]
        [HttpPost("{id:int}"), ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            var quickLink = await _db.HomeQuickLinks.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (quickLink == null)
            {
                TempData["HomeQuickLinkError"] = "找不到指定的資源下載資料。";
                return RedirectToAction(nameof(Index), new { key = "portal_03" });
            }

            quickLink.IsActive = false;
            quickLink.UpdatedAt = DateTime.UtcNow;
            quickLink.UpdatedById = User.FindFirstValue(ClaimTypes.NameIdentifier);

            await _db.SaveChangesAsync(cancellationToken);

            TempData["HomeQuickLinkSuccess"] = "資源下載已停用。";
            return RedirectToAction(nameof(Index), new { key = "portal_03" });
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Download(int id, CancellationToken cancellationToken)
        {
            var quickLink = await _db.HomeQuickLinks
                .AsNoTracking()
                .Include(x => x.FileMaster)
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);

            if (quickLink == null || quickLink.LinkType != HomeQuickLinkTypes.File || quickLink.FileMaster == null)
            {
                TempData["HomeQuickLinkError"] = "此資源尚未設定可下載檔案。";
                return RedirectToAction(nameof(Index), new { key = "portal_03" });
            }

            var result = await _fileStorageAppService.DownloadAsync(
                quickLink.FileMaster.ObjectName,
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                Request.Headers.UserAgent.ToString(),
                cancellationToken);

            return File(result.Content, result.ContentType, result.FileName);
        }

        private async Task<int> UploadHomeQuickLinkFileAsync(HomeQuickLinkEditViewModel model, string? userId, CancellationToken cancellationToken)
        {
            if (model.UploadFile == null)
            {
                throw new InvalidOperationException("未選擇上傳檔案。");
            }

            await using var stream = model.UploadFile.OpenReadStream();
            var uploadResult = await _fileStorageAppService.UploadAsync(new FileUploadRequestDto
            {
                Content = stream,
                OriginalFileName = model.UploadFile.FileName,
                DisplayName = model.Title,
                ContentType = model.UploadFile.ContentType,
                FileSizeBytes = model.UploadFile.Length,
                Prefix = BuildHomeQuickLinkPrefix(model.DisplayArea, model.LinkCode),
                ModuleCode = "HOME",
                ReferenceType = "HOME_QUICK_LINK",
                ReferenceId = model.LinkCode,
                FileCategory = "home-quick-link",
                Description = model.Description,
                SourceType = "UPLOAD",
                AccessScope = "INTERNAL",
                IsPublic = false,
                IsDownloadable = true,
                SortOrder = model.SortOrder,
                UserId = userId
            }, cancellationToken);

            return uploadResult.FileMasterId;
        }

        private static string BuildHomeQuickLinkPrefix(string displayArea, string linkCode)
        {
            return $"home/{NormalizePathSegment(displayArea)}/{NormalizePathSegment(linkCode)}/";
        }

        private static void NormalizeEditModel(HomeQuickLinkEditViewModel model, bool isCreate)
        {
            if (isCreate)
            {
                model.LinkCode = (model.LinkCode ?? string.Empty).Trim().ToUpperInvariant();
            }

            model.DisplayArea = string.IsNullOrWhiteSpace(model.DisplayArea)
                ? "HOME_RIGHT"
                : model.DisplayArea.Trim().ToUpperInvariant();

            model.LinkType = string.IsNullOrWhiteSpace(model.LinkType)
                ? HomeQuickLinkTypes.Url
                : model.LinkType.Trim().ToUpperInvariant();

            model.IconClass = string.IsNullOrWhiteSpace(model.IconClass)
                ? "ki-filled ki-document"
                : model.IconClass.Trim();

            model.IconToneClass = string.IsNullOrWhiteSpace(model.IconToneClass)
                ? "text-primary"
                : model.IconToneClass.Trim();
        }

        private void ValidateLinkTarget(HomeQuickLinkEditViewModel model, bool requireExistingFile)
        {
            if (model.LinkType == HomeQuickLinkTypes.Url && string.IsNullOrWhiteSpace(model.Url))
            {
                ModelState.AddModelError(nameof(model.Url), "連結類型為 URL 時，請輸入 URL。可使用 /Project/Projects/Index 或完整網址。");
            }

            if (model.LinkType == HomeQuickLinkTypes.File)
            {
                if (!requireExistingFile && model.UploadFile == null)
                {
                    ModelState.AddModelError(nameof(model.UploadFile), "連結類型為 FILE 時，請上傳檔案。檔案會寫入 Cloud Storage 與 FileMaster。");
                }

                if (model.UploadFile != null)
                {
                    if (model.UploadFile.Length <= 0)
                    {
                        ModelState.AddModelError(nameof(model.UploadFile), "上傳檔案大小不可為 0。");
                    }

                    if (model.UploadFile.Length > MaxUploadBytes)
                    {
                        ModelState.AddModelError(nameof(model.UploadFile), "上傳檔案不可超過 50MB。");
                    }
                }
            }
        }

        private async Task EnsureDefaultHomeQuickLinksAsync(CancellationToken cancellationToken)
        {
            if (await _db.HomeQuickLinks.AnyAsync(cancellationToken))
            {
                return;
            }

            var createdAt = DateTime.UtcNow;
            _db.HomeQuickLinks.AddRange(
                CreateDefaultQuickLink("COMPANY_PROFILE", "公司簡介", "發布日期：2026/05/15", "FILE", null, "ki-filled ki-document", "text-primary", 10, createdAt),
                CreateDefaultQuickLink("COMPANY_LOGO", "公司 Logo", "發布日期：2026/05/15", "FILE", null, "ki-filled ki-picture", "text-gray-700", 20, createdAt),
                CreateDefaultQuickLink("ORG_CHART", "組織表", "發布日期：2026/05/15", "FILE", null, "ki-filled ki-people", "text-success", 30, createdAt),
                CreateDefaultQuickLink("PROJECT_PORTFOLIO", "工程實績", "發布日期：2026/05/16", "FILE", null, "ki-filled ki-abstract-26", "text-info", 40, createdAt),
                CreateDefaultQuickLink("PROFESSIONAL_LICENSE", "專業證照", "發布日期：2026/05/16", "FILE", null, "ki-filled ki-award", "text-warning", 50, createdAt),
                CreateDefaultQuickLink("PROJECT_MANAGEMENT", "專案管理", "Projects", "URL", "/Project/Projects/Index", "ki-filled ki-briefcase", "text-primary", 60, createdAt),
                CreateDefaultQuickLink("TESTING", "功能測試", "Testing", "URL", "/test", "ki-filled ki-flask", "text-warning", 70, createdAt));

            await _db.SaveChangesAsync(cancellationToken);
        }

        private static HomeQuickLink CreateDefaultQuickLink(
            string linkCode,
            string title,
            string subtitle,
            string linkType,
            string? url,
            string iconClass,
            string iconToneClass,
            int sortOrder,
            DateTime createdAt)
        {
            return new HomeQuickLink
            {
                LinkCode = linkCode,
                Title = title,
                Subtitle = subtitle,
                DisplayArea = "HOME_RIGHT",
                LinkType = linkType,
                Url = url,
                FileMasterId = null,
                IconClass = iconClass,
                IconToneClass = iconToneClass,
                Description = $"資源下載：{title}。",
                OpenInNewTab = false,
                SortOrder = sortOrder,
                IsActive = true,
                CreatedAt = createdAt
            };
        }

        private static HomeQuickLinkEditViewModel ToEditViewModel(HomeQuickLink quickLink)
        {
            return new HomeQuickLinkEditViewModel
            {
                Id = quickLink.Id,
                LinkCode = quickLink.LinkCode,
                Title = quickLink.Title,
                Subtitle = quickLink.Subtitle,
                DisplayArea = quickLink.DisplayArea,
                LinkType = quickLink.LinkType,
                Url = quickLink.Url,
                FileMasterId = quickLink.FileMasterId,
                CurrentFileName = quickLink.FileMaster == null ? null : (string.IsNullOrWhiteSpace(quickLink.FileMaster.DisplayName) ? quickLink.FileMaster.OriginalFileName : quickLink.FileMaster.DisplayName),
                CurrentObjectName = quickLink.FileMaster?.ObjectName,
                IconClass = quickLink.IconClass,
                IconToneClass = quickLink.IconToneClass,
                Description = quickLink.Description,
                OpenInNewTab = quickLink.OpenInNewTab,
                SortOrder = quickLink.SortOrder,
                IsActive = quickLink.IsActive,
                CreatedAt = quickLink.CreatedAt,
                UpdatedAt = quickLink.UpdatedAt
            };
        }

        private static HomeQuickLinkDetailsViewModel ToDetailsViewModel(HomeQuickLink quickLink)
        {
            return new HomeQuickLinkDetailsViewModel
            {
                Id = quickLink.Id,
                LinkCode = quickLink.LinkCode,
                Title = quickLink.Title,
                Subtitle = quickLink.Subtitle,
                DisplayArea = quickLink.DisplayArea,
                LinkType = quickLink.LinkType,
                Url = quickLink.Url,
                FileMasterId = quickLink.FileMasterId,
                FileDisplayName = quickLink.FileMaster == null ? null : (string.IsNullOrWhiteSpace(quickLink.FileMaster.DisplayName) ? quickLink.FileMaster.OriginalFileName : quickLink.FileMaster.DisplayName),
                ObjectName = quickLink.FileMaster?.ObjectName,
                IconClass = quickLink.IconClass,
                IconToneClass = quickLink.IconToneClass,
                Description = quickLink.Description,
                ContentType = quickLink.FileMaster?.ContentType,
                FileSizeText = quickLink.FileMaster == null ? null : $"{quickLink.FileMaster.FileSizeBytes:N0} bytes",
                FileCreatedAt = quickLink.FileMaster?.CreatedAt,
                OpenInNewTab = quickLink.OpenInNewTab,
                SortOrder = quickLink.SortOrder,
                IsActive = quickLink.IsActive,
                DownloadCount = quickLink.FileMaster?.DownloadCount ?? 0,
                CreatedAt = quickLink.CreatedAt,
                UpdatedAt = quickLink.UpdatedAt,
                UpdatedById = quickLink.UpdatedById
            };
        }

        private static string? TrimOrNull(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static string NormalizePathSegment(string value)
        {
            var normalized = (value ?? string.Empty).Trim().ToLowerInvariant();
            normalized = Regex.Replace(normalized, @"[^a-z0-9_\-]+", "-");
            normalized = normalized.Trim('-');
            return string.IsNullOrWhiteSpace(normalized) ? "general" : normalized;
        }
    }
}
