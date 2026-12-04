using GTec.Application.Common.Models;
using GTec.Application.Masters;
using GTec.Application.Masters.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Masters
{
    public class EmployeeService : IEmployeeService
    {
        private readonly ApplicationDbContext _db;
        private readonly IGoogleWorkspaceEmployeeSource _googleWorkspaceEmployeeSource;

        public EmployeeService(
            ApplicationDbContext db,
            IGoogleWorkspaceEmployeeSource googleWorkspaceEmployeeSource)
        {
            _db = db;
            _googleWorkspaceEmployeeSource = googleWorkspaceEmployeeSource;
        }

        public async Task<PagedResult<EmployeeListItemDto>> GetPagedListAsync(EmployeeListFilterDto filter, CancellationToken cancellationToken = default)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : filter.PageSize;

            var query = _db.Employees.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    (x.EmployeeNo != null && x.EmployeeNo.Contains(keyword)) ||
                    x.DisplayName.Contains(keyword) ||
                    x.Email.Contains(keyword) ||
                    (x.DepartmentId != null && x.DepartmentId.Contains(keyword)) ||
                    (x.JobTitle != null && x.JobTitle.Contains(keyword)) ||
                    (x.Mobile != null && x.Mobile.Contains(keyword)) ||
                    (x.GwsOrgUnitPath != null && x.GwsOrgUnitPath.Contains(keyword)));
            }

            if (!string.IsNullOrWhiteSpace(filter.DepartmentId))
            {
                var departmentId = filter.DepartmentId.Trim();
                query = query.Where(x => x.DepartmentId == departmentId);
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

            var sortField = (filter.SortField ?? "DisplayName").Trim();
            var sortDirection = (filter.SortDirection ?? "asc").Trim().ToLowerInvariant();
            var isDescending = sortDirection == "desc";

            query = sortField switch
            {
                "EmployeeNo" => isDescending ? query.OrderByDescending(x => x.EmployeeNo) : query.OrderBy(x => x.EmployeeNo),
                "Email" => isDescending ? query.OrderByDescending(x => x.Email) : query.OrderBy(x => x.Email),
                "DepartmentId" => isDescending ? query.OrderByDescending(x => x.DepartmentId) : query.OrderBy(x => x.DepartmentId),
                "JobTitle" => isDescending ? query.OrderByDescending(x => x.JobTitle) : query.OrderBy(x => x.JobTitle),
                "IsActive" => isDescending ? query.OrderByDescending(x => x.IsActive) : query.OrderBy(x => x.IsActive),
                "LastSyncedAt" => isDescending ? query.OrderByDescending(x => x.LastSyncedAt) : query.OrderBy(x => x.LastSyncedAt),
                _ => isDescending ? query.OrderByDescending(x => x.DisplayName) : query.OrderBy(x => x.DisplayName)
            };

            var employees = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .ToListAsync(cancellationToken);

            var departmentCodes = employees
                .Where(x => !string.IsNullOrWhiteSpace(x.DepartmentId))
                .Select(x => x.DepartmentId!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var departmentMap = await _db.Departments.AsNoTracking()
                .Where(x => departmentCodes.Contains(x.DepartmentCode))
                .ToDictionaryAsync(x => x.DepartmentCode, x => x.DepartmentName, cancellationToken);

            var items = employees.Select(x => new EmployeeListItemDto
            {
                Id = x.Id,
                EmployeeNo = x.EmployeeNo,
                DisplayName = x.DisplayName,
                Email = x.Email,
                DepartmentId = x.DepartmentId,
                DepartmentName = !string.IsNullOrWhiteSpace(x.DepartmentId) && departmentMap.TryGetValue(x.DepartmentId, out var departmentName) ? departmentName : null,
                JobTitle = x.JobTitle,
                Mobile = x.Mobile,
                GwsUserId = x.GwsUserId,
                GwsOrgUnitPath = x.GwsOrgUnitPath,
                LastSyncedAt = x.LastSyncedAt,
                IsActive = x.IsActive,
                CreatedAt = x.CreatedAt,
                UpdatedAt = x.UpdatedAt
            }).ToList();

            return new PagedResult<EmployeeListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<EmployeeDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            var employee = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (employee == null)
            {
                return null;
            }

            var departmentName = await GetDepartmentNameAsync(employee.DepartmentId, cancellationToken);

            return new EmployeeDto
            {
                Id = employee.Id,
                EmployeeNo = employee.EmployeeNo,
                DisplayName = employee.DisplayName,
                Email = employee.Email,
                DepartmentId = employee.DepartmentId,
                DepartmentName = departmentName,
                JobTitle = employee.JobTitle,
                Mobile = employee.Mobile,
                GwsUserId = employee.GwsUserId,
                GwsOrgUnitPath = employee.GwsOrgUnitPath,
                LastSyncedAt = employee.LastSyncedAt,
                IsActive = employee.IsActive,
                CreatedAt = employee.CreatedAt,
                UpdatedAt = employee.UpdatedAt
            };
        }

        public async Task<EmployeeEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var entity = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的員工資料。");

            return new EmployeeEditDto
            {
                Id = entity.Id,
                EmployeeNo = entity.EmployeeNo,
                DisplayName = entity.DisplayName,
                Email = entity.Email,
                DepartmentId = entity.DepartmentId,
                JobTitle = entity.JobTitle,
                Mobile = entity.Mobile,
                GwsUserId = entity.GwsUserId,
                GwsOrgUnitPath = entity.GwsOrgUnitPath,
                LastSyncedAt = entity.LastSyncedAt,
                IsActive = entity.IsActive
            };
        }

        public async Task<int> CreateAsync(EmployeeEditDto model, CancellationToken cancellationToken = default)
        {
            var email = NormalizeRequired(model.Email).ToLowerInvariant();
            await EnsureEmailUniqueAsync(email, null, cancellationToken);
            await EnsureEmployeeNoUniqueAsync(model.EmployeeNo, null, cancellationToken);

            var entity = new Employee
            {
                EmployeeNo = NormalizeOptional(model.EmployeeNo),
                DisplayName = NormalizeRequired(model.DisplayName),
                Email = email,
                DepartmentId = NormalizeOptional(model.DepartmentId),
                JobTitle = NormalizeOptional(model.JobTitle),
                Mobile = NormalizeOptional(model.Mobile),
                GwsUserId = NormalizeOptional(model.GwsUserId),
                GwsOrgUnitPath = NormalizeOptional(model.GwsOrgUnitPath),
                LastSyncedAt = model.LastSyncedAt,
                IsActive = model.IsActive,
                CreatedAt = DateTime.UtcNow
            };

            _db.Employees.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            return entity.Id;
        }

        public async Task UpdateAsync(EmployeeEditDto model, CancellationToken cancellationToken = default)
        {
            if (!model.Id.HasValue)
            {
                throw new InvalidOperationException("缺少員工主檔識別碼。");
            }

            var entity = await _db.Employees.FirstOrDefaultAsync(x => x.Id == model.Id.Value, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的員工資料。");

            await EnsureEmployeeNoUniqueAsync(model.EmployeeNo, entity.Id, cancellationToken);

            entity.EmployeeNo = NormalizeOptional(model.EmployeeNo);
            entity.DepartmentId = NormalizeOptional(model.DepartmentId);

            if (!IsGoogleWorkspaceSynced(entity))
            {
                var email = NormalizeRequired(model.Email).ToLowerInvariant();
                await EnsureEmailUniqueAsync(email, entity.Id, cancellationToken);

                entity.DisplayName = NormalizeRequired(model.DisplayName);
                entity.Email = email;
                entity.JobTitle = NormalizeOptional(model.JobTitle);
                entity.Mobile = NormalizeOptional(model.Mobile);
                entity.GwsUserId = NormalizeOptional(model.GwsUserId);
                entity.GwsOrgUnitPath = NormalizeOptional(model.GwsOrgUnitPath);
                entity.LastSyncedAt = model.LastSyncedAt;
                entity.IsActive = model.IsActive;
            }

            entity.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeactivateAsync(int id, CancellationToken cancellationToken = default)
        {
            var entity = await _db.Employees.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的員工資料。");

            entity.IsActive = false;
            entity.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<EmployeeSyncResultDto?> SynchronizeGoogleWorkspaceIfNeededAsync(CancellationToken cancellationToken = default)
        {
            var today = DateTime.UtcNow.Date;
            var hasSyncedToday = await _db.Employees.AnyAsync(x => x.LastSyncedAt.HasValue && x.LastSyncedAt.Value >= today, cancellationToken);
            if (hasSyncedToday)
            {
                return null;
            }

            return await SynchronizeGoogleWorkspaceAsync(cancellationToken);
        }

        public async Task<EmployeeSyncResultDto> SynchronizeGoogleWorkspaceAsync(CancellationToken cancellationToken = default)
        {
            var syncedAt = DateTime.UtcNow;
            var sourceItems = await _googleWorkspaceEmployeeSource.GetEmployeesAsync(cancellationToken);

            var created = 0;
            var updated = 0;
            var deactivated = 0;

            foreach (var source in sourceItems.Where(x => !string.IsNullOrWhiteSpace(x.Email)))
            {
                var email = NormalizeRequired(source.Email).ToLowerInvariant();
                var gwsUserId = NormalizeOptional(source.GwsUserId);

                var entity = !string.IsNullOrWhiteSpace(gwsUserId)
                    ? await _db.Employees.FirstOrDefaultAsync(x => x.GwsUserId == gwsUserId, cancellationToken)
                    : null;

                entity ??= await _db.Employees.FirstOrDefaultAsync(x => x.Email == email, cancellationToken);

                if (entity == null)
                {
                    entity = new Employee
                    {
                        DisplayName = NormalizeRequired(source.DisplayName),
                        Email = email,
                        CreatedAt = syncedAt
                    };

                    _db.Employees.Add(entity);
                    created++;
                }
                else
                {
                    updated++;
                }

                var wasActive = entity.IsActive;

                entity.DisplayName = NormalizeRequired(source.DisplayName);
                entity.Email = email;
                entity.JobTitle = NormalizeOptional(source.JobTitle);
                entity.Mobile = NormalizeOptional(source.Mobile);
                entity.GwsUserId = gwsUserId;
                entity.GwsOrgUnitPath = NormalizeOptional(source.GwsOrgUnitPath);
                entity.LastSyncedAt = syncedAt;
                entity.IsActive = !source.IsSuspended;
                entity.UpdatedAt = entity.Id == 0 ? null : syncedAt;

                if (wasActive && source.IsSuspended)
                {
                    deactivated++;
                }

                if (!string.IsNullOrWhiteSpace(source.DepartmentId) && string.IsNullOrWhiteSpace(entity.DepartmentId))
                {
                    entity.DepartmentId = NormalizeOptional(source.DepartmentId);
                }
            }

            await _db.SaveChangesAsync(cancellationToken);

            return new EmployeeSyncResultDto
            {
                TotalCount = sourceItems.Count,
                CreatedCount = created,
                UpdatedCount = updated,
                DeactivatedCount = deactivated,
                SyncedAt = syncedAt,
                Message = $"Google Workspace 同步完成：新增 {created} 筆、更新 {updated} 筆、停用 {deactivated} 筆。"
            };
        }

        private async Task<string?> GetDepartmentNameAsync(string? departmentId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(departmentId))
            {
                return null;
            }

            return await _db.Departments.AsNoTracking()
                .Where(x => x.DepartmentCode == departmentId)
                .Select(x => x.DepartmentName)
                .FirstOrDefaultAsync(cancellationToken);
        }

        private async Task EnsureEmailUniqueAsync(string email, int? excludeId, CancellationToken cancellationToken)
        {
            var exists = await _db.Employees.AnyAsync(x => x.Email == email && (!excludeId.HasValue || x.Id != excludeId.Value), cancellationToken);
            if (exists)
            {
                throw new InvalidOperationException("Email 已存在，請使用其他 Email。");
            }
        }

        private async Task EnsureEmployeeNoUniqueAsync(string? employeeNo, int? excludeId, CancellationToken cancellationToken)
        {
            var normalized = NormalizeOptional(employeeNo);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return;
            }

            var exists = await _db.Employees.AnyAsync(x => x.EmployeeNo == normalized && (!excludeId.HasValue || x.Id != excludeId.Value), cancellationToken);
            if (exists)
            {
                throw new InvalidOperationException("員工編號已存在，請使用其他員工編號。");
            }
        }

        private static bool IsGoogleWorkspaceSynced(Employee entity)
        {
            return !string.IsNullOrWhiteSpace(entity.GwsUserId) || entity.LastSyncedAt.HasValue;
        }

        private static string NormalizeRequired(string? value)
        {
            var normalized = NormalizeOptional(value);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                throw new InvalidOperationException("必要欄位不可空白。");
            }

            return normalized;
        }

        private static string? NormalizeOptional(string? value)
        {
            var normalized = value?.Trim();
            return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
        }
    }
}
