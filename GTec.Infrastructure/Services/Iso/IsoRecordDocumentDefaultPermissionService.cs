using GTec.Application.Common.Models;
using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Iso
{
    public class IsoRecordDocumentDefaultPermissionService : IIsoRecordDocumentDefaultPermissionService
    {
        private readonly ApplicationDbContext _db;

        private static readonly HashSet<string> AllowedTargetTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "User",
            "Role",
            "Department"
        };

        public IsoRecordDocumentDefaultPermissionService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<PagedResult<IsoRecordDocumentDefaultPermissionListItemDto>> GetPagedListAsync(IsoRecordDocumentDefaultPermissionListFilterDto filter, CancellationToken cancellationToken = default)
        {
            NormalizeFilter(filter);

            var query = _db.IsoRecordDocumentDefaultPermissions
                .AsNoTracking()
                .Include(x => x.Category)
                .Include(x => x.SourceDocument)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.PermissionTargetType.Contains(keyword) ||
                    x.PermissionTargetId.Contains(keyword) ||
                    (x.Description != null && x.Description.Contains(keyword)) ||
                    (x.Category != null && (x.Category.CategoryCode.Contains(keyword) || x.Category.CategoryName.Contains(keyword))) ||
                    (x.SourceDocument != null && (x.SourceDocument.DocumentCode.Contains(keyword) || x.SourceDocument.DocumentName.Contains(keyword))));
            }

            if (filter.CategoryId.HasValue)
            {
                query = query.Where(x => x.CategoryId == filter.CategoryId.Value);
            }

            if (filter.SourceDocumentId.HasValue)
            {
                query = query.Where(x => x.SourceDocumentId == filter.SourceDocumentId.Value);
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
            var sortField = (filter.SortField ?? "Priority").Trim();
            var sortDirection = (filter.SortDirection ?? "asc").Trim().ToLowerInvariant();
            var isDescending = sortDirection == "desc";

            query = sortField switch
            {
                "Scope" => isDescending
                    ? query.OrderByDescending(x => x.SourceDocumentId.HasValue).ThenByDescending(x => x.SourceDocument!.DocumentCode).ThenByDescending(x => x.Category!.CategoryCode)
                    : query.OrderByDescending(x => x.SourceDocumentId.HasValue).ThenBy(x => x.SourceDocument!.DocumentCode).ThenBy(x => x.Category!.CategoryCode),
                "PermissionTargetType" => isDescending ? query.OrderByDescending(x => x.PermissionTargetType) : query.OrderBy(x => x.PermissionTargetType),
                "PermissionTargetId" => isDescending ? query.OrderByDescending(x => x.PermissionTargetId) : query.OrderBy(x => x.PermissionTargetId),
                "Priority" => isDescending ? query.OrderByDescending(x => x.Priority) : query.OrderBy(x => x.Priority),
                "IsActive" => isDescending ? query.OrderByDescending(x => x.IsActive) : query.OrderBy(x => x.IsActive),
                _ => query.OrderBy(x => x.Priority).ThenByDescending(x => x.SourceDocumentId.HasValue).ThenBy(x => x.PermissionTargetType).ThenBy(x => x.PermissionTargetId).ThenBy(x => x.Id)
            };

            var items = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new IsoRecordDocumentDefaultPermissionListItemDto
                {
                    Id = x.Id,
                    CategoryId = x.CategoryId,
                    CategoryCode = x.Category == null ? null : x.Category.CategoryCode,
                    CategoryName = x.Category == null ? null : x.Category.CategoryName,
                    SourceDocumentId = x.SourceDocumentId,
                    SourceDocumentCode = x.SourceDocument == null ? null : x.SourceDocument.DocumentCode,
                    SourceDocumentName = x.SourceDocument == null ? null : x.SourceDocument.DocumentName,
                    ScopeText = x.SourceDocument != null
                        ? x.SourceDocument.DocumentCode + " " + x.SourceDocument.DocumentName
                        : x.Category != null
                            ? x.Category.CategoryCode + " " + x.Category.CategoryName
                            : string.Empty,
                    PermissionTargetType = x.PermissionTargetType,
                    PermissionTargetId = x.PermissionTargetId,
                    PermissionTargetName = x.PermissionTargetId,
                    CanView = x.CanView,
                    CanDownload = x.CanDownload,
                    CanCreate = x.CanCreate,
                    CanEdit = x.CanEdit,
                    CanVoid = x.CanVoid,
                    CanManagePermission = x.CanManagePermission,
                    Priority = x.Priority,
                    IsActive = x.IsActive,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .ToListAsync(cancellationToken);

            await FillTargetNamesAsync(items, cancellationToken);

            return new PagedResult<IsoRecordDocumentDefaultPermissionListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<IsoRecordDocumentDefaultPermissionDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            var item = await _db.IsoRecordDocumentDefaultPermissions
                .AsNoTracking()
                .Include(x => x.Category)
                .Include(x => x.SourceDocument)
                .Where(x => x.Id == id)
                .Select(x => new IsoRecordDocumentDefaultPermissionDto
                {
                    Id = x.Id,
                    CategoryId = x.CategoryId,
                    CategoryCode = x.Category == null ? null : x.Category.CategoryCode,
                    CategoryName = x.Category == null ? null : x.Category.CategoryName,
                    SourceDocumentId = x.SourceDocumentId,
                    SourceDocumentCode = x.SourceDocument == null ? null : x.SourceDocument.DocumentCode,
                    SourceDocumentName = x.SourceDocument == null ? null : x.SourceDocument.DocumentName,
                    ScopeText = x.SourceDocument != null
                        ? x.SourceDocument.DocumentCode + " " + x.SourceDocument.DocumentName
                        : x.Category != null
                            ? x.Category.CategoryCode + " " + x.Category.CategoryName
                            : string.Empty,
                    PermissionTargetType = x.PermissionTargetType,
                    PermissionTargetId = x.PermissionTargetId,
                    PermissionTargetName = x.PermissionTargetId,
                    CanView = x.CanView,
                    CanDownload = x.CanDownload,
                    CanCreate = x.CanCreate,
                    CanEdit = x.CanEdit,
                    CanVoid = x.CanVoid,
                    CanManagePermission = x.CanManagePermission,
                    Priority = x.Priority,
                    Description = x.Description,
                    IsActive = x.IsActive,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt,
                    DeletedAt = x.DeletedAt
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (item != null)
            {
                item.PermissionTargetName = await ResolveTargetNameAsync(item.PermissionTargetType, item.PermissionTargetId, cancellationToken);
            }

            return item;
        }

        public Task<IsoRecordDocumentDefaultPermissionEditDto> GetForCreateAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new IsoRecordDocumentDefaultPermissionEditDto
            {
                PermissionTargetType = "Department",
                CanView = true,
                CanDownload = true,
                Priority = 100,
                IsActive = true
            });
        }

        public async Task<IsoRecordDocumentDefaultPermissionEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var model = await _db.IsoRecordDocumentDefaultPermissions
                .AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new IsoRecordDocumentDefaultPermissionEditDto
                {
                    Id = x.Id,
                    CategoryId = x.CategoryId,
                    SourceDocumentId = x.SourceDocumentId,
                    PermissionTargetType = x.PermissionTargetType,
                    PermissionTargetId = x.PermissionTargetId,
                    CanView = x.CanView,
                    CanDownload = x.CanDownload,
                    CanCreate = x.CanCreate,
                    CanEdit = x.CanEdit,
                    CanVoid = x.CanVoid,
                    CanManagePermission = x.CanManagePermission,
                    Priority = x.Priority,
                    Description = x.Description,
                    IsActive = x.IsActive
                })
                .FirstOrDefaultAsync(cancellationToken);

            return model ?? throw new InvalidOperationException("找不到指定的預設權限設定。");
        }

        public async Task<int> CreateAsync(IsoRecordDocumentDefaultPermissionEditDto model, string? currentUserId, CancellationToken cancellationToken = default)
        {
            await ValidateAsync(model, null, cancellationToken);

            var entity = new IsoRecordDocumentDefaultPermission
            {
                CategoryId = model.CategoryId,
                SourceDocumentId = model.SourceDocumentId,
                PermissionTargetType = model.PermissionTargetType.Trim(),
                PermissionTargetId = model.PermissionTargetId.Trim(),
                CanView = model.CanView,
                CanDownload = model.CanDownload,
                CanCreate = model.CanCreate,
                CanEdit = model.CanEdit,
                CanVoid = model.CanVoid,
                CanManagePermission = model.CanManagePermission,
                Priority = model.Priority,
                Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
                IsActive = model.IsActive,
                CreatedById = currentUserId,
                CreatedAt = DateTime.UtcNow
            };

            _db.IsoRecordDocumentDefaultPermissions.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            return entity.Id;
        }

        public async Task UpdateAsync(IsoRecordDocumentDefaultPermissionEditDto model, string? currentUserId, CancellationToken cancellationToken = default)
        {
            var entity = await _db.IsoRecordDocumentDefaultPermissions.FirstOrDefaultAsync(x => x.Id == model.Id, cancellationToken);
            if (entity == null)
            {
                throw new InvalidOperationException("找不到指定的預設權限設定。");
            }

            await ValidateAsync(model, model.Id, cancellationToken);

            entity.CategoryId = model.CategoryId;
            entity.SourceDocumentId = model.SourceDocumentId;
            entity.PermissionTargetType = model.PermissionTargetType.Trim();
            entity.PermissionTargetId = model.PermissionTargetId.Trim();
            entity.CanView = model.CanView;
            entity.CanDownload = model.CanDownload;
            entity.CanCreate = model.CanCreate;
            entity.CanEdit = model.CanEdit;
            entity.CanVoid = model.CanVoid;
            entity.CanManagePermission = model.CanManagePermission;
            entity.Priority = model.Priority;
            entity.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();
            entity.IsActive = model.IsActive;
            entity.UpdatedById = currentUserId;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteAsync(int id, string? currentUserId, CancellationToken cancellationToken = default)
        {
            var entity = await _db.IsoRecordDocumentDefaultPermissions.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (entity == null)
            {
                throw new InvalidOperationException("找不到指定的預設權限設定。");
            }

            entity.IsActive = false;
            entity.DeletedById = currentUserId;
            entity.DeletedAt = DateTime.UtcNow;
            entity.UpdatedById = currentUserId;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<IsoDocumentCategoryOptionDto>> GetCategoryOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.IsoDocumentCategories
                .AsNoTracking()
                .Where(x => x.IsActive && x.DeletedAt == null)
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

        public async Task<IReadOnlyList<IsoDocumentOptionDto>> GetSourceDocumentOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.IsoDocumentMasters
                .AsNoTracking()
                .Where(x => x.IsActive && x.DeletedAt == null && x.IsForm)
                .OrderBy(x => x.DocumentCode)
                .ThenBy(x => x.DocumentName)
                .Select(x => new IsoDocumentOptionDto
                {
                    Id = x.Id,
                    Code = x.DocumentCode,
                    Name = x.DocumentName
                })
                .ToListAsync(cancellationToken);
        }

        private async Task ValidateAsync(IsoRecordDocumentDefaultPermissionEditDto model, int? currentId, CancellationToken cancellationToken)
        {
            model.PermissionTargetType = model.PermissionTargetType?.Trim() ?? string.Empty;
            model.PermissionTargetId = model.PermissionTargetId?.Trim() ?? string.Empty;
            model.Description = model.Description?.Trim();

            if (!AllowedTargetTypes.Contains(model.PermissionTargetType))
            {
                throw new InvalidOperationException("授權對象類型不正確。");
            }

            if (string.IsNullOrWhiteSpace(model.PermissionTargetId))
            {
                throw new InvalidOperationException("請輸入授權對象代碼。");
            }

            if (!model.CategoryId.HasValue && !model.SourceDocumentId.HasValue)
            {
                throw new InvalidOperationException("請至少選擇 ISO 文件分類或來源標準表單其中一項。");
            }

            if (model.CategoryId.HasValue)
            {
                var categoryExists = await _db.IsoDocumentCategories.AnyAsync(x => x.Id == model.CategoryId.Value && x.DeletedAt == null, cancellationToken);
                if (!categoryExists)
                {
                    throw new InvalidOperationException("選擇的 ISO 文件分類不存在或已停用。");
                }
            }

            if (model.SourceDocumentId.HasValue)
            {
                var documentExists = await _db.IsoDocumentMasters.AnyAsync(x => x.Id == model.SourceDocumentId.Value && x.IsForm && x.DeletedAt == null, cancellationToken);
                if (!documentExists)
                {
                    throw new InvalidOperationException("選擇的來源標準表單不存在或已停用。");
                }
            }

            if (model.PermissionTargetType.Equals("Department", StringComparison.OrdinalIgnoreCase))
            {
                if (!int.TryParse(model.PermissionTargetId, out var departmentId))
                {
                    throw new InvalidOperationException("部門授權對象請輸入 Department.Id。 ");
                }

                var departmentExists = await _db.Departments.AnyAsync(x => x.Id == departmentId && x.IsActive, cancellationToken);
                if (!departmentExists)
                {
                    throw new InvalidOperationException("找不到指定的部門授權對象。");
                }
            }
            else if (model.PermissionTargetType.Equals("Role", StringComparison.OrdinalIgnoreCase))
            {
                var roleExists = await _db.Roles.AnyAsync(x => x.Id == model.PermissionTargetId || x.Name == model.PermissionTargetId, cancellationToken);
                if (!roleExists)
                {
                    throw new InvalidOperationException("找不到指定的角色授權對象。");
                }
            }
            else if (model.PermissionTargetType.Equals("User", StringComparison.OrdinalIgnoreCase))
            {
                var userExists = await _db.Users.AnyAsync(x => x.Id == model.PermissionTargetId, cancellationToken);
                if (!userExists)
                {
                    throw new InvalidOperationException("找不到指定的使用者授權對象。");
                }
            }

            var duplicateExists = await _db.IsoRecordDocumentDefaultPermissions.AnyAsync(x =>
                x.Id != (currentId ?? 0) &&
                x.IsActive &&
                x.DeletedAt == null &&
                x.CategoryId == model.CategoryId &&
                x.SourceDocumentId == model.SourceDocumentId &&
                x.PermissionTargetType == model.PermissionTargetType &&
                x.PermissionTargetId == model.PermissionTargetId,
                cancellationToken);

            if (duplicateExists)
            {
                throw new InvalidOperationException("同一個範圍與授權對象已有啟用中的預設權限設定。");
            }
        }

        private async Task FillTargetNamesAsync(IList<IsoRecordDocumentDefaultPermissionListItemDto> items, CancellationToken cancellationToken)
        {
            foreach (var item in items)
            {
                item.PermissionTargetName = await ResolveTargetNameAsync(item.PermissionTargetType, item.PermissionTargetId, cancellationToken);
            }
        }

        private async Task<string> ResolveTargetNameAsync(string targetType, string targetId, CancellationToken cancellationToken)
        {
            if (targetType.Equals("Department", StringComparison.OrdinalIgnoreCase) && int.TryParse(targetId, out var departmentId))
            {
                var department = await _db.Departments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == departmentId, cancellationToken);
                if (department != null)
                {
                    return $"{department.DepartmentCode} {department.DepartmentName}";
                }
            }

            if (targetType.Equals("Role", StringComparison.OrdinalIgnoreCase))
            {
                var role = await _db.Roles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == targetId || x.Name == targetId, cancellationToken);
                if (role != null)
                {
                    return role.Name ?? role.Id;
                }
            }

            if (targetType.Equals("User", StringComparison.OrdinalIgnoreCase))
            {
                var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == targetId, cancellationToken);
                if (user != null)
                {
                    return user.Email ?? user.UserName ?? user.Id;
                }
            }

            return targetId;
        }

        private static void NormalizeFilter(IsoRecordDocumentDefaultPermissionListFilterDto filter)
        {
            if (filter.PageIndex < 1) filter.PageIndex = 1;
            if (filter.PageSize < 1) filter.PageSize = 10;
            if (filter.PageSize > 100) filter.PageSize = 100;
            filter.Keyword = filter.Keyword?.Trim();
            filter.PermissionTargetType = filter.PermissionTargetType?.Trim();
            if (string.IsNullOrWhiteSpace(filter.SortField)) filter.SortField = "Priority";
            if (string.IsNullOrWhiteSpace(filter.SortDirection)) filter.SortDirection = "asc";
        }
    }
}
