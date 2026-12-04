using GTec.Application.Common.Authorization;
using GTec.Application.Common.Models;
using GTec.Application.Common.Validation;
using GTec.Application.Project;
using GTec.Application.Procurement.PR;
using GTec.Application.Project.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Project
{
    public class ProjectContractService : IProjectContractService
    {
        private const string ContractTypeCodeType = "PROJECT_CONTRACT_TYPE";
        private const string ContractStatusCodeType = "PROJECT_CONTRACT_STATUS";
        private const string ProjectContractFileModuleCode = "PROJECT_CONTRACT";
        private const string ProjectContractFileReferenceType = "PROJECT_CONTRACT";
        private readonly ApplicationDbContext _db;
        private readonly IProjectAmountSummaryService _amountSummaryService;

        public ProjectContractService(ApplicationDbContext db, IProjectAmountSummaryService amountSummaryService)
        {
            _db = db;
            _amountSummaryService = amountSummaryService;
        }

        public Task<PagedResult<ProjectContractListItemDto>> GetPagedListAsync(ProjectContractListFilterDto filter, CancellationToken cancellationToken = default)
        {
            return GetPagedListAsync(filter, new ProjectDataAccessContext { HasGlobalAccess = true }, cancellationToken);
        }

        public async Task<PagedResult<ProjectContractListItemDto>> GetPagedListAsync(
            ProjectContractListFilterDto filter,
            ProjectDataAccessContext access,
            CancellationToken cancellationToken = default)
        {
            filter ??= new ProjectContractListFilterDto();
            access ??= new ProjectDataAccessContext();
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : filter.PageSize;

            var query = ApplyDataAccess(BuildListQuery(), access);

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.ContractNo.Contains(keyword) ||
                    (x.ProjectVendorContractNo != null && x.ProjectVendorContractNo.Contains(keyword)) ||
                    x.ContractName.Contains(keyword) ||
                    x.ProjectNo.Contains(keyword) ||
                    x.ProjectNameCN.Contains(keyword) ||
                    (x.VendorName != null && x.VendorName.Contains(keyword)) ||
                    (x.OwnerVendorName != null && x.OwnerVendorName.Contains(keyword)) ||
                    (x.ContractVendorName != null && x.ContractVendorName.Contains(keyword)) ||
                    (x.Description != null && x.Description.Contains(keyword)) ||
                    (x.Remark != null && x.Remark.Contains(keyword)));
            }

            if (filter.ProjectId.HasValue)
            {
                query = query.Where(x => x.ProjectId == filter.ProjectId.Value);
            }

            if (!string.IsNullOrWhiteSpace(filter.ContractTypeCode))
            {
                var contractTypeCode = filter.ContractTypeCode.Trim();
                query = query.Where(x => x.ContractTypeCode == contractTypeCode);
            }

            if (!string.IsNullOrWhiteSpace(filter.ContractStatusCode))
            {
                var contractStatusCode = filter.ContractStatusCode.Trim();
                query = query.Where(x => x.ContractStatusCode == contractStatusCode);
            }

            if (filter.VendorId.HasValue)
            {
                query = query.Where(x => x.VendorId == filter.VendorId.Value || x.OwnerVendorId == filter.VendorId.Value || x.ContractVendorId == filter.VendorId.Value);
            }

            if (filter.SignedDateFrom.HasValue)
            {
                var from = filter.SignedDateFrom.Value.Date;
                query = query.Where(x => x.SignedDate.HasValue && x.SignedDate.Value.Date >= from);
            }

            if (filter.SignedDateTo.HasValue)
            {
                var to = filter.SignedDateTo.Value.Date;
                query = query.Where(x => x.SignedDate.HasValue && x.SignedDate.Value.Date <= to);
            }

            if (filter.IsActive.HasValue)
            {
                query = query.Where(x => x.IsActive == filter.IsActive.Value);
            }

            var totalCount = await query.CountAsync(cancellationToken);
            var sortField = (filter.SortField ?? "Id").Trim();
            var sortDirection = (filter.SortDirection ?? "desc").Trim().ToLowerInvariant();
            var isDescending = sortDirection == "desc";

            query = sortField switch
            {
                "ContractNo" => isDescending ? query.OrderByDescending(x => x.ContractNo) : query.OrderBy(x => x.ContractNo),
                "ContractName" => isDescending ? query.OrderByDescending(x => x.ContractName) : query.OrderBy(x => x.ContractName),
                "Project" => isDescending ? query.OrderByDescending(x => x.ProjectNo) : query.OrderBy(x => x.ProjectNo),
                "Vendor" => isDescending ? query.OrderByDescending(x => x.ContractVendorName ?? x.VendorName) : query.OrderBy(x => x.ContractVendorName ?? x.VendorName),
                "SignedDate" => isDescending ? query.OrderByDescending(x => x.SignedDate) : query.OrderBy(x => x.SignedDate),
                "ContractAmount" => isDescending ? query.OrderByDescending(x => x.ContractAmount ?? x.TotalAmount) : query.OrderBy(x => x.ContractAmount ?? x.TotalAmount),
                "BilledAmount" => isDescending ? query.OrderByDescending(x => x.BilledAmount) : query.OrderBy(x => x.BilledAmount),
                _ => isDescending ? query.OrderByDescending(x => x.Id) : query.OrderBy(x => x.Id)
            };

            var items = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .ToListAsync(cancellationToken);

            await EnrichReadOnlyMetadataAsync(items, cancellationToken);

            return new PagedResult<ProjectContractListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public Task<IReadOnlyList<ProjectContractListItemDto>> GetListByProjectIdAsync(int projectId, CancellationToken cancellationToken = default)
        {
            return GetListByProjectIdAsync(projectId, new ProjectDataAccessContext { HasGlobalAccess = true }, cancellationToken);
        }

        public async Task<IReadOnlyList<ProjectContractListItemDto>> GetListByProjectIdAsync(
            int projectId,
            ProjectDataAccessContext access,
            CancellationToken cancellationToken = default)
        {
            access ??= new ProjectDataAccessContext();
            var items = await ApplyDataAccess(BuildListQuery(), access)
                .Where(x => x.ProjectId == projectId)
                .OrderByDescending(x => x.SignedDate)
                .ThenByDescending(x => x.Id)
                .ToListAsync(cancellationToken);

            await EnrichReadOnlyMetadataAsync(items, cancellationToken);
            return items;
        }

        public Task<ProjectContractSummaryDto> GetSummaryByProjectIdAsync(int projectId, CancellationToken cancellationToken = default)
        {
            return GetSummaryByProjectIdAsync(
                projectId,
                new ProjectDataAccessContext { HasGlobalAccess = true },
                cancellationToken);
        }

        public async Task<ProjectContractSummaryDto> GetSummaryByProjectIdAsync(
            int projectId,
            ProjectDataAccessContext access,
            CancellationToken cancellationToken = default)
        {
            access ??= new ProjectDataAccessContext();
            var items = await GetListByProjectIdAsync(projectId, access, cancellationToken);
            var effectiveItems = items.Where(IsProjectSummaryContract).ToList();
            var scope = access.GetScope(projectId);

            if (scope >= ProjectDataScope.Project)
            {
                var amountSummary = await _amountSummaryService.GetSummaryAsync(projectId, cancellationToken);
                return new ProjectContractSummaryDto
                {
                    ProjectId = projectId,
                    TotalCount = items.Count,
                    ActiveCount = amountSummary.EffectiveContractCount,
                    OwnerContractCount = amountSummary.OwnerContractCount,
                    SubcontractCount = amountSummary.SubcontractCount,
                    TotalAmount = amountSummary.CurrentContractAmount,
                    ContractAmount = amountSummary.OriginalContractAmount,
                    ChangeAmount = amountSummary.ChangeAmount,
                    BilledAmount = amountSummary.BilledAmount,
                    OwnerContractAmount = amountSummary.OwnerOriginalContractAmount,
                    SubcontractAmount = amountSummary.SubcontractOriginalAmount,
                    OwnerBilledAmount = amountSummary.OwnerBilledAmount,
                    SubcontractValuationAmount = amountSummary.SubcontractValuationAmount,
                    ContractFileCount = effectiveItems.Sum(x => x.ContractFileCount),
                    DocumentReadyContractCount = effectiveItems.Count(x => x.DocumentReadyCount >= x.DocumentRequiredCount),
                    DocumentPartialContractCount = effectiveItems.Count(x => x.DocumentReadyCount > 0 && x.DocumentReadyCount < x.DocumentRequiredCount),
                    DocumentMissingContractCount = effectiveItems.Count(x => x.DocumentReadyCount == 0)
                };
            }

            // Own scope 不可呼叫全專案 AmountSummary，避免透過摘要洩漏其他成員合約金額。
            var ownerContracts = effectiveItems.Where(x => x.ContractTypeCode == "OWNER").ToList();
            var subcontracts = effectiveItems.Where(x => x.ContractTypeCode == "SUBCONTRACT").ToList();
            return new ProjectContractSummaryDto
            {
                ProjectId = projectId,
                TotalCount = items.Count,
                ActiveCount = effectiveItems.Count,
                OwnerContractCount = ownerContracts.Count,
                SubcontractCount = subcontracts.Count,
                TotalAmount = effectiveItems.Sum(GetCurrentContractAmountForSummary),
                ContractAmount = effectiveItems.Sum(GetOriginalContractAmountForSummary),
                ChangeAmount = effectiveItems.Sum(x => x.ChangeAmount ?? 0m),
                BilledAmount = effectiveItems.Sum(x => x.BilledAmount ?? 0m),
                OwnerContractAmount = ownerContracts.Sum(GetOriginalContractAmountForSummary),
                SubcontractAmount = subcontracts.Sum(GetOriginalContractAmountForSummary),
                OwnerBilledAmount = ownerContracts.Sum(x => x.BilledAmount ?? 0m),
                SubcontractValuationAmount = subcontracts.Sum(x => x.BilledAmount ?? 0m),
                ContractFileCount = effectiveItems.Sum(x => x.ContractFileCount),
                DocumentReadyContractCount = effectiveItems.Count(x => x.DocumentReadyCount >= x.DocumentRequiredCount),
                DocumentPartialContractCount = effectiveItems.Count(x => x.DocumentReadyCount > 0 && x.DocumentReadyCount < x.DocumentRequiredCount),
                DocumentMissingContractCount = effectiveItems.Count(x => x.DocumentReadyCount == 0)
            };
        }

        public Task<ProjectContractListItemDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            return GetByIdAsync(id, new ProjectDataAccessContext { HasGlobalAccess = true }, cancellationToken);
        }

        public async Task<ProjectContractListItemDto?> GetByIdAsync(
            int id,
            ProjectDataAccessContext access,
            CancellationToken cancellationToken = default)
        {
            access ??= new ProjectDataAccessContext();
            return await ApplyDataAccess(BuildListQuery(), access)
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        }

        public Task<ProjectContractEditDto> GetForCreateAsync(int? projectId = null, string? contractTypeCode = null, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new ProjectContractEditDto
            {
                ProjectId = projectId ?? 0,
                ContractTypeCode = NormalizeContractTypeCode(contractTypeCode),
                ContractStatusCode = "DRAFT",
                ChangeAmount = 0m,
                GuaranteeAmount = 0m,
                BilledAmount = 0m,
                BillingPercent = 0m,
                InvoiceCount = 0,
                BillingPeriodCount = 0,
                IsActive = true
            });
        }

        public async Task<ProjectContractEditDto> GetForCreateFromPurchaseOrderAsync(int purchaseOrderId, CancellationToken cancellationToken = default)
        {
            var po = await _db.PurchaseOrders.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == purchaseOrderId && x.IsActive, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的採購單。");

            if (!po.ProjectId.HasValue)
            {
                throw new InvalidOperationException("非專案採購單不可轉為下包合約。");
            }

            if (po.Status != PurchaseOrderStatusCodes.Approved)
            {
                throw new InvalidOperationException("只有紙本已核准、尚未正式下單的採購單可以轉為下包合約。");
            }

            var existingContract = await _db.ProjectContracts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.SourcePurchaseOrderId == purchaseOrderId && x.DeletedAt == null, cancellationToken);
            if (existingContract != null)
            {
                throw new InvalidOperationException($"此採購單已轉為下包合約 {existingContract.ContractNo}。");
            }

            var currencyId = string.IsNullOrWhiteSpace(po.CurrencyCode)
                ? (int?)null
                : await _db.Currencies.AsNoTracking()
                    .Where(x => x.IsActive && x.CurrencyCode == po.CurrencyCode)
                    .Select(x => (int?)x.Id)
                    .FirstOrDefaultAsync(cancellationToken);

            var projectParty = await _db.Projects.AsNoTracking()
                .Where(x => x.Id == po.ProjectId.Value && x.IsActive)
                .Select(x => new { x.OwnerID, x.OrdererID })
                .FirstOrDefaultAsync(cancellationToken);

            // 下包合約的甲方／發包方應為本專案的接單／簽約主體。
            // 目前專案主檔以 OrdererID 保存此關係；OwnerID 為上游專案業主。
            // 因此採購單轉下包合約時必須優先使用 OrdererID，避免把專案業主誤當成下包合約甲方。
            int? ownerVendorId = null;
            if (projectParty?.OrdererID is > 0 and <= int.MaxValue)
            {
                ownerVendorId = (int)projectParty.OrdererID.Value;
            }
            else if (projectParty?.OwnerID is > 0 and <= int.MaxValue)
            {
                // 舊資料若尚未設定 OrdererID，才以 OwnerID 相容回退。
                ownerVendorId = (int)projectParty.OwnerID.Value;
            }

            var projectVendorName = po.VendorNameSnapshot;
            if (string.IsNullOrWhiteSpace(projectVendorName) && po.VendorId > 0)
            {
                projectVendorName = await _db.Vendors.AsNoTracking()
                    .Where(x => x.Id == po.VendorId)
                    .Select(x => x.VendorName)
                    .FirstOrDefaultAsync(cancellationToken);
            }

            var isTwd = string.Equals(po.CurrencyCode?.Trim(), "TWD", StringComparison.OrdinalIgnoreCase);
            var contractTaxAmount = po.TotalAmount.HasValue
                ? (isTwd
                    ? Math.Round(po.TotalAmount.Value * 0.05m, 2, MidpointRounding.AwayFromZero)
                    : 0m)
                : (decimal?)null;
            var contractTotalAmount = po.TotalAmount.HasValue
                ? po.TotalAmount.Value + (contractTaxAmount ?? 0m)
                : (decimal?)null;

            return new ProjectContractEditDto
            {
                ProjectId = po.ProjectId.Value,
                ContractTypeCode = "SUBCONTRACT",
                ContractStatusCode = "SIGNED",
                ContractName = $"{po.PONo}－{po.VendorNameSnapshot ?? po.VendorCodeSnapshot ?? "下包合約"}",
                SourcePurchaseOrderId = po.Id,
                SourcePurchaseOrderNo = po.PONo,
                SourceProjectVendorName = string.IsNullOrWhiteSpace(projectVendorName)
                    ? po.VendorCodeSnapshot
                    : projectVendorName,
                OwnerVendorId = ownerVendorId,
                ContractVendorId = po.VendorId,
                VendorId = po.VendorId,
                CurrencyId = currencyId,
                OriginalAmount = po.TotalAmount,
                ContractAmount = po.TotalAmount,
                TaxAmount = contractTaxAmount,
                TotalAmount = contractTotalAmount,
                ChangeAmount = 0m,
                GuaranteeAmount = 0m,
                FinalContractAmount = po.TotalAmount,
                BilledAmount = 0m,
                BillingPercent = 0m,
                InvoiceCount = 0,
                BillingPeriodCount = 0,
                PaymentTermText = po.PaymentTerms,
                Description = $"由採購單 {po.PONo} 轉入建立。",
                Remark = po.Remark,
                HasPurchaseOrder = true,
                IsActive = true
            };
        }

        public async Task<ProjectContractEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var entity = await _db.ProjectContracts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的合約資料。");
            }

            var term = await _db.ProjectContractTerms.AsNoTracking().FirstOrDefaultAsync(x => x.ProjectContractId == id, cancellationToken);
            var documentStatus = await _db.ProjectContractDocumentStatuses.AsNoTracking().FirstOrDefaultAsync(x => x.ProjectContractId == id, cancellationToken);

            return new ProjectContractEditDto
            {
                Id = entity.Id,
                ProjectId = entity.ProjectId,
                ContractTypeCode = entity.ContractTypeCode,
                ContractNo = entity.ContractNo,
                ProjectVendorContractNo = entity.ProjectVendorContractNo,
                ContractName = entity.ContractName,
                SourcePurchaseOrderId = entity.SourcePurchaseOrderId,
                SourcePurchaseOrderNo = entity.SourcePurchaseOrderId.HasValue ? _db.PurchaseOrders.AsNoTracking().Where(x => x.Id == entity.SourcePurchaseOrderId.Value).Select(x => x.PONo).FirstOrDefault() : null,
                VendorId = entity.VendorId,
                OwnerVendorId = entity.OwnerVendorId,
                ContractVendorId = entity.ContractVendorId,
                CurrencyId = entity.CurrencyId,
                OriginalAmount = entity.OriginalAmount,
                TaxAmount = entity.TaxAmount,
                TotalAmount = entity.TotalAmount,
                BudgetAmount = entity.BudgetAmount,
                ContractAmount = entity.ContractAmount,
                ChangeAmount = entity.ChangeAmount,
                FinalContractAmount = entity.FinalContractAmount,
                BilledAmount = entity.BilledAmount,
                BillingPercent = entity.BillingPercent,
                InvoiceCount = entity.InvoiceCount,
                BillingPeriodCount = entity.BillingPeriodCount,
                ContractStartDate = entity.ContractStartDate,
                ContractEndDate = entity.ContractEndDate,
                SignedDate = entity.SignedDate,
                NextBillingDate = entity.NextBillingDate,
                ValuationDate = entity.ValuationDate,
                CompletionDate = entity.CompletionDate,
                ContractStatusCode = entity.ContractStatusCode,
                Description = entity.Description,
                Remark = entity.Remark,
                ConstructionPeriodText = term?.ConstructionPeriodText,
                BillingDayText = term?.BillingDayText,
                PaymentTermText = term?.PaymentTermText,
                PerformanceBondText = term?.PerformanceBondText,
                AdvancePaymentText = term?.AdvancePaymentText,
                ProgressPaymentText = term?.ProgressPaymentText,
                RetentionPaymentText = term?.RetentionPaymentText,
                WarrantyText = term?.WarrantyText,
                GuaranteeAmount = term?.GuaranteeAmount,
                WarrantyStartDate = term?.WarrantyStartDate,
                WarrantyEndDate = term?.WarrantyEndDate,
                TermDescription = term?.Description,
                HasPurchaseOrder = documentStatus?.HasPurchaseOrder ?? false,
                HasContractDocument = documentStatus?.HasContractDocument ?? false,
                HasValuationDocument = documentStatus?.HasValuationDocument ?? false,
                HasChangeOrderDocument = documentStatus?.HasChangeOrderDocument ?? false,
                HasRetentionDocument = documentStatus?.HasRetentionDocument ?? false,
                HasWarrantyBond = documentStatus?.HasWarrantyBond ?? false,
                HasPerformanceBond = documentStatus?.HasPerformanceBond ?? false,
                DocumentRemark = documentStatus?.Remark,
                IsActive = entity.IsActive
            };
        }

        public async Task<int> CreateAsync(ProjectContractEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            await ValidateAsync(input, null, cancellationToken);

            var now = DateTime.UtcNow;
            var entity = new ProjectContract();
            ApplyContractValues(entity, input, currentEmployeeId, now, isCreate: true);
            await ApplyAutomaticTaxAsync(entity, cancellationToken);

            _db.ProjectContracts.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            await UpsertTermAsync(entity.Id, input, currentEmployeeId, now, cancellationToken);
            await UpsertDocumentStatusAsync(entity.Id, input, currentEmployeeId, now, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
            await RecalculateContractAmountsFromChangesAsync(entity.Id, currentEmployeeId, cancellationToken);
            return entity.Id;
        }

        public async Task UpdateAsync(ProjectContractEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            if (!input.Id.HasValue)
            {
                throw new InvalidOperationException("缺少合約識別碼。");
            }

            var entity = await _db.ProjectContracts.FirstOrDefaultAsync(x => x.Id == input.Id.Value && x.DeletedAt == null, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的合約資料。");
            }
            if (string.Equals(entity.ContractStatusCode, "COMPLETED", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("已結案合約不可再編輯主要資料。");
            }

            await ValidateAsync(input, entity.Id, cancellationToken);

            var now = DateTime.UtcNow;
            ApplyContractValues(entity, input, currentEmployeeId, now, isCreate: false);
            await ApplyAutomaticTaxAsync(entity, cancellationToken);
            await UpsertTermAsync(entity.Id, input, currentEmployeeId, now, cancellationToken);
            await UpsertDocumentStatusAsync(entity.Id, input, currentEmployeeId, now, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
            await RecalculateContractAmountsFromChangesAsync(entity.Id, currentEmployeeId, cancellationToken);
        }

        public async Task DeleteAsync(int id, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var entity = await _db.ProjectContracts.FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的合約資料。");
            }

            entity.IsActive = false;
            entity.DeletedById = currentEmployeeId;
            entity.DeletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<bool> CanCloseAsync(int id, CancellationToken cancellationToken = default)
        {
            var result = await GetCloseCheckAsync(id, cancellationToken);
            return result.AllPassed;
        }

        public async Task<ProjectContractCloseCheckDto> GetCloseCheckAsync(int id, CancellationToken cancellationToken = default)
        {
            var contract = await _db.ProjectContracts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken);

            if (contract == null)
            {
                return new ProjectContractCloseCheckDto
                {
                    IsEligible = false,
                    Items = new[]
                    {
                        new ProjectContractCloseCheckItemDto { Label = "合約資料", IsPassed = false, Message = "找不到指定的合約資料。" }
                    }
                };
            }

            var isSubcontract = string.Equals(contract.ContractTypeCode, "SUBCONTRACT", StringComparison.OrdinalIgnoreCase);
            var isCompleted = string.Equals(contract.ContractStatusCode, "COMPLETED", StringComparison.OrdinalIgnoreCase);
            var validStatus = string.Equals(contract.ContractStatusCode, "SIGNED", StringComparison.OrdinalIgnoreCase)
                || string.Equals(contract.ContractStatusCode, "ACTIVE", StringComparison.OrdinalIgnoreCase);

            var valuations = await _db.ProjectContractValuations.AsNoTracking()
                .Where(x => x.ProjectContractId == id
                    && x.DeletedAt == null
                    && x.IsActive
                    && x.ValuationStatusCode != "CANCELLED")
                .OrderBy(x => x.ValuationPeriodNo ?? int.MaxValue)
                .ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);

            const decimal tolerance = 0.01m;
            var hasValuations = valuations.Count > 0;
            var allPaid = hasValuations && valuations.All(x => string.Equals(x.ValuationStatusCode, "PAID", StringComparison.OrdinalIgnoreCase));
            var finalValuations = valuations.Where(x => x.IsFinalPayment).ToList();
            var hasFinal = finalValuations.Count > 0;
            var finalPaid = hasFinal && finalValuations.All(x => string.Equals(x.ValuationStatusCode, "PAID", StringComparison.OrdinalIgnoreCase));
            var paidEnough = hasValuations && valuations.All(x => (x.PaidAmount ?? 0m) + tolerance >= (x.PayableAmount ?? 0m));
            var retentionCleared = hasValuations && valuations.All(x => (x.RetentionAmount ?? 0m) <= tolerance);
            var withholdingCleared = hasValuations && valuations.All(x => (x.WithholdingAmount ?? 0m) <= tolerance);
            var finalContractAmount = contract.FinalContractAmount ?? contract.ContractAmount ?? contract.OriginalAmount ?? 0m;
            var totalValuationExcludingTax = valuations.Sum(x => x.ValuationAmountExcludingTax ?? 0m);
            var amountMatched = finalContractAmount <= tolerance || Math.Abs(totalValuationExcludingTax - finalContractAmount) <= tolerance;

            var items = new List<ProjectContractCloseCheckItemDto>
            {
                new()
                {
                    Label = "合約狀態可結案",
                    IsPassed = contract.IsActive && isSubcontract && validStatus && !isCompleted,
                    Message = isCompleted ? "此合約已結案。"
                        : !contract.IsActive ? "合約目前為停用狀態。"
                        : !isSubcontract ? "目前僅下包合約使用此結案流程。"
                        : validStatus ? "合約目前為可結案狀態。" : "合約須為已簽約或執行中狀態。"
                },
                new()
                {
                    Label = "已有有效估驗紀錄",
                    IsPassed = hasValuations,
                    Message = hasValuations ? $"共 {valuations.Count} 筆有效估驗。" : "尚無有效的下包估驗紀錄。"
                },
                new()
                {
                    Label = "所有估驗皆已付款",
                    IsPassed = allPaid,
                    Message = allPaid ? "所有有效估驗皆已完成付款。" : $"尚有 {valuations.Count(x => !string.Equals(x.ValuationStatusCode, "PAID", StringComparison.OrdinalIgnoreCase))} 筆估驗未完成付款。"
                },
                new()
                {
                    Label = "已完成完工／尾款估驗",
                    IsPassed = hasFinal && finalPaid,
                    Message = !hasFinal ? "尚未建立完工／尾款估驗。" : finalPaid ? "完工／尾款估驗已完成付款。" : "完工／尾款估驗尚未完成付款。"
                },
                new()
                {
                    Label = "已付金額已達應付金額",
                    IsPassed = paidEnough,
                    Message = paidEnough ? "各期已付金額皆不低於應付金額。" : "仍有估驗的已付金額小於應付金額。"
                },
                new()
                {
                    Label = "保留款已結清",
                    IsPassed = retentionCleared,
                    Message = retentionCleared ? "無未結清保留款。" : $"尚有保留款 {valuations.Sum(x => x.RetentionAmount ?? 0m):N0} 元。"
                },
                new()
                {
                    Label = "暫扣款已結清",
                    IsPassed = withholdingCleared,
                    Message = withholdingCleared ? "無未結清暫扣款。" : $"尚有暫扣款 {valuations.Sum(x => x.WithholdingAmount ?? 0m):N0} 元。"
                },
                new()
                {
                    Label = "累計估驗金額符合最終合約金額",
                    IsPassed = amountMatched,
                    Message = amountMatched
                        ? $"累計估驗未稅金額 {totalValuationExcludingTax:N0} 元，符合最終合約未稅金額 {finalContractAmount:N0} 元。"
                        : $"累計估驗未稅金額 {totalValuationExcludingTax:N0} 元，與最終合約未稅金額 {finalContractAmount:N0} 元不一致。"
                }
            };

            return new ProjectContractCloseCheckDto
            {
                IsEligible = contract.IsActive && isSubcontract && !isCompleted,
                Items = items
            };
        }

        public async Task CloseAsync(int id, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var entity = await _db.ProjectContracts
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的合約資料。");
            }

            await ValidateCloseAsync(id, cancellationToken);

            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                var oldStatus = entity.ContractStatusCode;
                var now = DateTime.UtcNow;
                entity.ContractStatusCode = "COMPLETED";
                entity.CompletionDate ??= now.AddHours(8).Date;
                entity.UpdatedById = currentEmployeeId;
                entity.UpdatedAt = now;

                _db.StatusLogs.Add(new StatusLog
                {
                    DocType = "PROJECT_CONTRACT",
                    DocId = entity.Id,
                    OldStatus = oldStatus,
                    NewStatus = "COMPLETED",
                    Action = "Close",
                    StepName = "合約結案",
                    ChangedById = currentEmployeeId?.ToString(),
                    ChangedAt = now,
                    Remark = "下包合約估驗及付款均已完成，執行合約結案。"
                });

                // 先落地合約狀態，讓後續採購案件完整性檢查可讀到已結案狀態。
                await _db.SaveChangesAsync(cancellationToken);

                // 149：下包合約結案時，若所屬請採購流程已無其他未完成履約項目，
                // 同一交易內同步結案採購案件、來源採購單與請購單。
                await TryCompleteRelatedProcurementAsync(entity, currentEmployeeId, now, cancellationToken);
                await _db.SaveChangesAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        }

        private async Task TryCompleteRelatedProcurementAsync(
            ProjectContract contract,
            int? currentEmployeeId,
            DateTime now,
            CancellationToken cancellationToken)
        {
            var relatedCaseIds = await _db.ProcurementCases.AsNoTracking()
                .Where(x => x.IsActive && x.ProjectContractId == contract.Id)
                .Select(x => x.Id)
                .ToListAsync(cancellationToken);

            if (contract.SourcePurchaseOrderId.HasValue)
            {
                var sourceCaseId = await _db.PurchaseOrders.AsNoTracking()
                    .Where(x => x.Id == contract.SourcePurchaseOrderId.Value && x.IsActive && x.ProcurementCaseId.HasValue)
                    .Select(x => x.ProcurementCaseId)
                    .FirstOrDefaultAsync(cancellationToken);
                if (sourceCaseId.HasValue && !relatedCaseIds.Contains(sourceCaseId.Value))
                {
                    relatedCaseIds.Add(sourceCaseId.Value);
                }
            }

            if (relatedCaseIds.Count == 0) return;

            var userId = currentEmployeeId?.ToString() ?? string.Empty;

            foreach (var caseId in relatedCaseIds.Distinct())
            {
                var procurementCase = await _db.ProcurementCases
                    .FirstOrDefaultAsync(x => x.Id == caseId && x.IsActive, cancellationToken);
                if (procurementCase == null
                    || string.Equals(procurementCase.Status, ProcurementCaseStatusCodes.Completed, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(procurementCase.Status, ProcurementCaseStatusCodes.Cancelled, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var orders = await _db.PurchaseOrders
                    .Where(x => x.ProcurementCaseId == caseId
                        && x.IsActive
                        && x.Status != PurchaseOrderStatusCodes.Cancelled)
                    .ToListAsync(cancellationToken);
                var orderIds = orders.Select(x => x.Id).ToList();

                var paymentPoIds = orderIds.Count == 0
                    ? new List<int>()
                    : await _db.PurchasePaymentRequests.AsNoTracking()
                        .Where(x => orderIds.Contains(x.PurchaseOrderId)
                            && x.Status == PurchasePaymentRequestStatusCodes.Paid)
                        .Select(x => x.PurchaseOrderId)
                        .Distinct()
                        .ToListAsync(cancellationToken);

                var contractByPurchaseOrderId = orderIds.Count == 0
                    ? new Dictionary<int, string>()
                    : await _db.ProjectContracts.AsNoTracking()
                        .Where(x => x.SourcePurchaseOrderId.HasValue
                            && orderIds.Contains(x.SourcePurchaseOrderId.Value)
                            && x.DeletedAt == null
                            && x.IsActive)
                        .Select(x => new { PurchaseOrderId = x.SourcePurchaseOrderId!.Value, x.ContractStatusCode })
                        .ToDictionaryAsync(x => x.PurchaseOrderId, x => x.ContractStatusCode, cancellationToken);

                var poReady = orders.Count > 0 && orders.All(x =>
                    contractByPurchaseOrderId.TryGetValue(x.Id, out var linkedContractStatus)
                        ? string.Equals(linkedContractStatus, "COMPLETED", StringComparison.OrdinalIgnoreCase)
                        : (x.Status == PurchaseOrderStatusCodes.Accepted || x.Status == PurchaseOrderStatusCodes.Completed)
                            && paymentPoIds.Contains(x.Id));

                var contractReady = false;
                if (orders.Count == 0
                    && string.Equals(procurementCase.ResultType, ProcurementResultTypes.Subcontract, StringComparison.OrdinalIgnoreCase)
                    && procurementCase.ProjectContractId.HasValue)
                {
                    var directContract = await _db.ProjectContracts.AsNoTracking()
                        .FirstOrDefaultAsync(x => x.Id == procurementCase.ProjectContractId.Value
                            && x.IsActive
                            && x.DeletedAt == null, cancellationToken);
                    var hasValuation = await _db.ProjectContractValuations.AsNoTracking()
                        .AnyAsync(x => x.ProjectContractId == procurementCase.ProjectContractId.Value
                            && x.IsActive
                            && x.DeletedAt == null
                            && x.ValuationStatusCode != "CANCELLED", cancellationToken);
                    contractReady = directContract != null
                        && hasValuation
                        && string.Equals(directContract.ContractStatusCode, "COMPLETED", StringComparison.OrdinalIgnoreCase);
                }

                // 同一採購案件若仍有其他 PO／下包合約／付款尚未完成，只結案目前合約，不提前關閉上游流程。
                if (!poReady && !contractReady) continue;

                foreach (var po in orders.Where(x => x.Status != PurchaseOrderStatusCodes.Completed))
                {
                    var oldPoStatus = po.Status;
                    po.Status = PurchaseOrderStatusCodes.Completed;
                    po.CompletedAt ??= now;
                    po.CompletedById ??= userId;
                    po.UpdatedAt = now;
                    po.UpdatedById = userId;
                    _db.StatusLogs.Add(new StatusLog
                    {
                        DocType = "PURCHASE_ORDER",
                        DocId = po.Id,
                        OldStatus = oldPoStatus,
                        NewStatus = po.Status,
                        Action = "Complete",
                        StepName = "結案",
                        ChangedById = userId,
                        ChangedAt = now,
                        Remark = $"下包合約 {contract.ContractNo} 已結案，採購案件同步完成，採購單一併結案。"
                    });
                }

                var oldCaseStatus = procurementCase.Status;
                procurementCase.Status = ProcurementCaseStatusCodes.Completed;
                procurementCase.UpdatedAt = now;
                procurementCase.UpdatedById = userId;
                _db.StatusLogs.Add(new StatusLog
                {
                    DocType = "PROCUREMENT_CASE",
                    DocId = procurementCase.Id,
                    OldStatus = oldCaseStatus,
                    NewStatus = procurementCase.Status,
                    Action = "Complete",
                    StepName = "結案",
                    ChangedById = userId,
                    ChangedAt = now,
                    Remark = $"下包合約 {contract.ContractNo} 已完成估驗、付款並正式結案；採購案件同步結案。"
                });

                var purchaseRequest = await _db.PurchaseRequests
                    .FirstOrDefaultAsync(x => x.Id == procurementCase.PurchaseRequestId && x.IsActive, cancellationToken);
                if (purchaseRequest != null
                    && !PurchaseRequestStatusCodes.IsDraft(purchaseRequest.Status)
                    && !string.Equals(purchaseRequest.Status, PurchaseRequestStatusCodes.Completed, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(purchaseRequest.Status, PurchaseRequestStatusCodes.Cancelled, StringComparison.OrdinalIgnoreCase))
                {
                    var oldPrStatus = purchaseRequest.Status;
                    purchaseRequest.Status = PurchaseRequestStatusCodes.Completed;
                    purchaseRequest.UpdatedAt = now;
                    purchaseRequest.UpdatedById = userId;
                    _db.StatusLogs.Add(new StatusLog
                    {
                        DocType = "PURCHASE_REQUEST",
                        DocId = purchaseRequest.Id,
                        OldStatus = oldPrStatus,
                        NewStatus = purchaseRequest.Status,
                        Action = "ProcurementCompleted",
                        StepName = "採購完成",
                        ChangedById = userId,
                        ChangedAt = now,
                        Remark = $"採購案件 {procurementCase.ProcurementNo} 因下包合約 {contract.ContractNo} 結案而同步完成。"
                    });
                }
            }
        }

        private async Task ValidateCloseAsync(int id, CancellationToken cancellationToken)
        {
            var contract = await _db.ProjectContracts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken);
            if (contract == null)
            {
                throw new KeyNotFoundException("找不到指定的合約資料。");
            }
            if (!contract.IsActive)
            {
                throw new InvalidOperationException("停用中的合約不可結案。");
            }
            if (string.Equals(contract.ContractStatusCode, "COMPLETED", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("此合約已經結案。");
            }
            if (!string.Equals(contract.ContractTypeCode, "SUBCONTRACT", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("目前僅下包合約使用此結案流程。");
            }
            if (!string.Equals(contract.ContractStatusCode, "SIGNED", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(contract.ContractStatusCode, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("合約須為已簽約或執行中狀態才可結案。");
            }

            var valuations = await _db.ProjectContractValuations.AsNoTracking()
                .Where(x => x.ProjectContractId == id
                    && x.DeletedAt == null
                    && x.IsActive
                    && x.ValuationStatusCode != "CANCELLED")
                .OrderBy(x => x.ValuationPeriodNo ?? int.MaxValue)
                .ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);

            if (valuations.Count == 0)
            {
                throw new InvalidOperationException("尚無有效的下包估驗紀錄，無法結案。");
            }
            if (valuations.Any(x => !string.Equals(x.ValuationStatusCode, "PAID", StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException("仍有估驗尚未完成付款，請先完成所有估驗付款。");
            }
            if (!valuations.Any(x => x.IsFinalPayment))
            {
                throw new InvalidOperationException("尚未建立完工／尾款估驗，無法結案。");
            }
            if (valuations.Where(x => x.IsFinalPayment).Any(x => !string.Equals(x.ValuationStatusCode, "PAID", StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException("完工／尾款估驗尚未完成付款，無法結案。");
            }

            const decimal tolerance = 0.01m;
            if (valuations.Any(x => (x.PaidAmount ?? 0m) + tolerance < (x.PayableAmount ?? 0m)))
            {
                throw new InvalidOperationException("估驗已付金額仍小於應付金額，請先完成付款。");
            }
            if (valuations.Any(x => (x.RetentionAmount ?? 0m) > tolerance || (x.WithholdingAmount ?? 0m) > tolerance))
            {
                throw new InvalidOperationException("仍有保留款或暫扣款未結清，無法結案。");
            }

            var finalContractAmount = contract.FinalContractAmount ?? contract.ContractAmount ?? contract.OriginalAmount ?? 0m;
            var totalValuationExcludingTax = valuations.Sum(x => x.ValuationAmountExcludingTax ?? 0m);
            if (finalContractAmount > tolerance && Math.Abs(totalValuationExcludingTax - finalContractAmount) > tolerance)
            {
                throw new InvalidOperationException($"累計估驗未稅金額 {totalValuationExcludingTax:N0} 與最終合約未稅金額 {finalContractAmount:N0} 不一致，無法結案。");
            }
        }

        public async Task<bool> CanCancelPurchaseOrderConversionAsync(int id, CancellationToken cancellationToken = default)
        {
            var entity = await _db.ProjectContracts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken);
            if (entity == null || !entity.SourcePurchaseOrderId.HasValue)
            {
                return false;
            }

            var canCancelStatus = string.Equals(entity.ContractStatusCode, "SIGNED", StringComparison.OrdinalIgnoreCase)
                || string.Equals(entity.ContractStatusCode, "DRAFT", StringComparison.OrdinalIgnoreCase);
            if (!canCancelStatus)
            {
                return false;
            }

            var hasValuation = await _db.ProjectContractValuations.AsNoTracking()
                .AnyAsync(x => x.ProjectContractId == id && x.DeletedAt == null, cancellationToken);
            if (hasValuation) return false;

            var hasBilling = await _db.ProjectContractBillings.AsNoTracking()
                .AnyAsync(x => x.ProjectContractId == id && x.DeletedAt == null, cancellationToken);
            if (hasBilling) return false;

            var hasChange = await _db.ProjectContractChanges.AsNoTracking()
                .AnyAsync(x => x.ProjectContractId == id && x.DeletedAt == null, cancellationToken);
            return !hasChange;
        }

        public async Task CancelPurchaseOrderConversionAsync(int id, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var entity = await _db.ProjectContracts.FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException("找不到指定的合約資料。");
            }
            if (!entity.SourcePurchaseOrderId.HasValue)
            {
                throw new InvalidOperationException("此合約不是由採購單轉入，無法取消轉換。");
            }
            var canCancelStatus = string.Equals(entity.ContractStatusCode, "SIGNED", StringComparison.OrdinalIgnoreCase)
                || string.Equals(entity.ContractStatusCode, "DRAFT", StringComparison.OrdinalIgnoreCase); // 相容 091 前既有轉入草稿
            if (!canCancelStatus)
            {
                throw new InvalidOperationException("目前合約狀態不可取消轉下包合約。");
            }

            var hasValuation = await _db.ProjectContractValuations.AsNoTracking()
                .AnyAsync(x => x.ProjectContractId == id && x.DeletedAt == null, cancellationToken);
            var hasBilling = await _db.ProjectContractBillings.AsNoTracking()
                .AnyAsync(x => x.ProjectContractId == id && x.DeletedAt == null, cancellationToken);
            var hasChange = await _db.ProjectContractChanges.AsNoTracking()
                .AnyAsync(x => x.ProjectContractId == id && x.DeletedAt == null, cancellationToken);
            if (hasValuation || hasBilling || hasChange)
            {
                throw new InvalidOperationException("此下包合約已有估驗、請款或合約變更紀錄，無法取消轉換。");
            }

            var now = DateTime.UtcNow;
            entity.SourcePurchaseOrderId = null;
            entity.IsActive = false;
            entity.DeletedById = currentEmployeeId;
            entity.DeletedAt = now;
            entity.UpdatedById = currentEmployeeId;
            entity.UpdatedAt = now;
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<LookupOptionDto>> GetContractTypeOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await GetCodeOptionsAsync(ContractTypeCodeType, cancellationToken);
        }

        public async Task<IReadOnlyList<LookupOptionDto>> GetContractStatusOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await GetCodeOptionsAsync(ContractStatusCodeType, cancellationToken);
        }

        public async Task<IReadOnlyList<LookupOptionDto>> GetCurrencyOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.Currencies.AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.CurrencyCode)
                .Select(x => new LookupOptionDto { Id = x.Id, Code = x.CurrencyCode, Name = x.CurrencyName })
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<LookupOptionDto>> SearchProjectLookupOptionsAsync(string? keyword, int take = 20, CancellationToken cancellationToken = default)
        {
            var query = _db.Projects.AsNoTracking().Where(x => x.IsActive).AsQueryable();
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var keywordText = keyword.Trim();
                query = query.Where(x => x.ProjectNo.Contains(keywordText) || x.ProjectNameCN.Contains(keywordText) || (x.ProjectNameEN != null && x.ProjectNameEN.Contains(keywordText)));
            }

            return await query.OrderByDescending(x => x.Id).Take(take)
                .Select(x => new LookupOptionDto { Id = x.Id, Code = x.ProjectNo, Name = x.ProjectNo + " " + x.ProjectNameCN })
                .ToListAsync(cancellationToken);
        }

        public async Task<LookupOptionDto?> GetProjectLookupOptionByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            return await _db.Projects.AsNoTracking().Where(x => x.Id == id)
                .Select(x => new LookupOptionDto { Id = x.Id, Code = x.ProjectNo, Name = x.ProjectNo + " " + x.ProjectNameCN })
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<LookupOptionDto>> SearchVendorLookupOptionsAsync(string? keyword, int take = 20, CancellationToken cancellationToken = default)
        {
            var query = _db.Vendors.AsNoTracking().Where(x => x.IsActive).AsQueryable();
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var keywordText = keyword.Trim();
                query = query.Where(x => x.VendorName.Contains(keywordText) || (x.VendorCode != null && x.VendorCode.Contains(keywordText)) || (x.TaxIdNumber != null && x.TaxIdNumber.Contains(keywordText)));
            }

            return await query.OrderBy(x => x.SortOrder).ThenBy(x => x.VendorName).Take(take)
                .Select(x => new LookupOptionDto { Id = x.Id, Code = x.VendorCode, Name = x.VendorName })
                .ToListAsync(cancellationToken);
        }

        public async Task<LookupOptionDto?> GetVendorLookupOptionByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            return await _db.Vendors.AsNoTracking().Where(x => x.Id == id)
                .Select(x => new LookupOptionDto { Id = x.Id, Code = x.VendorCode, Name = x.VendorName })
                .FirstOrDefaultAsync(cancellationToken);
        }

        private async Task EnrichReadOnlyMetadataAsync(IReadOnlyList<ProjectContractListItemDto> items, CancellationToken cancellationToken)
        {
            if (items.Count == 0)
            {
                return;
            }

            foreach (var item in items)
            {
                item.DocumentRequiredCount = 7;
                item.DocumentReadyCount =
                    (item.HasPurchaseOrder ? 1 : 0) +
                    (item.HasContractDocument ? 1 : 0) +
                    (item.HasValuationDocument ? 1 : 0) +
                    (item.HasChangeOrderDocument ? 1 : 0) +
                    (item.HasRetentionDocument ? 1 : 0) +
                    (item.HasWarrantyBond ? 1 : 0) +
                    (item.HasPerformanceBond ? 1 : 0);
            }

            var referenceIds = items.Select(x => x.Id.ToString()).Distinct().ToList();

            var fileCounts = await _db.FileMasters.AsNoTracking()
                .Where(x => x.ModuleCode == ProjectContractFileModuleCode
                            && x.ReferenceType == ProjectContractFileReferenceType
                            && referenceIds.Contains(x.ReferenceId)
                            && x.IsActive
                            && x.DeletedAt == null)
                .GroupBy(x => x.ReferenceId)
                .Select(x => new { ReferenceId = x.Key, Count = x.Count() })
                .ToListAsync(cancellationToken);

            var fileCountMap = fileCounts.ToDictionary(x => x.ReferenceId, x => x.Count, StringComparer.OrdinalIgnoreCase);

            foreach (var item in items)
            {
                if (fileCountMap.TryGetValue(item.Id.ToString(), out var count))
                {
                    item.ContractFileCount = count;
                }
            }
        }

        private IQueryable<ProjectContractListItemDto> BuildListQuery()
        {
            return from contract in _db.ProjectContracts.AsNoTracking()
                   join project in _db.Projects.AsNoTracking() on contract.ProjectId equals project.Id
                   join type in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == ContractTypeCodeType) on contract.ContractTypeCode equals type.Code
                   join status in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == ContractStatusCodeType) on contract.ContractStatusCode equals status.Code
                   join legacyVendor in _db.Vendors.AsNoTracking() on contract.VendorId equals legacyVendor.Id into legacyVendorJoin
                   from legacyVendor in legacyVendorJoin.DefaultIfEmpty()
                   join ownerVendor in _db.Vendors.AsNoTracking() on contract.OwnerVendorId equals ownerVendor.Id into ownerVendorJoin
                   from ownerVendor in ownerVendorJoin.DefaultIfEmpty()
                   join contractVendor in _db.Vendors.AsNoTracking() on contract.ContractVendorId equals contractVendor.Id into contractVendorJoin
                   from contractVendor in contractVendorJoin.DefaultIfEmpty()
                   join currency in _db.Currencies.AsNoTracking() on contract.CurrencyId equals currency.Id into currencyJoin
                   from currency in currencyJoin.DefaultIfEmpty()
                   join termJoin in _db.ProjectContractTerms.AsNoTracking() on contract.Id equals termJoin.ProjectContractId into termGroup
                   from term in termGroup.DefaultIfEmpty()
                   join documentJoin in _db.ProjectContractDocumentStatuses.AsNoTracking() on contract.Id equals documentJoin.ProjectContractId into documentGroup
                   from document in documentGroup.DefaultIfEmpty()
                   where contract.DeletedAt == null
                   select new ProjectContractListItemDto
                   {
                       Id = contract.Id,
                       ProjectId = contract.ProjectId,
                       CreatedById = contract.CreatedById,
                       ProjectNo = project.ProjectNo,
                       ProjectNameCN = project.ProjectNameCN,
                       ContractTypeCode = contract.ContractTypeCode,
                       ContractTypeName = type.Name,
                       ContractNo = contract.ContractNo,
                       ProjectVendorContractNo = contract.ProjectVendorContractNo,
                       ContractName = contract.ContractName,
                       SourcePurchaseOrderId = contract.SourcePurchaseOrderId,
                       SourcePurchaseOrderNo = contract.SourcePurchaseOrderId.HasValue ? _db.PurchaseOrders.Where(po => po.Id == contract.SourcePurchaseOrderId.Value).Select(po => po.PONo).FirstOrDefault() : null,
                       VendorId = contract.VendorId,
                       VendorCode = legacyVendor != null ? legacyVendor.VendorCode : null,
                       VendorName = legacyVendor != null ? legacyVendor.VendorName : null,
                       OwnerVendorId = contract.OwnerVendorId,
                       OwnerVendorName = ownerVendor != null ? ownerVendor.VendorName : null,
                       ContractVendorId = contract.ContractVendorId,
                       ContractVendorName = contractVendor != null ? contractVendor.VendorName : null,
                       CurrencyId = contract.CurrencyId,
                       CurrencyCode = currency != null ? currency.CurrencyCode : null,
                       CurrencyName = currency != null ? currency.CurrencyName : null,
                       CurrencySymbol = currency != null ? currency.Symbol : null,
                       OriginalAmount = contract.OriginalAmount,
                       TaxAmount = contract.TaxAmount,
                       TotalAmount = contract.TotalAmount,
                       BudgetAmount = contract.BudgetAmount,
                       ContractAmount = contract.ContractAmount,
                       ChangeAmount = contract.ChangeAmount,
                       FinalContractAmount = contract.FinalContractAmount,
                       BilledAmount = contract.BilledAmount,
                       BillingPercent = contract.BillingPercent,
                       InvoiceCount = contract.InvoiceCount,
                       BillingPeriodCount = contract.BillingPeriodCount,
                       ContractStartDate = contract.ContractStartDate,
                       ContractEndDate = contract.ContractEndDate,
                       SignedDate = contract.SignedDate,
                       NextBillingDate = contract.NextBillingDate,
                       ValuationDate = contract.ValuationDate,
                       CompletionDate = contract.CompletionDate,
                       ContractStatusCode = contract.ContractStatusCode,
                       ContractStatusName = status.Name,
                       Description = contract.Description,
                       Remark = contract.Remark,
                       ConstructionPeriodText = term != null ? term.ConstructionPeriodText : null,
                       BillingDayText = term != null ? term.BillingDayText : null,
                       PaymentTermText = term != null ? term.PaymentTermText : null,
                       PerformanceBondText = term != null ? term.PerformanceBondText : null,
                       AdvancePaymentText = term != null ? term.AdvancePaymentText : null,
                       ProgressPaymentText = term != null ? term.ProgressPaymentText : null,
                       RetentionPaymentText = term != null ? term.RetentionPaymentText : null,
                       WarrantyText = term != null ? term.WarrantyText : null,
                       GuaranteeAmount = term != null ? term.GuaranteeAmount : null,
                       WarrantyStartDate = term != null ? term.WarrantyStartDate : null,
                       WarrantyEndDate = term != null ? term.WarrantyEndDate : null,
                       TermDescription = term != null ? term.Description : null,
                       HasPurchaseOrder = document != null && document.HasPurchaseOrder,
                       HasContractDocument = document != null && document.HasContractDocument,
                       HasValuationDocument = document != null && document.HasValuationDocument,
                       HasChangeOrderDocument = document != null && document.HasChangeOrderDocument,
                       HasRetentionDocument = document != null && document.HasRetentionDocument,
                       HasWarrantyBond = document != null && document.HasWarrantyBond,
                       HasPerformanceBond = document != null && document.HasPerformanceBond,
                       DocumentRemark = document != null ? document.Remark : null,
                       IsActive = contract.IsActive
                   };
        }


        private static IQueryable<ProjectContractListItemDto> ApplyDataAccess(
            IQueryable<ProjectContractListItemDto> query,
            ProjectDataAccessContext access)
        {
            if (access.HasGlobalAccess)
            {
                return query;
            }

            var projectScopeIds = access.ProjectScopeProjectIds.ToArray();
            var ownScopeIds = access.OwnScopeProjectIds.ToArray();
            if (projectScopeIds.Length == 0 && ownScopeIds.Length == 0)
            {
                return query.Where(_ => false);
            }

            if (!access.EmployeeId.HasValue || ownScopeIds.Length == 0)
            {
                return query.Where(x => projectScopeIds.Contains(x.ProjectId));
            }

            var employeeId = access.EmployeeId.Value;
            return query.Where(x =>
                projectScopeIds.Contains(x.ProjectId) ||
                (ownScopeIds.Contains(x.ProjectId) && x.CreatedById == employeeId));
        }

        private async Task<IReadOnlyList<LookupOptionDto>> GetCodeOptionsAsync(string codeType, CancellationToken cancellationToken)
        {
            return await _db.CommonCodes.AsNoTracking()
                .Where(x => x.CodeType == codeType && x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Code)
                .Select(x => new LookupOptionDto { Id = x.Id, Code = x.Code, Name = x.Name })
                .ToListAsync(cancellationToken);
        }

        private static string NormalizeContractTypeCode(string? contractTypeCode)
        {
            if (string.IsNullOrWhiteSpace(contractTypeCode)) return string.Empty;
            var normalized = contractTypeCode.Trim().ToUpperInvariant();
            return normalized switch
            {
                "OWNER" => "OWNER",
                "SUBCONTRACT" => "SUBCONTRACT",
                "PURCHASE" => "PURCHASE",
                "SERVICE" => "SERVICE",
                "OTHER" => "OTHER",
                _ => string.Empty
            };
        }

        private static string? Clean(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static bool IsProjectSummaryContract(ProjectContractListItemDto item)
        {
            if (!item.IsActive)
            {
                return false;
            }

            return ProjectAmountSummaryRules.IsEffectiveContract(item.ContractStatusCode);
        }

        private static decimal GetOriginalContractAmountForSummary(ProjectContractListItemDto item)
        {
            return item.ContractAmount ?? item.TotalAmount ?? item.OriginalAmount ?? 0m;
        }

        private static decimal GetCurrentContractAmountForSummary(ProjectContractListItemDto item)
        {
            return item.FinalContractAmount ?? item.ContractAmount ?? item.TotalAmount ?? item.OriginalAmount ?? 0m;
        }

        private static void ApplyContractValues(ProjectContract entity, ProjectContractEditDto input, int? currentEmployeeId, DateTime now, bool isCreate)
        {
            entity.ProjectId = input.ProjectId;
            entity.ContractTypeCode = input.ContractTypeCode.Trim();
            entity.ContractNo = input.ContractNo.Trim();
            entity.ProjectVendorContractNo = Clean(input.ProjectVendorContractNo);
            entity.ContractName = input.ContractName.Trim();
            if (isCreate) entity.SourcePurchaseOrderId = input.SourcePurchaseOrderId;
            entity.OwnerVendorId = input.OwnerVendorId;
            entity.ContractVendorId = input.ContractVendorId;
            entity.VendorId = input.ContractVendorId ?? input.OwnerVendorId ?? input.VendorId;
            entity.CurrencyId = input.CurrencyId;
            entity.OriginalAmount = input.OriginalAmount;
            entity.TaxAmount = input.TaxAmount;
            entity.BudgetAmount = input.BudgetAmount;
            entity.ContractAmount = input.ContractAmount;

            // 追加減金額、變更後合約金額由合約變更紀錄加總，不接受表單手動回寫。
            // 先依目前已保存的 ChangeAmount 做即時基礎計算，儲存後再由 RecalculateContractAmountsFromChangesAsync 依變更紀錄重算一次。
            var baseAmount = GetBaseContractAmount(input.ContractAmount, input.OriginalAmount, input.TotalAmount, input.TaxAmount);
            var changeAmount = isCreate ? 0m : (entity.ChangeAmount ?? 0m);
            entity.ChangeAmount = changeAmount;
            entity.FinalContractAmount = CalculateFinalContractAmount(baseAmount, changeAmount);
            entity.TotalAmount = CalculateContractTotalAmount(entity.FinalContractAmount, input.TaxAmount, input.TotalAmount);

            // 累計工程款、計價執行率、發票數量與請款總期數，
            // 僅能由請款／估驗服務依有效紀錄重新統計，不接受表單 POST 回寫。
            if (isCreate)
            {
                entity.BilledAmount = 0m;
                entity.BillingPercent = 0m;
                entity.InvoiceCount = 0;
                entity.BillingPeriodCount = 0;
            }
            entity.ContractStartDate = input.ContractStartDate;
            entity.ContractEndDate = input.ContractEndDate;
            entity.SignedDate = input.SignedDate;
            entity.NextBillingDate = input.NextBillingDate;
            entity.ValuationDate = input.ValuationDate;
            entity.CompletionDate = input.CompletionDate;
            entity.ContractStatusCode = input.ContractStatusCode.Trim();
            entity.Description = Clean(input.Description);
            entity.Remark = Clean(input.Remark);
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

        private async Task RecalculateContractAmountsFromChangesAsync(int projectContractId, int? currentEmployeeId, CancellationToken cancellationToken)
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
                var signedAmount = GetSignedChangeAmount(change.ChangeTypeCode, change.ChangeAmount);
                change.OriginalContractAmount = runningAmount;
                runningAmount += signedAmount;
                change.NewContractAmount = runningAmount;
                change.UpdatedById = currentEmployeeId;
                change.UpdatedAt = now;
            }

            contract.ChangeAmount = runningAmount - baseAmount;
            contract.FinalContractAmount = runningAmount;
            await ApplyAutomaticTaxAsync(contract, cancellationToken);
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

        private async Task ApplyAutomaticTaxAsync(ProjectContract entity, CancellationToken cancellationToken)
        {
            var currencyCode = entity.CurrencyId.HasValue
                ? await _db.Currencies.AsNoTracking()
                    .Where(x => x.Id == entity.CurrencyId.Value)
                    .Select(x => x.CurrencyCode)
                    .FirstOrDefaultAsync(cancellationToken)
                : null;

            var finalAmount = entity.FinalContractAmount;
            if (!finalAmount.HasValue)
            {
                entity.TaxAmount = null;
                entity.TotalAmount = null;
                return;
            }

            entity.TaxAmount = string.Equals(currencyCode?.Trim(), "TWD", StringComparison.OrdinalIgnoreCase)
                ? Math.Round(finalAmount.Value * 0.05m, 2, MidpointRounding.AwayFromZero)
                : 0m;
            entity.TotalAmount = finalAmount.Value + entity.TaxAmount.Value;
        }

        private static decimal? CalculateFinalContractAmount(decimal? baseAmount, decimal changeAmount)
        {
            return baseAmount.HasValue || changeAmount != 0m
                ? (baseAmount ?? 0m) + changeAmount
                : null;
        }

        private static decimal? CalculateContractTotalAmount(decimal? finalContractAmount, decimal? taxAmount, decimal? fallbackTotalAmount)
        {
            return finalContractAmount.HasValue || taxAmount.HasValue
                ? (finalContractAmount ?? 0m) + (taxAmount ?? 0m)
                : fallbackTotalAmount;
        }

        private static decimal GetSignedChangeAmount(string? changeTypeCode, decimal changeAmount)
        {
            return (changeTypeCode ?? string.Empty).Trim().ToUpperInvariant() switch
            {
                "DEDUCT" => -Math.Abs(changeAmount),
                "ADD" => Math.Abs(changeAmount),
                _ => changeAmount
            };
        }

        private async Task UpsertTermAsync(int projectContractId, ProjectContractEditDto input, int? currentEmployeeId, DateTime now, CancellationToken cancellationToken)
        {
            var entity = await _db.ProjectContractTerms.FirstOrDefaultAsync(x => x.ProjectContractId == projectContractId, cancellationToken);
            if (entity == null)
            {
                entity = new ProjectContractTerm
                {
                    ProjectContractId = projectContractId,
                    CreatedById = currentEmployeeId,
                    CreatedAt = now
                };
                _db.ProjectContractTerms.Add(entity);
            }
            else
            {
                entity.UpdatedById = currentEmployeeId;
                entity.UpdatedAt = now;
            }

            entity.ConstructionPeriodText = Clean(input.ConstructionPeriodText);
            entity.BillingDayText = Clean(input.BillingDayText);
            entity.PaymentTermText = Clean(input.PaymentTermText);
            entity.PerformanceBondText = Clean(input.PerformanceBondText);
            entity.AdvancePaymentText = Clean(input.AdvancePaymentText);
            entity.ProgressPaymentText = Clean(input.ProgressPaymentText);
            entity.RetentionPaymentText = Clean(input.RetentionPaymentText);
            entity.WarrantyText = Clean(input.WarrantyText);
            entity.GuaranteeAmount = input.GuaranteeAmount;
            entity.WarrantyStartDate = input.WarrantyStartDate;
            entity.WarrantyEndDate = input.WarrantyEndDate;
            entity.Description = Clean(input.TermDescription);
        }

        private async Task UpsertDocumentStatusAsync(int projectContractId, ProjectContractEditDto input, int? currentEmployeeId, DateTime now, CancellationToken cancellationToken)
        {
            var entity = await _db.ProjectContractDocumentStatuses.FirstOrDefaultAsync(x => x.ProjectContractId == projectContractId, cancellationToken);
            if (entity == null)
            {
                entity = new ProjectContractDocumentStatus
                {
                    ProjectContractId = projectContractId,
                    CreatedById = currentEmployeeId,
                    CreatedAt = now
                };
                _db.ProjectContractDocumentStatuses.Add(entity);
            }
            else
            {
                entity.UpdatedById = currentEmployeeId;
                entity.UpdatedAt = now;
            }

            entity.HasPurchaseOrder = input.HasPurchaseOrder;
            entity.HasContractDocument = input.HasContractDocument;
            entity.HasValuationDocument = input.HasValuationDocument;
            entity.HasChangeOrderDocument = input.HasChangeOrderDocument;
            entity.HasRetentionDocument = input.HasRetentionDocument;
            entity.HasWarrantyBond = input.HasWarrantyBond;
            entity.HasPerformanceBond = input.HasPerformanceBond;
            entity.Remark = Clean(input.DocumentRemark);
        }

        private async Task ValidateAsync(ProjectContractEditDto input, int? currentId, CancellationToken cancellationToken)
        {
            if (!await _db.Projects.AnyAsync(x => x.Id == input.ProjectId, cancellationToken))
            {
                throw new InvalidOperationException("所屬專案不存在。");
            }

            if (await _db.ProjectContracts.AnyAsync(x => x.DeletedAt == null && x.ContractNo == input.ContractNo.Trim() && (!currentId.HasValue || x.Id != currentId.Value), cancellationToken))
            {
                throw new InvalidOperationException("合約編號不可重複。");
            }

            if (!await _db.CommonCodes.AnyAsync(x => x.CodeType == ContractTypeCodeType && x.Code == input.ContractTypeCode && x.IsActive, cancellationToken))
            {
                throw new InvalidOperationException("合約類型代碼不存在或未啟用。");
            }

            if (!await _db.CommonCodes.AnyAsync(x => x.CodeType == ContractStatusCodeType && x.Code == input.ContractStatusCode && x.IsActive, cancellationToken))
            {
                throw new InvalidOperationException("合約狀態代碼不存在或未啟用。");
            }

            var vendorIds = new[] { input.VendorId, input.OwnerVendorId, input.ContractVendorId }.Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToList();
            foreach (var vendorId in vendorIds)
            {
                if (!await _db.Vendors.AnyAsync(x => x.Id == vendorId, cancellationToken))
                {
                    throw new InvalidOperationException("廠商 / 業主資料不存在。");
                }
            }

            if (input.CurrencyId.HasValue && !await _db.Currencies.AnyAsync(x => x.Id == input.CurrencyId.Value, cancellationToken))
            {
                throw new InvalidOperationException("幣別資料不存在。");
            }

            if (input.SourcePurchaseOrderId.HasValue)
            {
                var po = await _db.PurchaseOrders.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.Id == input.SourcePurchaseOrderId.Value && x.IsActive, cancellationToken)
                    ?? throw new InvalidOperationException("來源採購單不存在。");
                if (po.Status != PurchaseOrderStatusCodes.Approved)
                    throw new InvalidOperationException("來源採購單必須為紙本已核准且尚未正式下單，才能建立下包合約。");
                if (!po.ProjectId.HasValue || po.ProjectId.Value != input.ProjectId)
                    throw new InvalidOperationException("來源採購單與合約所屬專案不一致。");
                if (!string.Equals(input.ContractTypeCode, "SUBCONTRACT", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("採購單只能轉為下包合約。");

                var projectParty = await _db.Projects.AsNoTracking()
                    .Where(x => x.Id == po.ProjectId.Value && x.IsActive)
                    .Select(x => new { x.OwnerID, x.OrdererID })
                    .FirstOrDefaultAsync(cancellationToken);

                int? expectedOwnerVendorId = null;
                if (projectParty?.OrdererID is > 0 and <= int.MaxValue)
                    expectedOwnerVendorId = (int)projectParty.OrdererID.Value;
                else if (projectParty?.OwnerID is > 0 and <= int.MaxValue)
                    expectedOwnerVendorId = (int)projectParty.OwnerID.Value;

                if (input.OwnerVendorId != expectedOwnerVendorId)
                    throw new InvalidOperationException("下包合約甲方／發包方必須與專案的簽約主體一致。");
                if (input.ContractVendorId != po.VendorId)
                    throw new InvalidOperationException("下包合約乙方／承攬廠商必須與來源採購單供應商一致。");
                if (await _db.ProjectContracts.AnyAsync(x => x.SourcePurchaseOrderId == po.Id && x.DeletedAt == null && (!currentId.HasValue || x.Id != currentId.Value), cancellationToken))
                    throw new InvalidOperationException("此採購單已建立下包合約，不可重複轉換。");
            }

            NumberRangeValidator.ThrowIfNegative(input.OriginalAmount, "原幣金額");
            NumberRangeValidator.ThrowIfNegative(input.TaxAmount, "稅額");
            NumberRangeValidator.ThrowIfNegative(input.TotalAmount, "合約總額");
            NumberRangeValidator.ThrowIfNegative(input.BudgetAmount, "原預算");
            NumberRangeValidator.ThrowIfNegative(input.ContractAmount, "合約金額");
            NumberRangeValidator.ThrowIfNegative(input.FinalContractAmount, "變更後合約金額");
            NumberRangeValidator.ThrowIfNegative(input.BilledAmount, "累計工程款");
            NumberRangeValidator.ThrowIfNegative(input.GuaranteeAmount, "保證款");
            NumberRangeValidator.ThrowIfNegative(input.InvoiceCount, "發票數量");
            NumberRangeValidator.ThrowIfNegative(input.BillingPeriodCount, "請款總期數");
            NumberRangeValidator.ThrowIfOutOfRange(input.BillingPercent, 0m, 100m, "計價執行 %");

            DateRangeValidator.ThrowIfEndNotAfter(input.ContractStartDate, input.ContractEndDate, "工期起日", "工期迄日");
            DateRangeValidator.ThrowIfEndNotAfter(input.WarrantyStartDate, input.WarrantyEndDate, "保固起日", "保固迄日");
        }
    }
}
