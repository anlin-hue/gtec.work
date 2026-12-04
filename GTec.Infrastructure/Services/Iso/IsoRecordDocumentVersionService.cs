using GTec.Application.Common.Models;
using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Iso
{
    public class IsoRecordDocumentVersionService : IIsoRecordDocumentVersionService
    {
        private readonly ApplicationDbContext _db;

        private static readonly HashSet<string> AllowedStatuses = new(StringComparer.OrdinalIgnoreCase)
        {
            "Draft",
            "Archived",
            "Returned",
            "Voided",
            "Expired"
        };

        public IsoRecordDocumentVersionService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<PagedResult<IsoRecordDocumentVersionListItemDto>> GetPagedListAsync(IsoRecordDocumentVersionListFilterDto filter, CancellationToken cancellationToken = default)
        {
            NormalizeFilter(filter);

            var query = _db.IsoRecordDocumentVersions
                .AsNoTracking()
                .Include(x => x.RecordDocument)
                .Where(x => x.RecordDocumentId == filter.RecordDocumentId)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.VersionNo.Contains(keyword) ||
                    (x.OriginalFileName != null && x.OriginalFileName.Contains(keyword)) ||
                    (x.DisplayFileName != null && x.DisplayFileName.Contains(keyword)) ||
                    (x.ChangeReason != null && x.ChangeReason.Contains(keyword)) ||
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
            var sortField = (filter.SortField ?? "VersionNo").Trim();
            var sortDirection = (filter.SortDirection ?? "desc").Trim().ToLowerInvariant();
            var isDescending = sortDirection == "desc";

            query = sortField switch
            {
                "VersionNo" => isDescending ? query.OrderByDescending(x => x.VersionNo) : query.OrderBy(x => x.VersionNo),
                "OriginalFileName" => isDescending ? query.OrderByDescending(x => x.OriginalFileName) : query.OrderBy(x => x.OriginalFileName),
                "ArchivedAt" => isDescending ? query.OrderByDescending(x => x.ArchivedAt) : query.OrderBy(x => x.ArchivedAt),
                "ApprovedAt" => isDescending ? query.OrderByDescending(x => x.ApprovedAt) : query.OrderBy(x => x.ApprovedAt),
                "Status" => isDescending ? query.OrderByDescending(x => x.Status) : query.OrderBy(x => x.Status),
                "IsCurrent" => isDescending ? query.OrderByDescending(x => x.IsCurrent) : query.OrderBy(x => x.IsCurrent),
                _ => isDescending
                    ? query.OrderByDescending(x => x.IsCurrent).ThenByDescending(x => x.VersionNo).ThenByDescending(x => x.Id)
                    : query.OrderBy(x => x.IsCurrent).ThenBy(x => x.VersionNo).ThenBy(x => x.Id)
            };

            var items = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new IsoRecordDocumentVersionListItemDto
                {
                    Id = x.Id,
                    RecordDocumentId = x.RecordDocumentId,
                    RecordNo = x.RecordDocument.RecordNo,
                    RecordTitle = x.RecordDocument.RecordTitle,
                    VersionNo = x.VersionNo,
                    FileMasterId = x.FileMasterId,
                    OriginalFileName = x.OriginalFileName,
                    DisplayFileName = x.DisplayFileName,
                    ChangeReason = x.ChangeReason,
                    ChangeSummary = x.ChangeSummary,
                    IsCurrent = x.IsCurrent,
                    Status = x.Status,
                    ArchivedByEmployeeId = x.ArchivedByEmployeeId,
                    ArchivedAt = x.ArchivedAt,
                    ApprovedByEmployeeId = x.ApprovedByEmployeeId,
                    ApprovedAt = x.ApprovedAt,
                    DownloadCount = _db.IsoRecordDocumentDownloadLogs.Count(d => d.RecordDocumentVersionId == x.Id),
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .ToListAsync(cancellationToken);

            return new PagedResult<IsoRecordDocumentVersionListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<IsoRecordDocumentDto?> GetRecordDocumentAsync(int recordDocumentId, CancellationToken cancellationToken = default)
        {
            return await _db.IsoRecordDocuments
                .AsNoTracking()
                .Include(x => x.SourceDocumentVersion)
                .Include(x => x.OwnerDepartment)
                .Include(x => x.Project)
                .Where(x => x.Id == recordDocumentId)
                .Select(x => new IsoRecordDocumentDto
                {
                    Id = x.Id,
                    RecordNo = x.RecordNo,
                    RecordTitle = x.RecordTitle,
                    SourceDocumentId = x.SourceDocumentId,
                    SourceDocumentVersionId = x.SourceDocumentVersionId,
                    FormCode = x.FormCode,
                    FormName = x.FormName,
                    SourceVersionNo = x.SourceDocumentVersion == null ? null : x.SourceDocumentVersion.VersionNo,
                    SourcePublishDate = x.SourceDocumentVersion == null ? null : x.SourceDocumentVersion.PublishDate,
                    OwnerDepartmentId = x.OwnerDepartmentId,
                    OwnerDepartmentCode = x.OwnerDepartment.DepartmentCode,
                    OwnerDepartmentName = x.OwnerDepartment.DepartmentName,
                    ProjectId = x.ProjectId,
                    ProjectNo = x.Project == null ? null : x.Project.ProjectNo,
                    ProjectName = x.Project == null ? null : x.Project.ProjectNameCN,
                    ReferenceType = x.ReferenceType,
                    ReferenceNo = x.ReferenceNo,
                    RecordDate = x.RecordDate,
                    SequenceNo = x.SequenceNo,
                    CurrentVersionId = x.CurrentVersionId,
                    CurrentVersionNo = x.CurrentVersionNo,
                    VersionCount = _db.IsoRecordDocumentVersions.Count(v => v.RecordDocumentId == x.Id),
                    RetentionYears = x.RetentionYears,
                    RetentionUntil = x.RetentionUntil,
                    AccessLevel = x.AccessLevel,
                    IsConfidential = x.IsConfidential,
                    Status = x.Status,
                    Remark = x.Remark,
                    IsActive = x.IsActive,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<IsoRecordDocumentVersionDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            return await _db.IsoRecordDocumentVersions
                .AsNoTracking()
                .Include(x => x.RecordDocument)
                .Where(x => x.Id == id)
                .Select(x => new IsoRecordDocumentVersionDto
                {
                    Id = x.Id,
                    RecordDocumentId = x.RecordDocumentId,
                    RecordNo = x.RecordDocument.RecordNo,
                    RecordTitle = x.RecordDocument.RecordTitle,
                    FormCode = x.RecordDocument.FormCode,
                    FormName = x.RecordDocument.FormName,
                    VersionNo = x.VersionNo,
                    FileMasterId = x.FileMasterId,
                    OriginalFileName = x.OriginalFileName,
                    DisplayFileName = x.DisplayFileName,
                    ChangeReason = x.ChangeReason,
                    ChangeSummary = x.ChangeSummary,
                    IsCurrent = x.IsCurrent,
                    Status = x.Status,
                    ArchivedByEmployeeId = x.ArchivedByEmployeeId,
                    ArchivedAt = x.ArchivedAt,
                    ApprovedByEmployeeId = x.ApprovedByEmployeeId,
                    ApprovedAt = x.ApprovedAt,
                    Remark = x.Remark,
                    DownloadCount = _db.IsoRecordDocumentDownloadLogs.Count(d => d.RecordDocumentVersionId == x.Id),
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<IsoRecordDocumentVersionEditDto> GetForCreateAsync(int recordDocumentId, CancellationToken cancellationToken = default)
        {
            var recordDocument = await EnsureRecordDocumentExistsAsync(recordDocumentId, cancellationToken);
            var nextVersionNo = await GetNextVersionNoAsync(recordDocumentId, cancellationToken);
            var displayFileName = BuildDefaultDisplayFileName(recordDocument.RecordNo);

            return new IsoRecordDocumentVersionEditDto
            {
                RecordDocumentId = recordDocument.Id,
                RecordNo = recordDocument.RecordNo,
                RecordTitle = recordDocument.RecordTitle,
                VersionNo = nextVersionNo,
                OriginalFileName = displayFileName,
                DisplayFileName = displayFileName,
                Status = "Archived",
                ArchivedAt = DateTime.Now,
                IsCurrent = !await _db.IsoRecordDocumentVersions.AnyAsync(x => x.RecordDocumentId == recordDocumentId && x.IsCurrent, cancellationToken)
            };
        }

        public async Task<IsoRecordDocumentVersionEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var model = await _db.IsoRecordDocumentVersions
                .AsNoTracking()
                .Include(x => x.RecordDocument)
                .Where(x => x.Id == id)
                .Select(x => new IsoRecordDocumentVersionEditDto
                {
                    Id = x.Id,
                    RecordDocumentId = x.RecordDocumentId,
                    RecordNo = x.RecordDocument.RecordNo,
                    RecordTitle = x.RecordDocument.RecordTitle,
                    VersionNo = x.VersionNo,
                    FileMasterId = x.FileMasterId,
                    OriginalFileName = x.OriginalFileName,
                    DisplayFileName = x.DisplayFileName,
                    ChangeReason = x.ChangeReason,
                    ChangeSummary = x.ChangeSummary,
                    IsCurrent = x.IsCurrent,
                    Status = x.Status,
                    ArchivedByEmployeeId = x.ArchivedByEmployeeId,
                    ArchivedAt = x.ArchivedAt,
                    ApprovedByEmployeeId = x.ApprovedByEmployeeId,
                    ApprovedAt = x.ApprovedAt,
                    Remark = x.Remark
                })
                .FirstOrDefaultAsync(cancellationToken);

            return model ?? throw new KeyNotFoundException("找不到指定的 ISO 記錄文件版本。");
        }

        public async Task<int> CreateAsync(IsoRecordDocumentVersionEditDto model, string? currentUserId, CancellationToken cancellationToken = default)
        {
            await EnsureRecordDocumentExistsAsync(model.RecordDocumentId, cancellationToken);
            NormalizeModel(model);

            if (await _db.IsoRecordDocumentVersions.AnyAsync(x => x.RecordDocumentId == model.RecordDocumentId && x.VersionNo == model.VersionNo, cancellationToken))
            {
                throw new InvalidOperationException("此記錄文件版本已存在。不同版本請使用不同版本號。 ");
            }

            var entity = new IsoRecordDocumentVersion
            {
                RecordDocumentId = model.RecordDocumentId,
                VersionNo = model.VersionNo,
                FileMasterId = model.FileMasterId,
                OriginalFileName = model.OriginalFileName,
                DisplayFileName = model.DisplayFileName,
                ChangeReason = model.ChangeReason,
                ChangeSummary = model.ChangeSummary,
                IsCurrent = model.IsCurrent,
                Status = model.Status,
                ArchivedByEmployeeId = model.ArchivedByEmployeeId,
                ArchivedAt = model.ArchivedAt,
                ApprovedByEmployeeId = model.ApprovedByEmployeeId,
                ApprovedAt = model.ApprovedAt,
                Remark = model.Remark,
                CreatedById = currentUserId,
                CreatedAt = DateTime.UtcNow
            };

            if (entity.IsCurrent)
            {
                await ClearCurrentVersionsAsync(entity.RecordDocumentId, cancellationToken);
            }

            _db.IsoRecordDocumentVersions.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);

            if (entity.IsCurrent)
            {
                await UpdateCurrentVersionAsync(entity.RecordDocumentId, entity.Id, currentUserId, cancellationToken);
            }

            return entity.Id;
        }


        public async Task AttachFileAsync(int id, int fileMasterId, string originalFileName, string? displayFileName, string? currentUserId, CancellationToken cancellationToken = default)
        {
            var entity = await _db.IsoRecordDocumentVersions
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的 ISO 記錄文件版本。");
            }

            await EnsureFileMasterExistsAsync(fileMasterId, cancellationToken);

            entity.FileMasterId = fileMasterId;
            entity.OriginalFileName = NormalizeOptional(originalFileName, 260);
            entity.DisplayFileName = NormalizeOptional(displayFileName, 260) ?? entity.OriginalFileName;
            entity.UpdatedById = currentUserId;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task UpdateAsync(IsoRecordDocumentVersionEditDto model, string? currentUserId, CancellationToken cancellationToken = default)
        {
            if (!model.Id.HasValue)
            {
                throw new InvalidOperationException("缺少 ISO 記錄文件版本識別碼。 ");
            }

            var entity = await _db.IsoRecordDocumentVersions
                .FirstOrDefaultAsync(x => x.Id == model.Id.Value, cancellationToken);

            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的 ISO 記錄文件版本。");
            }

            NormalizeModel(model);

            if (await _db.IsoRecordDocumentVersions.AnyAsync(x => x.Id != entity.Id && x.RecordDocumentId == entity.RecordDocumentId && x.VersionNo == model.VersionNo, cancellationToken))
            {
                throw new InvalidOperationException("此記錄文件版本已存在。不同版本請使用不同版本號。 ");
            }

            if (model.IsCurrent && !model.FileMasterId.HasValue)
            {
                throw new InvalidOperationException("此版本尚未上傳檔案，無法設定為目前有效版本。 ");
            }

            await EnsureFileMasterExistsAsync(model.FileMasterId, cancellationToken);

            entity.VersionNo = model.VersionNo;
            entity.FileMasterId = model.FileMasterId;
            entity.OriginalFileName = model.OriginalFileName;
            entity.DisplayFileName = model.DisplayFileName;
            entity.ChangeReason = model.ChangeReason;
            entity.ChangeSummary = model.ChangeSummary;
            entity.Status = model.Status;
            entity.ArchivedByEmployeeId = model.ArchivedByEmployeeId;
            entity.ArchivedAt = model.ArchivedAt;
            entity.ApprovedByEmployeeId = model.ApprovedByEmployeeId;
            entity.ApprovedAt = model.ApprovedAt;
            entity.Remark = model.Remark;
            entity.UpdatedById = currentUserId;
            entity.UpdatedAt = DateTime.UtcNow;

            if (model.IsCurrent && !entity.IsCurrent)
            {
                await ClearCurrentVersionsAsync(entity.RecordDocumentId, cancellationToken);
                entity.IsCurrent = true;
            }
            else if (!model.IsCurrent && entity.IsCurrent)
            {
                entity.IsCurrent = false;
            }
            else
            {
                entity.IsCurrent = model.IsCurrent;
            }

            await _db.SaveChangesAsync(cancellationToken);

            if (entity.IsCurrent)
            {
                await UpdateCurrentVersionAsync(entity.RecordDocumentId, entity.Id, currentUserId, cancellationToken);
            }
            else
            {
                await EnsureRecordCurrentVersionAsync(entity.RecordDocumentId, currentUserId, cancellationToken);
            }
        }

        public async Task SetCurrentAsync(int id, string? currentUserId, CancellationToken cancellationToken = default)
        {
            var entity = await _db.IsoRecordDocumentVersions
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的 ISO 記錄文件版本。");
            }

            if (!entity.FileMasterId.HasValue)
            {
                throw new InvalidOperationException("此版本尚未上傳檔案，無法設定為目前有效版本。 ");
            }

            await EnsureFileMasterExistsAsync(entity.FileMasterId, cancellationToken);

            await ClearCurrentVersionsAsync(entity.RecordDocumentId, cancellationToken);
            entity.IsCurrent = true;
            entity.UpdatedById = currentUserId;
            entity.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            await UpdateCurrentVersionAsync(entity.RecordDocumentId, entity.Id, currentUserId, cancellationToken);
        }

        public async Task DeleteAsync(int id, string? currentUserId, CancellationToken cancellationToken = default)
        {
            var entity = await _db.IsoRecordDocumentVersions
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的 ISO 記錄文件版本。");
            }

            if (entity.IsCurrent)
            {
                throw new InvalidOperationException("目前有效版本不可停用，請先設定其他版本為目前有效版本。 ");
            }

            entity.Status = "Voided";
            entity.DeletedById = currentUserId;
            entity.DeletedAt = DateTime.UtcNow;
            entity.UpdatedById = currentUserId;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        private async Task<IsoRecordDocument> EnsureRecordDocumentExistsAsync(int recordDocumentId, CancellationToken cancellationToken)
        {
            var entity = await _db.IsoRecordDocuments
                .FirstOrDefaultAsync(x => x.Id == recordDocumentId, cancellationToken);

            return entity ?? throw new KeyNotFoundException("找不到指定的 ISO 記錄文件。 ");
        }

        private async Task EnsureFileMasterExistsAsync(int? fileMasterId, CancellationToken cancellationToken)
        {
            if (!fileMasterId.HasValue)
            {
                return;
            }

            var exists = await _db.FileMasters
                .AsNoTracking()
                .AnyAsync(x => x.Id == fileMasterId.Value && x.IsActive, cancellationToken);

            if (!exists)
            {
                throw new InvalidOperationException("找不到指定的檔案主檔，或檔案已停用。 ");
            }
        }

        private static string? NormalizeOptional(string? value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            value = value.Trim();
            return value.Length <= maxLength ? value : value[..maxLength];
        }

        private static void NormalizeFilter(IsoRecordDocumentVersionListFilterDto filter)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;
            filter.PageSize = filter.PageSize > 100 ? 100 : filter.PageSize;
            filter.Keyword = filter.Keyword?.Trim();
            filter.Status = filter.Status?.Trim();
            filter.SortField = string.IsNullOrWhiteSpace(filter.SortField) ? "VersionNo" : filter.SortField.Trim();
            filter.SortDirection = string.Equals(filter.SortDirection, "asc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc";
        }

        private static void NormalizeModel(IsoRecordDocumentVersionEditDto model)
        {
            model.VersionNo = model.VersionNo.Trim();
            model.OriginalFileName = string.IsNullOrWhiteSpace(model.OriginalFileName) ? null : model.OriginalFileName.Trim();
            model.DisplayFileName = string.IsNullOrWhiteSpace(model.DisplayFileName) ? model.OriginalFileName : model.DisplayFileName.Trim();
            model.ChangeReason = string.IsNullOrWhiteSpace(model.ChangeReason) ? null : model.ChangeReason.Trim();
            model.ChangeSummary = string.IsNullOrWhiteSpace(model.ChangeSummary) ? null : model.ChangeSummary.Trim();
            model.Status = model.Status.Trim();
            model.Remark = string.IsNullOrWhiteSpace(model.Remark) ? null : model.Remark.Trim();

            if (!AllowedStatuses.Contains(model.Status))
            {
                throw new InvalidOperationException("版本狀態不正確。 ");
            }
        }

        private async Task<string> GetNextVersionNoAsync(int recordDocumentId, CancellationToken cancellationToken)
        {
            var versions = await _db.IsoRecordDocumentVersions
                .AsNoTracking()
                .Where(x => x.RecordDocumentId == recordDocumentId)
                .Select(x => x.VersionNo)
                .ToListAsync(cancellationToken);

            var max = 0;
            foreach (var version in versions)
            {
                if (int.TryParse(version, out var number) && number > max)
                {
                    max = number;
                }
            }

            return (max + 1).ToString();
        }

        private static string BuildDefaultDisplayFileName(string recordNo)
        {
            return string.IsNullOrWhiteSpace(recordNo) ? string.Empty : recordNo.Trim();
        }

        private async Task ClearCurrentVersionsAsync(int recordDocumentId, CancellationToken cancellationToken)
        {
            var currentVersions = await _db.IsoRecordDocumentVersions
                .Where(x => x.RecordDocumentId == recordDocumentId && x.IsCurrent)
                .ToListAsync(cancellationToken);

            foreach (var version in currentVersions)
            {
                version.IsCurrent = false;
            }
        }

        private async Task UpdateCurrentVersionAsync(int recordDocumentId, int versionId, string? currentUserId, CancellationToken cancellationToken)
        {
            var recordDocument = await _db.IsoRecordDocuments.FirstOrDefaultAsync(x => x.Id == recordDocumentId, cancellationToken);
            var version = await _db.IsoRecordDocumentVersions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == versionId, cancellationToken);

            if (recordDocument == null || version == null)
            {
                return;
            }

            recordDocument.CurrentVersionId = version.Id;
            recordDocument.CurrentVersionNo = version.VersionNo;
            recordDocument.UpdatedById = currentUserId;
            recordDocument.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        private async Task EnsureRecordCurrentVersionAsync(int recordDocumentId, string? currentUserId, CancellationToken cancellationToken)
        {
            var current = await _db.IsoRecordDocumentVersions
                .AsNoTracking()
                .Where(x => x.RecordDocumentId == recordDocumentId && x.IsCurrent)
                .OrderByDescending(x => x.Id)
                .FirstOrDefaultAsync(cancellationToken);

            var recordDocument = await _db.IsoRecordDocuments.FirstOrDefaultAsync(x => x.Id == recordDocumentId, cancellationToken);
            if (recordDocument == null)
            {
                return;
            }

            recordDocument.CurrentVersionId = current?.Id;
            recordDocument.CurrentVersionNo = current?.VersionNo;
            recordDocument.UpdatedById = currentUserId;
            recordDocument.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }
    }
}
