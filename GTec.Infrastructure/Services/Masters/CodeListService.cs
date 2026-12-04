using GTec.Application.Common.Models;
using GTec.Application.Masters;
using GTec.Application.Masters.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Masters
{
    public class CodeListService : ICodeListService
    {
        private readonly ApplicationDbContext _db;

        public CodeListService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<PagedResult<CodeListListItemDto>> GetPagedListAsync(CodeListListFilterDto filter, CancellationToken cancellationToken = default)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : filter.PageSize;

            var query = _db.CommonCodes.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.CodeType.Contains(keyword) ||
                    (x.CodeGroup != null && x.CodeGroup.Contains(keyword)) ||
                    x.Code.Contains(keyword) ||
                    x.Name.Contains(keyword) ||
                    (x.Description != null && x.Description.Contains(keyword)));
            }

            if (!string.IsNullOrWhiteSpace(filter.CodeType))
            {
                var codeType = filter.CodeType.Trim();
                query = query.Where(x => x.CodeType == codeType);
            }

            if (!string.IsNullOrWhiteSpace(filter.CodeGroup))
            {
                var codeGroup = filter.CodeGroup.Trim();
                query = query.Where(x => x.CodeGroup == codeGroup);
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
                "CodeType" => isDescending ? query.OrderByDescending(x => x.CodeType).ThenByDescending(x => x.Code) : query.OrderBy(x => x.CodeType).ThenBy(x => x.Code),
                "CodeGroup" => isDescending ? query.OrderByDescending(x => x.CodeGroup).ThenByDescending(x => x.Code) : query.OrderBy(x => x.CodeGroup).ThenBy(x => x.Code),
                "Code" => isDescending ? query.OrderByDescending(x => x.Code) : query.OrderBy(x => x.Code),
                "Name" => isDescending ? query.OrderByDescending(x => x.Name) : query.OrderBy(x => x.Name),
                "IsActive" => isDescending ? query.OrderByDescending(x => x.IsActive) : query.OrderBy(x => x.IsActive),
                "CreatedDate" => isDescending ? query.OrderByDescending(x => x.CreatedDate) : query.OrderBy(x => x.CreatedDate),
                _ => isDescending
                    ? query.OrderByDescending(x => x.CodeType).ThenByDescending(x => x.SortOrder).ThenByDescending(x => x.Code)
                    : query.OrderBy(x => x.CodeType).ThenBy(x => x.SortOrder).ThenBy(x => x.Code)
            };

            var items = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new CodeListListItemDto
                {
                    Id = x.Id,
                    CodeType = x.CodeType,
                    CodeGroup = x.CodeGroup,
                    Code = x.Code,
                    Name = x.Name,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive,
                    CreatedDate = x.CreatedDate,
                    LastModifiedDate = x.LastModifiedDate
                })
                .ToListAsync(cancellationToken);

            return new PagedResult<CodeListListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<IReadOnlyList<string>> GetCodeTypesAsync(CancellationToken cancellationToken = default)
        {
            return await _db.CommonCodes.AsNoTracking()
                .Where(x => x.CodeType != "")
                .Select(x => x.CodeType)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<string>> GetCodeGroupsAsync(string? codeType = null, CancellationToken cancellationToken = default)
        {
            var query = _db.CommonCodes.AsNoTracking()
                .Where(x => x.CodeGroup != null && x.CodeGroup != "");

            if (!string.IsNullOrWhiteSpace(codeType))
            {
                var normalizedCodeType = codeType.Trim();
                query = query.Where(x => x.CodeType == normalizedCodeType);
            }

            return await query
                .Select(x => x.CodeGroup!)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync(cancellationToken);
        }

        public async Task<CodeListDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            return await _db.CommonCodes.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new CodeListDto
                {
                    Id = x.Id,
                    CodeType = x.CodeType,
                    CodeGroup = x.CodeGroup,
                    Code = x.Code,
                    Name = x.Name,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive,
                    CreatedBy = x.CreatedBy,
                    CreatedDate = x.CreatedDate,
                    LastModifiedBy = x.LastModifiedBy,
                    LastModifiedDate = x.LastModifiedDate
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<CodeListEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var model = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new CodeListEditDto
                {
                    Id = x.Id,
                    CodeType = x.CodeType,
                    CodeGroup = x.CodeGroup,
                    Code = x.Code,
                    Name = x.Name,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive
                })
                .FirstOrDefaultAsync(cancellationToken);

            return model ?? throw new KeyNotFoundException("找不到指定的代碼資料。");
        }

        public async Task<int> CreateAsync(CodeListEditDto model, long? userId = null, CancellationToken cancellationToken = default)
        {
            var codeType = NormalizeRequired(model.CodeType);
            var code = NormalizeRequired(model.Code);
            await EnsureCodeUniqueAsync(codeType, code, null, cancellationToken);

            var entity = new CommonCode
            {
                CodeType = codeType,
                CodeGroup = NormalizeOptional(model.CodeGroup),
                Code = code,
                Name = NormalizeRequired(model.Name),
                Description = NormalizeOptional(model.Description),
                SortOrder = model.SortOrder,
                IsActive = model.IsActive,
                CreatedBy = userId,
                CreatedDate = DateTime.UtcNow
            };

            _db.CommonCodes.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            return entity.Id;
        }

        public async Task UpdateAsync(CodeListEditDto model, long? userId = null, CancellationToken cancellationToken = default)
        {
            if (!model.Id.HasValue)
            {
                throw new InvalidOperationException("缺少代碼清單識別碼。");
            }

            var entity = await _db.CommonCodes.FirstOrDefaultAsync(x => x.Id == model.Id.Value, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的代碼資料。");

            var codeType = NormalizeRequired(model.CodeType);
            var code = NormalizeRequired(model.Code);
            await EnsureCodeUniqueAsync(codeType, code, entity.Id, cancellationToken);

            entity.CodeType = codeType;
            entity.CodeGroup = NormalizeOptional(model.CodeGroup);
            entity.Code = code;
            entity.Name = NormalizeRequired(model.Name);
            entity.Description = NormalizeOptional(model.Description);
            entity.SortOrder = model.SortOrder;
            entity.IsActive = model.IsActive;
            entity.LastModifiedBy = userId;
            entity.LastModifiedDate = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteAsync(int id, long? userId = null, CancellationToken cancellationToken = default)
        {
            var entity = await _db.CommonCodes.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的代碼資料。");

            entity.IsActive = false;
            entity.LastModifiedBy = userId;
            entity.LastModifiedDate = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        private async Task EnsureCodeUniqueAsync(string codeType, string code, int? excludeId, CancellationToken cancellationToken)
        {
            var exists = await _db.CommonCodes.AnyAsync(x =>
                x.CodeType == codeType &&
                x.Code == code &&
                (!excludeId.HasValue || x.Id != excludeId.Value), cancellationToken);

            if (exists)
            {
                throw new InvalidOperationException("同一代碼類型下的代碼已存在，請使用其他代碼。");
            }
        }

        private static string NormalizeRequired(string? value)
        {
            return (value ?? string.Empty).Trim();
        }

        private static string? NormalizeOptional(string? value)
        {
            var normalized = value?.Trim();
            return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
        }
    }
}
