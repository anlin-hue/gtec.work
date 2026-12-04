using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using GTec.Application.Common.Models;
using GTec.Application.Masters;
using GTec.Application.Masters.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Masters
{
    public sealed class UnitMasterService : IUnitMasterService
    {
        private readonly ApplicationDbContext _db;

        public UnitMasterService(ApplicationDbContext db) => _db = db;

        public async Task<PagedResult<UnitListItemDto>> GetPagedListAsync(UnitListFilterDto filter, CancellationToken cancellationToken = default)
        {
            filter.PageIndex = Math.Max(1, filter.PageIndex);
            filter.PageSize = new[] { 10, 20, 50, 100 }.Contains(filter.PageSize) ? filter.PageSize : 20;

            var query = _db.Units.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x => x.UnitCode.Contains(keyword)
                    || x.UnitName.Contains(keyword)
                    || (x.DisplaySymbol != null && x.DisplaySymbol.Contains(keyword))
                    || (x.Aliases != null && x.Aliases.Contains(keyword)));
            }
            if (!string.IsNullOrWhiteSpace(filter.Category))
            {
                var category = filter.Category.Trim().ToUpperInvariant();
                query = query.Where(x => x.Category == category);
            }
            if (filter.IsAutoCreated.HasValue) query = query.Where(x => x.IsAutoCreated == filter.IsAutoCreated.Value);
            if (filter.IsActive.HasValue) query = query.Where(x => x.IsActive == filter.IsActive.Value);
            else query = query.Where(x => x.IsActive);

            var total = await query.CountAsync(cancellationToken);
            var items = await query.OrderBy(x => x.SortOrder).ThenBy(x => x.UnitCode)
                .Skip((filter.PageIndex - 1) * filter.PageSize).Take(filter.PageSize)
                .Select(x => new UnitListItemDto
                {
                    Id = x.Id,
                    UnitCode = x.UnitCode,
                    UnitName = x.UnitName,
                    DisplaySymbol = x.DisplaySymbol ?? x.UnitName,
                    Category = x.Category,
                    IsAutoCreated = x.IsAutoCreated,
                    CreatedSource = x.CreatedSource,
                    IsActive = x.IsActive
                }).ToListAsync(cancellationToken);

            return new PagedResult<UnitListItemDto> { Items = items, TotalCount = total, PageIndex = filter.PageIndex, PageSize = filter.PageSize };
        }

        public Task<UnitDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            _db.Units.AsNoTracking().Where(x => x.Id == id).Select(ToDtoExpression()).FirstOrDefaultAsync(cancellationToken);

        public async Task<UnitEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var x = await _db.Units.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的單位資料。");
            return new UnitEditDto
            {
                Id = x.Id, UnitCode = x.UnitCode, UnitName = x.UnitName, DisplaySymbol = x.DisplaySymbol ?? x.UnitName,
                Category = x.Category, Aliases = x.Aliases, SortOrder = x.SortOrder, IsActive = x.IsActive
            };
        }

        public async Task<int> CreateAsync(UnitEditDto model, CancellationToken cancellationToken = default)
        {
            var code = NormalizeCode(model.UnitCode);
            await EnsureUniqueAsync(code, null, cancellationToken);
            var entity = new Unit
            {
                UnitCode = code,
                UnitName = Required(model.UnitName, "單位名稱", 50),
                DisplaySymbol = Required(model.DisplaySymbol, "工程顯示", 50),
                Category = NormalizeOptional(model.Category, 30)?.ToUpperInvariant(),
                Aliases = NormalizeAliases(model.Aliases),
                SortOrder = model.SortOrder,
                IsActive = model.IsActive,
                IsAutoCreated = false,
                CreatedSource = "MASTER_CRUD",
                CreatedAt = DateTime.UtcNow
            };
            _db.Units.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            return entity.Id;
        }

        public async Task UpdateAsync(UnitEditDto model, CancellationToken cancellationToken = default)
        {
            if (!model.Id.HasValue) throw new InvalidOperationException("缺少單位識別碼。");
            var entity = await _db.Units.FirstOrDefaultAsync(x => x.Id == model.Id.Value, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的單位資料。");
            var code = NormalizeCode(model.UnitCode);
            await EnsureUniqueAsync(code, entity.Id, cancellationToken);
            var previousCode = entity.UnitCode;
            entity.UnitCode = code;
            entity.UnitName = Required(model.UnitName, "單位名稱", 50);
            entity.DisplaySymbol = Required(model.DisplaySymbol, "工程顯示", 50);
            entity.Category = NormalizeOptional(model.Category, 30)?.ToUpperInvariant();
            entity.Aliases = NormalizeAliases(string.Join("|", new[] { model.Aliases, entity.OriginalValue, previousCode }));
            entity.SortOrder = model.SortOrder;
            entity.IsActive = model.IsActive;
            entity.IsAutoCreated = false; // Explicit master edit confirms the candidate; provenance is retained.
            entity.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
        {
            var entity = await _db.Units.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的單位資料。");
            entity.IsActive = false;
            entity.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<UnitDto?> ResolveAsync(string? rawUnit, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(rawUnit)) return null;
            var raw = rawUnit.Trim();
            var units = await _db.Units.AsNoTracking().Where(x => x.IsActive && !x.UnitCode.StartsWith("PENDING_") && !x.UnitCode.StartsWith("AUTO_")).ToListAsync(cancellationToken);
            // Stable code first; display text and aliases are used only to match source text.
            var codeMatches = units.Where(x => string.Equals(x.UnitCode, raw, StringComparison.OrdinalIgnoreCase)).ToList();
            if (codeMatches.Count > 1) throw new InvalidOperationException("單位代碼重複，請先整理主檔。");
            if (codeMatches.Count == 1) return ToDto(codeMatches[0]);
            var matches = units.Where(x => string.Equals(Canonical(x.UnitName), Canonical(raw), StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrWhiteSpace(x.DisplaySymbol) && string.Equals(Canonical(x.DisplaySymbol), Canonical(raw), StringComparison.OrdinalIgnoreCase))
                || AliasMatches(x.Aliases, raw)).ToList();
            if (matches.Count > 1) throw new InvalidOperationException($"來源單位「{raw}」對應多筆主檔，請人工確認。");
            return matches.Count == 0 ? null : ToDto(matches[0]);
        }

        public async Task<UnitDto?> ResolveOrCreateAsync(string? rawUnit, int? projectId, string source, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(rawUnit)) return null;
            var resolved = await ResolveAsync(rawUnit, cancellationToken);
            if (resolved != null) return resolved;
            var raw = Required(rawUnit, "來源單位", 100);
            var code = "PENDING_" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Canonical(raw)))).Substring(0, 12);
            var candidate = await _db.Units.SingleOrDefaultAsync(x => x.UnitCode == code, cancellationToken);
            if (candidate != null)
            {
                if (!string.Equals(Canonical(candidate.OriginalValue ?? ""), Canonical(raw), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("單位候選識別衝突，請人工確認。");
                if (projectId.HasValue && !candidate.FirstSeenProjectId.HasValue)
                {
                    candidate.FirstSeenProjectId = projectId;
                    candidate.UpdatedAt = DateTime.UtcNow;
                    await _db.SaveChangesAsync(cancellationToken);
                }
                return null; // Inactive candidates never become a formal Unit merely by being imported.
            }
            var entity = new Unit
            {
                UnitCode = code, UnitName = raw.Length > 50 ? raw[..50] : raw,
                DisplaySymbol = raw.Length > 50 ? raw[..50] : raw,
                Category = "OTHER", Aliases = raw, IsAutoCreated = true,
                OriginalValue = raw, CreatedSource = NormalizeOptional(source, 50)?.ToUpperInvariant() ?? "AGENT",
                FirstSeenAt = DateTime.UtcNow, FirstSeenProjectId = projectId,
                SortOrder = 9000, IsActive = false, CreatedAt = DateTime.UtcNow
            };
            _db.Units.Add(entity);
            try { await _db.SaveChangesAsync(cancellationToken); }
            catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException sql && sql.Number is 2601 or 2627)
            {
                _db.Entry(entity).State = EntityState.Detached;
                var concurrent = await _db.Units.AsNoTracking().SingleOrDefaultAsync(x => x.UnitCode == code, cancellationToken);
                if (concurrent == null || !string.Equals(Canonical(concurrent.OriginalValue ?? ""), Canonical(raw), StringComparison.OrdinalIgnoreCase)) throw;
                return await ResolveAsync(raw, cancellationToken);
            }
            return null;
        }

        public async Task<IReadOnlyDictionary<string, string>> GetDisplayMapAsync(CancellationToken cancellationToken = default)
        {
            var rows = await _db.Units.AsNoTracking().Where(x => x.IsActive && !x.UnitCode.StartsWith("PENDING_") && !x.UnitCode.StartsWith("AUTO_"))
                .Select(x => new { x.UnitCode, x.UnitName, x.DisplaySymbol, x.Aliases }).ToListAsync(cancellationToken);
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows)
            {
                var display = string.IsNullOrWhiteSpace(row.DisplaySymbol) ? row.UnitName : row.DisplaySymbol!;
                result[row.UnitCode] = display;
                result[row.UnitName] = display;
                if (!string.IsNullOrWhiteSpace(row.Aliases))
                {
                    foreach (var alias in SplitAliases(row.Aliases)) result[alias] = display;
                }
            }
            return result;
        }

        private static System.Linq.Expressions.Expression<Func<Unit, UnitDto>> ToDtoExpression() => x => new UnitDto
        {
            Id = x.Id, UnitCode = x.UnitCode, UnitName = x.UnitName, DisplaySymbol = x.DisplaySymbol ?? x.UnitName,
            Category = x.Category, Aliases = x.Aliases, IsAutoCreated = x.IsAutoCreated, OriginalValue = x.OriginalValue,
            CreatedSource = x.CreatedSource, FirstSeenAt = x.FirstSeenAt, FirstSeenProjectId = x.FirstSeenProjectId,
            SortOrder = x.SortOrder, IsActive = x.IsActive, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt
        };
        private static UnitDto ToDto(Unit x) => new()
        {
            Id = x.Id, UnitCode = x.UnitCode, UnitName = x.UnitName, DisplaySymbol = x.DisplaySymbol ?? x.UnitName,
            Category = x.Category, Aliases = x.Aliases, IsAutoCreated = x.IsAutoCreated, OriginalValue = x.OriginalValue,
            CreatedSource = x.CreatedSource, FirstSeenAt = x.FirstSeenAt, FirstSeenProjectId = x.FirstSeenProjectId,
            SortOrder = x.SortOrder, IsActive = x.IsActive, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt
        };

        private async Task EnsureUniqueAsync(string code, int? excludeId, CancellationToken ct)
        {
            if (await _db.Units.AnyAsync(x => x.UnitCode == code && (!excludeId.HasValue || x.Id != excludeId), ct))
                throw new InvalidOperationException($"單位代碼 {code} 已存在。");
        }
        private static string Canonical(string value) => value.Trim().Replace(" ", "").Replace("＾", "^").ToUpperInvariant();
        private static bool AliasMatches(string? aliases, string raw) => SplitAliases(aliases).Any(x => string.Equals(Canonical(x), Canonical(raw), StringComparison.OrdinalIgnoreCase));
        private static IEnumerable<string> SplitAliases(string? aliases) => string.IsNullOrWhiteSpace(aliases) ? Array.Empty<string>() : aliases.Split(new[] { '|', ';', ',', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        private static string NormalizeAliases(string? aliases)
        {
            var value = string.Join("|", SplitAliases(aliases).Distinct(StringComparer.OrdinalIgnoreCase));
            if (value.Length > 1000) throw new InvalidOperationException("單位別名不可超過 1000 字，請保留來源別名後整理重複內容。");
            return value;
        }
        private static string NormalizeCode(string? value)
        {
            var code = Required(value, "單位代碼", 20).Trim().ToUpperInvariant();
            if (!Regex.IsMatch(code, @"^[A-Z0-9_-]{1,20}$")) throw new InvalidOperationException("單位代碼僅能使用英文、數字、底線或連字號。");
            if (code.StartsWith("AUTO_", StringComparison.Ordinal) || code.StartsWith("PENDING_", StringComparison.Ordinal))
                throw new InvalidOperationException("請指定正式英文單位代碼，不可使用 AUTO_ 或 PENDING_ 保留前綴。");
            return code;
        }
        private static string Required(string? value, string name, int max)
        {
            var s = value?.Trim();
            if (string.IsNullOrWhiteSpace(s)) throw new InvalidOperationException($"{name}為必填欄位。");
            if (s.Length > max) throw new InvalidOperationException($"{name}不可超過 {max} 字。");
            return s;
        }
        private static string? NormalizeOptional(string? value, int max)
        {
            var s = value?.Trim();
            if (string.IsNullOrEmpty(s)) return null;
            return s.Length > max ? s[..max] : s;
        }
    }
}
