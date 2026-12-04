using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Reflection;

namespace GTec.Procurix.Web.Authorization
{
    public sealed class ProjectResourceResolver : IProjectResourceResolver
    {
        private const string ProjectDocumentModuleCode = "PROJECT";
        private const string ProjectDocumentReferenceType = "PROJECT_DOCUMENT";
        private const string ProjectContractFileModuleCode = "PROJECT_CONTRACT";
        private const string ProjectContractFileReferenceType = "PROJECT_CONTRACT";

        private readonly ApplicationDbContext _db;

        public ProjectResourceResolver(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<ProjectResourceResolution> ResolveAsync(
            IDictionary<string, object?> actionArguments,
            ProjectResourceType resourceType,
            string argumentName,
            string? propertyName = null,
            CancellationToken cancellationToken = default)
        {
            if (resourceType == ProjectResourceType.None)
            {
                return ProjectResourceResolution.Invalid("未指定專案資源類型。");
            }

            if (!TryReadArgumentValue(actionArguments, argumentName, propertyName, out var rawValue))
            {
                var sourceName = string.IsNullOrWhiteSpace(propertyName)
                    ? argumentName
                    : $"{argumentName}.{propertyName}";
                return ProjectResourceResolution.Invalid($"缺少專案授權所需的參數：{sourceName}。");
            }

            if (!TryConvertToLong(rawValue, out var resourceId) || resourceId <= 0)
            {
                return ProjectResourceResolution.Invalid("專案授權資源識別碼無效。");
            }

            int? projectId = resourceType switch
            {
                ProjectResourceType.Project => await ResolveProjectAsync(resourceId, cancellationToken),
                ProjectResourceType.ProjectMember => await ResolveProjectMemberAsync(resourceId, cancellationToken),
                ProjectResourceType.ProjectProgress => await ResolveProjectProgressAsync(resourceId, cancellationToken),
                ProjectResourceType.ProjectContract => await ResolveProjectContractAsync(resourceId, cancellationToken),
                ProjectResourceType.ProjectContractChange => await ResolveProjectContractChangeAsync(resourceId, cancellationToken),
                ProjectResourceType.ProjectContractValuation => await ResolveProjectContractValuationAsync(resourceId, cancellationToken),
                ProjectResourceType.ProjectContractBilling => await ResolveProjectContractBillingAsync(resourceId, cancellationToken),
                ProjectResourceType.ProjectBudget => await ResolveProjectBudgetAsync(resourceId, cancellationToken),
                ProjectResourceType.ProjectBudgetItem => await ResolveProjectBudgetItemAsync(resourceId, cancellationToken),
                ProjectResourceType.ProjectPhotoAlbum => await ResolveProjectPhotoAlbumAsync(resourceId, cancellationToken),
                ProjectResourceType.ProjectPhoto => await ResolveProjectPhotoAsync(resourceId, cancellationToken),
                ProjectResourceType.ProjectDocumentFile => await ResolveProjectDocumentFileAsync(resourceId, cancellationToken),
                ProjectResourceType.ProjectContractFile => await ResolveProjectContractFileAsync(resourceId, cancellationToken),
                ProjectResourceType.IsoRecordDocument => await ResolveIsoRecordDocumentAsync(resourceId, cancellationToken),
                ProjectResourceType.PurchaseRequest => await ResolvePurchaseRequestAsync(resourceId, cancellationToken),
                _ => null
            };

            return projectId.HasValue
                ? ProjectResourceResolution.Resolved(projectId.Value)
                : ProjectResourceResolution.NotFound();
        }

        private async Task<int?> ResolveProjectAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue)
            {
                return null;
            }

            return await _db.Projects.AsNoTracking()
                .Where(x => x.Id == (int)id)
                .Select(x => (int?)x.Id)
                .SingleOrDefaultAsync(cancellationToken);
        }

        private async Task<int?> ResolveProjectMemberAsync(long id, CancellationToken cancellationToken)
        {
            return await _db.ProjectMembers.AsNoTracking()
                .Where(x => x.Id == id && x.DeletedAt == null)
                .Select(x => (int?)x.ProjectId)
                .SingleOrDefaultAsync(cancellationToken);
        }

