using GTec.Application.Common.Models;
using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Iso
{
    public class IsoDocumentVersionService : IIsoDocumentVersionService
    {
        private readonly ApplicationDbContext _db;
        private readonly IIsoDownloadFileNameService _downloadFileNameService;

        private static readonly HashSet<string> AllowedStatuses = new(StringComparer.OrdinalIgnoreCase)
        {
            "Draft",
            "Reviewing",
            "Approved",
            "Published",
            "Disabled",
            "Obsolete"
        };

        public IsoDocumentVersionService(
            ApplicationDbContext db,
            IIsoDownloadFileNameService downloadFileNameService)
        {
            _db = db;
            _downloadFileNameService = downloadFileNameService;
        }

        public async Task<PagedResult<IsoDocumentVersionListItemDto>> GetPagedListAsync(IsoDocumentVersionListFilterDto filter, CancellationToken cancellationToken = default)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : filter.PageSize;

            await EnsureDocumentExistsAsync(filter.DocumentId, cancellationToken);

            var query = _db.IsoDocumentVersions
                .AsNoTracking()
                .Include(x => x.Document)
                .Include(x => x.PreparedByEmployee)
                .Include(x => x.ReviewedByEmployee)
                .Include(x => x.ApprovedByEmployee)
                .Include(x => x.PublishedByEmployee)
                .Where(x => x.DocumentId == filter.DocumentId && x.DeletedAt == null)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.VersionNo.Contains(keyword) ||
                    x.OriginalFileName.Contains(keyword) ||
                    (x.DisplayFileName != null && x.DisplayFileName.Contains(keyword)) ||
                    (x.ChangeSummary != null && x.ChangeSummary.Contains(keyword)) ||
                    (x.Remark != null && x.Remark.Contains(keyword)));
            }

            if (!string.IsNullOrWhiteSpace(filter.Status))
            {
                var status = filter.Status.Trim();
                query = query.Where(x => x.Status == status);
            }

            if (filter.IsCurrent.HasValue)
            {
                query = query.Where(x => x.IsCurrent == filter.IsCurrent.Value);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var sortField = (filter.SortField ?? "PublishDate").Trim();
            var sortDirection = (filter.SortDirection ?? "desc").Trim().ToLowerInvariant();
            var isDescending = sortDirection == "desc";

            query = sortField switch
            {
                "VersionNo" => isDescending ? query.OrderByDescending(x => x.VersionNo) : query.OrderBy(x => x.VersionNo),
                "PublishDate" => isDescending ? query.OrderByDescending(x => x.PublishDate) : query.OrderBy(x => x.PublishDate),
                "EffectiveDate" => isDescending ? query.OrderByDescending(x => x.EffectiveDate) : query.OrderBy(x => x.EffectiveDate),
                "RevisionDate" => isDescending ? query.OrderByDescending(x => x.RevisionDate) : query.OrderBy(x => x.RevisionDate),
                "Status" => isDescending ? query.OrderByDescending(x => x.Status) : query.OrderBy(x => x.Status),
                "IsCurrent" => isDescending ? query.OrderByDescending(x => x.IsCurrent) : query.OrderBy(x => x.IsCurrent),
                _ => isDescending
                    ? query.OrderByDescending(x => x.PublishDate).ThenByDescending(x => x.Id)
                    : query.OrderBy(x => x.PublishDate).ThenBy(x => x.Id)
            };

            var items = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new IsoDocumentVersionListItemDto
                {
                    Id = x.Id,
                    DocumentId = x.DocumentId,
                    DocumentCode = x.Document.DocumentCode,
                    DocumentName = x.Document.DocumentName,
                    VersionNo = x.VersionNo,
                    PublishDate = x.PublishDate,
                    EffectiveDate = x.EffectiveDate,
                    RevisionDate = x.RevisionDate,
                    ChangeSummary = x.ChangeSummary,
                    OriginalFileName = x.OriginalFileName,
                    DisplayFileName = x.DisplayFileName,
                    FileMasterId = x.FileMasterId,
                    Status = x.Status,
                    IsCurrent = x.IsCurrent,
                    PreparedByEmployeeName = x.PreparedByEmployee == null ? null : x.PreparedByEmployee.DisplayName,
                    ReviewedByEmployeeName = x.ReviewedByEmployee == null ? null : x.ReviewedByEmployee.DisplayName,
                    ApprovedByEmployeeName = x.ApprovedByEmployee == null ? null : x.ApprovedByEmployee.DisplayName,
                    ApprovedAt = x.ApprovedAt,
                    PublishedByEmployeeName = x.PublishedByEmployee == null ? null : x.PublishedByEmployee.DisplayName,
                    PublishedAt = x.PublishedAt,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .ToListAsync(cancellationToken);

            return new PagedResult<IsoDocumentVersionListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<IsoDocumentDto?> GetDocumentAsync(int documentId, CancellationToken cancellationToken = default)
        {
            return await _db.IsoDocumentMasters
                .AsNoTracking()
                .Include(x => x.Category)
                .Include(x => x.OwnerDepartment)
                .Include(x => x.OwnerEmployee)
                .Where(x => x.Id == documentId)
                .Select(x => new IsoDocumentDto
                {
                    Id = x.Id,
                    DocumentCode = x.DocumentCode,
                    DocumentName = x.DocumentName,
                    DocumentNameEn = x.DocumentNameEn,
                    DocumentType = x.DocumentType,
                    IsForm = x.IsForm,
                    CategoryId = x.CategoryId,
                    CategoryCode = x.Category.CategoryCode,
                    CategoryName = x.Category.CategoryName,
                    DocumentLevel = x.DocumentLevel,
                    ProcessCode = x.ProcessCode,
                    FormNo = x.FormNo,
                    OwnerDepartmentId = x.OwnerDepartmentId,
                    OwnerDepartmentCode = x.OwnerDepartment == null ? null : x.OwnerDepartment.DepartmentCode,
                    OwnerDepartmentName = x.OwnerDepartment == null ? null : x.OwnerDepartment.DepartmentName,
                    OwnerEmployeeId = x.OwnerEmployeeId,
                    OwnerEmployeeName = x.OwnerEmployee == null ? null : x.OwnerEmployee.DisplayName,
                    CurrentVersionNo = x.CurrentVersionNo,
                    CurrentPublishDate = x.CurrentPublishDate,
                    CurrentEffectiveDate = x.CurrentEffectiveDate,
                    Status = x.Status,
                    IsDownloadable = x.IsDownloadable,
                    IsControlled = x.IsControlled,
                    NeedReview = x.NeedReview,
                    ReviewCycleMonths = x.ReviewCycleMonths,
                    LastReviewDate = x.LastReviewDate,
                    NextReviewDate = x.NextReviewDate,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive,
                    VersionCount = _db.IsoDocumentVersions.Count(v => v.DocumentId == x.Id && v.DeletedAt == null),
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<IsoDocumentVersionDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            return await _db.IsoDocumentVersions
                .AsNoTracking()
                .Include(x => x.Document)
                .Include(x => x.PreparedByEmployee)
                .Include(x => x.ReviewedByEmployee)
                .Include(x => x.ApprovedByEmployee)
                .Include(x => x.PublishedByEmployee)
                .Where(x => x.Id == id && x.DeletedAt == null)
                .Select(x => new IsoDocumentVersionDto
                {
                    Id = x.Id,
                    DocumentId = x.DocumentId,
                    DocumentCode = x.Document.DocumentCode,
                    DocumentName = x.Document.DocumentName,
                    DocumentType = x.Document.DocumentType,
                    VersionNo = x.VersionNo,
                    PublishDate = x.PublishDate,
                    EffectiveDate = x.EffectiveDate,
                    RevisionDate = x.RevisionDate,
                    ChangeSummary = x.ChangeSummary,
                    OriginalFileName = x.OriginalFileName,
                    DisplayFileName = x.DisplayFileName,
                    FileMasterId = x.FileMasterId,
                    Status = x.Status,
                    IsCurrent = x.IsCurrent,
                    PreparedByEmployeeId = x.PreparedByEmployeeId,
                    PreparedByEmployeeName = x.PreparedByEmployee == null ? null : x.PreparedByEmployee.DisplayName,
                    ReviewedByEmployeeId = x.ReviewedByEmployeeId,
                    ReviewedByEmployeeName = x.ReviewedByEmployee == null ? null : x.ReviewedByEmployee.DisplayName,
                    ApprovedByEmployeeId = x.ApprovedByEmployeeId,
                    ApprovedByEmployeeName = x.ApprovedByEmployee == null ? null : x.ApprovedByEmployee.DisplayName,
                    ApprovedAt = x.ApprovedAt,
                    PublishedByEmployeeId = x.PublishedByEmployeeId,
                    PublishedByEmployeeName = x.PublishedByEmployee == null ? null : x.PublishedByEmployee.DisplayName,
                    PublishedAt = x.PublishedAt,
                    Remark = x.Remark,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<IsoDocumentVersionEditDto> GetForCreateAsync(int documentId, CancellationToken cancellationToken = default)
        {
            var document = await EnsureDocumentExistsAsync(documentId, cancellationToken);

            var nextVersion = await GetNextVersionNoAsync(documentId, cancellationToken);
            var publishDate = DateTime.Today;
            var fileName = BuildStandardFileName(document.DocumentCode, document.DocumentName, nextVersion, publishDate);

            return new IsoDocumentVersionEditDto
            {
                DocumentId = document.Id,
                DocumentCode = document.DocumentCode,
                DocumentName = document.DocumentName,
                VersionNo = nextVersion,
                PublishDate = publishDate,
                EffectiveDate = publishDate,
                RevisionDate = publishDate,
                OriginalFileName = fileName,
                DisplayFileName = fileName,
                Status = "Published",
                IsCurrent = !await _db.IsoDocumentVersions.AnyAsync(x => x.DocumentId == documentId && x.IsCurrent, cancellationToken)
            };
        }

        public async Task<IsoDocumentVersionEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var model = await _db.IsoDocumentVersions
                .AsNoTracking()
                .Include(x => x.Document)
                .Where(x => x.Id == id && x.DeletedAt == null)
                .Select(x => new IsoDocumentVersionEditDto
                {
                    Id = x.Id,
                    DocumentId = x.DocumentId,
                    DocumentCode = x.Document.DocumentCode,
                    DocumentName = x.Document.DocumentName,
                    VersionNo = x.VersionNo,
                    PublishDate = x.PublishDate,
                    EffectiveDate = x.EffectiveDate,
                    RevisionDate = x.RevisionDate,
                    ChangeSummary = x.ChangeSummary,
                    OriginalFileName = x.OriginalFileName,
                    DisplayFileName = x.DisplayFileName,
                    FileMasterId = x.FileMasterId,
                    Status = x.Status,
                    IsCurrent = x.IsCurrent,
                    PreparedByEmployeeId = x.PreparedByEmployeeId,
                    ReviewedByEmployeeId = x.ReviewedByEmployeeId,
                    ApprovedByEmployeeId = x.ApprovedByEmployeeId,
                    ApprovedAt = x.ApprovedAt,
                    PublishedByEmployeeId = x.PublishedByEmployeeId,
                    PublishedAt = x.PublishedAt,
                    Remark = x.Remark
                })
                .FirstOrDefaultAsync(cancellationToken);

            return model ?? throw new KeyNotFoundException("找不到指定的 ISO 文件版本。");
        }

        public async Task<IsoDocumentDownloadFileDto?> GetDownloadFileAsync(int documentVersionId, bool requireCurrentVersion = false, CancellationToken cancellationToken = default)
        {
            var query = _db.IsoDocumentVersions
                .AsNoTracking()
                .Include(x => x.Document)
                .Include(x => x.FileMaster)
                .Where(x =>
                    x.Id == documentVersionId &&
                    x.DeletedAt == null &&
                    x.Status == "Published" &&
                    x.FileMasterId.HasValue &&
                    x.FileMaster != null &&
                    x.FileMaster.IsActive &&
                    x.FileMaster.IsDownloadable &&
                    x.Document.IsActive &&
                    x.Document.IsDownloadable &&
                    x.Document.Status == "Published");

            if (requireCurrentVersion)
            {
                query = query.Where(x => x.IsCurrent);
            }

            var file = await query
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

            return new IsoDocumentDownloadFileDto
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

        public async Task<IsoDocumentDownloadFileDto?> GetCurrentDownloadFileAsync(int documentId, CancellationToken cancellationToken = default)
        {
            var file = await _db.IsoDocumentVersions
                .AsNoTracking()
                .Include(x => x.Document)
                .Include(x => x.FileMaster)
                .Where(x =>
                    x.DocumentId == documentId &&
                    x.IsCurrent &&
                    x.DeletedAt == null &&
                    x.Status == "Published" &&
                    x.FileMasterId.HasValue &&
                    x.FileMaster != null &&
                    x.FileMaster.IsActive &&
                    x.FileMaster.IsDownloadable &&
                    x.Document.IsActive &&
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

            return new IsoDocumentDownloadFileDto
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
            IsoDocumentDownloadFileDto file,
            string? userId,
            string? ipAddress,
            string? userAgent,
            string? remark,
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
                Remark = Truncate(remark, 500)
            });

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<IsoDocumentOptionDto>> GetEmployeeOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.Employees
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.DisplayName)
                .Select(x => new IsoDocumentOptionDto
                {
                    Id = x.Id,
                    Code = x.EmployeeNo ?? string.Empty,
                    Name = x.DisplayName
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<int> CreateAsync(IsoDocumentVersionEditDto model, string? userId = null, CancellationToken cancellationToken = default)
        {
            var document = await EnsureDocumentExistsAsync(model.DocumentId, cancellationToken);
            var status = NormalizeStatus(model.Status);
            var versionNo = NormalizeRequired(model.VersionNo, "版本", 20);
            var publishDate = model.PublishDate ?? throw new InvalidOperationException("請選擇發布日期。");

            await EnsureVersionNoUniqueAsync(document.Id, versionNo, null, cancellationToken);
            await EnsureEmployeeExistsAsync(model.PreparedByEmployeeId, "編製人", cancellationToken);
            await EnsureEmployeeExistsAsync(model.ReviewedByEmployeeId, "審查人", cancellationToken);
            await EnsureEmployeeExistsAsync(model.ApprovedByEmployeeId, "核准人", cancellationToken);
            await EnsureEmployeeExistsAsync(model.PublishedByEmployeeId, "發布人", cancellationToken);
            await EnsureFileMasterExistsAsync(model.FileMasterId, cancellationToken);

            var entity = new IsoDocumentVersion
            {
                DocumentId = document.Id,
                VersionNo = versionNo,
                PublishDate = publishDate,
                EffectiveDate = model.EffectiveDate,
                RevisionDate = model.RevisionDate,
                ChangeSummary = NormalizeOptional(model.ChangeSummary, null),
                OriginalFileName = NormalizeOptional(model.OriginalFileName, 255) ?? string.Empty,
                DisplayFileName = NormalizeOptional(model.DisplayFileName, 255),
                FileMasterId = model.FileMasterId,
                Status = status,
                IsCurrent = false,
                PreparedByEmployeeId = model.PreparedByEmployeeId,
                ReviewedByEmployeeId = model.ReviewedByEmployeeId,
                ApprovedByEmployeeId = model.ApprovedByEmployeeId,
                ApprovedAt = model.ApprovedAt,
                PublishedByEmployeeId = model.PublishedByEmployeeId,
                PublishedAt = model.PublishedAt,
                Remark = NormalizeOptional(model.Remark, 500),
                CreatedById = userId,
                CreatedAt = DateTime.UtcNow
            };

            _db.IsoDocumentVersions.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);

            if (model.IsCurrent)
            {
                await SetCurrentAsync(entity.Id, userId, cancellationToken);
            }

            return entity.Id;
        }

        public async Task AttachFileAsync(int id, int fileMasterId, string originalFileName, string? displayFileName, string? userId = null, CancellationToken cancellationToken = default)
        {
            var entity = await _db.IsoDocumentVersions
                .Include(x => x.Document)
                .Include(x => x.FileMaster)
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的 ISO 文件版本。");

            await EnsureFileMasterExistsAsync(fileMasterId, cancellationToken);

            entity.FileMasterId = fileMasterId;
            entity.OriginalFileName = NormalizeRequired(originalFileName, "原始檔名", 255);
            entity.DisplayFileName = NormalizeOptional(displayFileName, 255);
            entity.UpdatedById = userId;
            entity.UpdatedAt = DateTime.UtcNow;

            var fileMaster = await _db.FileMasters.FirstOrDefaultAsync(x => x.Id == fileMasterId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的檔案主檔。");

            fileMaster.OriginalFileName = entity.OriginalFileName;
            fileMaster.DisplayName = entity.DisplayFileName;
            fileMaster.VersionNo = entity.VersionNo;
            fileMaster.Description = entity.ChangeSummary;
            fileMaster.UpdatedById = userId;
            fileMaster.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task UpdateAsync(IsoDocumentVersionEditDto model, string? userId = null, CancellationToken cancellationToken = default)
        {
            if (!model.Id.HasValue)
            {
                throw new InvalidOperationException("缺少 ISO 文件版本識別碼。");
            }

            var entity = await _db.IsoDocumentVersions
                .Include(x => x.Document)
                .Include(x => x.FileMaster)
                .FirstOrDefaultAsync(x => x.Id == model.Id.Value && x.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的 ISO 文件版本。");

            var status = NormalizeStatus(model.Status);
            var versionNo = NormalizeRequired(model.VersionNo, "版本", 20);
            var publishDate = model.PublishDate ?? throw new InvalidOperationException("請選擇發布日期。");

            await EnsureVersionNoUniqueAsync(entity.DocumentId, versionNo, entity.Id, cancellationToken);
            await EnsureEmployeeExistsAsync(model.PreparedByEmployeeId, "編製人", cancellationToken);
            await EnsureEmployeeExistsAsync(model.ReviewedByEmployeeId, "審查人", cancellationToken);
            await EnsureEmployeeExistsAsync(model.ApprovedByEmployeeId, "核准人", cancellationToken);
            await EnsureEmployeeExistsAsync(model.PublishedByEmployeeId, "發布人", cancellationToken);
            await EnsureFileMasterExistsAsync(model.FileMasterId, cancellationToken);

            var wasCurrent = entity.IsCurrent;

            entity.VersionNo = versionNo;
            entity.PublishDate = publishDate;
            entity.EffectiveDate = model.EffectiveDate;
            entity.RevisionDate = model.RevisionDate;
            entity.ChangeSummary = NormalizeOptional(model.ChangeSummary, null);
            entity.OriginalFileName = NormalizeRequired(model.OriginalFileName, "原始檔名", 255);
            entity.DisplayFileName = NormalizeOptional(model.DisplayFileName, 255);
            entity.FileMasterId = model.FileMasterId;
            entity.Status = status;
            if (!model.IsCurrent)
            {
                entity.IsCurrent = false;
            }
            entity.PreparedByEmployeeId = model.PreparedByEmployeeId;
            entity.ReviewedByEmployeeId = model.ReviewedByEmployeeId;
            entity.ApprovedByEmployeeId = model.ApprovedByEmployeeId;
            entity.ApprovedAt = model.ApprovedAt;
            entity.PublishedByEmployeeId = model.PublishedByEmployeeId;
            entity.PublishedAt = model.PublishedAt;
            entity.Remark = NormalizeOptional(model.Remark, 500);
            entity.UpdatedById = userId;
            entity.UpdatedAt = DateTime.UtcNow;

            if (entity.FileMasterId.HasValue)
            {
                var fileMaster = await _db.FileMasters.FirstOrDefaultAsync(x => x.Id == entity.FileMasterId.Value, cancellationToken);
                if (fileMaster != null)
                {
                    fileMaster.OriginalFileName = entity.OriginalFileName;
                    fileMaster.DisplayName = entity.DisplayFileName;
                    fileMaster.VersionNo = entity.VersionNo;
                    fileMaster.Description = entity.ChangeSummary;
                    fileMaster.UpdatedById = userId;
                    fileMaster.UpdatedAt = DateTime.UtcNow;
                }
            }

            await _db.SaveChangesAsync(cancellationToken);

            if (model.IsCurrent)
            {
                await SetCurrentAsync(entity.Id, userId, cancellationToken);
            }
            else if (wasCurrent)
            {
                await RefreshDocumentCurrentVersionAsync(entity.DocumentId, userId, cancellationToken);
            }
        }

        public async Task SetCurrentAsync(int id, string? userId = null, CancellationToken cancellationToken = default)
        {
            var entity = await _db.IsoDocumentVersions
                .Include(x => x.Document)
                .Include(x => x.FileMaster)
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的 ISO 文件版本。");

            if (entity.Status.Equals("Disabled", StringComparison.OrdinalIgnoreCase) ||
                entity.Status.Equals("Obsolete", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("已停用或已廢止的版本不可設為目前版本。");
            }

            var versions = await _db.IsoDocumentVersions
                .Where(x => x.DocumentId == entity.DocumentId && x.DeletedAt == null)
                .ToListAsync(cancellationToken);

            foreach (var version in versions)
            {
                version.IsCurrent = version.Id == entity.Id;
                version.UpdatedById = userId;
                version.UpdatedAt = DateTime.UtcNow;
            }

            entity.Document.CurrentVersionId = entity.Id;
            entity.Document.CurrentVersionNo = entity.VersionNo;
            entity.Document.CurrentPublishDate = entity.PublishDate;
            entity.Document.CurrentEffectiveDate = entity.EffectiveDate;
            entity.Document.UpdatedById = userId;
            entity.Document.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteAsync(int id, string? userId = null, CancellationToken cancellationToken = default)
        {
            var entity = await _db.IsoDocumentVersions
                .Include(x => x.Document)
                .Include(x => x.FileMaster)
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的 ISO 文件版本。");

            entity.Status = "Disabled";
            entity.IsCurrent = false;
            entity.DeletedById = userId;
            entity.DeletedAt = DateTime.UtcNow;
            entity.UpdatedById = userId;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
            await RefreshDocumentCurrentVersionAsync(entity.DocumentId, userId, cancellationToken);
        }

        private async Task RefreshDocumentCurrentVersionAsync(int documentId, string? userId, CancellationToken cancellationToken)
        {
            var document = await _db.IsoDocumentMasters.FirstOrDefaultAsync(x => x.Id == documentId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的 ISO 標準文件或標準表單。");

            var current = await _db.IsoDocumentVersions
                .Where(x => x.DocumentId == documentId && x.IsCurrent && x.DeletedAt == null && x.Status != "Disabled" && x.Status != "Obsolete")
                .OrderByDescending(x => x.PublishDate)
                .FirstOrDefaultAsync(cancellationToken);

            if (current == null)
            {
                current = await _db.IsoDocumentVersions
                    .Where(x => x.DocumentId == documentId && x.DeletedAt == null && x.Status != "Disabled" && x.Status != "Obsolete")
                    .OrderByDescending(x => x.PublishDate)
                    .ThenByDescending(x => x.Id)
                    .FirstOrDefaultAsync(cancellationToken);
            }

            var versions = await _db.IsoDocumentVersions.Where(x => x.DocumentId == documentId && x.DeletedAt == null).ToListAsync(cancellationToken);
            foreach (var version in versions)
            {
                version.IsCurrent = current != null && version.Id == current.Id;
                version.UpdatedById = userId;
                version.UpdatedAt = DateTime.UtcNow;
            }

            document.CurrentVersionId = current?.Id;
            document.CurrentVersionNo = current?.VersionNo;
            document.CurrentPublishDate = current?.PublishDate;
            document.CurrentEffectiveDate = current?.EffectiveDate;
            document.UpdatedById = userId;
            document.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        private async Task<IsoDocumentMaster> EnsureDocumentExistsAsync(int? documentId, CancellationToken cancellationToken)
        {
            if (!documentId.HasValue || documentId.Value <= 0)
            {
                throw new InvalidOperationException("缺少 ISO 標準文件或標準表單識別碼。");
            }

            var document = await _db.IsoDocumentMasters.FirstOrDefaultAsync(x => x.Id == documentId.Value, cancellationToken);
            if (document == null)
            {
                throw new InvalidOperationException("指定的 ISO 標準文件或標準表單不存在。");
            }

            return document;
        }

        private async Task EnsureVersionNoUniqueAsync(int documentId, string versionNo, int? excludeId, CancellationToken cancellationToken)
        {
            var exists = await _db.IsoDocumentVersions.AnyAsync(x =>
                x.DocumentId == documentId &&
                x.DeletedAt == null &&
                x.VersionNo == versionNo &&
                (!excludeId.HasValue || x.Id != excludeId.Value), cancellationToken);

            if (exists)
            {
                throw new InvalidOperationException($"版本 {versionNo} 已存在。");
            }
        }

        private async Task EnsureEmployeeExistsAsync(int? employeeId, string fieldName, CancellationToken cancellationToken)
        {
            if (!employeeId.HasValue)
            {
                return;
            }

            var exists = await _db.Employees.AnyAsync(x => x.Id == employeeId.Value && x.IsActive, cancellationToken);
            if (!exists)
            {
                throw new InvalidOperationException($"指定的{fieldName}不存在或已停用。");
            }
        }

        private async Task EnsureFileMasterExistsAsync(int? fileMasterId, CancellationToken cancellationToken)
        {
            if (!fileMasterId.HasValue)
            {
                return;
            }

            var exists = await _db.FileMasters.AnyAsync(x => x.Id == fileMasterId.Value && x.IsActive, cancellationToken);
            if (!exists)
            {
                throw new InvalidOperationException("指定的檔案主檔不存在或已停用。");
            }
        }

        private static string NormalizeStatus(string? value)
        {
            var normalized = NormalizeRequired(value, "版本狀態", 30);
            if (!AllowedStatuses.Contains(normalized))
            {
                throw new InvalidOperationException("版本狀態不正確。");
            }

            return normalized;
        }

        private static string NormalizeRequired(string? value, string fieldName, int maxLength)
        {
            var normalized = (value ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(normalized))
            {
                throw new InvalidOperationException($"請輸入{fieldName}。");
            }

            if (normalized.Length > maxLength)
            {
                throw new InvalidOperationException($"{fieldName}不可超過 {maxLength} 字。");
            }

            return normalized;
        }

        private static string? Truncate(string? value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var normalized = value.Trim();
            return normalized.Length <= maxLength ? normalized : normalized[..maxLength];
        }

        private static string? NormalizeOptional(string? value, int? maxLength)
        {
            var normalized = (value ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return null;
            }

            if (maxLength.HasValue && normalized.Length > maxLength.Value)
            {
                throw new InvalidOperationException($"欄位長度不可超過 {maxLength.Value} 字。");
            }

            return normalized;
        }

        private async Task<string> GetNextVersionNoAsync(int documentId, CancellationToken cancellationToken)
        {
            var versions = await _db.IsoDocumentVersions
                .AsNoTracking()
                .Where(x => x.DocumentId == documentId && x.DeletedAt == null)
                .Select(x => x.VersionNo)
                .ToListAsync(cancellationToken);

            var maxVersion = 0;
            foreach (var version in versions)
            {
                if (int.TryParse(version, out var versionNumber) && versionNumber > maxVersion)
                {
                    maxVersion = versionNumber;
                }
            }

            return (maxVersion + 1).ToString();
        }

        private static string BuildStandardFileName(string documentCode, string documentName, string versionNo, DateTime publishDate)
        {
            return $"{documentCode}-{documentName}-{versionNo}-{publishDate:yyyyMMdd}";
        }
    }
}
