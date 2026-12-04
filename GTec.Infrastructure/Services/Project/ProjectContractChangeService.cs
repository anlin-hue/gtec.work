using GTec.Application.Common.Validation;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Project
{
    public class ProjectContractChangeService : IProjectContractChangeService
    {
        private const string ContractTypeCodeType = "PROJECT_CONTRACT_TYPE";
        private const string ChangeTypeCodeType = "PROJECT_CONTRACT_CHANGE_TYPE";
        private readonly ApplicationDbContext _db;

        public ProjectContractChangeService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IReadOnlyList<ProjectContractChangeListItemDto>> GetListByContractIdAsync(int projectContractId, CancellationToken cancellationToken = default)
        {
            var items = await BuildListQuery()
                .Where(x => x.ProjectContractId == projectContractId)
                .ToListAsync(cancellationToken);

            return items
                .OrderBy(x => GetChangeNumberPrefix(x.ChangeNo), StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => GetChangeNumberSequence(x.ChangeNo))
                .ThenBy(x => x.ChangeNo, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Id)
                .ToList();
        }

        public async Task<ProjectContractChangeListItemDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            return await BuildListQuery().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        }

        public async Task<ProjectContractChangeEditDto> GetForCreateAsync(int projectContractId, CancellationToken cancellationToken = default)
        {
            var contract = await _db.ProjectContracts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == projectContractId && x.DeletedAt == null, cancellationToken);
            if (contract == null)
            {
                throw new KeyNotFoundException("找不到指定的合約資料。");
            }

            return new ProjectContractChangeEditDto
            {
                ProjectContractId = projectContractId,
                ChangeTypeCode = "ADD",
                ChangeDate = DateTime.Today,
                OriginalContractAmount = contract.FinalContractAmount ?? contract.ContractAmount ?? contract.TotalAmount ?? contract.OriginalAmount,
                IsActive = true
            };
        }

        public async Task<ProjectContractChangeEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var entity = await _db.ProjectContractChanges.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的合約變更資料。");
            }

            return new ProjectContractChangeEditDto
            {
                Id = entity.Id,
                ProjectContractId = entity.ProjectContractId,
                ChangeNo = entity.ChangeNo,
                ChangeTypeCode = entity.ChangeTypeCode,
                ChangeDate = entity.ChangeDate,
                ChangeAmount = entity.ChangeAmount,
                OriginalContractAmount = entity.OriginalContractAmount,
                NewContractAmount = entity.NewContractAmount,
                HasChangeApplication = entity.HasChangeApplication,
                Description = entity.Description,
                IsActive = entity.IsActive
            };
        }

        public async Task<int> CreateAsync(ProjectContractChangeEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            await ValidateAsync(input, null, cancellationToken);

            var now = DateTime.UtcNow;
            var entity = new ProjectContractChange();
            ApplyValues(entity, input, currentEmployeeId, now, isCreate: true);

            _db.ProjectContractChanges.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            await RecalculateContractAmountsAsync(input.ProjectContractId, currentEmployeeId, cancellationToken);
            return entity.Id;
        }

        public async Task UpdateAsync(ProjectContractChangeEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            if (!input.Id.HasValue)
            {
                throw new InvalidOperationException("缺少合約變更識別碼。");
            }

            var entity = await _db.ProjectContractChanges
                .FirstOrDefaultAsync(x => x.Id == input.Id.Value && x.DeletedAt == null, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的合約變更資料。");
            }

            await ValidateAsync(input, entity.Id, cancellationToken);

            var oldContractId = entity.ProjectContractId;
            var now = DateTime.UtcNow;
            ApplyValues(entity, input, currentEmployeeId, now, isCreate: false);
            await _db.SaveChangesAsync(cancellationToken);

            await RecalculateContractAmountsAsync(input.ProjectContractId, currentEmployeeId, cancellationToken);
            if (oldContractId != input.ProjectContractId)
            {
                await RecalculateContractAmountsAsync(oldContractId, currentEmployeeId, cancellationToken);
            }
        }

        public async Task DeleteAsync(int id, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var entity = await _db.ProjectContractChanges
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的合約變更資料。");
            }

            var projectContractId = entity.ProjectContractId;
            entity.IsActive = false;
            entity.DeletedById = currentEmployeeId;
            entity.DeletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            await RecalculateContractAmountsAsync(projectContractId, currentEmployeeId, cancellationToken);
        }

        public async Task<IReadOnlyList<LookupOptionDto>> GetChangeTypeOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.CommonCodes.AsNoTracking()
                .Where(x => x.CodeType == ChangeTypeCodeType && x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Code)
                .Select(x => new LookupOptionDto { Id = x.Id, Code = x.Code, Name = x.Name })
                .ToListAsync(cancellationToken);
        }

        private IQueryable<ProjectContractChangeListItemDto> BuildListQuery()
        {
            return from change in _db.ProjectContractChanges.AsNoTracking()
                   join contract in _db.ProjectContracts.AsNoTracking() on change.ProjectContractId equals contract.Id
                   join project in _db.Projects.AsNoTracking() on contract.ProjectId equals project.Id
                   join contractType in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == ContractTypeCodeType) on contract.ContractTypeCode equals contractType.Code
                   join changeType in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == ChangeTypeCodeType) on change.ChangeTypeCode equals changeType.Code
                   join currency in _db.Currencies.AsNoTracking() on contract.CurrencyId equals currency.Id into currencyJoin
                   from currency in currencyJoin.DefaultIfEmpty()
                   where change.DeletedAt == null && contract.DeletedAt == null
                   select new ProjectContractChangeListItemDto
                   {
                       Id = change.Id,
                       ProjectContractId = change.ProjectContractId,
                       ProjectId = contract.ProjectId,
                       ProjectNo = project.ProjectNo,
                       ProjectNameCN = project.ProjectNameCN,
                       ContractNo = contract.ContractNo,
                       ContractName = contract.ContractName,
                       ContractTypeCode = contract.ContractTypeCode,
                       ContractTypeName = contractType.Name,
                       CurrencySymbol = currency != null ? currency.Symbol : null,
                       ChangeNo = change.ChangeNo,
                       ChangeTypeCode = change.ChangeTypeCode,
                       ChangeTypeName = changeType.Name,
                       ChangeDate = change.ChangeDate,
                       ChangeAmount = change.ChangeAmount,
                       SignedChangeAmount = change.ChangeTypeCode == "DEDUCT" ? -change.ChangeAmount : change.ChangeAmount,
                       OriginalContractAmount = change.OriginalContractAmount,
                       NewContractAmount = change.NewContractAmount,
                       HasChangeApplication = change.HasChangeApplication,
                       Description = change.Description,
                       IsActive = change.IsActive,
                       CreatedAt = change.CreatedAt,
                       UpdatedAt = change.UpdatedAt
                   };
        }

        private static string GetChangeNumberPrefix(string? changeNo)
        {
            if (string.IsNullOrWhiteSpace(changeNo))
            {
                return string.Empty;
            }

            var value = changeNo.Trim();
            var index = value.Length - 1;
            while (index >= 0 && char.IsDigit(value[index]))
            {
                index--;
            }

            return value[..(index + 1)];
        }

        private static int GetChangeNumberSequence(string? changeNo)
        {
            if (string.IsNullOrWhiteSpace(changeNo))
            {
                return int.MaxValue;
            }

            var value = changeNo.Trim();
            var index = value.Length - 1;
            while (index >= 0 && char.IsDigit(value[index]))
            {
                index--;
            }

            var numericPart = value[(index + 1)..];
            return int.TryParse(numericPart, out var sequence)
                ? sequence
                : int.MaxValue;
        }

        private async Task ValidateAsync(ProjectContractChangeEditDto input, int? currentId, CancellationToken cancellationToken)
        {
            if (!await _db.ProjectContracts.AnyAsync(x => x.Id == input.ProjectContractId && x.DeletedAt == null, cancellationToken))
            {
                throw new InvalidOperationException("合約資料不存在。");
            }

            if (string.IsNullOrWhiteSpace(input.ChangeNo))
            {
                throw new InvalidOperationException("請輸入變更編號。");
            }

            if (string.IsNullOrWhiteSpace(input.ChangeTypeCode))
            {
                throw new InvalidOperationException("請選擇變更類型。");
            }

            if (!await _db.CommonCodes.AnyAsync(x => x.CodeType == ChangeTypeCodeType && x.Code == input.ChangeTypeCode && x.IsActive, cancellationToken))
            {
                throw new InvalidOperationException("變更類型代碼不存在或未啟用。");
            }

            if (!input.ChangeDate.HasValue)
            {
                throw new InvalidOperationException("請選擇變更日期。");
            }

            if (input.ChangeAmount < 0m)
            {
                throw new InvalidOperationException("變更金額不可小於 0。");
            }

            NumberRangeValidator.ThrowIfNegative(input.OriginalContractAmount, "變更前金額");
            NumberRangeValidator.ThrowIfNegative(input.NewContractAmount, "變更後金額");

            var normalizedChangeNo = input.ChangeNo.Trim();
            var duplicate = await _db.ProjectContractChanges.AnyAsync(x =>
                x.ProjectContractId == input.ProjectContractId &&
                x.ChangeNo == normalizedChangeNo &&
                x.DeletedAt == null &&
                (!currentId.HasValue || x.Id != currentId.Value), cancellationToken);
            if (duplicate)
            {
                throw new InvalidOperationException("同一份合約不可使用重複的變更編號。");
            }
        }

        private static void ApplyValues(ProjectContractChange entity, ProjectContractChangeEditDto input, int? currentEmployeeId, DateTime now, bool isCreate)
        {
            entity.ProjectContractId = input.ProjectContractId;
            entity.ChangeNo = input.ChangeNo.Trim();
            entity.ChangeTypeCode = input.ChangeTypeCode.Trim();
            entity.ChangeDate = input.ChangeDate;
            entity.ChangeAmount = input.ChangeAmount;
            entity.OriginalContractAmount = input.OriginalContractAmount;
            entity.NewContractAmount = input.NewContractAmount;
            entity.HasChangeApplication = input.HasChangeApplication;
            entity.Description = Clean(input.Description);
            entity.IsActive = input.IsActive;

            if (isCreate)
            {
                entity.CreatedById = currentEmployeeId;
                entity.CreatedAt = now;
            }
            else
            {
                entity.UpdatedById = currentEmployeeId;
                entity.UpdatedAt = now;
            }
        }

        private async Task RecalculateContractAmountsAsync(int projectContractId, int? currentEmployeeId, CancellationToken cancellationToken)
        {
            var contract = await _db.ProjectContracts
                .FirstOrDefaultAsync(x => x.Id == projectContractId && x.DeletedAt == null, cancellationToken);
            if (contract == null)
            {
                return;
            }

            var changes = await _db.ProjectContractChanges
                .Where(x => x.ProjectContractId == projectContractId && x.DeletedAt == null && x.IsActive)
                .OrderBy(x => x.ChangeDate ?? DateTime.MaxValue)
                .ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);

            var baseAmount = GetBaseContractAmount(contract.ContractAmount, contract.OriginalAmount, contract.TotalAmount, contract.TaxAmount, contract.FinalContractAmount, contract.ChangeAmount) ?? 0m;
            var runningAmount = baseAmount;
            var now = DateTime.UtcNow;

            foreach (var change in changes)
            {
                var signedAmount = GetSignedAmount(change.ChangeTypeCode, change.ChangeAmount);
                change.OriginalContractAmount = runningAmount;
                runningAmount += signedAmount;
                change.NewContractAmount = runningAmount;
                change.UpdatedById = currentEmployeeId;
                change.UpdatedAt = now;
            }

            contract.ChangeAmount = runningAmount - baseAmount;
            contract.FinalContractAmount = runningAmount;
            contract.TotalAmount = CalculateContractTotalAmount(contract.FinalContractAmount, contract.TaxAmount, contract.TotalAmount);
            contract.UpdatedById = currentEmployeeId;
            contract.UpdatedAt = now;
            await _db.SaveChangesAsync(cancellationToken);
        }

        private static decimal? GetBaseContractAmount(decimal? contractAmount, decimal? originalAmount, decimal? totalAmount, decimal? taxAmount, decimal? finalContractAmount = null, decimal? changeAmount = null)
        {
            if (contractAmount.HasValue)
            {
                return contractAmount.Value;
            }

            if (originalAmount.HasValue)
            {
                return originalAmount.Value;
            }

            if (finalContractAmount.HasValue)
            {
                return finalContractAmount.Value - (changeAmount ?? 0m);
            }

            if (totalAmount.HasValue)
            {
                return Math.Max(0m, totalAmount.Value - (taxAmount ?? 0m));
            }

            return null;
        }

        private static decimal? CalculateContractTotalAmount(decimal? finalContractAmount, decimal? taxAmount, decimal? fallbackTotalAmount)
        {
            return finalContractAmount.HasValue || taxAmount.HasValue
                ? (finalContractAmount ?? 0m) + (taxAmount ?? 0m)
                : fallbackTotalAmount;
        }

        private static decimal GetSignedAmount(string changeTypeCode, decimal changeAmount)
        {
            return changeTypeCode.Trim().ToUpperInvariant() switch
            {
                "DEDUCT" => -Math.Abs(changeAmount),
                "ADD" => Math.Abs(changeAmount),
                _ => changeAmount
            };
        }

        private static string? Clean(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
