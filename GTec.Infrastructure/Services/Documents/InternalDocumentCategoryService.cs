using GTec.Application.Common.Models;
using GTec.Application.Documents;
using GTec.Application.Documents.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Documents
{
    public class InternalDocumentCategoryService : IInternalDocumentCategoryService
    {
        private readonly ApplicationDbContext _db;
        private static readonly HashSet<string> AllowedTypes = new(InternalDocumentConstants.DocumentTypes, StringComparer.OrdinalIgnoreCase);

        public InternalDocumentCategoryService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<PagedResult<InternalDocumentCategoryListItemDto>> GetPagedListAsync(
            InternalDocumentCategoryListFilterDto filter,
            CancellationToken cancellationToken = default)
        {
            Normalize(filter);

            var q = _db.InternalDocumentCategories
                .AsNoTracking()
                .Include(x => x.ParentCategory)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                q = q.Where(x => x.CategoryCode.Contains(keyword)
                    || x.CategoryName.Contains(keyword)
                    || (x.Description != null && x.Description.Contains(keyword)));
            }

            if (!string.IsNullOrWhiteSpace(filter.DocumentType))
            {
                var documentType = filter.DocumentType.Trim();
                q = q.Where(x => x.DocumentType == documentType);
            }

            if (filter.IsActive.HasValue)
            {
                q = q.Where(x => x.IsActive == filter.IsActive.Value);
            }
            else
            {
                q = q.Where(x => x.IsActive);
            }

            q = q.Where(x => x.DeletedAt == null);

            var total = await q.CountAsync(cancellationToken);
            var descending = (filter.SortDirection ?? "asc").Equals("desc", StringComparison.OrdinalIgnoreCase);

            q = (filter.SortField ?? "SortOrder") switch
            {
                "CategoryCode" => descending ? q.OrderByDescending(x => x.CategoryCode) : q.OrderBy(x => x.CategoryCode),
                "CategoryName" => descending ? q.OrderByDescending(x => x.CategoryName) : q.OrderBy(x => x.CategoryName),
                "DocumentType" => descending ? q.OrderByDescending(x => x.DocumentType) : q.OrderBy(x => x.DocumentType),
                _ => descending
                    ? q.OrderByDescending(x => x.SortOrder).ThenByDescending(x => x.CategoryCode)
                    : q.OrderBy(x => x.SortOrder).ThenBy(x => x.CategoryCode)
            };

            var items = await q
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new InternalDocumentCategoryListItemDto
                {
                    Id = x.Id,
                    DocumentType = x.DocumentType,
                    CategoryCode = x.CategoryCode,
                    CategoryName = x.CategoryName,
                    ParentCategoryName = x.ParentCategory == null ? null : x.ParentCategory.CategoryName,
                    CategoryLevel = x.CategoryLevel,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive,
                    DocumentCount = _db.InternalDocumentMasters.Count(d => d.CategoryId == x.Id && d.DeletedAt == null)
                })
                .ToListAsync(cancellationToken);

            return new PagedResult<InternalDocumentCategoryListItemDto>
            {
                Items = items,
                TotalCount = total,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<IReadOnlyList<InternalDocumentCategoryOptionDto>> GetOptionsAsync(
            string? documentType = null,
            CancellationToken cancellationToken = default)
        {
            var q = _db.InternalDocumentCategories
                .AsNoTracking()
                .Where(x => x.IsActive && x.DeletedAt == null);

            if (!string.IsNullOrWhiteSpace(documentType))
            {
                var normalizedType = documentType.Trim();
                q = q.Where(x => x.DocumentType == normalizedType);
            }

            return await q
                .OrderBy(x => x.DocumentType)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.CategoryCode)
                .Select(x => new InternalDocumentCategoryOptionDto
                {
                    Id = x.Id,
                    ParentCategoryId = x.ParentCategoryId,
                    CategoryLevel = x.CategoryLevel,
                    DocumentType = x.DocumentType,
                    CategoryCode = x.CategoryCode,
                    CategoryName = x.CategoryName
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<InternalDocumentCategoryOptionDto>> GetOptionsByRootAsync(
            int rootCategoryId,
            CancellationToken cancellationToken = default)
        {
            var nodes = await _db.InternalDocumentCategories
                .AsNoTracking()
                .Where(x => x.IsActive && x.DeletedAt == null)
                .Select(x => new CategoryNode
                {
                    Id = x.Id,
                    ParentCategoryId = x.ParentCategoryId,
                    DocumentType = x.DocumentType,
                    CategoryCode = x.CategoryCode,
                    CategoryName = x.CategoryName,
                    CategoryLevel = x.CategoryLevel,
                    SortOrder = x.SortOrder
                })
                .ToListAsync(cancellationToken);

            var root = nodes.FirstOrDefault(x => x.Id == rootCategoryId && !x.ParentCategoryId.HasValue);
            if (root == null)
            {
                return Array.Empty<InternalDocumentCategoryOptionDto>();
            }

            var descendantIds = CollectDescendantIds(nodes, rootCategoryId);

            return nodes
                .Where(x => descendantIds.Contains(x.Id))
                .OrderBy(x => x.CategoryLevel)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.CategoryCode)
                .Select(x => new InternalDocumentCategoryOptionDto
                {
                    Id = x.Id,
                    ParentCategoryId = x.ParentCategoryId,
                    CategoryLevel = x.CategoryLevel,
                    DocumentType = x.DocumentType,
                    CategoryCode = x.CategoryCode,
                    CategoryName = x.CategoryName
                })
                .ToList();
        }

        public async Task<IReadOnlyList<InternalDocumentRootNavigationDto>> GetRootNavigationItemsAsync(
            CancellationToken cancellationToken = default)
        {
            return await _db.InternalDocumentCategories
                .AsNoTracking()
                .Where(x => x.ParentCategoryId == null && x.IsActive && x.DeletedAt == null)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.CategoryName)
                .ThenBy(x => x.Id)
                .Select(x => new InternalDocumentRootNavigationDto
                {
                    Id = x.Id,
                    DocumentType = x.DocumentType,
                    CategoryCode = x.CategoryCode,
                    CategoryName = x.CategoryName,
                    SortOrder = x.SortOrder
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<InternalDocumentRootNavigationDto?> GetRootNavigationItemAsync(
            int rootCategoryId,
            CancellationToken cancellationToken = default)
        {
            return await _db.InternalDocumentCategories
                .AsNoTracking()
                .Where(x => x.Id == rootCategoryId && x.ParentCategoryId == null && x.IsActive && x.DeletedAt == null)
                .Select(x => new InternalDocumentRootNavigationDto
                {
                    Id = x.Id,
                    DocumentType = x.DocumentType,
                    CategoryCode = x.CategoryCode,
                    CategoryName = x.CategoryName,
                    SortOrder = x.SortOrder
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<InternalDocumentRootNavigationDto?> GetRootNavigationByCategoryIdAsync(
            int categoryId,
            CancellationToken cancellationToken = default)
        {
            var nodes = await _db.InternalDocumentCategories
                .AsNoTracking()
                .Where(x => x.DeletedAt == null)
                .Select(x => new CategoryNode
                {
                    Id = x.Id,
                    ParentCategoryId = x.ParentCategoryId,
                    DocumentType = x.DocumentType,
                    CategoryCode = x.CategoryCode,
                    CategoryName = x.CategoryName,
                    CategoryLevel = x.CategoryLevel,
                    SortOrder = x.SortOrder
                })
                .ToListAsync(cancellationToken);

            var byId = nodes.ToDictionary(x => x.Id);
            if (!byId.TryGetValue(categoryId, out var current))
            {
                return null;
            }

            var visited = new HashSet<int>();
            while (current.ParentCategoryId.HasValue)
            {
                if (!visited.Add(current.Id)
                    || !byId.TryGetValue(current.ParentCategoryId.Value, out var parent))
                {
                    return null;
                }

                current = parent;
            }

            return new InternalDocumentRootNavigationDto
            {
                Id = current.Id,
                DocumentType = current.DocumentType,
                CategoryCode = current.CategoryCode,
                CategoryName = current.CategoryName,
                SortOrder = current.SortOrder
            };
        }

        public async Task<InternalDocumentCategoryDto?> GetByIdAsync(
            int id,
            CancellationToken cancellationToken = default)
            => await _db.InternalDocumentCategories
                .AsNoTracking()
                .Include(x => x.ParentCategory)
                .Where(x => x.Id == id && x.DeletedAt == null)
                .Select(x => new InternalDocumentCategoryDto
                {
                    Id = x.Id,
                    DocumentType = x.DocumentType,
                    ParentCategoryId = x.ParentCategoryId,
                    ParentCategoryName = x.ParentCategory == null ? null : x.ParentCategory.CategoryName,
                    CategoryCode = x.CategoryCode,
                    CategoryName = x.CategoryName,
                    CategoryLevel = x.CategoryLevel,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .FirstOrDefaultAsync(cancellationToken);

        public async Task<InternalDocumentCategoryEditDto> GetForEditAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            var entity = await _db.InternalDocumentCategories
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException();

            return new InternalDocumentCategoryEditDto
            {
                Id = entity.Id,
                DocumentType = entity.DocumentType,
                ParentCategoryId = entity.ParentCategoryId,
                CategoryCode = entity.CategoryCode,
                CategoryName = entity.CategoryName,
                CategoryLevel = entity.CategoryLevel,
                Description = entity.Description,
                SortOrder = entity.SortOrder,
                IsActive = entity.IsActive
            };
        }

        public async Task<int> CreateAsync(
            InternalDocumentCategoryEditDto model,
            string? userId = null,
            CancellationToken cancellationToken = default)
        {
            Validate(model);
            await EnsureUniqueAsync(model, null, cancellationToken);

            var entity = new InternalDocumentCategory
            {
                DocumentType = model.DocumentType.Trim(),
                ParentCategoryId = model.ParentCategoryId,
                CategoryCode = model.CategoryCode.Trim(),
                CategoryName = model.CategoryName.Trim(),
                CategoryLevel = Math.Max(1, model.CategoryLevel),
                Description = model.Description?.Trim(),
                SortOrder = model.SortOrder,
                IsActive = model.IsActive,
                CreatedById = userId,
                CreatedAt = DateTime.UtcNow
            };

            _db.InternalDocumentCategories.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            return entity.Id;
        }

        public async Task UpdateAsync(
            InternalDocumentCategoryEditDto model,
            string? userId = null,
            CancellationToken cancellationToken = default)
        {
            if (!model.Id.HasValue)
            {
                throw new InvalidOperationException("缺少分類識別碼。");
            }

            Validate(model);
            await EnsureUniqueAsync(model, model.Id.Value, cancellationToken);

            var entity = await _db.InternalDocumentCategories
                .FirstOrDefaultAsync(x => x.Id == model.Id.Value && x.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException();

            if (model.ParentCategoryId == entity.Id)
            {
                throw new InvalidOperationException("上層分類不可選擇自己。");
            }

            entity.DocumentType = model.DocumentType.Trim();
            entity.ParentCategoryId = model.ParentCategoryId;
            entity.CategoryCode = model.CategoryCode.Trim();
            entity.CategoryName = model.CategoryName.Trim();
            entity.CategoryLevel = Math.Max(1, model.CategoryLevel);
            entity.Description = model.Description?.Trim();
            entity.SortOrder = model.SortOrder;
            entity.IsActive = model.IsActive;
            entity.UpdatedById = userId;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteAsync(
            int id,
            string? userId = null,
            CancellationToken cancellationToken = default)
        {
            var entity = await _db.InternalDocumentCategories
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException();

            var hasChild = await _db.InternalDocumentCategories
                .AnyAsync(x => x.ParentCategoryId == id && x.DeletedAt == null && x.IsActive, cancellationToken);
            if (hasChild)
            {
                throw new InvalidOperationException("此分類仍有啟用中的子分類，無法停用。");
            }

            var hasDocument = await _db.InternalDocumentMasters
                .AnyAsync(x => x.CategoryId == id && x.DeletedAt == null && x.IsActive, cancellationToken);
            if (hasDocument)
            {
                throw new InvalidOperationException("此分類仍有啟用中的文件，無法停用。");
            }

            entity.IsActive = false;
            entity.DeletedById = userId;
            entity.DeletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        private static HashSet<int> CollectDescendantIds(IReadOnlyList<CategoryNode> nodes, int rootCategoryId)
        {
            var result = new HashSet<int> { rootCategoryId };
            var pending = new Queue<int>();
            pending.Enqueue(rootCategoryId);

            while (pending.Count > 0)
            {
                var parentId = pending.Dequeue();
                foreach (var child in nodes.Where(x => x.ParentCategoryId == parentId))
                {
                    if (result.Add(child.Id))
                    {
                        pending.Enqueue(child.Id);
                    }
                }
            }

            return result;
        }

        private static void Normalize(InternalDocumentCategoryListFilterDto filter)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : filter.PageSize;
        }

        private static void Validate(InternalDocumentCategoryEditDto model)
        {
            if (!AllowedTypes.Contains(model.DocumentType))
            {
                throw new InvalidOperationException("文件類型不正確。");
            }

            if (string.IsNullOrWhiteSpace(model.CategoryCode) || string.IsNullOrWhiteSpace(model.CategoryName))
            {
                throw new InvalidOperationException("分類代碼與名稱不可空白。");
            }
        }

        private async Task EnsureUniqueAsync(
            InternalDocumentCategoryEditDto model,
            int? id,
            CancellationToken cancellationToken)
        {
            var categoryCode = model.CategoryCode.Trim();
            var exists = await _db.InternalDocumentCategories.AnyAsync(
                x => x.DocumentType == model.DocumentType
                    && x.CategoryCode == categoryCode
                    && x.DeletedAt == null
                    && (!id.HasValue || x.Id != id.Value),
                cancellationToken);

            if (exists)
            {
                throw new InvalidOperationException("同一文件類型下的分類代碼不可重複。");
            }
        }

        private sealed class CategoryNode
        {
            public int Id { get; set; }
            public int? ParentCategoryId { get; set; }
            public string DocumentType { get; set; } = string.Empty;
            public string CategoryCode { get; set; } = string.Empty;
            public string CategoryName { get; set; } = string.Empty;
            public int CategoryLevel { get; set; }
            public int SortOrder { get; set; }
        }
    }
}
