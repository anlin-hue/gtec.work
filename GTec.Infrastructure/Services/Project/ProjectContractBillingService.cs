using GTec.Application.Common.Validation;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Project
{
    public class ProjectContractBillingService : IProjectContractBillingService
    {
        private const string ContractTypeCodeType = "PROJECT_CONTRACT_TYPE";
        private const string BillingStatusCodeType = "PROJECT_CONTRACT_BILLING_STATUS";
        private const string OwnerContractTypeCode = "OWNER";
        private readonly ApplicationDbContext _db;

        public ProjectContractBillingService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IReadOnlyList<ProjectContractBillingListItemDto>> GetListByContractIdAsync(int projectContractId, CancellationToken cancellationToken = default)
        {
            return await BuildListQuery()
                .Where(x => x.ProjectContractId == projectContractId)
                .OrderByDescending(x => x.BillingDate)
                .ThenByDescending(x => x.BillingPeriodNo)
                .ThenByDescending(x => x.Id)
                .ToListAsync(cancellationToken);
        }

        public async Task<ProjectContractBillingListItemDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            return await BuildListQuery().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        }

        public async Task<IReadOnlyList<ProjectContractBillingListItemDto>> GetEffectiveListByProjectIdAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var effectiveBillingStatusCodes = ProjectAmountSummaryRuleCodes.EffectiveBillingStatusCodes;

            return await BuildListQuery(onlyEffectiveContracts: true)
                .Where(x => x.ProjectId == projectId
                    && x.IsActive
                    && effectiveBillingStatusCodes.Contains(x.BillingStatusCode))
                .OrderByDescending(x => x.BillingDate)
                .ThenByDescending(x => x.BillingPeriodNo)
                .ThenByDescending(x => x.Id)
                .ToListAsync(cancellationToken);
        }

        public async Task<ProjectContractBillingEditDto> GetForCreateAsync(int projectContractId, CancellationToken cancellationToken = default)
        {
            var contract = await _db.ProjectContracts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == projectContractId && x.DeletedAt == null, cancellationToken);
            if (contract == null)
            {
                throw new KeyNotFoundException("找不到指定的合約資料。");
            }

            EnsureOwnerContract(contract.ContractTypeCode);

            var nextPeriodNo = await _db.ProjectContractBillings.AsNoTracking()
                .Where(x => x.ProjectContractId == projectContractId && x.DeletedAt == null)
                .Select(x => x.BillingPeriodNo ?? 0)
                .DefaultIfEmpty()
                .MaxAsync(cancellationToken) + 1;

            return new ProjectContractBillingEditDto
            {
                ProjectContractId = projectContractId,
                BillingPeriodNo = nextPeriodNo,
                BillingDate = DateTime.Today,
                BillingStatusCode = "DRAFT",
                IsActive = true
            };
        }

        public async Task<ProjectContractBillingEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var entity = await _db.ProjectContractBillings.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的上包請款 / 計價資料。");
            }

            var contract = await _db.ProjectContracts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == entity.ProjectContractId && x.DeletedAt == null, cancellationToken);
            if (contract == null)
            {
                throw new KeyNotFoundException("找不到指定的合約資料。");
            }

            EnsureOwnerContract(contract.ContractTypeCode);

            return new ProjectContractBillingEditDto
            {
                Id = entity.Id,
                ProjectContractId = entity.ProjectContractId,
                BillingNo = entity.BillingNo,
                BillingDate = entity.BillingDate,
                BillingPeriodNo = entity.BillingPeriodNo,
                BillingName = entity.BillingName,
                BillingAmount = entity.BillingAmount,
                TaxAmount = entity.TaxAmount,
                TotalAmount = entity.TotalAmount,
                InvoiceNo = entity.InvoiceNo,
                InvoiceDate = entity.InvoiceDate,
                InvoiceAmount = entity.InvoiceAmount,
                RetentionAmount = entity.RetentionAmount,
                BillingStatusCode = entity.BillingStatusCode,
                ExpectedPaymentDate = entity.ExpectedPaymentDate,
                ActualPaymentDate = entity.ActualPaymentDate,
                NextBillingDate = entity.NextBillingDate,
                Description = entity.Description,
                IsActive = entity.IsActive
            };
        }

        public async Task<int> CreateAsync(ProjectContractBillingEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            await ValidateAsync(input, null, cancellationToken);

            var now = DateTime.UtcNow;
            var entity = new ProjectContractBilling();
            ApplyValues(entity, input, currentEmployeeId, now, isCreate: true);
            _db.ProjectContractBillings.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            await RecalculateContractBillingSummaryAsync(input.ProjectContractId, currentEmployeeId, cancellationToken);
            return entity.Id;
        }

        public async Task UpdateAsync(ProjectContractBillingEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            if (!input.Id.HasValue)
            {
                throw new InvalidOperationException("缺少上包請款 / 計價識別碼。");
            }

            var entity = await _db.ProjectContractBillings
                .FirstOrDefaultAsync(x => x.Id == input.Id.Value && x.DeletedAt == null, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的上包請款 / 計價資料。");
            }

            await ValidateAsync(input, entity.Id, cancellationToken);

            var oldContractId = entity.ProjectContractId;
            var now = DateTime.UtcNow;
            ApplyValues(entity, input, currentEmployeeId, now, isCreate: false);
            await _db.SaveChangesAsync(cancellationToken);

            await RecalculateContractBillingSummaryAsync(input.ProjectContractId, currentEmployeeId, cancellationToken);
            if (oldContractId != input.ProjectContractId)
            {
                await RecalculateContractBillingSummaryAsync(oldContractId, currentEmployeeId, cancellationToken);
            }
        }

        public async Task DeleteAsync(int id, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var entity = await _db.ProjectContractBillings
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的上包請款 / 計價資料。");
            }

            var projectContractId = entity.ProjectContractId;
            var contract = await _db.ProjectContracts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == projectContractId && x.DeletedAt == null, cancellationToken);
            if (contract == null)
            {
                throw new KeyNotFoundException("找不到指定的合約資料。");
            }

            EnsureOwnerContract(contract.ContractTypeCode);

            entity.IsActive = false;
            entity.DeletedById = currentEmployeeId;
            entity.DeletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            await RecalculateContractBillingSummaryAsync(projectContractId, currentEmployeeId, cancellationToken);
        }

        public async Task<IReadOnlyList<LookupOptionDto>> GetBillingStatusOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.CommonCodes.AsNoTracking()
                .Where(x => x.CodeType == BillingStatusCodeType && x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Code)
                .Select(x => new LookupOptionDto { Id = x.Id, Code = x.Code, Name = x.Name })
                .ToListAsync(cancellationToken);
        }

        private IQueryable<ProjectContractBillingListItemDto> BuildListQuery(bool onlyEffectiveContracts = false)
        {
            return from billing in _db.ProjectContractBillings.AsNoTracking()
                   join contract in _db.ProjectContracts.AsNoTracking() on billing.ProjectContractId equals contract.Id
                   join project in _db.Projects.AsNoTracking() on contract.ProjectId equals project.Id
                   join contractType in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == ContractTypeCodeType) on contract.ContractTypeCode equals contractType.Code
                   join billingStatus in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == BillingStatusCodeType) on billing.BillingStatusCode equals billingStatus.Code
                   join currency in _db.Currencies.AsNoTracking() on contract.CurrencyId equals currency.Id into currencyJoin
                   from currency in currencyJoin.DefaultIfEmpty()
                   where billing.DeletedAt == null
                       && contract.DeletedAt == null
                       && contract.ContractTypeCode == OwnerContractTypeCode
                       && (!onlyEffectiveContracts || (contract.IsActive && ProjectAmountSummaryRuleCodes.EffectiveContractStatusCodes.Contains(contract.ContractStatusCode)))
                   select new ProjectContractBillingListItemDto
                   {
                       Id = billing.Id,
                       ProjectContractId = billing.ProjectContractId,
                       ProjectId = contract.ProjectId,
                       ProjectNo = project.ProjectNo,
                       ProjectNameCN = project.ProjectNameCN,
                       ContractNo = contract.ContractNo,
                       ContractName = contract.ContractName,
                       ContractTypeCode = contract.ContractTypeCode,
                       ContractTypeName = contractType.Name,
                       CurrencySymbol = currency != null ? currency.Symbol : null,
                       BillingNo = billing.BillingNo,
                       BillingDate = billing.BillingDate,
                       BillingPeriodNo = billing.BillingPeriodNo,
                       BillingName = billing.BillingName,
                       BillingAmount = billing.BillingAmount,
                       TaxAmount = billing.TaxAmount,
                       TotalAmount = billing.TotalAmount,
                       InvoiceNo = billing.InvoiceNo,
                       InvoiceDate = billing.InvoiceDate,
                       InvoiceAmount = billing.InvoiceAmount,
                       RetentionAmount = billing.RetentionAmount,
                       BillingStatusCode = billing.BillingStatusCode,
                       BillingStatusName = billingStatus.Name,
                       ExpectedPaymentDate = billing.ExpectedPaymentDate,
                       ActualPaymentDate = billing.ActualPaymentDate,
                       NextBillingDate = billing.NextBillingDate,
                       Description = billing.Description,
                       IsActive = billing.IsActive,
                       CreatedAt = billing.CreatedAt,
                       UpdatedAt = billing.UpdatedAt
                   };
        }

        private async Task ValidateAsync(ProjectContractBillingEditDto input, int? currentId, CancellationToken cancellationToken)
        {
            var contract = await _db.ProjectContracts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == input.ProjectContractId && x.DeletedAt == null, cancellationToken);
            if (contract == null)
            {
                throw new InvalidOperationException("合約資料不存在。");
            }

            EnsureOwnerContract(contract.ContractTypeCode);

            if (string.IsNullOrWhiteSpace(input.BillingNo))
            {
                throw new InvalidOperationException("請輸入上包請款編號。");
            }

            if (string.IsNullOrWhiteSpace(input.BillingName))
            {
                throw new InvalidOperationException("請輸入上包請款名稱。");
            }

            if (string.IsNullOrWhiteSpace(input.BillingStatusCode))
            {
                throw new InvalidOperationException("請選擇上包請款狀態。");
            }

            if (!await _db.CommonCodes.AnyAsync(x => x.CodeType == BillingStatusCodeType && x.Code == input.BillingStatusCode && x.IsActive, cancellationToken))
            {
                throw new InvalidOperationException("上包請款狀態代碼不存在或未啟用。");
            }

            if (input.BillingAmount < 0m)
            {
                throw new InvalidOperationException("上包請款金額不可小於 0。");
            }

            if (input.TaxAmount.HasValue && input.TaxAmount.Value < 0m)
            {
                throw new InvalidOperationException("稅額不可小於 0。");
            }

            if (input.TotalAmount.HasValue && input.TotalAmount.Value < 0m)
            {
                throw new InvalidOperationException("含稅總額不可小於 0。");
            }

            if (input.InvoiceAmount.HasValue && input.InvoiceAmount.Value < 0m)
            {
                throw new InvalidOperationException("發票金額不可小於 0。");
            }

            if (input.RetentionAmount.HasValue && input.RetentionAmount.Value < 0m)
            {
                throw new InvalidOperationException("保留款不可小於 0。");
            }

            NumberRangeValidator.ThrowIfNegative(input.BillingPeriodNo, "請款期別");

            var normalizedBillingNo = input.BillingNo.Trim();
            var duplicate = await _db.ProjectContractBillings.AnyAsync(x =>
                x.ProjectContractId == input.ProjectContractId &&
                x.BillingNo == normalizedBillingNo &&
                x.DeletedAt == null &&
                (!currentId.HasValue || x.Id != currentId.Value), cancellationToken);
            if (duplicate)
            {
                throw new InvalidOperationException("同一份上包合約不可使用重複的請款編號。");
            }
        }

        private static void ApplyValues(ProjectContractBilling entity, ProjectContractBillingEditDto input, int? currentEmployeeId, DateTime now, bool isCreate)
        {
            entity.ProjectContractId = input.ProjectContractId;
            entity.BillingNo = input.BillingNo.Trim();
            entity.BillingDate = input.BillingDate;
            entity.BillingPeriodNo = input.BillingPeriodNo;
            entity.BillingName = input.BillingName.Trim();
            entity.BillingAmount = input.BillingAmount;
            entity.TaxAmount = input.TaxAmount;
            entity.TotalAmount = input.TotalAmount ?? input.BillingAmount + (input.TaxAmount ?? 0m);
            entity.InvoiceNo = Clean(input.InvoiceNo);
            entity.InvoiceDate = input.InvoiceDate;
            entity.InvoiceAmount = input.InvoiceAmount;
            entity.RetentionAmount = input.RetentionAmount;
            entity.BillingStatusCode = input.BillingStatusCode.Trim();
            entity.ExpectedPaymentDate = input.ExpectedPaymentDate;
            entity.ActualPaymentDate = input.ActualPaymentDate;
            entity.NextBillingDate = input.NextBillingDate;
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

        private async Task RecalculateContractBillingSummaryAsync(int projectContractId, int? currentEmployeeId, CancellationToken cancellationToken)
        {
            var contract = await _db.ProjectContracts
                .FirstOrDefaultAsync(x => x.Id == projectContractId && x.DeletedAt == null, cancellationToken);
            if (contract == null)
            {
                return;
            }

            var billings = await _db.ProjectContractBillings
                .Where(x => x.ProjectContractId == projectContractId && x.DeletedAt == null && x.IsActive)
                .ToListAsync(cancellationToken);

            var effectiveBillings = billings
                .Where(x => ProjectAmountSummaryRules.IsEffectiveBilling(x.BillingStatusCode))
                .ToList();

            var billedAmount = effectiveBillings.Sum(x => x.TotalAmount ?? x.BillingAmount);
            var invoiceCount = effectiveBillings.Count(x => !string.IsNullOrWhiteSpace(x.InvoiceNo) || x.InvoiceAmount.HasValue || x.InvoiceDate.HasValue);
            var billingPeriodCount = effectiveBillings.Select(x => x.BillingPeriodNo).Where(x => x.HasValue).Select(x => x!.Value).Distinct().Count();
            var finalContractAmount = contract.FinalContractAmount ?? contract.ContractAmount ?? contract.TotalAmount ?? contract.OriginalAmount ?? 0m;

            contract.BilledAmount = billedAmount;
            contract.BillingPercent = finalContractAmount > 0m ? Math.Round(billedAmount / finalContractAmount * 100m, 2) : 0m;
            contract.InvoiceCount = invoiceCount;
            contract.BillingPeriodCount = billingPeriodCount > 0 ? billingPeriodCount : effectiveBillings.Count;
            contract.NextBillingDate = effectiveBillings.Where(x => x.NextBillingDate.HasValue).OrderByDescending(x => x.NextBillingDate).Select(x => x.NextBillingDate).FirstOrDefault();
            contract.ValuationDate = effectiveBillings.Where(x => x.BillingDate.HasValue).OrderByDescending(x => x.BillingDate).Select(x => x.BillingDate).FirstOrDefault();
            contract.UpdatedById = currentEmployeeId;
            contract.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        private static void EnsureOwnerContract(string? contractTypeCode)
        {
            if (!string.Equals(contractTypeCode, OwnerContractTypeCode, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("只有上包合約可以建立或維護上包請款 / 計價紀錄。");
            }
        }

        private static string? Clean(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
