using GTec.Application.Common.Models;
using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Iso
{
    public class IsoDocumentCategoryService : IIsoDocumentCategoryService
    {
        private readonly ApplicationDbContext _db;

        public IsoDocumentCategoryService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<PagedResult<IsoDocumentCategoryListItemDto>> GetPagedListAsync(IsoDocumentCategoryListFilterDto filter, CancellationToken cancellationToken = default)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : filter.PageSize;

            var query = _db.IsoDocumentCategories
                .AsNoTracking()
                .Include(x => x.ParentCategory)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.CategoryCode.Contains(keyword) ||
                    x.CategoryName.Contains(keyword) ||
                    (x.CategoryNameEn != null && x.CategoryNameEn.Contains(keyword)) ||
                    (x.Description != null && x.Description.Contains(keyword)));
            }

            if (filter.ParentCategoryId.HasValue)
            {
                query = query.Where(x => x.ParentCategoryId == filter.ParentCategoryId.Value);
            }

            if (filter.CategoryLevel.HasValue)
            {
                query = query.Where(x => x.CategoryLevel == filter.CategoryLevel.Value);
            }

            if (filter.IsActive.HasValue)
            {
                query = query.Where(x => x.IsActive == filter.IsActive.Value);
            }
            else
            {
                query = query.Where(x => x.IsActive);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var sortField = (filter.SortField ?? "SortOrder").Trim();
            var sortDirection = (filter.SortDirection ?? "asc").Trim().ToLowerInvariant();
            var isDescending = sortDirection == "desc";

            query = sortField switch
            {
                "CategoryCode" => isDescending ? query.OrderByDescending(x => x.CategoryCode) : query.OrderBy(x => x.CategoryCode),
                "CategoryName" => isDescending ? query.OrderByDescending(x => x.CategoryName) : query.OrderBy(x => x.CategoryName),
                "CategoryNameEn" => isDescending ? query.OrderByDescending(x => x.CategoryNameEn) : query.OrderBy(x => x.CategoryNameEn),
                "CategoryLevel" => isDescending ? query.OrderByDescending(x => x.CategoryLevel) : query.OrderBy(x => x.CategoryLevel),
                "IsActive" => isDescending ? query.OrderByDescending(x => x.IsActive) : query.OrderBy(x => x.IsActive),
                _ => isDescending
                    ? query.OrderByDescending(x => x.SortOrder).ThenByDescending(x => x.CategoryCode)
                    : query.OrderBy(x => x.SortOrder).ThenBy(x => x.CategoryCode)
            };

            var items = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new IsoDocumentCategoryListItemDto
                {
                    Id = x.Id,
                    ParentCategoryId = x.ParentCategoryId,
                    ParentCategoryName = x.ParentCategory == null ? null : x.ParentCategory.CategoryName,
                    CategoryCode = x.CategoryCode,
                    CategoryName = x.CategoryName,
                    CategoryNameEn = x.CategoryNameEn,
                    CategoryLevel = x.CategoryLevel,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive,
                    ChildCategoryCount = _db.IsoDocumentCategories.Count(c => c.ParentCategoryId == x.Id),
                    DocumentCount = _db.IsoDocumentMasters.Count(d => d.CategoryId == x.Id)
                })
                .ToListAsync(cancellationToken);

            return new PagedResult<IsoDocumentCategoryListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<IsoDocumentCategoryDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            return await _db.IsoDocumentCategories
                .AsNoTracking()
                .Include(x => x.ParentCategory)
                .Where(x => x.Id == id)
                .Select(x => new IsoDocumentCategoryDto
                {
                    Id = x.Id,
                    ParentCategoryId = x.ParentCategoryId,
                    ParentCategoryCode = x.ParentCategory == null ? null : x.ParentCategory.CategoryCode,
                    ParentCategoryName = x.ParentCategory == null ? null : x.ParentCategory.CategoryName,
                    CategoryCode = x.CategoryCode,
                    CategoryName = x.CategoryName,
                    CategoryNameEn = x.CategoryNameEn,
                    CategoryLevel = x.CategoryLevel,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive,
                    ChildCategoryCount = _db.IsoDocumentCategories.Count(c => c.ParentCategoryId == x.Id),
                    DocumentCount = _db.IsoDocumentMasters.Count(d => d.CategoryId == x.Id),
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<IsoDocumentCategoryEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var model = await _db.IsoDocumentCategories
                .AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new IsoDocumentCategoryEditDto
                {
                    Id = x.Id,
                    ParentCategoryId = x.ParentCategoryId,
                    CategoryCode = x.CategoryCode,
                    CategoryName = x.CategoryName,
                    CategoryNameEn = x.CategoryNameEn,
                    CategoryLevel = x.CategoryLevel,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive
                })
                .FirstOrDefaultAsync(cancellationToken);

            return model ?? throw new KeyNotFoundException("找不到指定的 ISO 文件分類。");
        }

        public async Task<IReadOnlyList<IsoDocumentCategoryOptionDto>> GetParentOptionsAsync(int? excludeId = null, CancellationToken cancellationToken = default)
        {
            var excludedIds = excludeId.HasValue
                ? await GetSelfAndDescendantIdsAsync(excludeId.Value, cancellationToken)
                : new HashSet<int>();

            var query = _db.IsoDocumentCategories
                .AsNoTracking()
                .Where(x => x.IsActive);

            if (excludedIds.Count > 0)
            {
                query = query.Where(x => !excludedIds.Contains(x.Id));
            }

            return await query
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

        public async Task<int> CreateAsync(IsoDocumentCategoryEditDto model, string? userId = null, CancellationToken cancellationToken = default)
        {
            var code = NormalizeRequired(model.CategoryCode, "分類代碼", 30);
            await EnsureCategoryCodeUniqueAsync(code, null, cancellationToken);
            await EnsureParentExistsAsync(model.ParentCategoryId, cancellationToken);

            var entity = new IsoDocumentCategory
            {
                ParentCategoryId = model.ParentCategoryId,
                CategoryCode = code,
                CategoryName = NormalizeRequired(model.CategoryName, "分類名稱", 100),
                CategoryNameEn = NormalizeOptional(model.CategoryNameEn, 150),
                CategoryLevel = NormalizeCategoryLevel(model.CategoryLevel),
                Description = NormalizeOptional(model.Description, 500),
                SortOrder = NormalizeSortOrder(model.SortOrder),
                IsActive = model.IsActive,
                CreatedById = userId,
                CreatedAt = DateTime.UtcNow
            };

            _db.IsoDocumentCategories.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            return entity.Id;
        }

        public async Task UpdateAsync(IsoDocumentCategoryEditDto model, string? userId = null, CancellationToken cancellationToken = default)
        {
            if (!model.Id.HasValue)
            {
                throw new InvalidOperationException("缺少 ISO 文件分類識別碼。");
            }

            var entity = await _db.IsoDocumentCategories.FirstOrDefaultAsync(x => x.Id == model.Id.Value, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的 ISO 文件分類。");

            var code = NormalizeRequired(model.CategoryCode, "分類代碼", 30);
            await EnsureCategoryCodeUniqueAsync(code, entity.Id, cancellationToken);
            await EnsureParentIsValidAsync(entity.Id, model.ParentCategoryId, cancellationToken);

            entity.ParentCategoryId = model.ParentCategoryId;
            entity.CategoryCode = code;
            entity.CategoryName = NormalizeRequired(model.CategoryName, "分類名稱", 100);
            entity.CategoryNameEn = NormalizeOptional(model.CategoryNameEn, 150);
            entity.CategoryLevel = NormalizeCategoryLevel(model.CategoryLevel);
            entity.Description = NormalizeOptional(model.Description, 500);
            entity.SortOrder = NormalizeSortOrder(model.SortOrder);
            entity.IsActive = model.IsActive;
            entity.UpdatedById = userId;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteAsync(int id, string? userId = null, CancellationToken cancellationToken = default)
        {
            var entity = await _db.IsoDocumentCategories.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的 ISO 文件分類。");

            var hasChildCategories = await _db.IsoDocumentCategories.AnyAsync(x => x.ParentCategoryId == id && x.IsActive, cancellationToken);
            if (hasChildCategories)
            {
                throw new InvalidOperationException("此分類仍有啟用中的子分類，請先調整子分類後再停用。");
            }

            var hasDocuments = await _db.IsoDocumentMasters.AnyAsync(x => x.CategoryId == id && x.IsActive, cancellationToken);
            if (hasDocuments)
            {
                throw new InvalidOperationException("此分類仍有啟用中的 ISO 文件，請先調整文件分類後再停用。");
            }

            entity.IsActive = false;
            entity.DeletedById = userId;
            entity.DeletedAt = DateTime.UtcNow;
            entity.UpdatedById = userId;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        private async Task EnsureCategoryCodeUniqueAsync(string code, int? excludeId, CancellationToken cancellationToken)
        {
            var exists = await _db.IsoDocumentCategories.AnyAsync(x => x.CategoryCode == code && (!excludeId.HasValue || x.Id != excludeId.Value), cancellationToken);
            if (exists)
            {
                throw new InvalidOperationException($"分類代碼 {code} 已存在。");
            }
        }

        private async Task EnsureParentExistsAsync(int? parentCategoryId, CancellationToken cancellationToken)
        {
            if (!parentCategoryId.HasValue)
            {
                return;
            }

            var exists = await _db.IsoDocumentCategories.AnyAsync(x => x.Id == parentCategoryId.Value, cancellationToken);
            if (!exists)
            {
                throw new InvalidOperationException("指定的上層分類不存在。");
            }
        }

        private async Task EnsureParentIsValidAsync(int id, int? parentCategoryId, CancellationToken cancellationToken)
        {
            if (!parentCategoryId.HasValue)
            {
                return;
            }

            if (parentCategoryId.Value == id)
            {
                throw new InvalidOperationException("上層分類不可選擇自己。");
            }

            await EnsureParentExistsAsync(parentCategoryId, cancellationToken);

            var excludedIds = await GetSelfAndDescendantIdsAsync(id, cancellationToken);
            if (excludedIds.Contains(parentCategoryId.Value))
            {
                throw new InvalidOperationException("上層分類不可選擇自己的子分類。");
            }
        }

        private async Task<HashSet<int>> GetSelfAndDescendantIdsAsync(int id, CancellationToken cancellationToken)
        {
            var allCategories = await _db.IsoDocumentCategories
                .AsNoTracking()
                .Select(x => new { x.Id, x.ParentCategoryId })
                .ToListAsync(cancellationToken);

            var result = new HashSet<int> { id };
            var changed = true;

            while (changed)
            {
                changed = false;
                foreach (var category in allCategories)
                {
                    if (category.ParentCategoryId.HasValue && result.Contains(category.ParentCategoryId.Value) && result.Add(category.Id))
                    {
                        changed = true;
                    }
                }
            }

            return result;
        }

        private static string NormalizeRequired(string? value, string fieldName, int maxLength)
        {
            var normalized = value?.Trim();
            if (string.IsNullOrWhiteSpace(normalized))
            {
                throw new InvalidOperationException($"{fieldName}為必填欄位。");
            }

            if (normalized.Length > maxLength)
            {
                throw new InvalidOperationException($"{fieldName}不可超過 {maxLength} 字。");
            }

            return normalized;
        }

        private static string? NormalizeOptional(string? value, int maxLength)
        {
            var normalized = value?.Trim();
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return null;
            }

            if (normalized.Length > maxLength)
            {
                throw new InvalidOperationException($"欄位內容不可超過 {maxLength} 字。");
            }

            return normalized;
        }

        private static int NormalizeCategoryLevel(int value)
        {
            if (value < 1 || value > 9)
            {
                throw new InvalidOperationException("分類階層必須介於 1 到 9。");
            }

            return value;
        }

        private static int NormalizeSortOrder(int value)
        {
            if (value < 0 || value > 999999)
            {
                throw new InvalidOperationException("排序必須介於 0 到 999999。");
            }

            return value;
        }
    }
}
