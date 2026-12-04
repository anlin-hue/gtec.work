using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Project
{
    public class ProjectAmountSummaryService : IProjectAmountSummaryService
    {
        private readonly ApplicationDbContext _db;

        public ProjectAmountSummaryService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<ProjectAmountSummaryDto> GetSummaryAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var summaries = await GetSummariesAsync(new[] { projectId }, cancellationToken);
            return summaries.TryGetValue(projectId, out var summary)
                ? summary
                : ProjectAmountSummaryDto.Empty(projectId);
        }

        public async Task<IReadOnlyDictionary<int, ProjectAmountSummaryDto>> GetSummariesAsync(IEnumerable<int> projectIds, CancellationToken cancellationToken = default)
        {
            var ids = projectIds
                .Where(x => x > 0)
                .Distinct()
                .ToList();

            var result = ids.ToDictionary(x => x, x => ProjectAmountSummaryDto.Empty(x));
            if (ids.Count == 0)
            {
                return result;
            }

            await ApplyContractSummariesAsync(ids, result, cancellationToken);
            await ApplyCurrentBudgetSummariesAsync(ids, result, cancellationToken);
            await ApplyOverdueReceivableSummariesAsync(ids, result, cancellationToken);

            foreach (var summary in result.Values)
            {
                // 財務公式統一以「收入端合約金額」為分母：優先使用上包合約；若未區分上包，則 fallback 到全部有效合約。
                summary.RevenueOriginalContractAmount = summary.OwnerContractCount > 0
                    ? summary.OwnerOriginalContractAmount
                    : summary.OriginalContractAmount;
                summary.RevenueContractAmount = summary.OwnerContractCount > 0
                    ? summary.OwnerCurrentContractAmount
                    : summary.CurrentContractAmount;
                summary.RevenueBilledAmount = summary.OwnerContractCount > 0
                    ? summary.OwnerBilledAmount
                    : summary.BilledAmount;

                summary.EstimatedGrossProfit = summary.RevenueContractAmount - summary.SubcontractCurrentAmount;
                summary.EstimatedGrossMarginRate = summary.RevenueContractAmount == 0m
                    ? null
                    : Math.Round(summary.EstimatedGrossProfit / summary.RevenueContractAmount * 100m, 2);

                summary.BudgetGrossProfit = summary.RevenueContractAmount - summary.BudgetAmount;
                summary.BudgetGrossMarginRate = summary.RevenueContractAmount == 0m
                    ? null
                    : Math.Round(summary.BudgetGrossProfit / summary.RevenueContractAmount * 100m, 2);

                summary.UnbilledAmount = Math.Max(0m, summary.RevenueContractAmount - summary.RevenueBilledAmount);
                summary.BillingCompletionRate = summary.RevenueContractAmount == 0m
                    ? null
                    : Math.Round(summary.RevenueBilledAmount / summary.RevenueContractAmount * 100m, 2);
                summary.BillingCompletionPercent = summary.BillingCompletionRate ?? 0m;

                summary.BudgetCoverageRate = summary.RevenueContractAmount == 0m
                    ? null
                    : Math.Round(summary.BudgetAmount / summary.RevenueContractAmount * 100m, 2);
                summary.BudgetCoveragePercent = summary.BudgetCoverageRate ?? 0m;
            }

            return result;
        }

        private async Task ApplyContractSummariesAsync(
            IReadOnlyCollection<int> projectIds,
            IDictionary<int, ProjectAmountSummaryDto> result,
            CancellationToken cancellationToken)
        {
            var effectiveContractStatusCodes = ProjectAmountSummaryRules.EffectiveContractStatusCodes;
            var contractRows = await _db.ProjectContracts.AsNoTracking()
                .Where(x => projectIds.Contains(x.ProjectId)
                    && x.IsActive
                    && x.DeletedAt == null
                    && effectiveContractStatusCodes.Contains(x.ContractStatusCode))
                .Select(x => new
                {
                    x.Id,
                    x.ProjectId,
                    x.ContractTypeCode,
                    OriginalAmount = x.ContractTypeCode == "SUBCONTRACT"
                        ? (x.ContractAmount ?? x.OriginalAmount ?? 0m)
                        : (x.ContractAmount ?? x.TotalAmount ?? x.OriginalAmount ?? 0m),
                    CurrentAmount = x.ContractTypeCode == "SUBCONTRACT"
                        ? (x.FinalContractAmount ?? x.ContractAmount ?? x.OriginalAmount ?? 0m)
                        : (x.FinalContractAmount ?? x.ContractAmount ?? x.TotalAmount ?? x.OriginalAmount ?? 0m),
                    ChangeAmount = x.ChangeAmount ?? 0m
                })
                .ToListAsync(cancellationToken);

            var contractIds = contractRows.Select(x => x.Id).Distinct().ToList();
            var billingAmountMap = await GetEffectiveBillingAmountMapAsync(contractIds, cancellationToken);
            var valuationAmountMap = await GetEffectiveValuationAmountMapAsync(contractIds, cancellationToken);

            var rows = contractRows.Select(x =>
            {
                var billedAmount = string.Equals(x.ContractTypeCode, "OWNER", StringComparison.OrdinalIgnoreCase)
                    ? billingAmountMap.GetValueOrDefault(x.Id)
                    : string.Equals(x.ContractTypeCode, "SUBCONTRACT", StringComparison.OrdinalIgnoreCase)
                        ? valuationAmountMap.GetValueOrDefault(x.Id)
                        : 0m;

                return new
                {
                    x.Id,
                    x.ProjectId,
                    x.ContractTypeCode,
                    x.OriginalAmount,
                    x.CurrentAmount,
                    x.ChangeAmount,
                    BilledAmount = billedAmount
                };
            }).ToList();

            foreach (var group in rows.GroupBy(x => x.ProjectId))
            {
                if (!result.TryGetValue(group.Key, out var summary))
                {
                    continue;
                }

                summary.OriginalContractAmount = group.Sum(x => x.OriginalAmount);
                summary.CurrentContractAmount = group.Sum(x => x.CurrentAmount);
                summary.EffectiveContractCount = group.Count();
                summary.ChangeAmount = group.Sum(x => x.ChangeAmount);
                summary.BilledAmount = group.Sum(x => x.BilledAmount);
                var ownerRows = group.Where(x => string.Equals(x.ContractTypeCode, "OWNER", StringComparison.OrdinalIgnoreCase)).ToList();
                summary.OwnerOriginalContractAmount = ownerRows.Sum(x => x.OriginalAmount);
                summary.OwnerCurrentContractAmount = ownerRows.Sum(x => x.CurrentAmount);
                summary.OwnerContractCount = ownerRows.Count;
                summary.OwnerBilledAmount = ownerRows.Sum(x => x.BilledAmount);

                var unbilledRows = ownerRows.Count > 0 ? ownerRows : group.ToList();
                summary.UnbilledContractCount = unbilledRows.Count(x => x.CurrentAmount > 0m && x.BilledAmount < x.CurrentAmount);

                var subcontractRows = group.Where(x => string.Equals(x.ContractTypeCode, "SUBCONTRACT", StringComparison.OrdinalIgnoreCase)).ToList();
                summary.SubcontractOriginalAmount = subcontractRows.Sum(x => x.OriginalAmount);
                summary.SubcontractCurrentAmount = subcontractRows.Sum(x => x.CurrentAmount);
                summary.SubcontractCount = subcontractRows.Count;
                summary.SubcontractValuationAmount = subcontractRows.Sum(x => x.BilledAmount);

                var otherRows = group.Where(x =>
                    !string.Equals(x.ContractTypeCode, "OWNER", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(x.ContractTypeCode, "SUBCONTRACT", StringComparison.OrdinalIgnoreCase)).ToList();
                summary.OtherOriginalContractAmount = otherRows.Sum(x => x.OriginalAmount);
                summary.OtherCurrentContractAmount = otherRows.Sum(x => x.CurrentAmount);
                summary.OtherContractCount = otherRows.Count;
            }
        }

        private async Task<IReadOnlyDictionary<int, decimal>> GetEffectiveBillingAmountMapAsync(
            IReadOnlyCollection<int> contractIds,
            CancellationToken cancellationToken)
        {
            if (contractIds.Count == 0)
            {
                return new Dictionary<int, decimal>();
            }

            var effectiveBillingStatusCodes = ProjectAmountSummaryRules.EffectiveBillingStatusCodes;
            return await _db.ProjectContractBillings.AsNoTracking()
                .Where(x => contractIds.Contains(x.ProjectContractId)
                    && x.IsActive
                    && x.DeletedAt == null
                    && effectiveBillingStatusCodes.Contains(x.BillingStatusCode))
                .GroupBy(x => x.ProjectContractId)
                .Select(g => new
                {
                    ProjectContractId = g.Key,
                    Amount = g.Sum(x => x.TotalAmount ?? x.BillingAmount)
                })
                .ToDictionaryAsync(x => x.ProjectContractId, x => x.Amount, cancellationToken);
        }

        private async Task<IReadOnlyDictionary<int, decimal>> GetEffectiveValuationAmountMapAsync(
            IReadOnlyCollection<int> contractIds,
            CancellationToken cancellationToken)
        {
            if (contractIds.Count == 0)
            {
                return new Dictionary<int, decimal>();
            }

            var effectiveValuationStatusCodes = ProjectAmountSummaryRules.EffectiveValuationStatusCodes;
            return await _db.ProjectContractValuations.AsNoTracking()
                .Where(x => contractIds.Contains(x.ProjectContractId)
                    && x.IsActive
                    && x.DeletedAt == null
                    && effectiveValuationStatusCodes.Contains(x.ValuationStatusCode))
                .GroupBy(x => x.ProjectContractId)
                .Select(g => new
                {
                    ProjectContractId = g.Key,
                    Amount = g.Sum(x => x.ValuationAmountExcludingTax ?? 0m)
                })
                .ToDictionaryAsync(x => x.ProjectContractId, x => x.Amount, cancellationToken);
        }

        private async Task ApplyCurrentBudgetSummariesAsync(
            IReadOnlyCollection<int> projectIds,
            IDictionary<int, ProjectAmountSummaryDto> result,
            CancellationToken cancellationToken)
        {
            var effectiveBudgetStatusCodes = ProjectAmountSummaryRules.EffectiveBudgetStatusCodes;
            var currentBudgetCandidates = await _db.ProjectBudgets.AsNoTracking()
                .Where(x => projectIds.Contains(x.ProjectId)
                    && x.IsActive
                    && x.DeletedAt == null
                    && x.IsCurrent
                    && effectiveBudgetStatusCodes.Contains(x.StatusCode))
                .Select(x => new
                {
                    x.Id,
                    x.ProjectId,
                    x.BudgetNo,
                    x.BudgetName,
                    x.BudgetVersion,
                    x.BudgetDate,
                    x.CreatedAt
                })
                .ToListAsync(cancellationToken);

            var currentBudgets = currentBudgetCandidates
                .GroupBy(x => x.ProjectId)
                .Select(x => x
                    .OrderByDescending(b => b.BudgetVersion)
                    .ThenByDescending(b => b.BudgetDate)
                    .ThenByDescending(b => b.CreatedAt)
                    .First())
                .ToList();

            var currentBudgetIds = currentBudgets.Select(x => x.Id).ToList();
            var budgetItemRows = currentBudgetIds.Count == 0
                ? new List<BudgetItemSummaryRow>()
                : (await _db.ProjectBudgetItems.AsNoTracking()
                    .Where(x => currentBudgetIds.Contains(x.ProjectBudgetId)
                        && x.IsActive
                        && x.DeletedAt == null)
                    .GroupBy(x => x.ProjectBudgetId)
                    .Select(g => new
                    {
                        ProjectBudgetId = g.Key,
                        TotalCost = g.Sum(x => x.TotalCost),
                        ItemCount = g.Count()
                    })
                    .ToListAsync(cancellationToken))
                    .Select(x => new BudgetItemSummaryRow(x.ProjectBudgetId, x.TotalCost, x.ItemCount))
                    .ToList();

            var budgetItemMap = budgetItemRows.ToDictionary(x => x.ProjectBudgetId);

            foreach (var budget in currentBudgets)
            {
                if (!result.TryGetValue(budget.ProjectId, out var summary))
                {
                    continue;
                }

                summary.CurrentBudgetId = budget.Id;
                summary.CurrentBudgetNo = budget.BudgetNo;
                summary.CurrentBudgetName = budget.BudgetName;
                summary.CurrentBudgetVersion = budget.BudgetVersion;
                summary.CurrentBudgetReference = string.IsNullOrWhiteSpace(budget.BudgetNo)
                    ? $"v{budget.BudgetVersion}"
                    : $"{budget.BudgetNo} / v{budget.BudgetVersion}";

                if (budgetItemMap.TryGetValue(budget.Id, out var itemSummary))
                {
                    summary.BudgetAmount = itemSummary.TotalCost;
                    summary.CurrentBudgetItemCount = itemSummary.ItemCount;
                }
            }
        }

        private async Task ApplyOverdueReceivableSummariesAsync(
            IReadOnlyCollection<int> projectIds,
            IDictionary<int, ProjectAmountSummaryDto> result,
            CancellationToken cancellationToken)
        {
            var today = DateTime.Today;

            var overdueRows = await _db.ProjectContractBillings.AsNoTracking()
                .Where(x => x.IsActive
                    && x.DeletedAt == null
                    && ProjectAmountSummaryRules.OverdueReceivableBillingStatusCodes.Contains(x.BillingStatusCode)
                    && x.ExpectedPaymentDate.HasValue
                    && x.ExpectedPaymentDate.Value.Date < today
                    && !x.ActualPaymentDate.HasValue)
                .Join(
                    _db.ProjectContracts.AsNoTracking().Where(x => projectIds.Contains(x.ProjectId)
                        && x.IsActive
                        && x.DeletedAt == null
                        && ProjectAmountSummaryRules.EffectiveContractStatusCodes.Contains(x.ContractStatusCode)),
                    billing => billing.ProjectContractId,
                    contract => contract.Id,
                    (billing, contract) => new
                    {
                        contract.ProjectId,
                        Amount = billing.TotalAmount ?? billing.BillingAmount
                    })
                .GroupBy(x => x.ProjectId)
                .Select(g => new
                {
                    ProjectId = g.Key,
                    Count = g.Count(),
                    Amount = g.Sum(x => x.Amount)
                })
                .ToListAsync(cancellationToken);

            foreach (var row in overdueRows)
            {
                if (!result.TryGetValue(row.ProjectId, out var summary))
                {
                    continue;
                }

                summary.OverdueReceivableCount = row.Count;
                summary.OverdueReceivableAmount = row.Amount;
            }
        }

        private sealed record BudgetItemSummaryRow(int ProjectBudgetId, decimal TotalCost, int ItemCount);
    }
}
