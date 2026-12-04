using GTec.Application.Common.Models;
using GTec.Application.Masters;
using GTec.Application.Masters.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Masters
{
    public class CompanyService : ICompanyService
    {
        private readonly ApplicationDbContext _db;

        public CompanyService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<PagedResult<CompanyListItemDto>> GetPagedListAsync(CompanyListFilterDto filter, CancellationToken cancellationToken = default)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : filter.PageSize;

            var query = _db.Companies.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.CompanyCode.Contains(keyword) ||
                    x.CompanyName.Contains(keyword) ||
                    (x.CompanyNameEn != null && x.CompanyNameEn.Contains(keyword)) ||
                    (x.TaxId != null && x.TaxId.Contains(keyword)) ||
                    (x.Phone != null && x.Phone.Contains(keyword)) ||
                    (x.Email != null && x.Email.Contains(keyword)));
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
                "CompanyCode" => isDescending ? query.OrderByDescending(x => x.CompanyCode) : query.OrderBy(x => x.CompanyCode),
                "CompanyName" => isDescending ? query.OrderByDescending(x => x.CompanyName) : query.OrderBy(x => x.CompanyName),
                "TaxId" => isDescending ? query.OrderByDescending(x => x.TaxId) : query.OrderBy(x => x.TaxId),
                "IsActive" => isDescending ? query.OrderByDescending(x => x.IsActive) : query.OrderBy(x => x.IsActive),
                "CreatedAt" => isDescending ? query.OrderByDescending(x => x.CreatedAt) : query.OrderBy(x => x.CreatedAt),
                _ => isDescending
                    ? query.OrderByDescending(x => x.SortOrder).ThenByDescending(x => x.Id)
                    : query.OrderBy(x => x.SortOrder).ThenBy(x => x.CompanyCode)
            };

            var items = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new CompanyListItemDto
                {
                    Id = x.Id,
                    CompanyCode = x.CompanyCode,
                    CompanyName = x.CompanyName,
                    CompanyNameEn = x.CompanyNameEn,
                    TaxId = x.TaxId,
                    Phone = x.Phone,
                    Email = x.Email,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .ToListAsync(cancellationToken);

            return new PagedResult<CompanyListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<CompanyDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            return await _db.Companies.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new CompanyDto
                {
                    Id = x.Id,
                    CompanyCode = x.CompanyCode,
                    CompanyName = x.CompanyName,
                    CompanyNameEn = x.CompanyNameEn,
                    TaxId = x.TaxId,
                    Phone = x.Phone,
                    Fax = x.Fax,
                    Email = x.Email,
                    Website = x.Website,
                    Address = x.Address,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive,
                    CreatedBy = x.CreatedBy,
                    CreatedAt = x.CreatedAt,
                    UpdatedBy = x.UpdatedBy,
                    UpdatedAt = x.UpdatedAt
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<CompanyEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var model = await _db.Companies.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new CompanyEditDto
                {
                    Id = x.Id,
                    CompanyCode = x.CompanyCode,
                    CompanyName = x.CompanyName,
                    CompanyNameEn = x.CompanyNameEn,
                    TaxId = x.TaxId,
                    Phone = x.Phone,
                    Fax = x.Fax,
                    Email = x.Email,
                    Website = x.Website,
                    Address = x.Address,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive
                })
                .FirstOrDefaultAsync(cancellationToken);

            return model ?? throw new KeyNotFoundException("找不到指定的公司資料。");
        }

        public async Task<int> CreateAsync(CompanyEditDto model, long? userId = null, CancellationToken cancellationToken = default)
        {
            var companyCode = NormalizeRequired(model.CompanyCode);
            var taxId = NormalizeOptional(model.TaxId);

            await EnsureCompanyCodeUniqueAsync(companyCode, null, cancellationToken);
            await EnsureTaxIdUniqueAsync(taxId, null, cancellationToken);

            var entity = new Company
            {
                CompanyCode = companyCode,
                CompanyName = NormalizeRequired(model.CompanyName),
                CompanyNameEn = NormalizeOptional(model.CompanyNameEn),
                TaxId = taxId,
                Phone = NormalizeOptional(model.Phone),
                Fax = NormalizeOptional(model.Fax),
                Email = NormalizeOptional(model.Email),
                Website = NormalizeOptional(model.Website),
                Address = NormalizeOptional(model.Address),
                SortOrder = model.SortOrder,
                IsActive = model.IsActive,
                CreatedBy = userId,
                CreatedAt = DateTime.UtcNow
            };

            _db.Companies.Add(entity);
            await SaveChangesWithUniqueIndexHandlingAsync(cancellationToken);
            return entity.Id;
        }

        public async Task UpdateAsync(CompanyEditDto model, long? userId = null, CancellationToken cancellationToken = default)
        {
            if (!model.Id.HasValue)
            {
                throw new InvalidOperationException("缺少公司主檔識別碼。");
            }

            var entity = await _db.Companies.FirstOrDefaultAsync(x => x.Id == model.Id.Value, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的公司資料。");

            var companyCode = NormalizeRequired(model.CompanyCode);
            var taxId = NormalizeOptional(model.TaxId);

            await EnsureCompanyCodeUniqueAsync(companyCode, entity.Id, cancellationToken);
            await EnsureTaxIdUniqueAsync(taxId, entity.Id, cancellationToken);

            entity.CompanyCode = companyCode;
            entity.CompanyName = NormalizeRequired(model.CompanyName);
            entity.CompanyNameEn = NormalizeOptional(model.CompanyNameEn);
            entity.TaxId = taxId;
            entity.Phone = NormalizeOptional(model.Phone);
            entity.Fax = NormalizeOptional(model.Fax);
            entity.Email = NormalizeOptional(model.Email);
            entity.Website = NormalizeOptional(model.Website);
            entity.Address = NormalizeOptional(model.Address);
            entity.SortOrder = model.SortOrder;
            entity.IsActive = model.IsActive;
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTime.UtcNow;

            await SaveChangesWithUniqueIndexHandlingAsync(cancellationToken);
        }

        public async Task DeleteAsync(int id, long? userId = null, CancellationToken cancellationToken = default)
        {
            var entity = await _db.Companies.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的公司資料。");

            entity.IsActive = false;
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        private async Task EnsureCompanyCodeUniqueAsync(string companyCode, int? excludeId, CancellationToken cancellationToken)
        {
            var exists = await _db.Companies.AnyAsync(x =>
                x.CompanyCode == companyCode &&
                (!excludeId.HasValue || x.Id != excludeId.Value), cancellationToken);

            if (exists)
            {
                throw new InvalidOperationException("公司代碼已存在，請使用其他公司代碼。");
            }
        }

        private async Task EnsureTaxIdUniqueAsync(string? taxId, int? excludeId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(taxId))
            {
                return;
            }

            var exists = await _db.Companies.AnyAsync(x =>
                x.TaxId == taxId &&
                (!excludeId.HasValue || x.Id != excludeId.Value), cancellationToken);

            if (exists)
            {
                throw new InvalidOperationException("公司統一編號已存在，請確認後再儲存。");
            }
        }

        private async Task SaveChangesWithUniqueIndexHandlingAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (IsUniqueIndexViolation(ex, "UX_Company_TaxId"))
            {
                throw new InvalidOperationException("公司統一編號已存在，請確認後再儲存。", ex);
            }
            catch (DbUpdateException ex) when (IsUniqueIndexViolation(ex, "UX_Company_CompanyCode"))
            {
                throw new InvalidOperationException("公司代碼已存在，請使用其他公司代碼。", ex);
            }
        }

        private static bool IsUniqueIndexViolation(DbUpdateException exception, string indexName)
        {
            var message = exception.GetBaseException().Message;
            return message.Contains(indexName, StringComparison.OrdinalIgnoreCase);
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
