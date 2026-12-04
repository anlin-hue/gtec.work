using GTec.Application.Common.Models;
using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Iso
{
    public class IsoFormDownloadService : IIsoFormDownloadService
    {
        private readonly ApplicationDbContext _db;
        private readonly IIsoDownloadFileNameService _downloadFileNameService;

        public IsoFormDownloadService(
            ApplicationDbContext db,
            IIsoDownloadFileNameService downloadFileNameService)
        {
            _db = db;
            _downloadFileNameService = downloadFileNameService;
        }

        public async Task<PagedResult<IsoFormDownloadListItemDto>> GetPagedListAsync(
            IsoFormDownloadListFilterDto filter,
            CancellationToken cancellationToken = default)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : Math.Min(filter.PageSize, 100);

            var query = _db.IsoDocumentMasters
                .AsNoTracking()
                .Include(x => x.Category)
                .Include(x => x.CurrentVersion)!
                    .ThenInclude(x => x.FileMaster)
                .Where(x =>
                    x.IsActive &&
                    x.IsForm &&
                    x.IsDownloadable &&
                    x.Status == "Published" &&
                    x.CurrentVersion != null &&
                    x.CurrentVersion.IsCurrent &&
                    x.CurrentVersion.DeletedAt == null &&
                    x.CurrentVersion.Status == "Published" &&
                    x.CurrentVersion.FileMasterId.HasValue &&
                    x.CurrentVersion.FileMaster != null &&
                    x.CurrentVersion.FileMaster.IsActive &&
                    x.CurrentVersion.FileMaster.IsDownloadable)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.DocumentCode.Contains(keyword) ||
                    x.DocumentName.Contains(keyword) ||
                    (x.DocumentNameEn != null && x.DocumentNameEn.Contains(keyword)) ||
                    (x.ProcessCode != null && x.ProcessCode.Contains(keyword)) ||
                    (x.FormNo != null && x.FormNo.Contains(keyword)) ||
                    (x.CurrentVersion != null && x.CurrentVersion.OriginalFileName.Contains(keyword)) ||
                    (x.CurrentVersion != null && x.CurrentVersion.DisplayFileName != null && x.CurrentVersion.DisplayFileName.Contains(keyword)));
            }

            if (filter.CategoryId.HasValue)
            {
                query = query.Where(x => x.CategoryId == filter.CategoryId.Value);
            }

            if (!string.IsNullOrWhiteSpace(filter.FileExtension))
            {
                var extension = NormalizeExtension(filter.FileExtension);
                query = query.Where(x => x.CurrentVersion != null && x.CurrentVersion.FileMaster != null && x.CurrentVersion.FileMaster.FileExtension == extension);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var sortField = (filter.SortField ?? "SortOrder").Trim();
            var sortDirection = (filter.SortDirection ?? "asc").Trim().ToLowerInvariant();
            var isDescending = sortDirection == "desc";

            query = sortField switch
            {
                "DocumentCode" => isDescending ? query.OrderByDescending(x => x.DocumentCode) : query.OrderBy(x => x.DocumentCode),
                "DocumentName" => isDescending ? query.OrderByDescending(x => x.DocumentName) : query.OrderBy(x => x.DocumentName),
                "Category" => isDescending ? query.OrderByDescending(x => x.Category.CategoryCode) : query.OrderBy(x => x.Category.CategoryCode),
                "CurrentVersionNo" => isDescending ? query.OrderByDescending(x => x.CurrentVersionNo) : query.OrderBy(x => x.CurrentVersionNo),
                "CurrentPublishDate" => isDescending ? query.OrderByDescending(x => x.CurrentPublishDate) : query.OrderBy(x => x.CurrentPublishDate),
                "DownloadCount" => isDescending
                    ? query.OrderByDescending(x => x.CurrentVersion != null && x.CurrentVersion.FileMaster != null ? x.CurrentVersion.FileMaster.DownloadCount : 0)
                    : query.OrderBy(x => x.CurrentVersion != null && x.CurrentVersion.FileMaster != null ? x.CurrentVersion.FileMaster.DownloadCount : 0),
                _ => isDescending
                    ? query.OrderByDescending(x => x.SortOrder).ThenByDescending(x => x.DocumentCode)
                    : query.OrderBy(x => x.SortOrder).ThenBy(x => x.DocumentCode)
            };

            var items = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new IsoFormDownloadListItemDto
                {
                    DocumentId = x.Id,
                    DocumentVersionId = x.CurrentVersion == null ? null : x.CurrentVersion.Id,
                    DocumentCode = x.DocumentCode,
                    DocumentName = x.DocumentName,
                    DocumentNameEn = x.DocumentNameEn,
                    CategoryCode = x.Category.CategoryCode,
                    CategoryName = x.Category.CategoryName,
                    VersionNo = x.CurrentVersionNo,
                    PublishDate = x.CurrentPublishDate,
                    EffectiveDate = x.CurrentEffectiveDate,
                    OriginalFileName = x.CurrentVersion == null ? null : x.CurrentVersion.OriginalFileName,
                    DisplayFileName = x.CurrentVersion == null ? null : x.CurrentVersion.DisplayFileName,
                    FileMasterId = x.CurrentVersion == null ? null : x.CurrentVersion.FileMasterId,
                    FileExtension = x.CurrentVersion == null || x.CurrentVersion.FileMaster == null ? null : x.CurrentVersion.FileMaster.FileExtension,
                    FileSizeBytes = x.CurrentVersion == null || x.CurrentVersion.FileMaster == null ? null : x.CurrentVersion.FileMaster.FileSizeBytes,
                    DownloadCount = x.CurrentVersion == null || x.CurrentVersion.FileMaster == null ? 0 : x.CurrentVersion.FileMaster.DownloadCount,
                    Status = x.Status,
                    CanDownload = x.CurrentVersion != null &&
                                  x.CurrentVersion.IsCurrent &&
                                  x.CurrentVersion.DeletedAt == null &&
                                  x.CurrentVersion.Status == "Published" &&
                                  x.CurrentVersion.FileMaster != null &&
                                  x.CurrentVersion.FileMaster.IsActive &&
                                  x.CurrentVersion.FileMaster.IsDownloadable
                })
                .ToListAsync(cancellationToken);

            return new PagedResult<IsoFormDownloadListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<IReadOnlyList<IsoDocumentCategoryOptionDto>> GetCategoryOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.IsoDocumentCategories
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.CategoryCode)
                .Select(x => new IsoDocumentCategoryOptionDto
                {
                    Id = x.Id,
                    CategoryCode = x.CategoryCode,
                    CategoryName = x.CategoryName,
                    CategoryLevel = x.CategoryLevel
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<string>> GetFileExtensionOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.IsoDocumentMasters
                .AsNoTracking()
                .Where(x =>
                    x.IsActive &&
                    x.IsForm &&
                    x.IsDownloadable &&
                    x.Status == "Published" &&
                    x.CurrentVersion != null &&
                    x.CurrentVersion.FileMaster != null &&
                    x.CurrentVersion.FileMaster.IsActive &&
                    x.CurrentVersion.FileMaster.IsDownloadable)
                .Select(x => x.CurrentVersion != null && x.CurrentVersion.FileMaster != null ? x.CurrentVersion.FileMaster.FileExtension : null)
                .Where(x => x != null && x != string.Empty)
                .Distinct()
                .OrderBy(x => x)
                .Select(x => x!)
                .ToListAsync(cancellationToken);
        }

        public async Task<IsoFormDownloadFileDto?> GetDownloadFileAsync(int documentVersionId, CancellationToken cancellationToken = default)
        {
            var file = await _db.IsoDocumentVersions
                .AsNoTracking()
                .Include(x => x.Document)
                .Include(x => x.FileMaster)
                .Where(x =>
                    x.Id == documentVersionId &&
                    x.IsCurrent &&
                    x.DeletedAt == null &&
                    x.Status == "Published" &&
                    x.FileMasterId.HasValue &&
                    x.FileMaster != null &&
                    x.FileMaster.IsActive &&
                    x.FileMaster.IsDownloadable &&
                    x.Document.IsActive &&
                    x.Document.IsForm &&
                    x.Document.IsDownloadable &&
                    x.Document.Status == "Published")
                .Select(x => new
                {
                    x.DocumentId,
                    DocumentVersionId = x.Id,
                    FileMasterId = x.FileMasterId!.Value,
                    x.Document.DocumentCode,
                    x.Document.DocumentName,
                    x.VersionNo,
                    x.PublishDate,
                    x.FileMaster!.ObjectName,
                    SourceFileName = x.FileMaster.OriginalFileName
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (file == null)
            {
                return null;
            }

            return new IsoFormDownloadFileDto
            {
                DocumentId = file.DocumentId,
                DocumentVersionId = file.DocumentVersionId,
                FileMasterId = file.FileMasterId,
                DocumentCode = file.DocumentCode,
                DocumentName = file.DocumentName,
                VersionNo = file.VersionNo,
                ObjectName = file.ObjectName,
                DownloadFileName = _downloadFileNameService.BuildStandardDocumentFileName(
                    file.DocumentCode,
                    file.DocumentName,
                    file.VersionNo,
                    file.PublishDate,
                    file.SourceFileName)
            };
        }

        public async Task WriteDownloadLogAsync(
            IsoFormDownloadFileDto file,
            string? userId,
            string? ipAddress,
            string? userAgent,
            CancellationToken cancellationToken = default)
        {
            _db.IsoDocumentDownloadLogs.Add(new IsoDocumentDownloadLog
            {
                DocumentId = file.DocumentId,
                DocumentVersionId = file.DocumentVersionId,
                FileMasterId = file.FileMasterId,
                DownloadedById = Truncate(userId, 450),
                DownloadedAt = DateTime.UtcNow,
                DownloadFileName = Truncate(file.DownloadFileName, 255),
                IpAddress = Truncate(ipAddress, 64),
                UserAgent = Truncate(userAgent, 512),
                Remark = "FORM_DOWNLOAD_CENTER"
            });

            await _db.SaveChangesAsync(cancellationToken);
        }

        private static string NormalizeExtension(string value)
        {
            var extension = value.Trim();
            return extension.StartsWith('.') ? extension : $".{extension}";
        }

        private static string? Truncate(string? value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            return value.Length <= maxLength ? value : value[..maxLength];
        }
    }
}
