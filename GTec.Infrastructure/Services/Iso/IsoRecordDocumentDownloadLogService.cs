using GTec.Application.Common.Models;
using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Iso
{
    public class IsoRecordDocumentDownloadLogService : IIsoRecordDocumentDownloadLogService
    {
        private readonly ApplicationDbContext _db;
        private readonly IIsoRecordAccessService _accessService;

        public IsoRecordDocumentDownloadLogService(
            ApplicationDbContext db,
            IIsoRecordAccessService accessService)
        {
            _db = db;
            _accessService = accessService;
        }

        public async Task<PagedResult<IsoRecordDocumentDownloadLogListItemDto>> GetPagedListAsync(
            IsoRecordDocumentDownloadLogListFilterDto filter,
            string? currentUserId = null,
            CancellationToken cancellationToken = default)
        {
            NormalizeFilter(filter);

            var query = _db.IsoRecordDocumentDownloadLogs
                .AsNoTracking()
                .Include(x => x.RecordDocument)
                .Include(x => x.RecordDocumentVersion)
                .AsQueryable();

            var accessibleIds = await _accessService.GetAccessibleRecordDocumentIdsAsync(currentUserId, "View", cancellationToken);
            if (accessibleIds != null)
            {
                query = accessibleIds.Count == 0
                    ? query.Where(x => false)
                    : query.Where(x => accessibleIds.Contains(x.RecordDocumentId));
            }

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.RecordDocument.RecordNo.Contains(keyword) ||
                    x.RecordDocument.RecordTitle.Contains(keyword) ||
                    (x.DownloadFileName != null && x.DownloadFileName.Contains(keyword)) ||
                    (x.DownloadedById != null && x.DownloadedById.Contains(keyword)) ||
                    (x.IpAddress != null && x.IpAddress.Contains(keyword)));
            }

            if (filter.RecordDocumentId.HasValue)
            {
                query = query.Where(x => x.RecordDocumentId == filter.RecordDocumentId.Value);
            }

            if (filter.RecordDocumentVersionId.HasValue)
            {
                query = query.Where(x => x.RecordDocumentVersionId == filter.RecordDocumentVersionId.Value);
            }

            if (!string.IsNullOrWhiteSpace(filter.DownloadedById))
            {
                var downloadedById = filter.DownloadedById.Trim();
                query = query.Where(x => x.DownloadedById == downloadedById);
            }

            if (filter.DownloadedAtFrom.HasValue)
            {
                query = query.Where(x => x.DownloadedAt >= filter.DownloadedAtFrom.Value.Date);
            }

            if (filter.DownloadedAtTo.HasValue)
            {
                var endDate = filter.DownloadedAtTo.Value.Date.AddDays(1).AddTicks(-1);
                query = query.Where(x => x.DownloadedAt <= endDate);
            }

            var totalCount = await query.CountAsync(cancellationToken);
            var sortField = (filter.SortField ?? "DownloadedAt").Trim();
            var sortDirection = (filter.SortDirection ?? "desc").Trim().ToLowerInvariant();
            var isDescending = sortDirection == "desc";

            query = sortField switch
            {
                "RecordNo" => isDescending ? query.OrderByDescending(x => x.RecordDocument.RecordNo) : query.OrderBy(x => x.RecordDocument.RecordNo),
                "DownloadFileName" => isDescending ? query.OrderByDescending(x => x.DownloadFileName) : query.OrderBy(x => x.DownloadFileName),
                "DownloadedById" => isDescending ? query.OrderByDescending(x => x.DownloadedById) : query.OrderBy(x => x.DownloadedById),
                _ => isDescending ? query.OrderByDescending(x => x.DownloadedAt) : query.OrderBy(x => x.DownloadedAt)
            };

            var items = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new IsoRecordDocumentDownloadLogListItemDto
                {
                    Id = x.Id,
                    RecordDocumentId = x.RecordDocumentId,
                    RecordDocumentVersionId = x.RecordDocumentVersionId,
                    FileMasterId = x.FileMasterId,
                    RecordNo = x.RecordDocument.RecordNo,
                    RecordTitle = x.RecordDocument.RecordTitle,
                    VersionNo = x.RecordDocumentVersion == null ? null : x.RecordDocumentVersion.VersionNo,
                    DownloadedById = x.DownloadedById,
                    DownloadedByName = _db.Users
                        .Where(u => u.Id == x.DownloadedById)
                        .Select(u => u.Email ?? u.UserName)
                        .FirstOrDefault(),
                    DownloadedAt = x.DownloadedAt,
                    DownloadFileName = x.DownloadFileName,
                    IpAddress = x.IpAddress,
                    UserAgent = x.UserAgent,
                    Remark = x.Remark
                })
                .ToListAsync(cancellationToken);

            return new PagedResult<IsoRecordDocumentDownloadLogListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        private static void NormalizeFilter(IsoRecordDocumentDownloadLogListFilterDto filter)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;
            filter.PageSize = filter.PageSize > 100 ? 100 : filter.PageSize;
            filter.SortField = string.IsNullOrWhiteSpace(filter.SortField) ? "DownloadedAt" : filter.SortField.Trim();
            filter.SortDirection = string.Equals(filter.SortDirection, "asc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc";
        }
    }
}
