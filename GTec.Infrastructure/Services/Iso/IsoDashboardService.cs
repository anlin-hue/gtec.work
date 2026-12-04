using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Iso
{
    public class IsoDashboardService : IIsoDashboardService
    {
        private readonly ApplicationDbContext _db;

        public IsoDashboardService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IsoDashboardDto> GetDashboardAsync(bool publishedOnly = false, CancellationToken cancellationToken = default)
        {
            var today = DateTime.Today;
            var dueSoonDate = today.AddDays(30);

            var documents = _db.IsoDocumentMasters
                .AsNoTracking()
                .Where(x => x.IsActive);

            if (publishedOnly)
            {
                documents = documents.Where(x => x.Status == "Published");
            }

            var summary = new IsoDashboardSummaryDto
            {
                TotalDocuments = await documents.CountAsync(cancellationToken),
                StandardDocumentCount = await documents.CountAsync(x => !x.IsForm, cancellationToken),
                FormCount = await documents.CountAsync(x => x.IsForm, cancellationToken),
                PublishedCount = await documents.CountAsync(x => x.Status == "Published", cancellationToken),
                DraftCount = await documents.CountAsync(x => x.Status == "Draft", cancellationToken),
                ReviewingCount = await documents.CountAsync(x => x.Status == "Reviewing", cancellationToken),
                DisabledCount = publishedOnly ? 0 : await _db.IsoDocumentMasters.AsNoTracking().CountAsync(x => !x.IsActive || x.Status == "Disabled", cancellationToken),
                ObsoleteCount = publishedOnly ? 0 : await _db.IsoDocumentMasters.AsNoTracking().CountAsync(x => x.Status == "Obsolete", cancellationToken),
                NeedReviewCount = publishedOnly ? 0 : await documents.CountAsync(x => x.NeedReview, cancellationToken),
                ReviewDueSoonCount = publishedOnly ? 0 : await documents.CountAsync(x => x.NeedReview && x.NextReviewDate.HasValue && x.NextReviewDate.Value.Date >= today && x.NextReviewDate.Value.Date <= dueSoonDate, cancellationToken),
                ReviewOverdueCount = publishedOnly ? 0 : await documents.CountAsync(x => x.NeedReview && x.NextReviewDate.HasValue && x.NextReviewDate.Value.Date < today, cancellationToken),
                DownloadableCount = await documents.CountAsync(x => x.IsDownloadable, cancellationToken),
                VersionCount = publishedOnly
                    ? await _db.IsoDocumentVersions.AsNoTracking().CountAsync(x => x.DeletedAt == null && x.Status == "Published" && x.Document.IsActive && x.Document.Status == "Published", cancellationToken)
                    : await _db.IsoDocumentVersions.AsNoTracking().CountAsync(x => x.DeletedAt == null, cancellationToken)
            };

            var categoryStats = await _db.IsoDocumentCategories
                .AsNoTracking()
                .Where(x => x.IsActive)
                .Select(x => new IsoDashboardCategoryStatDto
                {
                    CategoryId = x.Id,
                    CategoryCode = x.CategoryCode,
                    CategoryName = x.CategoryName,
                    DocumentCount = _db.IsoDocumentMasters.Count(d => d.CategoryId == x.Id && d.IsActive && !d.IsForm && (!publishedOnly || d.Status == "Published")),
                    FormCount = _db.IsoDocumentMasters.Count(d => d.CategoryId == x.Id && d.IsActive && d.IsForm && (!publishedOnly || d.Status == "Published")),
                    PublishedCount = _db.IsoDocumentMasters.Count(d => d.CategoryId == x.Id && d.IsActive && d.Status == "Published")
                })
                .Where(x => x.DocumentCount > 0 || x.FormCount > 0)
                .OrderByDescending(x => x.DocumentCount + x.FormCount)
                .ThenBy(x => x.CategoryCode)
                .Take(8)
                .ToListAsync(cancellationToken);

            var recentDocuments = await documents
                .Include(x => x.Category)
                .Where(x => x.Status == "Published")
                .OrderByDescending(x => x.CurrentPublishDate ?? x.UpdatedAt ?? x.CreatedAt)
                .ThenBy(x => x.DocumentCode)
                .Take(15)
                .Select(x => new IsoDashboardRecentDocumentDto
                {
                    Id = x.Id,
                    DocumentCode = x.DocumentCode,
                    DocumentName = x.DocumentName,
                    DocumentType = x.DocumentType,
                    IsForm = x.IsForm,
                    CurrentVersionNo = x.CurrentVersionNo,
                    CurrentPublishDate = x.CurrentPublishDate,
                    CurrentEffectiveDate = x.CurrentEffectiveDate,
                    Status = x.Status,
                    CategoryCode = x.Category.CategoryCode,
                    CategoryName = x.Category.CategoryName
                })
                .ToListAsync(cancellationToken);

            var upcomingReviews = publishedOnly
                ? new List<IsoDashboardReviewDocumentDto>()
                : await documents
                    .Include(x => x.OwnerDepartment)
                    .Where(x => x.NeedReview && x.NextReviewDate.HasValue)
                    .OrderBy(x => x.NextReviewDate)
                    .ThenBy(x => x.DocumentCode)
                    .Take(8)
                    .Select(x => new IsoDashboardReviewDocumentDto
                    {
                        Id = x.Id,
                        DocumentCode = x.DocumentCode,
                        DocumentName = x.DocumentName,
                        IsForm = x.IsForm,
                        CurrentVersionNo = x.CurrentVersionNo,
                        NextReviewDate = x.NextReviewDate,
                        Status = x.Status,
                        OwnerDepartmentName = x.OwnerDepartment == null ? null : x.OwnerDepartment.DepartmentName,
                        IsOverdue = x.NextReviewDate.Value.Date < today
                    })
                    .ToListAsync(cancellationToken);

            return new IsoDashboardDto
            {
                Summary = summary,
                CategoryStats = categoryStats,
                RecentDocuments = recentDocuments,
                UpcomingReviews = upcomingReviews
            };
        }
    }
}