        private async Task<int?> ResolveProjectProgressAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue)
            {
                return null;
            }

            return await _db.ProjectProgresses.AsNoTracking()
                .Where(x => x.Id == (int)id && x.DeletedAt == null)
                .Select(x => (int?)x.ProjectId)
                .SingleOrDefaultAsync(cancellationToken);
        }

        private async Task<int?> ResolveProjectContractAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue)
            {
                return null;
            }

            return await _db.ProjectContracts.AsNoTracking()
                .Where(x => x.Id == (int)id && x.DeletedAt == null)
                .Select(x => (int?)x.ProjectId)
                .SingleOrDefaultAsync(cancellationToken);
        }

        private async Task<int?> ResolveProjectContractChangeAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue)
            {
                return null;
            }

            return await (
                from change in _db.ProjectContractChanges.AsNoTracking()
                join contract in _db.ProjectContracts.AsNoTracking()
                    on change.ProjectContractId equals contract.Id
                where change.Id == (int)id
                    && change.DeletedAt == null
                    && contract.DeletedAt == null
                select (int?)contract.ProjectId)
                .SingleOrDefaultAsync(cancellationToken);
        }

        private async Task<int?> ResolveProjectContractValuationAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue)
            {
                return null;
            }

            return await (
                from valuation in _db.ProjectContractValuations.AsNoTracking()
                join contract in _db.ProjectContracts.AsNoTracking()
                    on valuation.ProjectContractId equals contract.Id
                where valuation.Id == (int)id
                    && valuation.DeletedAt == null
                    && contract.DeletedAt == null
                select (int?)contract.ProjectId)
                .SingleOrDefaultAsync(cancellationToken);
        }

        private async Task<int?> ResolveProjectContractBillingAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue)
            {
                return null;
            }

            return await (
                from billing in _db.ProjectContractBillings.AsNoTracking()
                join contract in _db.ProjectContracts.AsNoTracking()
                    on billing.ProjectContractId equals contract.Id
                where billing.Id == (int)id
                    && billing.DeletedAt == null
                    && contract.DeletedAt == null
                select (int?)contract.ProjectId)
                .SingleOrDefaultAsync(cancellationToken);
        }

        private async Task<int?> ResolveProjectBudgetAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue)
            {
                return null;
            }

            return await _db.ProjectBudgets.AsNoTracking()
                .Where(x => x.Id == (int)id && x.DeletedAt == null)
                .Select(x => (int?)x.ProjectId)
                .SingleOrDefaultAsync(cancellationToken);
        }

        private async Task<int?> ResolveProjectBudgetItemAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue)
            {
                return null;
            }

            return await (
                from item in _db.ProjectBudgetItems.AsNoTracking()
                join budget in _db.ProjectBudgets.AsNoTracking()
                    on item.ProjectBudgetId equals budget.Id
                where item.Id == (int)id
                    && item.DeletedAt == null
                    && budget.DeletedAt == null
                select (int?)budget.ProjectId)
                .SingleOrDefaultAsync(cancellationToken);
        }

        private async Task<int?> ResolveProjectPhotoAlbumAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue)
            {
                return null;
            }

            return await _db.ProjectPhotoAlbums.AsNoTracking()
                .Where(x => x.Id == (int)id && x.DeletedAt == null)
                .Select(x => (int?)x.ProjectId)
                .SingleOrDefaultAsync(cancellationToken);
        }

        private async Task<int?> ResolveProjectPhotoAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue)
            {
                return null;
            }

            return await _db.ProjectPhotos.AsNoTracking()
                .Where(x => x.Id == (int)id && x.DeletedAt == null)
                .Select(x => (int?)x.ProjectId)
                .SingleOrDefaultAsync(cancellationToken);
        }

        private async Task<int?> ResolveProjectDocumentFileAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue)
            {
                return null;
            }

            var referenceId = await _db.FileMasters.AsNoTracking()
                .Where(x => x.Id == (int)id
                    && x.ModuleCode == ProjectDocumentModuleCode
                    && x.ReferenceType == ProjectDocumentReferenceType
                    && x.IsActive
                    && x.DeletedAt == null)
                .Select(x => x.ReferenceId)
                .SingleOrDefaultAsync(cancellationToken);

            if (!int.TryParse(referenceId, NumberStyles.Integer, CultureInfo.InvariantCulture, out var projectId))
            {
                return null;
            }

            return await ResolveProjectAsync(projectId, cancellationToken);
        }

        private async Task<int?> ResolveIsoRecordDocumentAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue)
            {
                return null;
            }

            return await _db.IsoRecordDocuments.AsNoTracking()
                .Where(x => x.Id == (int)id
                    && x.ProjectId.HasValue
                    && x.IsActive
                    && x.DeletedAt == null)
                .Select(x => x.ProjectId)
                .SingleOrDefaultAsync(cancellationToken);
        }

        private async Task<int?> ResolveProjectContractFileAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue)
            {
                return null;
            }

            var referenceId = await _db.FileMasters.AsNoTracking()
                .Where(x => x.Id == (int)id
                    && x.ModuleCode == ProjectContractFileModuleCode
                    && x.ReferenceType == ProjectContractFileReferenceType
                    && x.IsActive
                    && x.DeletedAt == null)
                .Select(x => x.ReferenceId)
                .SingleOrDefaultAsync(cancellationToken);

            if (!int.TryParse(referenceId, NumberStyles.Integer, CultureInfo.InvariantCulture, out var contractId))
            {
                return null;
            }

            return await ResolveProjectContractAsync(contractId, cancellationToken);
        }


        private async Task<int?> ResolvePurchaseRequestAsync(long id, CancellationToken cancellationToken)
        {
            if (id > int.MaxValue)
            {
                return null;
            }

            return await _db.PurchaseRequests.AsNoTracking()
                .Where(x => x.Id == (int)id && x.IsActive)
                .Select(x => (int?)x.ProjectId)
                .SingleOrDefaultAsync(cancellationToken);
        }

        private static bool TryReadArgumentValue(
            IDictionary<string, object?> actionArguments,
            string argumentName,
            string? propertyName,
            out object? value)
        {
            value = null;
            var pair = actionArguments.FirstOrDefault(x =>
                string.Equals(x.Key, argumentName, StringComparison.OrdinalIgnoreCase));

            if (string.IsNullOrWhiteSpace(pair.Key))
            {
                return false;
            }

            value = pair.Value;
            if (string.IsNullOrWhiteSpace(propertyName))
            {
                return value != null;
            }

            if (value == null)
            {
                return false;
            }

            var property = value.GetType().GetProperty(
                propertyName,
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);

            if (property == null)
            {
                return false;
            }

            value = property.GetValue(value);
            return value != null;
        }

        private static bool TryConvertToLong(object? value, out long result)
        {
            switch (value)
            {
                case byte byteValue:
                    result = byteValue;
                    return true;
                case short shortValue:
                    result = shortValue;
                    return true;
                case int intValue:
                    result = intValue;
                    return true;
                case long longValue:
                    result = longValue;
                    return true;
                case uint uintValue when uintValue <= long.MaxValue:
                    result = uintValue;
                    return true;
                case string stringValue:
                    return long.TryParse(stringValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
                default:
                    result = 0;
                    return false;
            }
        }
    }
}
