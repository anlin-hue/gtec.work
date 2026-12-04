using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Iso
{
    public class IsoRecordDashboardService : IIsoRecordDashboardService
    {
        private readonly ApplicationDbContext _db;

        public IsoRecordDashboardService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IsoRecordDashboardDto> GetDashboardAsync(CancellationToken cancellationToken = default)
        {
            var today = DateTime.Today;
            var monthStart = new DateTime(today.Year, today.Month, 1);
            var dueSoonDate = today.AddDays(30);

            var activeRecords = _db.IsoRecordDocuments
                .AsNoTracking()
                .Where(x => x.DeletedAt == null && x.IsActive);

            var allRecords = _db.IsoRecordDocuments.AsNoTracking();
            var versions = _db.IsoRecordDocumentVersions.AsNoTracking().Where(x => x.DeletedAt == null);
            var downloads = _db.IsoRecordDocumentDownloadLogs.AsNoTracking();

            var summary = new IsoRecordDashboardSummaryDto
            {
                TotalRecords = await allRecords.CountAsync(cancellationToken),
                ActiveRecords = await activeRecords.CountAsync(cancellationToken),
                ArchivedRecords = await activeRecords.CountAsync(x => x.Status == "Archived", cancellationToken),
                DraftRecords = await activeRecords.CountAsync(x => x.Status == "Draft", cancellationToken),
                VoidedRecords = await allRecords.CountAsync(x => !x.IsActive || x.Status == "Voided" || x.DeletedAt != null, cancellationToken),
                ConfidentialRecords = await activeRecords.CountAsync(x => x.IsConfidential, cancellationToken),
                CurrentVersionCount = await versions.CountAsync(x => x.IsCurrent, cancellationToken),
                TotalVersionCount = await versions.CountAsync(cancellationToken),
                ThisMonthArchivedCount = await activeRecords.CountAsync(x => x.CreatedAt >= monthStart, cancellationToken),
                RetentionDueSoonCount = await activeRecords.CountAsync(x => x.RetentionUntil.HasValue && x.RetentionUntil.Value.Date >= today && x.RetentionUntil.Value.Date <= dueSoonDate, cancellationToken),
                RetentionExpiredCount = await activeRecords.CountAsync(x => x.RetentionUntil.HasValue && x.RetentionUntil.Value.Date < today, cancellationToken),
                DownloadCount = await downloads.CountAsync(cancellationToken),
                ThisMonthDownloadCount = await downloads.CountAsync(x => x.DownloadedAt >= monthStart, cancellationToken)
            };

            var departmentStats = await _db.Departments
                .AsNoTracking()
                .Where(x => x.IsActive)
                .Select(x => new IsoRecordDashboardDepartmentStatDto
                {
                    DepartmentId = x.Id,
                    DepartmentCode = x.DepartmentCode,
                    DepartmentName = x.DepartmentName,
                    RecordCount = _db.IsoRecordDocuments.Count(r => r.OwnerDepartmentId == x.Id && r.IsActive && r.DeletedAt == null),
                    ConfidentialCount = _db.IsoRecordDocuments.Count(r => r.OwnerDepartmentId == x.Id && r.IsActive && r.DeletedAt == null && r.IsConfidential),
                    DueSoonCount = _db.IsoRecordDocuments.Count(r => r.OwnerDepartmentId == x.Id && r.IsActive && r.DeletedAt == null && r.RetentionUntil.HasValue && r.RetentionUntil.Value.Date >= today && r.RetentionUntil.Value.Date <= dueSoonDate)
                })
                .Where(x => x.RecordCount > 0)
                .OrderByDescending(x => x.RecordCount)
                .ThenBy(x => x.DepartmentCode)
                .Take(8)
                .ToListAsync(cancellationToken);

            var sourceFormStats = await activeRecords
                .GroupBy(x => new { x.SourceDocumentId, x.FormCode, x.FormName })
                .Select(x => new IsoRecordDashboardSourceFormStatDto
                {
                    SourceDocumentId = x.Key.SourceDocumentId,
                    FormCode = x.Key.FormCode,
                    FormName = x.Key.FormName,
                    RecordCount = x.Count(),
                    DownloadCount = _db.IsoRecordDocumentDownloadLogs.Count(d => d.RecordDocument.SourceDocumentId == x.Key.SourceDocumentId)
                })
                .OrderByDescending(x => x.RecordCount)
                .ThenBy(x => x.FormCode)
                .Take(8)
                .ToListAsync(cancellationToken);

            var recentRecords = await activeRecords
                .Include(x => x.OwnerDepartment)
                .Include(x => x.Project)
                .OrderByDescending(x => x.CreatedAt)
                .ThenByDescending(x => x.RecordDate)
                .Take(8)
                .Select(x => new IsoRecordDashboardRecentRecordDto
                {
                    Id = x.Id,
                    RecordNo = x.RecordNo,
                    RecordTitle = x.RecordTitle,
                    FormCode = x.FormCode,
                    FormName = x.FormName,
                    CurrentVersionNo = x.CurrentVersionNo,
                    OwnerDepartmentName = x.OwnerDepartment.DepartmentName,
                    ProjectNo = x.Project == null ? null : x.Project.ProjectNo,
                    ProjectName = x.Project == null ? null : x.Project.ProjectNameCN,
                    RecordDate = x.RecordDate,
                    CreatedAt = x.CreatedAt,
                    Status = x.Status,
                    IsConfidential = x.IsConfidential,
                    AccessLevel = x.AccessLevel
                })
                .ToListAsync(cancellationToken);

            var retentionAlerts = await activeRecords
                .Include(x => x.OwnerDepartment)
                .Where(x => x.RetentionUntil.HasValue && x.RetentionUntil.Value.Date <= dueSoonDate)
                .OrderBy(x => x.RetentionUntil)
                .ThenBy(x => x.RecordNo)
                .Take(8)
                .Select(x => new IsoRecordDashboardRetentionDto
                {
                    Id = x.Id,
                    RecordNo = x.RecordNo,
                    RecordTitle = x.RecordTitle,
                    FormCode = x.FormCode,
                    FormName = x.FormName,
                    OwnerDepartmentName = x.OwnerDepartment.DepartmentName,
                    RetentionUntil = x.RetentionUntil,
                    RetentionYears = x.RetentionYears,
                    IsExpired = x.RetentionUntil.HasValue && x.RetentionUntil.Value.Date < today
                })
                .ToListAsync(cancellationToken);

            var recentDownloadRows = await downloads
                .Include(x => x.RecordDocument)
                .Include(x => x.RecordDocumentVersion)
                .OrderByDescending(x => x.DownloadedAt)
                .Take(8)
                .Select(x => new IsoRecordDashboardDownloadDto
                {
                    Id = x.Id,
                    RecordDocumentId = x.RecordDocumentId,
                    RecordNo = x.RecordDocument.RecordNo,
                    RecordTitle = x.RecordDocument.RecordTitle,
                    VersionNo = x.RecordDocumentVersion == null ? null : x.RecordDocumentVersion.VersionNo,
                    DownloadFileName = x.DownloadFileName,
                    DownloadedById = x.DownloadedById,
                    DownloadedAt = x.DownloadedAt
                })
                .ToListAsync(cancellationToken);

            var downloaderIds = recentDownloadRows
                .Select(x => x.DownloadedById)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList();

            if (downloaderIds.Count > 0)
            {
                var userNames = await _db.Users
                    .AsNoTracking()
                    .Where(x => downloaderIds.Contains(x.Id))
                    .Select(x => new { x.Id, Name = x.Email ?? x.UserName ?? x.Id })
                    .ToDictionaryAsync(x => x.Id, x => x.Name, cancellationToken);

                foreach (var row in recentDownloadRows)
                {
                    if (!string.IsNullOrWhiteSpace(row.DownloadedById) && userNames.TryGetValue(row.DownloadedById, out var userName))
                    {
                        row.DownloadedByName = userName;
                    }
                }
            }

            return new IsoRecordDashboardDto
            {
                Summary = summary,
                DepartmentStats = departmentStats,
                SourceFormStats = sourceFormStats,
                RecentRecords = recentRecords,
                RetentionAlerts = retentionAlerts,
                RecentDownloads = recentDownloadRows
            };
        }
    }
}
