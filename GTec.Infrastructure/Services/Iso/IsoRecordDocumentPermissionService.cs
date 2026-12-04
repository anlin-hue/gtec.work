using GTec.Application.Common.Models;
using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Iso
{
    public class IsoRecordDocumentPermissionService : IIsoRecordDocumentPermissionService
    {
        private readonly ApplicationDbContext _db;

        private static readonly HashSet<string> AllowedTargetTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "User",
            "Role",
            "Department"
        };

        public IsoRecordDocumentPermissionService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<PagedResult<IsoRecordDocumentPermissionListItemDto>> GetPagedListAsync(IsoRecordDocumentPermissionListFilterDto filter, CancellationToken cancellationToken = default)
        {
            NormalizeFilter(filter);

            var query = _db.IsoRecordDocumentPermissions
                .AsNoTracking()
                .Include(x => x.RecordDocument)
                .Where(x => x.RecordDocumentId == filter.RecordDocumentId)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.PermissionTargetType.Contains(keyword) ||
                    x.PermissionTargetId.Contains(keyword) ||
                    x.RecordDocument.RecordNo.Contains(keyword) ||
                    x.RecordDocument.RecordTitle.Contains(keyword));
            }

            if (!string.IsNullOrWhiteSpace(filter.PermissionTargetType))
            {
                var targetType = filter.PermissionTargetType.Trim();
                query = query.Where(x => x.PermissionTargetType == targetType);
            }

            if (filter.IsActive.HasValue)
            {
                query = query.Where(x => x.IsActive == filter.IsActive.Value);
            }

            var totalCount = await query.CountAsync(cancellationToken);
            var sortField = (filter.SortField ?? "PermissionTargetType").Trim();
            var sortDirection = (filter.SortDirection ?? "asc").Trim().ToLowerInvariant();
            var isDescending = sortDirection == "desc";

            query = sortField switch
            {
                "PermissionTargetType" => isDescending ? query.OrderByDescending(x => x.PermissionTargetType) : query.OrderBy(x => x.PermissionTargetType),
                "PermissionTargetId" => isDescending ? query.OrderByDescending(x => x.PermissionTargetId) : query.OrderBy(x => x.PermissionTargetId),
                "CanView" => isDescending ? query.OrderByDescending(x => x.CanView) : query.OrderBy(x => x.CanView),
                "CanDownload" => isDescending ? query.OrderByDescending(x => x.CanDownload) : query.OrderBy(x => x.CanDownload),
                "CanEdit" => isDescending ? query.OrderByDescending(x => x.CanEdit) : query.OrderBy(x => x.CanEdit),
                "IsActive" => isDescending ? query.OrderByDescending(x => x.IsActive) : query.OrderBy(x => x.IsActive),
                _ => query.OrderBy(x => x.PermissionTargetType).ThenBy(x => x.PermissionTargetId).ThenBy(x => x.Id)
            };

            var items = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new IsoRecordDocumentPermissionListItemDto
                {
                    Id = x.Id,
                    RecordDocumentId = x.RecordDocumentId,
                    RecordNo = x.RecordDocument.RecordNo,
                    RecordTitle = x.RecordDocument.RecordTitle,
                    PermissionTargetType = x.PermissionTargetType,
                    PermissionTargetId = x.PermissionTargetId,
                    PermissionTargetName = x.PermissionTargetId,
                    CanView = x.CanView,
                    CanDownload = x.CanDownload,
                    CanEdit = x.CanEdit,
                    CanVoid = x.CanVoid,
                    CanManagePermission = x.CanManagePermission,
                    IsActive = x.IsActive,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .ToListAsync(cancellationToken);

            await FillTargetNamesAsync(items, cancellationToken);

            return new PagedResult<IsoRecordDocumentPermissionListItemDto>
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

        public async Task<IsoRecordDocumentPermissionDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            var item = await _db.IsoRecordDocumentPermissions
                .AsNoTracking()
                .Include(x => x.RecordDocument)
                .Where(x => x.Id == id)
                .Select(x => new IsoRecordDocumentPermissionDto
                {
                    Id = x.Id,
                    RecordDocumentId = x.RecordDocumentId,
                    RecordNo = x.RecordDocument.RecordNo,
                    RecordTitle = x.RecordDocument.RecordTitle,
                    PermissionTargetType = x.PermissionTargetType,
                    PermissionTargetId = x.PermissionTargetId,
                    PermissionTargetName = x.PermissionTargetId,
                    CanView = x.CanView,
                    CanDownload = x.CanDownload,
                    CanEdit = x.CanEdit,
                    CanVoid = x.CanVoid,
                    CanManagePermission = x.CanManagePermission,
                    IsActive = x.IsActive,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (item != null)
            {
                item.PermissionTargetName = await ResolveTargetNameAsync(item.PermissionTargetType, item.PermissionTargetId, cancellationToken);
            }

            return item;
        }

        public async Task<IsoRecordDocumentPermissionEditDto> GetForCreateAsync(int recordDocumentId, CancellationToken cancellationToken = default)
        {
            var recordDocument = await EnsureRecordDocumentExistsAsync(recordDocumentId, cancellationToken);

            return new IsoRecordDocumentPermissionEditDto
            {
                RecordDocumentId = recordDocument.Id,
                RecordNo = recordDocument.RecordNo,
                RecordTitle = recordDocument.RecordTitle,
                PermissionTargetType = "User",
                CanView = true,
                CanDownload = true,
                IsActive = true
            };
        }

        public async Task<IsoRecordDocumentPermissionEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var model = await _db.IsoRecordDocumentPermissions
                .AsNoTracking()
                .Include(x => x.RecordDocument)
                .Where(x => x.Id == id)
                .Select(x => new IsoRecordDocumentPermissionEditDto
                {
                    Id = x.Id,
                    RecordDocumentId = x.RecordDocumentId,
                    RecordNo = x.RecordDocument.RecordNo,
                    RecordTitle = x.RecordDocument.RecordTitle,
                    PermissionTargetType = x.PermissionTargetType,
                    PermissionTargetId = x.PermissionTargetId,
                    CanView = x.CanView,
                    CanDownload = x.CanDownload,
                    CanEdit = x.CanEdit,
                    CanVoid = x.CanVoid,
                    CanManagePermission = x.CanManagePermission,
                    IsActive = x.IsActive
                })
                .FirstOrDefaultAsync(cancellationToken);

            return model ?? throw new InvalidOperationException("找不到指定的授權設定。");
        }

        public async Task<int> CreateAsync(IsoRecordDocumentPermissionEditDto model, string? currentUserId, CancellationToken cancellationToken = default)
        {
            Validate(model);
            _ = await EnsureRecordDocumentExistsAsync(model.RecordDocumentId, cancellationToken);

            var exists = await _db.IsoRecordDocumentPermissions.AnyAsync(x =>
                x.RecordDocumentId == model.RecordDocumentId &&
                x.PermissionTargetType == model.PermissionTargetType &&
                x.PermissionTargetId == model.PermissionTargetId,
                cancellationToken);

            if (exists)
            {
                throw new InvalidOperationException("此授權對象已存在，請直接編輯原授權設定。");
            }

            var entity = new IsoRecordDocumentPermission
            {
                RecordDocumentId = model.RecordDocumentId,
                PermissionTargetType = model.PermissionTargetType.Trim(),
                PermissionTargetId = model.PermissionTargetId.Trim(),
                CanView = model.CanView,
                CanDownload = model.CanDownload,
                CanEdit = model.CanEdit,
                CanVoid = model.CanVoid,
                CanManagePermission = model.CanManagePermission,
                IsActive = model.IsActive,
                CreatedById = currentUserId,
                CreatedAt = DateTime.Now
            };

            _db.IsoRecordDocumentPermissions.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            return entity.Id;
        }

        public async Task UpdateAsync(IsoRecordDocumentPermissionEditDto model, string? currentUserId, CancellationToken cancellationToken = default)
        {
            Validate(model);

            var entity = await _db.IsoRecordDocumentPermissions
                .FirstOrDefaultAsync(x => x.Id == model.Id, cancellationToken)
                ?? throw new InvalidOperationException("找不到指定的授權設定。");

            var exists = await _db.IsoRecordDocumentPermissions.AnyAsync(x =>
                x.Id != model.Id &&
                x.RecordDocumentId == model.RecordDocumentId &&
                x.PermissionTargetType == model.PermissionTargetType &&
                x.PermissionTargetId == model.PermissionTargetId,
                cancellationToken);

            if (exists)
            {
                throw new InvalidOperationException("此授權對象已存在，請調整授權對象或編輯原授權設定。");
            }

            entity.PermissionTargetType = model.PermissionTargetType.Trim();
            entity.PermissionTargetId = model.PermissionTargetId.Trim();
            entity.CanView = model.CanView;
            entity.CanDownload = model.CanDownload;
            entity.CanEdit = model.CanEdit;
            entity.CanVoid = model.CanVoid;
            entity.CanManagePermission = model.CanManagePermission;
            entity.IsActive = model.IsActive;
            entity.UpdatedById = currentUserId;
            entity.UpdatedAt = DateTime.Now;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteAsync(int id, string? currentUserId, CancellationToken cancellationToken = default)
        {
            var entity = await _db.IsoRecordDocumentPermissions
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new InvalidOperationException("找不到指定的授權設定。");

            entity.IsActive = false;
            entity.UpdatedById = currentUserId;
            entity.UpdatedAt = DateTime.Now;
            await _db.SaveChangesAsync(cancellationToken);
        }

        private async Task<IsoRecordDocument> EnsureRecordDocumentExistsAsync(int recordDocumentId, CancellationToken cancellationToken)
        {
            return await _db.IsoRecordDocuments
                .FirstOrDefaultAsync(x => x.Id == recordDocumentId, cancellationToken)
                ?? throw new InvalidOperationException("找不到指定的 ISO 記錄文件。");
        }

        private static void NormalizeFilter(IsoRecordDocumentPermissionListFilterDto filter)
        {
            if (filter.PageIndex < 1) filter.PageIndex = 1;
            if (filter.PageSize < 1) filter.PageSize = 10;
            if (filter.PageSize > 100) filter.PageSize = 100;
            filter.Keyword = filter.Keyword?.Trim();
            filter.PermissionTargetType = filter.PermissionTargetType?.Trim();
            if (string.IsNullOrWhiteSpace(filter.SortField)) filter.SortField = "PermissionTargetType";
            if (string.IsNullOrWhiteSpace(filter.SortDirection)) filter.SortDirection = "asc";
        }

        private static void Validate(IsoRecordDocumentPermissionEditDto model)
        {
            model.PermissionTargetType = model.PermissionTargetType?.Trim() ?? string.Empty;
            model.PermissionTargetId = model.PermissionTargetId?.Trim() ?? string.Empty;

            if (!AllowedTargetTypes.Contains(model.PermissionTargetType))
            {
                throw new InvalidOperationException("授權對象類型不正確。");
            }

            if (string.IsNullOrWhiteSpace(model.PermissionTargetId))
            {
                throw new InvalidOperationException("請輸入授權對象代碼。");
            }

            if (!model.CanView && !model.CanDownload && !model.CanEdit && !model.CanVoid && !model.CanManagePermission)
            {
                throw new InvalidOperationException("至少需勾選一項授權項目。");
            }
        }

        private async Task FillTargetNamesAsync(IReadOnlyList<IsoRecordDocumentPermissionListItemDto> items, CancellationToken cancellationToken)
        {
            foreach (var item in items)
            {
                item.PermissionTargetName = await ResolveTargetNameAsync(item.PermissionTargetType, item.PermissionTargetId, cancellationToken);
            }
        }

        private async Task<string> ResolveTargetNameAsync(string targetType, string targetId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(targetId))
            {
                return "-";
            }

            if (string.Equals(targetType, "User", StringComparison.OrdinalIgnoreCase))
            {
                var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == targetId, cancellationToken);
                if (user != null)
                {
                    return string.IsNullOrWhiteSpace(user.Email) ? user.UserName ?? targetId : user.Email;
                }
            }

            if (string.Equals(targetType, "Role", StringComparison.OrdinalIgnoreCase))
            {
                var role = await _db.Roles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == targetId || x.Name == targetId, cancellationToken);
                if (role != null)
                {
                    return role.Name ?? targetId;
                }
            }

            if (string.Equals(targetType, "Department", StringComparison.OrdinalIgnoreCase))
            {
                if (int.TryParse(targetId, out var departmentId))
                {
                    var department = await _db.Departments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == departmentId, cancellationToken);
                    if (department != null)
                    {
                        return $"{department.DepartmentCode} {department.DepartmentName}";
                    }
                }
            }

            return targetId;
        }
    }
}
