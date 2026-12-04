using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Reflection;

namespace GTec.Procurix.Web.Authorization
{
    /// <summary>
    /// 解析合約／請購資源的 ProjectId 與建立者，用於 Own／Project 資料列範圍判斷。
    /// </summary>
    public sealed class ProjectRowScopeResolver : IProjectRowScopeResolver
    {
        private const string ProjectContractFileModuleCode = "PROJECT_CONTRACT";
        private const string ProjectContractFileReferenceType = "PROJECT_CONTRACT";
        private readonly ApplicationDbContext _db;

        public ProjectRowScopeResolver(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<ProjectRowScopeResolution> ResolveAsync(
            IDictionary<string, object?> actionArguments,
            ProjectResourceType resourceType,
            string argumentName,
            string? propertyName = null,
            CancellationToken cancellationToken = default)
        {
            if (!TryReadArgumentValue(actionArguments, argumentName, propertyName, out var rawValue))
            {
                var sourceName = string.IsNullOrWhiteSpace(propertyName) ? argumentName : $"{argumentName}.{propertyName}";
                return ProjectRowScopeResolution.Invalid($"缺少資料範圍判斷參數：{sourceName}。");
            }

            if (!TryConvertToLong(rawValue, out var resourceId) || resourceId <= 0)
            {
                return ProjectRowScopeResolution.Invalid("資料範圍資源識別碼無效。");
            }

            if (resourceType == ProjectResourceType.Project)
            {
                if (resourceId > int.MaxValue)
                {
                    return ProjectRowScopeResolution.NotFound();
                }

                var projectId = await _db.Projects.AsNoTracking()
                    .Where(x => x.Id == (int)resourceId)
                    .Select(x => (int?)x.Id)
                    .SingleOrDefaultAsync(cancellationToken);

                return projectId.HasValue
                    ? ProjectRowScopeResolution.Resolved(projectId.Value, isNewResource: true)
                    : ProjectRowScopeResolution.NotFound();
            }

            var row = resourceType switch
            {
                ProjectResourceType.ProjectContract => await ResolveContractAsync(resourceId, cancellationToken),
                ProjectResourceType.ProjectContractChange => await ResolveContractChangeAsync(resourceId, cancellationToken),
                ProjectResourceType.ProjectContractValuation => await ResolveContractValuationAsync(resourceId, cancellationToken),
                ProjectResourceType.ProjectContractBilling => await ResolveContractBillingAsync(resourceId, cancellationToken),
                ProjectResourceType.ProjectContractFile => await ResolveContractFileAsync(resourceId, cancellationToken),
                ProjectResourceType.PurchaseRequest => await ResolvePurchaseRequestAsync(resourceId, cancellationToken),
                _ => null
            };

            return row ?? ProjectRowScopeResolution.NotFound();
        }

        private async Task<ProjectRowScopeResolution?> ResolveContractAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue) return null;
            return await _db.ProjectContracts.AsNoTracking()
                .Where(x => x.Id == (int)id && x.DeletedAt == null)
                .Select(x => new ProjectRowScopeResolution
                {
                    IsResolved = true,
                    ResourceExists = true,
                    ProjectId = x.ProjectId,
                    OwnerEmployeeId = x.CreatedById
                })
                .SingleOrDefaultAsync(cancellationToken);
        }

        private async Task<ProjectRowScopeResolution?> ResolveContractChangeAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue) return null;
            return await (
                from child in _db.ProjectContractChanges.AsNoTracking()
                join contract in _db.ProjectContracts.AsNoTracking() on child.ProjectContractId equals contract.Id
                where child.Id == (int)id && child.DeletedAt == null && contract.DeletedAt == null
                select new ProjectRowScopeResolution
                {
                    IsResolved = true,
                    ResourceExists = true,
                    ProjectId = contract.ProjectId,
                    OwnerEmployeeId = contract.CreatedById
                }).SingleOrDefaultAsync(cancellationToken);
        }

        private async Task<ProjectRowScopeResolution?> ResolveContractValuationAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue) return null;
            return await (
                from child in _db.ProjectContractValuations.AsNoTracking()
                join contract in _db.ProjectContracts.AsNoTracking() on child.ProjectContractId equals contract.Id
                where child.Id == (int)id && child.DeletedAt == null && contract.DeletedAt == null
                select new ProjectRowScopeResolution
                {
                    IsResolved = true,
                    ResourceExists = true,
                    ProjectId = contract.ProjectId,
                    OwnerEmployeeId = contract.CreatedById
                }).SingleOrDefaultAsync(cancellationToken);
        }

        private async Task<ProjectRowScopeResolution?> ResolveContractBillingAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue) return null;
            return await (
                from child in _db.ProjectContractBillings.AsNoTracking()
                join contract in _db.ProjectContracts.AsNoTracking() on child.ProjectContractId equals contract.Id
                where child.Id == (int)id && child.DeletedAt == null && contract.DeletedAt == null
                select new ProjectRowScopeResolution
                {
                    IsResolved = true,
                    ResourceExists = true,
                    ProjectId = contract.ProjectId,
                    OwnerEmployeeId = contract.CreatedById
                }).SingleOrDefaultAsync(cancellationToken);
        }

        private async Task<ProjectRowScopeResolution?> ResolveContractFileAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue) return null;
            var referenceId = await _db.FileMasters.AsNoTracking()
                .Where(x => x.Id == (int)id
                    && x.ModuleCode == ProjectContractFileModuleCode
                    && x.ReferenceType == ProjectContractFileReferenceType
                    && x.IsActive
                    && x.DeletedAt == null)
                .Select(x => x.ReferenceId)
                .SingleOrDefaultAsync(cancellationToken);

            return int.TryParse(referenceId, NumberStyles.Integer, CultureInfo.InvariantCulture, out var contractId)
                ? await ResolveContractAsync(contractId, cancellationToken)
                : null;
        }

        private async Task<ProjectRowScopeResolution?> ResolvePurchaseRequestAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue) return null;
            return await _db.PurchaseRequests.AsNoTracking()
                .Where(x => x.Id == (int)id && x.IsActive)
                .Select(x => new ProjectRowScopeResolution
                {
                    IsResolved = true,
                    ResourceExists = true,
                    ProjectId = x.ProjectId,
                    OwnerUserId = x.RequesterId
                })
                .SingleOrDefaultAsync(cancellationToken);
        }

        private static bool TryReadArgumentValue(
            IDictionary<string, object?> actionArguments,
            string argumentName,
            string? propertyName,
            out object? value)
        {
            value = null;
            var pair = actionArguments.FirstOrDefault(x => string.Equals(x.Key, argumentName, StringComparison.OrdinalIgnoreCase));
            if (string.IsNullOrWhiteSpace(pair.Key)) return false;

            value = pair.Value;
            if (string.IsNullOrWhiteSpace(propertyName)) return value != null;
            if (value == null) return false;

            var property = value.GetType().GetProperty(
                propertyName,
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (property == null) return false;

            value = property.GetValue(value);
            return value != null;
        }

        private static bool TryConvertToLong(object? value, out long result)
        {
            switch (value)
            {
                case byte byteValue: result = byteValue; return true;
                case short shortValue: result = shortValue; return true;
                case int intValue: result = intValue; return true;
                case long longValue: result = longValue; return true;
                case uint uintValue when uintValue <= long.MaxValue: result = uintValue; return true;
                case string stringValue: return long.TryParse(stringValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
                default: result = 0; return false;
            }
        }
    }
}
