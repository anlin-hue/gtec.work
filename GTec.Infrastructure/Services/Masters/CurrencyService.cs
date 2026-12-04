using GTec.Application.Common.Models;
using GTec.Application.Masters;
using GTec.Application.Masters.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace GTec.Infrastructure.Services.Masters
{
    public class CurrencyService : ICurrencyService
    {
        private readonly ApplicationDbContext _db;

        public CurrencyService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<PagedResult<CurrencyListItemDto>> GetPagedListAsync(CurrencyListFilterDto filter, CancellationToken cancellationToken = default)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : filter.PageSize;

            var query = _db.Currencies.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.CurrencyCode.Contains(keyword) ||
                    x.CurrencyName.Contains(keyword) ||
                    (x.CurrencyNameEn != null && x.CurrencyNameEn.Contains(keyword)) ||
                    (x.Symbol != null && x.Symbol.Contains(keyword)));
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
                "CurrencyCode" => isDescending ? query.OrderByDescending(x => x.CurrencyCode) : query.OrderBy(x => x.CurrencyCode),
                "CurrencyName" => isDescending ? query.OrderByDescending(x => x.CurrencyName) : query.OrderBy(x => x.CurrencyName),
                "CurrencyNameEn" => isDescending ? query.OrderByDescending(x => x.CurrencyNameEn) : query.OrderBy(x => x.CurrencyNameEn),
                "DecimalPlaces" => isDescending ? query.OrderByDescending(x => x.DecimalPlaces) : query.OrderBy(x => x.DecimalPlaces),
                "IsBaseCurrency" => isDescending ? query.OrderByDescending(x => x.IsBaseCurrency) : query.OrderBy(x => x.IsBaseCurrency),
                "IsActive" => isDescending ? query.OrderByDescending(x => x.IsActive) : query.OrderBy(x => x.IsActive),
                _ => isDescending
                    ? query.OrderByDescending(x => x.SortOrder).ThenByDescending(x => x.CurrencyCode)
                    : query.OrderBy(x => x.SortOrder).ThenBy(x => x.CurrencyCode)
            };

            var items = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new CurrencyListItemDto
                {
                    Id = x.Id,
                    CurrencyCode = x.CurrencyCode,
                    CurrencyName = x.CurrencyName,
                    CurrencyNameEn = x.CurrencyNameEn,
                    Symbol = x.Symbol,
                    DecimalPlaces = x.DecimalPlaces,
                    IsBaseCurrency = x.IsBaseCurrency,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive
                })
                .ToListAsync(cancellationToken);

            return new PagedResult<CurrencyListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<CurrencyDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            return await _db.Currencies.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new CurrencyDto
                {
                    Id = x.Id,
                    CurrencyCode = x.CurrencyCode,
                    CurrencyName = x.CurrencyName,
                    CurrencyNameEn = x.CurrencyNameEn,
                    Symbol = x.Symbol,
                    DecimalPlaces = x.DecimalPlaces,
                    IsBaseCurrency = x.IsBaseCurrency,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<CurrencyEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var model = await _db.Currencies.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new CurrencyEditDto
                {
                    Id = x.Id,
                    CurrencyCode = x.CurrencyCode,
                    CurrencyName = x.CurrencyName,
                    CurrencyNameEn = x.CurrencyNameEn,
                    Symbol = x.Symbol,
                    DecimalPlaces = x.DecimalPlaces,
                    IsBaseCurrency = x.IsBaseCurrency,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive
                })
                .FirstOrDefaultAsync(cancellationToken);

            return model ?? throw new KeyNotFoundException("找不到指定的幣別資料。");
        }

        public async Task<int> CreateAsync(CurrencyEditDto model, long? userId = null, CancellationToken cancellationToken = default)
        {
            var code = NormalizeCode(model.CurrencyCode);
            await EnsureCurrencyCodeUniqueAsync(code, null, cancellationToken);
            await EnsureBaseCurrencyAsync(model.IsBaseCurrency, null, cancellationToken);

            var entity = new Currency
            {
                CurrencyCode = code,
                CurrencyName = NormalizeRequired(model.CurrencyName, "幣別中文名稱", 50),
                CurrencyNameEn = NormalizeRequired(model.CurrencyNameEn, "幣別英文名稱", 100),
                Symbol = NormalizeRequired(model.Symbol, "幣別符號", 10),
                DecimalPlaces = NormalizeDecimalPlaces(model.DecimalPlaces),
                IsBaseCurrency = model.IsBaseCurrency,
                SortOrder = NormalizeSortOrder(model.SortOrder),
                IsActive = model.IsActive,
                CreatedAt = DateTime.UtcNow
            };

            _db.Currencies.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            return entity.Id;
        }

        public async Task UpdateAsync(CurrencyEditDto model, long? userId = null, CancellationToken cancellationToken = default)
        {
            if (!model.Id.HasValue)
            {
                throw new InvalidOperationException("缺少幣別識別碼。");
            }

            var entity = await _db.Currencies.FirstOrDefaultAsync(x => x.Id == model.Id.Value, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的幣別資料。");

            var code = NormalizeCode(model.CurrencyCode);
            await EnsureCurrencyCodeUniqueAsync(code, entity.Id, cancellationToken);
            await EnsureBaseCurrencyAsync(model.IsBaseCurrency, entity.Id, cancellationToken);

            entity.CurrencyCode = code;
            entity.CurrencyName = NormalizeRequired(model.CurrencyName, "幣別中文名稱", 50);
            entity.CurrencyNameEn = NormalizeRequired(model.CurrencyNameEn, "幣別英文名稱", 100);
            entity.Symbol = NormalizeRequired(model.Symbol, "幣別符號", 10);
            entity.DecimalPlaces = NormalizeDecimalPlaces(model.DecimalPlaces);
            entity.IsBaseCurrency = model.IsBaseCurrency;
            entity.SortOrder = NormalizeSortOrder(model.SortOrder);
            entity.IsActive = model.IsActive;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteAsync(int id, long? userId = null, CancellationToken cancellationToken = default)
        {
            var entity = await _db.Currencies.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的幣別資料。");

            entity.IsActive = false;
            entity.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        private async Task EnsureCurrencyCodeUniqueAsync(string code, int? excludeId, CancellationToken cancellationToken)
        {
            var exists = await _db.Currencies.AnyAsync(x => x.CurrencyCode == code && (!excludeId.HasValue || x.Id != excludeId.Value), cancellationToken);
            if (exists)
            {
                throw new InvalidOperationException($"幣別代碼 {code} 已存在。");
            }
        }

        private async Task EnsureBaseCurrencyAsync(bool isBaseCurrency, int? currentId, CancellationToken cancellationToken)
        {
            if (!isBaseCurrency)
            {
                return;
            }

            var exists = await _db.Currencies.AnyAsync(x => x.IsBaseCurrency && (!currentId.HasValue || x.Id != currentId.Value), cancellationToken);
            if (exists)
            {
                throw new InvalidOperationException("系統只能設定一個本位幣。");
            }
        }

        private static string NormalizeCode(string? value)
        {
            var normalized = NormalizeRequired(value, "幣別代碼", 3).ToUpperInvariant();
            if (!Regex.IsMatch(normalized, @"^[A-Z]{3}$"))
            {
                throw new InvalidOperationException("幣別代碼格式錯誤，請輸入 ISO 4217 三碼英文代碼，例如 TWD、USD。");
            }

            return normalized;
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

        private static int NormalizeDecimalPlaces(int value)
        {
            if (value < 0 || value > 6)
            {
                throw new InvalidOperationException("小數位數必須介於 0 到 6。");
            }

            return value;
        }

        private static int NormalizeSortOrder(int value)
        {
            if (value < 0 || value > 9999)
            {
                throw new InvalidOperationException("排序必須介於 0 到 9999。");
            }

            return value;
        }
    }
}
