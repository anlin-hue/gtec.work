using GTec.Application.Common.Validation;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Project
{
    public class ProjectContractValuationService : IProjectContractValuationService
    {
        private const string ContractTypeCodeType = "PROJECT_CONTRACT_TYPE";
        private const string ValuationStatusCodeType = "PROJECT_CONTRACT_VALUATION_STATUS";
        private const string SubcontractContractTypeCode = "SUBCONTRACT";
        private readonly ApplicationDbContext _db;

        public ProjectContractValuationService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IReadOnlyList<ProjectContractValuationListItemDto>> GetListByContractIdAsync(int projectContractId, CancellationToken cancellationToken = default)
        {
            return await BuildListQuery()
                .Where(x => x.ProjectContractId == projectContractId)
                .OrderBy(x => x.ValuationPeriodNo.HasValue ? 0 : 1)
                .ThenBy(x => x.ValuationPeriodNo)
                .ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);
        }

        public async Task<ProjectContractValuationListItemDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            return await BuildListQuery().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        }

        public async Task<bool> CanCreateNextAsync(int projectContractId, CancellationToken cancellationToken = default)
        {
            var contractStatus = await _db.ProjectContracts.AsNoTracking()
                .Where(x => x.Id == projectContractId && x.DeletedAt == null)
                .Select(x => x.ContractStatusCode)
                .FirstOrDefaultAsync(cancellationToken);
            if (string.Equals(contractStatus, "COMPLETED", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var latest = await _db.ProjectContractValuations.AsNoTracking()
                .Where(x => x.ProjectContractId == projectContractId
                    && x.DeletedAt == null
                    && x.IsActive
                    && x.ValuationStatusCode != "CANCELLED")
                .OrderByDescending(x => x.ValuationPeriodNo ?? 0)
                .ThenByDescending(x => x.Id)
                .Select(x => x.ValuationStatusCode)
                .FirstOrDefaultAsync(cancellationToken);

            if (string.IsNullOrWhiteSpace(latest))
            {
                return true;
            }

            return string.Equals(latest, "APPROVED", StringComparison.OrdinalIgnoreCase)
                || string.Equals(latest, "PAYABLE", StringComparison.OrdinalIgnoreCase)
                || string.Equals(latest, "PAID", StringComparison.OrdinalIgnoreCase);
        }

        public async Task<IReadOnlyList<ProjectContractValuationListItemDto>> GetEffectiveListByProjectIdAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var effectiveValuationStatusCodes = ProjectAmountSummaryRuleCodes.EffectiveValuationStatusCodes;

            return await BuildListQuery(onlyEffectiveContracts: true)
                .Where(x => x.ProjectId == projectId
                    && x.IsActive
                    && effectiveValuationStatusCodes.Contains(x.ValuationStatusCode))
                .OrderByDescending(x => x.ValuationDate)
                .ThenByDescending(x => x.ValuationPeriodNo)
                .ThenByDescending(x => x.Id)
                .ToListAsync(cancellationToken);
        }

        public async Task<ProjectContractValuationEditDto> GetForCreateAsync(int projectContractId, CancellationToken cancellationToken = default)
        {
            var contract = await _db.ProjectContracts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == projectContractId && x.DeletedAt == null, cancellationToken);
            if (contract == null)
            {
                throw new KeyNotFoundException("找不到指定的合約資料。");
            }

            EnsureSubcontract(contract.ContractTypeCode);

            if (!await CanCreateNextAsync(projectContractId, cancellationToken))
            {
                throw new InvalidOperationException("前一期下包估驗尚未核准；須至少為已核准、待付款或已付款，才能建立下一期估驗。");
            }

            var currency = contract.CurrencyId.HasValue
                ? await _db.Currencies.AsNoTracking().FirstOrDefaultAsync(x => x.Id == contract.CurrencyId.Value, cancellationToken)
                : null;
            var currencyCode = currency?.CurrencyCode ?? "TWD";
            var currencyDecimalPlaces = currency?.DecimalPlaces ?? 0;

            var nextPeriodNo = await _db.ProjectContractValuations.AsNoTracking()
                .Where(x => x.ProjectContractId == projectContractId && x.DeletedAt == null)
                .Select(x => x.ValuationPeriodNo ?? 0)
                .DefaultIfEmpty()
                .MaxAsync(cancellationToken) + 1;

            var originalAmount = contract.OriginalAmount ?? contract.ContractAmount ?? contract.TotalAmount ?? 0m;
            var changeAmount = contract.ChangeAmount ?? 0m;
            var additionAmount = changeAmount > 0m ? changeAmount : 0m;
            var reductionAmount = changeAmount < 0m ? Math.Abs(changeAmount) : 0m;
            var revisedAmount = contract.FinalContractAmount ?? (originalAmount + additionAmount - reductionAmount);

            return new ProjectContractValuationEditDto
            {
                ProjectContractId = projectContractId,
                CurrencyCode = currencyCode,
                CurrencyDecimalPlaces = currencyDecimalPlaces,
                ValuationPeriodNo = nextPeriodNo,
                ValuationDate = GetTaipeiToday(),
                ValuationStatusCode = "DRAFT",
                TaxRate = 5m,
                OriginalContractAmountSnapshot = originalAmount,
                AdditionAmountSnapshot = additionAmount,
                ReductionAmountSnapshot = reductionAmount,
                RevisedContractAmountSnapshot = revisedAmount,
                IsActive = true
            };
        }

        public async Task<ProjectContractValuationEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var entity = await _db.ProjectContractValuations.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的下包估驗 / 計價資料。");
            }

            var contract = await _db.ProjectContracts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == entity.ProjectContractId && x.DeletedAt == null, cancellationToken);
            if (contract == null)
            {
                throw new KeyNotFoundException("找不到指定的合約資料。");
            }

            EnsureSubcontract(contract.ContractTypeCode);

            if (!CanEditValuation(entity.ValuationStatusCode))
            {
                throw new InvalidOperationException("估驗已核准、待付款、已付款或已取消後不可再編輯；如已核准但尚未付款且內容有誤，請使用「作廢估驗」後重新建立。 ");
            }

            var currency = contract.CurrencyId.HasValue
                ? await _db.Currencies.AsNoTracking().FirstOrDefaultAsync(x => x.Id == contract.CurrencyId.Value, cancellationToken)
                : null;

            return new ProjectContractValuationEditDto
            {
                Id = entity.Id,
                ProjectContractId = entity.ProjectContractId,
                CurrencyCode = currency?.CurrencyCode ?? "TWD",
                CurrencyDecimalPlaces = currency?.DecimalPlaces ?? 0,
                ValuationNo = entity.ValuationNo,
                ValuationDate = entity.ValuationDate,
                ValuationPeriodNo = entity.ValuationPeriodNo,
                ValuationName = entity.ValuationName,
                ValuationPeriodStartDate = entity.ValuationPeriodStartDate,
                ValuationPeriodEndDate = entity.ValuationPeriodEndDate,
                WorkCompletedDate = entity.WorkCompletedDate,
                IsFinalPayment = entity.IsFinalPayment,
                ProgressComplianceCode = entity.ProgressComplianceCode,
                QualityComplianceCode = entity.QualityComplianceCode,
                QuantityComplianceCode = entity.QuantityComplianceCode,
                IsPricedByValuationDetail = entity.IsPricedByValuationDetail,
                InspectionResultDescription = entity.InspectionResultDescription,
                TaxRate = entity.TaxRate,
                ValuationAmountExcludingTax = entity.ValuationAmountExcludingTax,
                ValuationTaxAmount = entity.ValuationTaxAmount,
                AdvancePaymentDeductionAmount = entity.AdvancePaymentDeductionAmount,
                WithholdingAmount = entity.WithholdingAmount,
                OriginalContractAmountSnapshot = entity.OriginalContractAmountSnapshot,
                AdditionAmountSnapshot = entity.AdditionAmountSnapshot,
                ReductionAmountSnapshot = entity.ReductionAmountSnapshot,
                RevisedContractAmountSnapshot = entity.RevisedContractAmountSnapshot,
                AdvancePaymentPercentSnapshot = entity.AdvancePaymentPercentSnapshot,
                ProgressPaymentPercentSnapshot = entity.ProgressPaymentPercentSnapshot,
                InstallationPaymentPercentSnapshot = entity.InstallationPaymentPercentSnapshot,
                FinalPaymentPercentSnapshot = entity.FinalPaymentPercentSnapshot,
                PaymentTermDaysSnapshot = entity.PaymentTermDaysSnapshot,
                PaymentMethodCode = entity.PaymentMethodCode,
                CheckIssueDate = entity.CheckIssueDate,
                CheckDueDate = entity.CheckDueDate,
                BankAccountLastDigits = entity.BankAccountLastDigits,
                PaymentReferenceNo = entity.PaymentReferenceNo,
                PaymentMethodDescription = entity.PaymentMethodDescription,
                ValuationAmount = entity.ValuationAmount,
                DeductionAmount = entity.DeductionAmount,
                RetentionAmount = entity.RetentionAmount,
                PayableAmount = entity.PayableAmount,
                PaidAmount = entity.PaidAmount,
                PaymentDate = entity.PaymentDate,
                ValuationStatusCode = entity.ValuationStatusCode,
                Description = entity.Description,
                IsActive = entity.IsActive
            };
        }

        public async Task<int> CreateAsync(ProjectContractValuationEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var contractStatus = await _db.ProjectContracts.AsNoTracking()
                .Where(x => x.Id == input.ProjectContractId && x.DeletedAt == null)
                .Select(x => x.ContractStatusCode)
                .FirstOrDefaultAsync(cancellationToken);
            if (string.Equals(contractStatus, "COMPLETED", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("已結案合約不可再新增估驗。");
            }

            if (!await CanCreateNextAsync(input.ProjectContractId, cancellationToken))
            {
                throw new InvalidOperationException("前一期下包估驗尚未核准；須至少為已核准、待付款或已付款，才能建立下一期估驗。");
            }

            await ApplyContractSnapshotAsync(input, cancellationToken);
            input.ValuationPeriodNo = await GetNextPeriodNoAsync(input.ProjectContractId, cancellationToken);
            await NormalizeCalculatedAmountsAsync(input, cancellationToken);
            await ValidateAsync(input, null, cancellationToken);

            var now = DateTime.UtcNow;
            var entity = new ProjectContractValuation();
            ApplyValues(entity, input, currentEmployeeId, now, isCreate: true);
            _db.ProjectContractValuations.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            await RecalculateContractValuationSummaryAsync(input.ProjectContractId, currentEmployeeId, cancellationToken);
            return entity.Id;
        }

        public async Task UpdateAsync(ProjectContractValuationEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            if (!input.Id.HasValue)
            {
                throw new InvalidOperationException("缺少下包估驗 / 計價識別碼。");
            }

            var entity = await _db.ProjectContractValuations
                .FirstOrDefaultAsync(x => x.Id == input.Id.Value && x.DeletedAt == null, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的下包估驗 / 計價資料。");
            }
            var contractStatus = await _db.ProjectContracts.AsNoTracking()
                .Where(x => x.Id == entity.ProjectContractId && x.DeletedAt == null)
                .Select(x => x.ContractStatusCode)
                .FirstOrDefaultAsync(cancellationToken);
            if (string.Equals(contractStatus, "COMPLETED", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("已結案合約不可再編輯估驗。");
            }
            if (!CanEditValuation(entity.ValuationStatusCode))
            {
                throw new InvalidOperationException("估驗已核准、待付款、已付款或已取消後不可再編輯；如已核准但尚未付款且內容有誤，請使用「作廢估驗」後重新建立。");
            }

            input.ProjectContractId = entity.ProjectContractId;
            input.ValuationPeriodNo = entity.ValuationPeriodNo;
            input.OriginalContractAmountSnapshot = entity.OriginalContractAmountSnapshot;
            input.AdditionAmountSnapshot = entity.AdditionAmountSnapshot;
            input.ReductionAmountSnapshot = entity.ReductionAmountSnapshot;
            input.RevisedContractAmountSnapshot = entity.RevisedContractAmountSnapshot;
            input.AdvancePaymentPercentSnapshot = entity.AdvancePaymentPercentSnapshot;
            input.ProgressPaymentPercentSnapshot = entity.ProgressPaymentPercentSnapshot;
            input.InstallationPaymentPercentSnapshot = entity.InstallationPaymentPercentSnapshot;
            input.FinalPaymentPercentSnapshot = entity.FinalPaymentPercentSnapshot;
            input.PaymentTermDaysSnapshot = entity.PaymentTermDaysSnapshot;

            await NormalizeCalculatedAmountsAsync(input, cancellationToken);
            await ValidateAsync(input, entity.Id, cancellationToken);

            var oldContractId = entity.ProjectContractId;
            var now = DateTime.UtcNow;
            ApplyValues(entity, input, currentEmployeeId, now, isCreate: false);
            await _db.SaveChangesAsync(cancellationToken);

            await RecalculateContractValuationSummaryAsync(input.ProjectContractId, currentEmployeeId, cancellationToken);
            if (oldContractId != input.ProjectContractId)
            {
                await RecalculateContractValuationSummaryAsync(oldContractId, currentEmployeeId, cancellationToken);
            }
        }

        public async Task DeleteAsync(int id, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var entity = await _db.ProjectContractValuations
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的下包估驗 / 計價資料。");
            }

            var projectContractId = entity.ProjectContractId;
            var contract = await _db.ProjectContracts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == projectContractId && x.DeletedAt == null, cancellationToken);
            if (contract == null)
            {
                throw new KeyNotFoundException("找不到指定的合約資料。");
            }
            if (string.Equals(contract.ContractStatusCode, "COMPLETED", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("已結案合約不可再刪除估驗。");
            }

            EnsureSubcontract(contract.ContractTypeCode);

            if (!string.Equals(entity.ValuationStatusCode, "DRAFT", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("只有草稿估驗可以刪除；已送審或已核准資料必須保留流程紀錄。");
            }

            entity.IsActive = false;
            entity.DeletedById = currentEmployeeId;
            entity.DeletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            await RecalculateContractValuationSummaryAsync(projectContractId, currentEmployeeId, cancellationToken);
        }

        public async Task CancelApprovedAsync(int id, string reason, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                throw new InvalidOperationException("請輸入作廢原因。");
            }

            var entity = await _db.ProjectContractValuations
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的下包估驗 / 計價資料。");
            }

            var contract = await _db.ProjectContracts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == entity.ProjectContractId && x.DeletedAt == null, cancellationToken);
            if (contract == null)
            {
                throw new KeyNotFoundException("找不到指定的合約資料。");
            }
            if (string.Equals(contract.ContractStatusCode, "COMPLETED", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("已結案合約不可作廢估驗。");
            }

            EnsureSubcontract(contract.ContractTypeCode);

            var oldStatus = entity.ValuationStatusCode;
            var canCancel = string.Equals(oldStatus, "APPROVED", StringComparison.OrdinalIgnoreCase)
                || string.Equals(oldStatus, "PAYABLE", StringComparison.OrdinalIgnoreCase);
            if (!canCancel)
            {
                throw new InvalidOperationException("只有已核准且尚未付款的估驗可以作廢。");
            }
            if ((entity.PaidAmount ?? 0m) > 0m || entity.PaymentDate.HasValue)
            {
                throw new InvalidOperationException("此估驗已有付款紀錄，不可作廢；請改走付款沖銷或後續調整流程。");
            }

            entity.ValuationStatusCode = "CANCELLED";
            entity.IsActive = false;
            entity.UpdatedById = currentEmployeeId;
            entity.UpdatedAt = DateTime.UtcNow;

            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PROJECT_CONTRACT_VALUATION",
                DocId = entity.Id,
                OldStatus = oldStatus,
                NewStatus = "CANCELLED",
                Action = "Cancel",
                StepName = "下包估驗",
                ChangedById = currentEmployeeId?.ToString(),
                ChangedAt = DateTime.UtcNow,
                Remark = reason.Trim()
            });

            await _db.SaveChangesAsync(cancellationToken);
            await RecalculateContractValuationSummaryAsync(entity.ProjectContractId, currentEmployeeId, cancellationToken);
        }

        public async Task<IReadOnlyList<LookupOptionDto>> GetValuationStatusOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.CommonCodes.AsNoTracking()
                .Where(x => x.CodeType == ValuationStatusCodeType && x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Code)
                .Select(x => new LookupOptionDto { Id = x.Id, Code = x.Code, Name = x.Name })
                .ToListAsync(cancellationToken);
        }

        private IQueryable<ProjectContractValuationListItemDto> BuildListQuery(bool onlyEffectiveContracts = false)
        {
            return from valuation in _db.ProjectContractValuations.AsNoTracking()
                   join contract in _db.ProjectContracts.AsNoTracking() on valuation.ProjectContractId equals contract.Id
                   join project in _db.Projects.AsNoTracking() on contract.ProjectId equals project.Id
                   join contractType in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == ContractTypeCodeType) on contract.ContractTypeCode equals contractType.Code
                   join valuationStatus in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == ValuationStatusCodeType) on valuation.ValuationStatusCode equals valuationStatus.Code
                   join legacyVendor in _db.Vendors.AsNoTracking() on contract.VendorId equals legacyVendor.Id into legacyVendorJoin
                   from legacyVendor in legacyVendorJoin.DefaultIfEmpty()
                   join contractVendor in _db.Vendors.AsNoTracking() on contract.ContractVendorId equals contractVendor.Id into contractVendorJoin
                   from contractVendor in contractVendorJoin.DefaultIfEmpty()
                   join currency in _db.Currencies.AsNoTracking() on contract.CurrencyId equals currency.Id into currencyJoin
                   from currency in currencyJoin.DefaultIfEmpty()
                   where valuation.DeletedAt == null
                       && contract.DeletedAt == null
                       && contract.ContractTypeCode == SubcontractContractTypeCode
                       && (!onlyEffectiveContracts || (contract.IsActive && ProjectAmountSummaryRuleCodes.EffectiveContractStatusCodes.Contains(contract.ContractStatusCode)))
                   select new ProjectContractValuationListItemDto
                   {
                       Id = valuation.Id,
                       ProjectContractId = valuation.ProjectContractId,
                       ProjectId = contract.ProjectId,
                       ProjectNo = project.ProjectNo,
                       ProjectNameCN = project.ProjectNameCN,
                       ContractNo = contract.ContractNo,
                       ContractName = contract.ContractName,
                       ContractVendorName = contractVendor != null ? contractVendor.VendorName : (legacyVendor != null ? legacyVendor.VendorName : null),
                       ContractTypeCode = contract.ContractTypeCode,
                       ContractTypeName = contractType.Name,
                       CurrencySymbol = currency != null ? currency.Symbol : null,
                       CurrencyCode = currency != null ? currency.CurrencyCode : "TWD",
                       CurrencyDecimalPlaces = currency != null ? currency.DecimalPlaces : 0,
                       ValuationNo = valuation.ValuationNo,
                       ValuationDate = valuation.ValuationDate,
                       ValuationPeriodNo = valuation.ValuationPeriodNo,
                       ValuationName = valuation.ValuationName,
                       ValuationPeriodStartDate = valuation.ValuationPeriodStartDate,
                       ValuationPeriodEndDate = valuation.ValuationPeriodEndDate,
                       WorkCompletedDate = valuation.WorkCompletedDate,
                       IsFinalPayment = valuation.IsFinalPayment,
                       ProgressComplianceCode = valuation.ProgressComplianceCode,
                       QualityComplianceCode = valuation.QualityComplianceCode,
                       QuantityComplianceCode = valuation.QuantityComplianceCode,
                       IsPricedByValuationDetail = valuation.IsPricedByValuationDetail,
                       InspectionResultDescription = valuation.InspectionResultDescription,
                       TaxRate = valuation.TaxRate,
                       ValuationAmountExcludingTax = valuation.ValuationAmountExcludingTax,
                       ValuationTaxAmount = valuation.ValuationTaxAmount,
                       AdvancePaymentDeductionAmount = valuation.AdvancePaymentDeductionAmount,
                       WithholdingAmount = valuation.WithholdingAmount,
                       OriginalContractAmountSnapshot = valuation.OriginalContractAmountSnapshot.HasValue && valuation.OriginalContractAmountSnapshot.Value != 0m
                           ? valuation.OriginalContractAmountSnapshot
                           : (contract.OriginalAmount ?? contract.ContractAmount ?? contract.TotalAmount ?? 0m),
                       AdditionAmountSnapshot = valuation.AdditionAmountSnapshot.HasValue
                           ? valuation.AdditionAmountSnapshot
                           : ((contract.ChangeAmount ?? 0m) > 0m ? contract.ChangeAmount : 0m),
                       ReductionAmountSnapshot = valuation.ReductionAmountSnapshot.HasValue
                           ? valuation.ReductionAmountSnapshot
                           : ((contract.ChangeAmount ?? 0m) < 0m ? -(contract.ChangeAmount ?? 0m) : 0m),
                       RevisedContractAmountSnapshot = valuation.RevisedContractAmountSnapshot.HasValue && valuation.RevisedContractAmountSnapshot.Value != 0m
                           ? valuation.RevisedContractAmountSnapshot
                           : (contract.FinalContractAmount
                              ?? ((contract.OriginalAmount ?? contract.ContractAmount ?? contract.TotalAmount ?? 0m)
                                  + ((contract.ChangeAmount ?? 0m) > 0m ? (contract.ChangeAmount ?? 0m) : 0m)
                                  - ((contract.ChangeAmount ?? 0m) < 0m ? -(contract.ChangeAmount ?? 0m) : 0m))),
                       AdvancePaymentPercentSnapshot = valuation.AdvancePaymentPercentSnapshot,
                       ProgressPaymentPercentSnapshot = valuation.ProgressPaymentPercentSnapshot,
                       InstallationPaymentPercentSnapshot = valuation.InstallationPaymentPercentSnapshot,
                       FinalPaymentPercentSnapshot = valuation.FinalPaymentPercentSnapshot,
                       PaymentTermDaysSnapshot = valuation.PaymentTermDaysSnapshot,
                       PaymentMethodCode = valuation.PaymentMethodCode,
                       CheckIssueDate = valuation.CheckIssueDate,
                       CheckDueDate = valuation.CheckDueDate,
                       BankAccountLastDigits = valuation.BankAccountLastDigits,
                       PaymentReferenceNo = valuation.PaymentReferenceNo,
                       PaymentMethodDescription = valuation.PaymentMethodDescription,
                       ValuationAmount = valuation.ValuationAmount,
                       DeductionAmount = valuation.DeductionAmount,
                       RetentionAmount = valuation.RetentionAmount,
                       PayableAmount = valuation.PayableAmount,
                       PaidAmount = valuation.PaidAmount,
                       PaymentDate = valuation.PaymentDate,
                       ValuationStatusCode = valuation.ValuationStatusCode,
                       ValuationStatusName = valuationStatus.Name,
                       Description = valuation.Description,
                       IsActive = valuation.IsActive,
                       CreatedAt = valuation.CreatedAt,
                       UpdatedAt = valuation.UpdatedAt
                   };
        }

        private async Task ValidateAsync(ProjectContractValuationEditDto input, int? currentId, CancellationToken cancellationToken)
        {
            var contract = await _db.ProjectContracts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == input.ProjectContractId && x.DeletedAt == null, cancellationToken);
            if (contract == null)
            {
                throw new InvalidOperationException("合約資料不存在。");
            }

            EnsureSubcontract(contract.ContractTypeCode);

            if (string.IsNullOrWhiteSpace(input.ValuationNo))
            {
                throw new InvalidOperationException("請輸入下包估驗編號。");
            }

            if (string.IsNullOrWhiteSpace(input.ValuationName))
            {
                throw new InvalidOperationException("請輸入下包估驗名稱。");
            }

            if (string.IsNullOrWhiteSpace(input.ValuationStatusCode))
            {
                throw new InvalidOperationException("請選擇下包估驗狀態。");
            }

            if (!await _db.CommonCodes.AnyAsync(x => x.CodeType == ValuationStatusCodeType && x.Code == input.ValuationStatusCode && x.IsActive, cancellationToken))
            {
                throw new InvalidOperationException("下包估驗狀態代碼不存在或未啟用。");
            }

            if (input.ValuationAmount < 0m)
            {
                throw new InvalidOperationException("估驗金額不可小於 0。");
            }

            if (!input.ValuationPeriodStartDate.HasValue)
            {
                throw new InvalidOperationException("請選擇估驗期間起日。");
            }

            if (!input.ValuationPeriodEndDate.HasValue)
            {
                throw new InvalidOperationException("請選擇估驗期間迄日。");
            }

            if (!input.WorkCompletedDate.HasValue)
            {
                throw new InvalidOperationException("請選擇本次估驗完成日期。");
            }

            if (input.ValuationPeriodStartDate > input.ValuationPeriodEndDate)
            {
                throw new InvalidOperationException("估驗期間起日不可晚於迄日。");
            }

            if (input.TaxRate < 0m || input.TaxRate > 100m)
            {
                throw new InvalidOperationException("稅率必須介於 0 至 100 之間。");
            }

            if (input.DeductionAmount.HasValue && input.DeductionAmount.Value < 0m)
            {
                throw new InvalidOperationException("扣款金額不可小於 0。");
            }

            if (input.RetentionAmount.HasValue && input.RetentionAmount.Value < 0m)
            {
                throw new InvalidOperationException("保留款不可小於 0。");
            }

            if (input.PayableAmount.HasValue && input.PayableAmount.Value < 0m)
            {
                throw new InvalidOperationException("應付金額不可小於 0。");
            }

            if (input.PaidAmount.HasValue && input.PaidAmount.Value < 0m)
            {
                throw new InvalidOperationException("已付金額不可小於 0。");
            }

            var payableAmount = input.PayableAmount.GetValueOrDefault();
            var maximumPaidAmount = string.Equals(input.CurrencyCode, "TWD", StringComparison.OrdinalIgnoreCase)
                ? Math.Round(payableAmount, 0, MidpointRounding.AwayFromZero)
                : payableAmount;

            if (input.PaidAmount.GetValueOrDefault() > maximumPaidAmount)
            {
                throw new InvalidOperationException("已付金額不可大於應付金額；新台幣僅容許四捨五入至整元的尾差。");
            }

            if (input.CheckIssueDate.HasValue && input.CheckDueDate.HasValue && input.CheckIssueDate > input.CheckDueDate)
            {
                throw new InvalidOperationException("支票開立日不可晚於支票到期日。");
            }

            if (string.Equals(input.PaymentMethodCode, "CHECK", StringComparison.OrdinalIgnoreCase) && !input.CheckIssueDate.HasValue)
            {
                throw new InvalidOperationException("付款方式為支票時，請輸入支票開立日。");
            }

            if (string.Equals(input.PaymentMethodCode, "BANK_TRANSFER", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(input.BankAccountLastDigits))
            {
                throw new InvalidOperationException("付款方式為匯款時，請輸入匯款帳戶末碼。");
            }

            NumberRangeValidator.ThrowIfNegative(input.ValuationPeriodNo, "估驗期別");

            var normalizedValuationNo = input.ValuationNo.Trim();
            var duplicate = await _db.ProjectContractValuations.AnyAsync(x =>
                x.ProjectContractId == input.ProjectContractId &&
                x.ValuationNo == normalizedValuationNo &&
                x.DeletedAt == null &&
                (!currentId.HasValue || x.Id != currentId.Value), cancellationToken);
            if (duplicate)
            {
                throw new InvalidOperationException("同一份下包合約不可使用重複的估驗編號。");
            }
        }

        private async Task NormalizeCalculatedAmountsAsync(ProjectContractValuationEditDto input, CancellationToken cancellationToken)
        {
            var currency = await (from contract in _db.ProjectContracts.AsNoTracking()
                                  join c in _db.Currencies.AsNoTracking() on contract.CurrencyId equals c.Id into currencyJoin
                                  from c in currencyJoin.DefaultIfEmpty()
                                  where contract.Id == input.ProjectContractId && contract.DeletedAt == null
                                  select new
                                  {
                                      Code = c != null ? c.CurrencyCode : "TWD",
                                      DecimalPlaces = c != null ? c.DecimalPlaces : 0
                                  }).FirstOrDefaultAsync(cancellationToken)
                           ?? throw new InvalidOperationException("合約資料不存在。");

            input.CurrencyCode = currency.Code;
            input.CurrencyDecimalPlaces = Math.Clamp(currency.DecimalPlaces, 0, 6);

            decimal Money(decimal? value) => Math.Round(value ?? 0m, input.CurrencyDecimalPlaces, MidpointRounding.AwayFromZero);

            var excludingTax = Money(input.ValuationAmountExcludingTax);
            var taxAmount = Money(excludingTax * input.TaxRate / 100m);
            var includingTax = Money(excludingTax + taxAmount);

            input.ValuationAmountExcludingTax = excludingTax;
            input.ValuationTaxAmount = taxAmount;
            input.ValuationAmount = includingTax;
            input.AdvancePaymentDeductionAmount = Money(input.AdvancePaymentDeductionAmount);
            input.DeductionAmount = Money(input.DeductionAmount);
            input.WithholdingAmount = Money(input.WithholdingAmount);
            input.RetentionAmount = Money(input.RetentionAmount);
            input.PaidAmount = Money(input.PaidAmount);

            var totalDeductions = input.AdvancePaymentDeductionAmount.GetValueOrDefault()
                + input.DeductionAmount.GetValueOrDefault()
                + input.WithholdingAmount.GetValueOrDefault()
                + input.RetentionAmount.GetValueOrDefault();
            input.PayableAmount = Money(Math.Max(0m, includingTax - totalDeductions));

            // 已付款代表本期付款已完成；若舊流程／畫面未帶入已付金額，
            // 不可留下 Status=PAID 但 PaidAmount=0 的矛盾資料。
            // 僅補正空值／0，保留既有正數 PaidAmount（例如 TWD 整元尾差）。
            if (string.Equals(input.ValuationStatusCode, "PAID", StringComparison.OrdinalIgnoreCase)
                && input.PaidAmount.GetValueOrDefault() <= 0m
                && input.PayableAmount.GetValueOrDefault() > 0m)
            {
                input.PaidAmount = input.PayableAmount;
            }
        }

        private async Task ApplyContractSnapshotAsync(ProjectContractValuationEditDto input, CancellationToken cancellationToken)
        {
            var contract = await _db.ProjectContracts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == input.ProjectContractId && x.DeletedAt == null, cancellationToken)
                ?? throw new InvalidOperationException("合約資料不存在。");

            EnsureSubcontract(contract.ContractTypeCode);
            var originalAmount = contract.OriginalAmount ?? contract.ContractAmount ?? contract.TotalAmount ?? 0m;
            var changeAmount = contract.ChangeAmount ?? 0m;
            var additionAmount = changeAmount > 0m ? changeAmount : 0m;
            var reductionAmount = changeAmount < 0m ? Math.Abs(changeAmount) : 0m;

            var decimalPlaces = contract.CurrencyId.HasValue
                ? await _db.Currencies.AsNoTracking()
                    .Where(x => x.Id == contract.CurrencyId.Value)
                    .Select(x => (int?)x.DecimalPlaces)
                    .FirstOrDefaultAsync(cancellationToken) ?? 0
                : 0;
            decimal Money(decimal value) => Math.Round(value, Math.Clamp(decimalPlaces, 0, 6), MidpointRounding.AwayFromZero);

            input.OriginalContractAmountSnapshot = Money(originalAmount);
            input.AdditionAmountSnapshot = Money(additionAmount);
            input.ReductionAmountSnapshot = Money(reductionAmount);
            input.RevisedContractAmountSnapshot = Money(
                contract.FinalContractAmount ?? (originalAmount + additionAmount - reductionAmount));
        }

        private async Task<int> GetNextPeriodNoAsync(int projectContractId, CancellationToken cancellationToken)
        {
            return await _db.ProjectContractValuations.AsNoTracking()
                .Where(x => x.ProjectContractId == projectContractId && x.DeletedAt == null)
                .Select(x => x.ValuationPeriodNo ?? 0)
                .DefaultIfEmpty()
                .MaxAsync(cancellationToken) + 1;
        }

        private static DateTime GetTaipeiToday()
        {
            var timeZone = TimeZoneInfo.FindSystemTimeZoneById(
                OperatingSystem.IsWindows() ? "Taipei Standard Time" : "Asia/Taipei");
            return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone).Date;
        }

        private static void ApplyValues(ProjectContractValuation entity, ProjectContractValuationEditDto input, int? currentEmployeeId, DateTime now, bool isCreate)
        {
            entity.ProjectContractId = input.ProjectContractId;
            entity.ValuationNo = input.ValuationNo.Trim();
            entity.ValuationDate = input.ValuationDate;
            entity.ValuationPeriodNo = input.ValuationPeriodNo;
            entity.ValuationName = input.ValuationName.Trim();
            entity.ValuationPeriodStartDate = input.ValuationPeriodStartDate;
            entity.ValuationPeriodEndDate = input.ValuationPeriodEndDate;
            entity.WorkCompletedDate = input.WorkCompletedDate;
            entity.IsFinalPayment = input.IsFinalPayment;
            entity.ProgressComplianceCode = Clean(input.ProgressComplianceCode);
            entity.QualityComplianceCode = Clean(input.QualityComplianceCode);
            entity.QuantityComplianceCode = Clean(input.QuantityComplianceCode);
            entity.IsPricedByValuationDetail = input.IsPricedByValuationDetail;
            entity.InspectionResultDescription = input.InspectionResultDescription;
            entity.TaxRate = input.TaxRate;
            entity.ValuationAmountExcludingTax = input.ValuationAmountExcludingTax;
            entity.ValuationTaxAmount = input.ValuationTaxAmount;
            entity.AdvancePaymentDeductionAmount = input.AdvancePaymentDeductionAmount;
            entity.WithholdingAmount = input.WithholdingAmount;
            entity.OriginalContractAmountSnapshot = input.OriginalContractAmountSnapshot;
            entity.AdditionAmountSnapshot = input.AdditionAmountSnapshot;
            entity.ReductionAmountSnapshot = input.ReductionAmountSnapshot;
            entity.RevisedContractAmountSnapshot = input.RevisedContractAmountSnapshot;
            entity.AdvancePaymentPercentSnapshot = input.AdvancePaymentPercentSnapshot;
            entity.ProgressPaymentPercentSnapshot = input.ProgressPaymentPercentSnapshot;
            entity.InstallationPaymentPercentSnapshot = input.InstallationPaymentPercentSnapshot;
            entity.FinalPaymentPercentSnapshot = input.FinalPaymentPercentSnapshot;
            entity.PaymentTermDaysSnapshot = input.PaymentTermDaysSnapshot;
            entity.PaymentMethodCode = Clean(input.PaymentMethodCode);
            entity.CheckIssueDate = input.CheckIssueDate;
            entity.CheckDueDate = input.CheckDueDate;
            entity.BankAccountLastDigits = Clean(input.BankAccountLastDigits);
            entity.PaymentReferenceNo = Clean(input.PaymentReferenceNo);
            entity.PaymentMethodDescription = Clean(input.PaymentMethodDescription);
            entity.ValuationAmount = input.ValuationAmount;
            entity.DeductionAmount = input.DeductionAmount;
            entity.RetentionAmount = input.RetentionAmount;
            entity.PayableAmount = input.PayableAmount;
            entity.PaidAmount = input.PaidAmount;
            entity.PaymentDate = input.PaymentDate;
            entity.ValuationStatusCode = input.ValuationStatusCode.Trim();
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

        private async Task RecalculateContractValuationSummaryAsync(int projectContractId, int? currentEmployeeId, CancellationToken cancellationToken)
        {
            var contract = await _db.ProjectContracts
                .FirstOrDefaultAsync(x => x.Id == projectContractId && x.DeletedAt == null, cancellationToken);
            if (contract == null)
            {
                return;
            }

            var valuations = await _db.ProjectContractValuations
                .Where(x => x.ProjectContractId == projectContractId && x.DeletedAt == null && x.IsActive)
                .ToListAsync(cancellationToken);

            var effectiveValuations = valuations
                .Where(x => ProjectAmountSummaryRules.IsEffectiveValuation(x.ValuationStatusCode))
                .ToList();

            var valuationAmountExcludingTax = effectiveValuations.Sum(x => x.ValuationAmountExcludingTax ?? 0m);
            var billingPeriodCount = effectiveValuations.Select(x => x.ValuationPeriodNo).Where(x => x.HasValue).Select(x => x!.Value).Distinct().Count();
            var finalContractAmount = contract.FinalContractAmount ?? contract.ContractAmount ?? contract.OriginalAmount ?? 0m;

            contract.BilledAmount = valuationAmountExcludingTax;
            contract.BillingPercent = finalContractAmount > 0m ? Math.Round(valuationAmountExcludingTax / finalContractAmount * 100m, 2) : 0m;
            contract.BillingPeriodCount = billingPeriodCount > 0 ? billingPeriodCount : effectiveValuations.Count;
            contract.ValuationDate = effectiveValuations.Where(x => x.ValuationDate.HasValue).OrderByDescending(x => x.ValuationDate).Select(x => x.ValuationDate).FirstOrDefault();
            contract.UpdatedById = currentEmployeeId;
            contract.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        private static bool CanEditValuation(string? statusCode)
        {
            return string.Equals(statusCode, "DRAFT", StringComparison.OrdinalIgnoreCase)
                || string.Equals(statusCode, "SUBMITTED", StringComparison.OrdinalIgnoreCase);
        }

        private static void EnsureSubcontract(string? contractTypeCode)
        {
            if (!string.Equals(contractTypeCode, SubcontractContractTypeCode, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("只有下包合約可以建立或維護下包估驗 / 計價紀錄。");
            }
        }

        private static string? Clean(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
