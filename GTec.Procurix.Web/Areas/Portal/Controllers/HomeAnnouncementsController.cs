using GTec.Application.Common.Models;
using GTec.Application.Storage;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Portal.Models;
using GTec.Procurix.Web.Common.Security;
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
    public class HomeAnnouncementsController : Controller
    {
        private const int MaxUploadBytes = 50 * 1024 * 1024;

        private readonly ApplicationDbContext _db;
        private readonly IFileStorageAppService _fileStorageAppService;
        private readonly StorageOptions _storageOptions;

        public HomeAnnouncementsController(
            ApplicationDbContext db,
            IFileStorageAppService fileStorageAppService,
            IOptions<StorageOptions> storageOptions)
        {
            _db = db;
            _fileStorageAppService = fileStorageAppService;
            _storageOptions = storageOptions.Value;
        }

        [Authorize(Policy = "Portal.HomeAnnouncements.View")]
        [HttpGet]
        public async Task<IActionResult> Index(HomeAnnouncementListFilterViewModel filter, CancellationToken cancellationToken)
        {
            await EnsureDefaultHomeAnnouncementAsync(cancellationToken);

            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : Math.Min(filter.PageSize, 100);

            var query = _db.HomeAnnouncements.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.AnnouncementCode.Contains(keyword) ||
                    x.CategoryCode.Contains(keyword) ||
                    x.Title.Contains(keyword) ||
                    x.Summary.Contains(keyword) ||
                    x.Content.Contains(keyword) ||
                    (x.Subtitle != null && x.Subtitle.Contains(keyword)) ||
                    (x.LinkText != null && x.LinkText.Contains(keyword)) ||
                    (x.LinkUrl != null && x.LinkUrl.Contains(keyword)));
            }

            if (!string.IsNullOrWhiteSpace(filter.CategoryCode))
            {
                var categoryCode = filter.CategoryCode.Trim().ToUpperInvariant();
                query = query.Where(x => x.CategoryCode == categoryCode);
            }

            if (filter.DisplayInHeroSlider.HasValue)
            {
                query = query.Where(x => x.DisplayInHeroSlider == filter.DisplayInHeroSlider.Value);
            }

            if (filter.DisplayInNoticeBoard.HasValue)
            {
                query = query.Where(x => x.DisplayInNoticeBoard == filter.DisplayInNoticeBoard.Value);
            }

            if (filter.IsPinned.HasValue)
            {
                query = query.Where(x => x.IsPinned == filter.IsPinned.Value);
            }

            if (filter.IsPublished.HasValue)
            {
                query = query.Where(x => x.IsPublished == filter.IsPublished.Value);
            }

            if (filter.IsActive.HasValue)
            {
                query = query.Where(x => x.IsActive == filter.IsActive.Value);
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
                    .Where(x => x.IsActive && x.ModuleCode == "HOME" && x.ReferenceType == "HOME_ANNOUNCEMENT" && x.FileCategory == "announcement-attachment" && referenceIds.Contains(x.ReferenceId))
                    .GroupBy(x => x.ReferenceId)
                    .Select(x => new { ReferenceId = x.Key, Count = x.Count() })
                    .ToDictionaryAsync(x => x.ReferenceId, x => x.Count, cancellationToken);

                foreach (var item in items)
                {
                    item.AttachmentCount = attachmentCounts.TryGetValue(item.Id.ToString(), out var count) ? count : 0;
                }
            }

            ViewBag.Filter = filter;

            return View(new PagedResult<HomeAnnouncementListItemViewModel>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            });
        }

        [Authorize(Policy = "Portal.HomeAnnouncements.Create")]
        [HttpGet]
        public IActionResult Create()
        {
            return View(new HomeAnnouncementEditViewModel
            {
                AnnouncementCode = string.Empty,
                CategoryCode = "GENERAL",
                Title = string.Empty,
                Summary = string.Empty,
                Content = string.Empty,
                IconClass = "ki-filled ki-notification-on",
                IconToneClass = "text-primary",
                BadgeText = "一般",
                BadgeClass = "kt-badge-secondary kt-badge-outline",
                LinkText = "查看公告內容",
                LinkUrl = string.Empty,
                ImagePath = string.Empty,
                ImageDarkPath = string.Empty,
                DisplayInHeroSlider = false,
                HeroSortOrder = 100,
                DisplayInNoticeBoard = true,
                IsPinned = false,
                PinnedSortOrder = 100,
                NoticeSortOrder = 100,
                IsActive = true,
                IsPublished = true,
                PublishedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow
            });
        }

        [Authorize(Policy = "Portal.HomeAnnouncements.Create")]
        [HttpGet]
        public async Task<IActionResult> GenerateCode(string categoryCode, CancellationToken cancellationToken)
        {
            try { return Json(new { announcementCode = await PreviewAnnouncementCodeAsync(categoryCode, cancellationToken), message = "" }); }
            catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
        }
        private async Task<string> PreviewAnnouncementCodeAsync(string categoryCode, CancellationToken cancellationToken)
        {
            var normalizedCategoryCode = (categoryCode ?? string.Empty).Trim().ToUpperInvariant();
            var categoryExists = HomeAnnouncementOptions.Categories
                .Any(x => string.Equals(x.Value, normalizedCategoryCode, StringComparison.OrdinalIgnoreCase));

            if (!categoryExists)
            {
                throw new InvalidOperationException("請先選擇有效的公告分類。");
            }

            var prefix = normalizedCategoryCode + "_";
            var existingCodes = await _db.HomeAnnouncements
                .AsNoTracking()
                .Where(x => x.AnnouncementCode.StartsWith(prefix))
                .Select(x => x.AnnouncementCode)
                .ToListAsync(cancellationToken);

            var pattern = new Regex("^" + Regex.Escape(prefix) + @"(?<sequence>\d{5})$", RegexOptions.CultureInvariant);
            var maxSequence = existingCodes
                .Select(code => pattern.Match(code ?? string.Empty))
                .Where(match => match.Success)
                .Select(match => int.TryParse(match.Groups["sequence"].Value, out var value) ? value : 0)
                .DefaultIfEmpty(0)
                .Max();

            return $"{prefix}{checked(maxSequence + 1):00000}";
        }

        [Authorize(Policy = "Portal.HomeAnnouncements.Create")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(HomeAnnouncementEditViewModel model, CancellationToken cancellationToken)
        {
            if (model.AutoNumber)
            {
                ModelState.Remove(nameof(model.AnnouncementCode));
                try { model.AnnouncementCode = await PreviewAnnouncementCodeAsync(model.CategoryCode, cancellationToken); }
                catch (InvalidOperationException ex) { ModelState.AddModelError(nameof(model.CategoryCode), ex.Message); }
            }
            NormalizeEditModel(model, true);
            ValidateEditModel(model);
            if (!ModelState.IsValid) return View(model);
            var prepared = new List<FileUploadResultDto>();
            var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
            try
            {
                var order = 10;
                foreach (var file in model.UploadFiles)
                {
                    prepared.Add(await UploadAnnouncementFileAsync(0, model.AnnouncementCode, model.Title, file, order, actor, cancellationToken));
                    order += 10;
                }
                await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
                await GTec.Infrastructure.Services.Common.NumberingCommitLock.AcquireAsync(_db, "Announcement", cancellationToken);
                if (model.AutoNumber) model.AnnouncementCode = await PreviewAnnouncementCodeAsync(model.CategoryCode, cancellationToken);
                if (await _db.HomeAnnouncements.AnyAsync(x => x.AnnouncementCode == model.AnnouncementCode, cancellationToken))
                    throw new InvalidOperationException("公告代碼已存在，請使用其他代碼。");
                var announcement = BuildAnnouncementFromModel(model, null);
                announcement.CreatedAt = DateTime.UtcNow;
                announcement.UpdatedById = actor;
                _db.HomeAnnouncements.Add(announcement);
                await _db.SaveChangesAsync(cancellationToken);
                foreach (var file in prepared)
                {
                    var metadata = await _db.FileMasters.SingleAsync(x => x.Id == file.FileMasterId, cancellationToken);
                    metadata.ReferenceId = announcement.Id.ToString();
                }
                await _db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                TempData["HomeAnnouncementSuccess"] = "首頁公告已新增。";
                return RedirectToAction(nameof(Details), new { id = announcement.Id, key = "portal_01" });
            }
            catch (Exception ex)
            {
                _db.ChangeTracker.Clear();
                foreach (var file in prepared)
                {
                    try { await _fileStorageAppService.DeleteAsync(file.ObjectName, actor, CancellationToken.None); }
                    catch { /* Retain metadata if cleanup fails. */ }
                }
                ModelState.AddModelError(string.Empty, ex.Message);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            await EnsureDefaultHomeAnnouncementAsync(cancellationToken);

            var announcement = await _db.HomeAnnouncements.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (announcement == null)
            {
                TempData["HomeAnnouncementError"] = "找不到指定的首頁公告。";
                return RedirectToAction(nameof(Index), new { key = "portal_01" });
            }

            var attachments = await _db.FileMasters
                .AsNoTracking()
                .Where(x => x.IsActive && x.ModuleCode == "HOME" && x.ReferenceType == "HOME_ANNOUNCEMENT" && x.ReferenceId == id.ToString() && x.FileCategory == "announcement-attachment")
                .OrderBy(x => x.DisplayName ?? x.OriginalFileName)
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

            var vm = ToDetailsViewModel(announcement);
            vm.AttachmentCount = attachments.Count;
            vm.Attachments = attachments;

            return View(vm);
        }

        [Authorize(Policy = "Portal.HomeAnnouncements.Edit")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            await EnsureDefaultHomeAnnouncementAsync(cancellationToken);

            var announcement = await _db.HomeAnnouncements.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (announcement == null)
            {
                TempData["HomeAnnouncementError"] = "找不到指定的首頁公告。";
                return RedirectToAction(nameof(Index), new { key = "portal_01" });
            }

            var model = ToEditViewModel(announcement);
            model.ExistingAttachments = await GetAnnouncementAttachmentsAsync(id, cancellationToken);
            return View(model);
        }

        [Authorize(Policy = "Portal.HomeAnnouncements.Edit")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, HomeAnnouncementEditViewModel model, CancellationToken cancellationToken)
        {
            if (id != model.Id)
            {
                return BadRequest();
            }

            var announcement = await _db.HomeAnnouncements.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (announcement == null)
            {
                TempData["HomeAnnouncementError"] = "找不到指定的首頁公告。";
                return RedirectToAction(nameof(Index), new { key = "portal_01" });
            }

            model.AnnouncementCode = announcement.AnnouncementCode;
            NormalizeEditModel(model, false);
            ValidateEditModel(model);

            if (!ModelState.IsValid)
            {
                model.CreatedAt = announcement.CreatedAt;
                model.UpdatedAt = announcement.UpdatedAt;
                model.ExistingAttachments = await GetAnnouncementAttachmentsAsync(id, cancellationToken);
                return View(model);
            }

            try
            {
                var replacements = model.ReplacementFiles
                    .Where(x => x.File != null)
                    .ToDictionary(x => x.AttachmentId, x => x.File!);

                await ApplyAttachmentChangesAsync(
                    announcement.Id,
                    announcement.AnnouncementCode,
                    model.Title,
                    model.UploadFiles,
                    replacements,
                    model.RemoveAttachmentIds,
                    User.FindFirstValue(ClaimTypes.NameIdentifier),
                    cancellationToken);
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                model.CreatedAt = announcement.CreatedAt;
                model.UpdatedAt = announcement.UpdatedAt;
                model.ExistingAttachments = await GetAnnouncementAttachmentsAsync(id, cancellationToken);
                return View(model);
            }

            BuildAnnouncementFromModel(model, announcement);
            announcement.UpdatedAt = DateTime.UtcNow;
            announcement.UpdatedById = User.FindFirstValue(ClaimTypes.NameIdentifier);
            await _db.SaveChangesAsync(cancellationToken);

            TempData["HomeAnnouncementSuccess"] = "首頁公告已更新。";
            return RedirectToAction(nameof(Details), new { id = announcement.Id, key = "portal_01" });
        }



        [Authorize(Policy = "Portal.HomeAnnouncements.Delete")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            await EnsureDefaultHomeAnnouncementAsync(cancellationToken);

            var announcement = await _db.HomeAnnouncements.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (announcement == null)
            {
                TempData["HomeAnnouncementError"] = "找不到指定的首頁公告。";
                return RedirectToAction(nameof(Index), new { key = "portal_01" });
            }

            var attachments = await _db.FileMasters
                .AsNoTracking()
                .Where(x => x.IsActive && x.ModuleCode == "HOME" && x.ReferenceType == "HOME_ANNOUNCEMENT" && x.ReferenceId == id.ToString() && x.FileCategory == "announcement-attachment")
                .OrderBy(x => x.DisplayName ?? x.OriginalFileName)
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

            var vm = ToDetailsViewModel(announcement);
            vm.AttachmentCount = attachments.Count;
            vm.Attachments = attachments;

            return View(vm);
        }

        [Authorize(Policy = "Portal.HomeAnnouncements.Delete")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            var announcement = await _db.HomeAnnouncements.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (announcement == null)
            {
                TempData["HomeAnnouncementError"] = "找不到指定的首頁公告。";
                return RedirectToAction(nameof(Index), new { key = "portal_01" });
            }

            announcement.IsActive = false;
            announcement.IsPublished = false;
            announcement.DisplayInHeroSlider = false;
            announcement.DisplayInNoticeBoard = false;
            announcement.IsPinned = false;
            announcement.UpdatedAt = DateTime.UtcNow;
            announcement.UpdatedById = User.FindFirstValue(ClaimTypes.NameIdentifier);

            await _db.SaveChangesAsync(cancellationToken);

            TempData["HomeAnnouncementSuccess"] = "首頁公告已停用。";
            return RedirectToAction(nameof(Index), new { key = "portal_01" });
        }

        [HttpGet("{fileMasterId:int}")]
        public async Task<IActionResult> Download(int fileMasterId, CancellationToken cancellationToken)
        {
            var file = await _db.FileMasters
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == fileMasterId && x.IsActive && x.IsDownloadable && x.ModuleCode == "HOME" && x.ReferenceType == "HOME_ANNOUNCEMENT" && x.FileCategory == "announcement-attachment", cancellationToken);

            if (file == null)
            {
                TempData["HomeAnnouncementError"] = "找不到可下載的公告附件。";
                return RedirectToAction(nameof(Index), new { key = "portal_01" });
            }

            var result = await _fileStorageAppService.DownloadAsync(
                file.ObjectName,
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                Request.Headers.UserAgent.ToString(),
                cancellationToken);

            return File(result.Content, result.ContentType, result.FileName);
        }

        private HomeAnnouncement BuildAnnouncementFromModel(HomeAnnouncementEditViewModel model, HomeAnnouncement? announcement)
        {
            announcement ??= new HomeAnnouncement();

            if (announcement.Id == 0)
            {
                announcement.AnnouncementCode = model.AnnouncementCode;
            }

            announcement.CategoryCode = model.CategoryCode;
            announcement.Title = model.Title.Trim();
            announcement.Subtitle = TrimOrNull(model.Subtitle);
            announcement.Summary = model.Summary.Trim();
            announcement.Content = AnnouncementHtmlSanitizer.SanitizeForStorage(model.Content);
            announcement.IconClass = model.IconClass.Trim();
            announcement.IconToneClass = model.IconToneClass.Trim();
            announcement.BadgeText = model.BadgeText.Trim();
            announcement.BadgeClass = model.BadgeClass.Trim();
            announcement.LinkText = TrimOrNull(model.LinkText);
            announcement.LinkUrl = TrimOrNull(model.LinkUrl);
            announcement.OpenInNewTab = model.OpenInNewTab;

            announcement.Point1 = TrimOrNull(model.Point1);
            announcement.Point2 = TrimOrNull(model.Point2);
            announcement.Point3 = TrimOrNull(model.Point3);
            announcement.Point4 = TrimOrNull(model.Point4);
            announcement.ImagePath = TrimOrNull(model.ImagePath);
            announcement.ImageDarkPath = TrimOrNull(model.ImageDarkPath);

            announcement.DisplayInHeroSlider = model.DisplayInHeroSlider;
            announcement.HeroSortOrder = model.HeroSortOrder;
            announcement.HeroStartAt = model.HeroStartAt;
            announcement.HeroEndAt = model.HeroEndAt;

            announcement.DisplayInNoticeBoard = model.DisplayInNoticeBoard;
            announcement.IsPinned = model.IsPinned;
            announcement.PinnedSortOrder = model.PinnedSortOrder;
            announcement.PinnedUntil = model.PinnedUntil;
            announcement.NoticeSortOrder = model.NoticeSortOrder;
            announcement.NoticeStartAt = model.NoticeStartAt;
            announcement.NoticeEndAt = model.NoticeEndAt;

            announcement.IsActive = model.IsActive;
            announcement.IsPublished = model.IsPublished;
            announcement.PublishedAt = model.IsPublished ? model.PublishedAt ?? DateTime.UtcNow : model.PublishedAt;
            announcement.PublishStartAt = model.PublishStartAt;
            announcement.PublishEndAt = model.PublishEndAt;


            return announcement;
        }

        private static void NormalizeEditModel(HomeAnnouncementEditViewModel model, bool isCreate)
        {
            if (isCreate)
            {
                model.AnnouncementCode = (model.AnnouncementCode ?? string.Empty).Trim().ToUpperInvariant();
            }

            model.CategoryCode = string.IsNullOrWhiteSpace(model.CategoryCode) ? "GENERAL" : model.CategoryCode.Trim().ToUpperInvariant();
            model.IconClass = string.IsNullOrWhiteSpace(model.IconClass) ? "ki-filled ki-notification-on" : model.IconClass.Trim();
            model.IconToneClass = string.IsNullOrWhiteSpace(model.IconToneClass) ? "text-primary" : model.IconToneClass.Trim();
            model.BadgeText = string.IsNullOrWhiteSpace(model.BadgeText) ? "一般" : model.BadgeText.Trim();
            model.BadgeClass = string.IsNullOrWhiteSpace(model.BadgeClass) ? "kt-badge-secondary kt-badge-outline" : model.BadgeClass.Trim();
        }

        private void ValidateEditModel(HomeAnnouncementEditViewModel model)
        {
            model.UploadFiles ??= new List<IFormFile>();
            model.ReplacementFiles ??= new List<HomeAnnouncementReplacementFileInput>();
            model.RemoveAttachmentIds ??= new List<int>();

            if (model.DisplayInNoticeBoard && model.IsPinned && string.IsNullOrWhiteSpace(model.BadgeText))
            {
                ModelState.AddModelError(nameof(model.BadgeText), "顯示於首頁公告欄時，請輸入標籤文字。");
            }

            foreach (var file in model.UploadFiles.Concat(model.ReplacementFiles.Where(x => x.File != null).Select(x => x.File!)))
            {
                if (file.Length <= 0)
                {
                    ModelState.AddModelError(nameof(model.UploadFiles), $"附件「{file.FileName}」沒有檔案內容。");
                }
                else if (file.Length > MaxUploadBytes)
                {
                    ModelState.AddModelError(nameof(model.UploadFiles), $"附件「{file.FileName}」不可超過 50 MB。");
                }
            }

            var replacementIds = model.ReplacementFiles
                .Where(x => x.File != null)
                .Select(x => x.AttachmentId)
                .ToHashSet();
            var duplicateActions = model.RemoveAttachmentIds.Distinct().Where(replacementIds.Contains).ToArray();
            if (duplicateActions.Length > 0)
            {
                ModelState.AddModelError(nameof(model.UploadFiles), "同一附件不可同時標記為替換與移除。");
            }
        }

        private async Task ApplyAttachmentChangesAsync(
            int announcementId,
            string announcementCode,
            string title,
            IReadOnlyCollection<IFormFile> uploadFiles,
            IReadOnlyDictionary<int, IFormFile> replacementFiles,
            IReadOnlyCollection<int> removeAttachmentIds,
            string? userId,
            CancellationToken cancellationToken)
        {
            var existingFiles = await _db.FileMasters
                .Where(x => x.IsActive
                    && x.ModuleCode == "HOME"
                    && x.ReferenceType == "HOME_ANNOUNCEMENT"
                    && x.ReferenceId == announcementId.ToString()
                    && x.FileCategory == "announcement-attachment")
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);

            var existingById = existingFiles.ToDictionary(x => x.Id);
            var requestedIds = replacementFiles.Keys.Concat(removeAttachmentIds).Distinct().ToArray();
            if (requestedIds.Any(id => !existingById.ContainsKey(id)))
            {
                throw new InvalidOperationException("附件資料已變更，請重新整理頁面後再操作。");
            }

            foreach (var replacement in replacementFiles.OrderBy(x => existingById[x.Key].SortOrder))
            {
                var oldFile = existingById[replacement.Key];
                var uploaded = await UploadAnnouncementFileAsync(
                    announcementId,
                    announcementCode,
                    title,
                    replacement.Value,
                    oldFile.SortOrder,
                    userId,
                    cancellationToken);

                try
                {
                    // 新檔已成功寫入後才刪除舊檔；失敗時舊檔仍保持有效。
                    await _fileStorageAppService.DeleteAsync(oldFile.ObjectName, userId, cancellationToken);
                }
                catch
                {
                    var uploadedFile = await _db.FileMasters.AsNoTracking()
                        .FirstOrDefaultAsync(x => x.Id == uploaded.FileMasterId && x.IsActive, CancellationToken.None);
                    if (uploadedFile != null)
                    {
                        try
                        {
                            await _fileStorageAppService.DeleteAsync(uploadedFile.ObjectName, userId, CancellationToken.None);
                        }
                        catch
                        {
                            // 保留原始刪除例外；FileMaster 可追蹤未清理的新檔。
                        }
                    }

                    throw new InvalidOperationException($"附件「{oldFile.OriginalFileName}」替換失敗，原附件仍予保留。");
                }
            }

            foreach (var removeId in removeAttachmentIds.Distinct())
            {
                await _fileStorageAppService.DeleteAsync(existingById[removeId].ObjectName, userId, cancellationToken);
            }

            var nextSortOrder = existingFiles
                .Where(x => x.IsActive && !removeAttachmentIds.Contains(x.Id) && !replacementFiles.ContainsKey(x.Id))
                .Select(x => x.SortOrder)
                .DefaultIfEmpty(0)
                .Max() + 1;

            var uploadedNewFileIds = new List<int>();
            try
            {
                foreach (var uploadFile in uploadFiles)
                {
                    var uploaded = await UploadAnnouncementFileAsync(
                        announcementId,
                        announcementCode,
                        title,
                        uploadFile,
                        nextSortOrder++,
                        userId,
                        cancellationToken);
                    uploadedNewFileIds.Add(uploaded.FileMasterId);
                }
            }
            catch
            {
                foreach (var uploadedId in uploadedNewFileIds)
                {
                    var uploadedFile = await _db.FileMasters.AsNoTracking()
                        .FirstOrDefaultAsync(x => x.Id == uploadedId && x.IsActive, CancellationToken.None);
                    if (uploadedFile != null)
                    {
                        try
                        {
                            await _fileStorageAppService.DeleteAsync(uploadedFile.ObjectName, userId, CancellationToken.None);
                        }
                        catch
                        {
                            // 保留上傳例外；FileMaster 可追蹤未清理的新檔。
                        }
                    }
                }

                throw new InvalidOperationException("新增公告附件失敗，系統已回復本次尚未完成的新增作業。");
            }
        }

        private async Task<FileUploadResultDto> UploadAnnouncementFileAsync(
            int announcementId,
            string announcementCode,
            string title,
            IFormFile uploadFile,
            int sortOrder,
            string? userId,
            CancellationToken cancellationToken)
        {
            await using var stream = uploadFile.OpenReadStream();
            return await _fileStorageAppService.UploadAsync(new FileUploadRequestDto
            {
                Content = stream,
                OriginalFileName = uploadFile.FileName,
                DisplayName = uploadFile.FileName,
                ContentType = uploadFile.ContentType,
                FileSizeBytes = uploadFile.Length,
                Prefix = BuildAnnouncementAttachmentPrefix(announcementCode),
                ModuleCode = "HOME",
                ReferenceType = "HOME_ANNOUNCEMENT",
                ReferenceId = announcementId.ToString(),
                FileCategory = "announcement-attachment",
                Description = title,
                SourceType = "UPLOAD",
                AccessScope = "INTERNAL",
                IsPublic = false,
                IsDownloadable = true,
                SortOrder = sortOrder,
                UserId = userId
            }, cancellationToken);
        }

        private async Task<List<HomeAnnouncementAttachmentViewModel>> GetAnnouncementAttachmentsAsync(
            int announcementId,
            CancellationToken cancellationToken)
        {
            return await _db.FileMasters
                .AsNoTracking()
                .Where(x => x.IsActive
                    && x.ModuleCode == "HOME"
                    && x.ReferenceType == "HOME_ANNOUNCEMENT"
                    && x.ReferenceId == announcementId.ToString()
                    && x.FileCategory == "announcement-attachment")
                .OrderBy(x => x.DisplayName ?? x.OriginalFileName)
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
        }

        private static string BuildAnnouncementAttachmentPrefix(string announcementCode)
        {
            return $"home/announcements/{NormalizePathSegment(announcementCode)}/";
        }

        private static string NormalizePathSegment(string value)
        {
            var normalized = Regex.Replace((value ?? string.Empty).Trim().ToLowerInvariant(), @"[^a-z0-9\-_]+", "-").Trim('-');
            return string.IsNullOrWhiteSpace(normalized) ? "default" : normalized;
        }

        private static string? TrimOrNull(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static HomeAnnouncementEditViewModel ToEditViewModel(HomeAnnouncement announcement)
        {
            return new HomeAnnouncementEditViewModel
            {
                Id = announcement.Id,
                AnnouncementCode = announcement.AnnouncementCode,
                CategoryCode = announcement.CategoryCode,
                Title = announcement.Title,
                Subtitle = announcement.Subtitle,
                Summary = announcement.Summary,
                Content = announcement.Content,
                IconClass = announcement.IconClass,
                IconToneClass = announcement.IconToneClass,
                BadgeText = announcement.BadgeText,
                BadgeClass = announcement.BadgeClass,
                LinkText = announcement.LinkText,
                LinkUrl = announcement.LinkUrl,
                OpenInNewTab = announcement.OpenInNewTab,
                Point1 = announcement.Point1,
                Point2 = announcement.Point2,
                Point3 = announcement.Point3,
                Point4 = announcement.Point4,
                ImagePath = announcement.ImagePath,
                ImageDarkPath = announcement.ImageDarkPath,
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
                UpdatedAt = announcement.UpdatedAt
            };
        }

        private static HomeAnnouncementDetailsViewModel ToDetailsViewModel(HomeAnnouncement announcement)
        {
            return new HomeAnnouncementDetailsViewModel
            {
                Id = announcement.Id,
                AnnouncementCode = announcement.AnnouncementCode,
                CategoryCode = announcement.CategoryCode,
                Title = announcement.Title,
                Subtitle = announcement.Subtitle,
                Summary = announcement.Summary,
                Content = AnnouncementHtmlSanitizer.SanitizeForDisplay(announcement.Content),
                IconClass = announcement.IconClass,
                IconToneClass = announcement.IconToneClass,
                BadgeText = announcement.BadgeText,
                BadgeClass = announcement.BadgeClass,
                LinkText = announcement.LinkText,
                LinkUrl = announcement.LinkUrl,
                OpenInNewTab = announcement.OpenInNewTab,
                Point1 = announcement.Point1,
                Point2 = announcement.Point2,
                Point3 = announcement.Point3,
                Point4 = announcement.Point4,
                ImagePath = announcement.ImagePath,
                ImageDarkPath = announcement.ImageDarkPath,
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
                UpdatedById = announcement.UpdatedById
            };
        }

        private async Task EnsureDefaultHomeAnnouncementAsync(CancellationToken cancellationToken)
        {
            if (await _db.HomeAnnouncements.AnyAsync(cancellationToken))
            {
                return;
            }

            _db.HomeAnnouncements.Add(new HomeAnnouncement
            {
                AnnouncementCode = "SECURITY_NOTICE",
                CategoryCode = "SECURITY",
                Title = "落實 Google Workspace 使用安全",
                Subtitle = "吉大工程雲端辦公資安宣告",
                Summary = "吉大工程以 Google Workspace 作為雲端辦公平台，請務必妥善保護個人帳號與公司文件。",
                Content = "吉大工程以 Google Workspace 作為雲端辦公平台，請務必妥善保護個人帳號與公司文件。除定期修改密碼外，也請確認帳號安全設定、雙重驗證狀態、文件分享權限與郵件連結來源，避免帳號遭冒用、資料遭未授權存取或造成資訊外洩。",
                Point1 = "定期修改密碼",
                Point2 = "不共用帳號密碼",
                Point3 = "妥善設定分享權限",
                Point4 = "警覺釣魚郵件連結",
                ImagePath = "assets/media/illustrations/5.svg",
                ImageDarkPath = "assets/media/illustrations/5-dark.svg",
                IconClass = "ki-filled ki-notification-on",
                IconToneClass = "text-primary",
                BadgeText = "資安公告",
                BadgeClass = "kt-badge-primary kt-badge-outline",
                LinkText = "查看公告內容",
                LinkUrl = "javascript:void(0);",
                DisplayInHeroSlider = true,
                HeroSortOrder = 10,
                DisplayInNoticeBoard = true,
                IsPinned = true,
                PinnedSortOrder = 10,
                NoticeSortOrder = 10,
                IsActive = true,
                IsPublished = true,
                PublishedAt = new DateTime(2026, 5, 15, 0, 0, 0, DateTimeKind.Utc),
                CreatedAt = DateTime.UtcNow
            });

            await _db.SaveChangesAsync(cancellationToken);
        }
    }
}
