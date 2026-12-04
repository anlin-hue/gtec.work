using GTec.Application.Project;
using GTec.Application.Project.Dtos;

namespace GTec.Infrastructure.Services.Project
{
    public class ProjectFinanceService : IProjectFinanceService
    {
        private readonly IProjectService _projectService;
        private readonly IProjectContractService _projectContractService;
        private readonly IProjectBudgetService _projectBudgetService;
        private readonly IProjectContractBillingService _projectContractBillingService;
        private readonly IProjectContractValuationService _projectContractValuationService;
        private readonly IProjectAmountSummaryService _amountSummaryService;

        public ProjectFinanceService(
            IProjectService projectService,
            IProjectContractService projectContractService,
            IProjectBudgetService projectBudgetService,
            IProjectContractBillingService projectContractBillingService,
            IProjectContractValuationService projectContractValuationService,
            IProjectAmountSummaryService amountSummaryService)
        {
            _projectService = projectService;
            _projectContractService = projectContractService;
            _projectBudgetService = projectBudgetService;
            _projectContractBillingService = projectContractBillingService;
            _projectContractValuationService = projectContractValuationService;
            _amountSummaryService = amountSummaryService;
        }

        public async Task<ProjectFinanceDetailDto> GetProjectFinanceDetailAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var project = await _projectService.GetByIdAsync(projectId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的專案資料。");

            var amountSummary = await _amountSummaryService.GetSummaryAsync(projectId, cancellationToken);

            var contracts = (await _projectContractService.GetListByProjectIdAsync(projectId, cancellationToken))
                .Where(x => x.IsActive && ProjectAmountSummaryRuleCodes.EffectiveContractStatusCodes.Contains(x.ContractStatusCode))
                .ToList();

            var contractItems = contracts
                .Select(ToFinanceContractItem)
                .OrderBy(x => x.ContractTypeCode)
                .ThenBy(x => x.ContractNo)
                .ToList();

            var ownerContracts = contractItems.Where(x => x.ContractTypeCode == "OWNER").ToList();
            var subcontracts = contractItems.Where(x => x.ContractTypeCode == "SUBCONTRACT").ToList();
            var otherContracts = contractItems.Where(x => x.ContractTypeCode != "OWNER" && x.ContractTypeCode != "SUBCONTRACT").ToList();

            var ownerContractAmount = amountSummary.RevenueContractAmount;
            var subcontractAmount = amountSummary.SubcontractCurrentAmount;
            var ownerBilledAmount = amountSummary.RevenueBilledAmount;
            var subcontractValuationAmount = amountSummary.SubcontractValuationAmount;
            var estimatedGrossProfit = amountSummary.EstimatedGrossProfit;
            var currentBudget = await _projectBudgetService.GetCurrentDetailByProjectIdAsync(projectId, cancellationToken);
            var billingItems = await _projectContractBillingService.GetEffectiveListByProjectIdAsync(projectId, cancellationToken);
            var valuationItems = await _projectContractValuationService.GetEffectiveListByProjectIdAsync(projectId, cancellationToken);
            var actualCostAmount = subcontractValuationAmount + (currentBudget?.AccumulatedCost ?? 0m);
            var budgetTotalCost = amountSummary.BudgetAmount;
            var budgetCostVarianceAmount = budgetTotalCost - actualCostAmount;
            var documentRequiredCount = contractItems.Sum(x => x.DocumentRequiredCount);
            var documentReadyCount = contractItems.Sum(x => x.DocumentReadyCount);

            return new ProjectFinanceDetailDto
            {
                Project = project,
                ProjectId = project.Id,
                ProjectNo = project.ProjectNo,
                ProjectNameCN = project.ProjectNameCN,
                OwnerContractAmount = ownerContractAmount,
                SubcontractAmount = subcontractAmount,
                OwnerBilledAmount = ownerBilledAmount,
                SubcontractValuationAmount = subcontractValuationAmount,
                OwnerRemainingAmount = Math.Max(0m, ownerContractAmount - ownerBilledAmount),
                SubcontractRemainingAmount = Math.Max(0m, subcontractAmount - subcontractValuationAmount),
                EstimatedGrossProfit = estimatedGrossProfit,
                EstimatedGrossMarginRate = amountSummary.EstimatedGrossMarginRate,
                OwnerBillingPercent = amountSummary.BillingCompletionRate,
                SubcontractValuationPercent = subcontractAmount == 0m ? null : Math.Round(subcontractValuationAmount / subcontractAmount * 100m, 2),
                BillingCompletionPercent = amountSummary.BillingCompletionRate,
                BudgetCoveragePercent = amountSummary.BudgetCoverageRate,
                ChangeAmount = amountSummary.ChangeAmount,
                TotalContractCount = amountSummary.EffectiveContractCount,
                OwnerContractCount = amountSummary.OwnerContractCount,
                SubcontractCount = amountSummary.SubcontractCount,
                ContractFileCount = contractItems.Sum(x => x.ContractFileCount),
                DocumentReadyCount = documentReadyCount,
                DocumentRequiredCount = documentRequiredCount,
                DocumentReadyRate = documentRequiredCount == 0 ? 0m : Math.Round((decimal)documentReadyCount / documentRequiredCount * 100m, 2),
                HasCurrentBudget = currentBudget != null,
                CurrentBudgetId = currentBudget?.Id,
                CurrentBudgetNo = currentBudget?.BudgetNo,
                CurrentBudgetName = currentBudget?.BudgetName,
                CurrentBudgetVersion = currentBudget?.BudgetVersion,
                CurrentBudgetStatusName = currentBudget?.StatusName,
                BudgetContractAmount = currentBudget?.ContractAmountSnapshot ?? amountSummary.RevenueContractAmount,
                BudgetTotalCost = budgetTotalCost,
                BudgetAccumulatedCost = currentBudget?.AccumulatedCost ?? 0m,
                BudgetRemainingAmount = currentBudget?.RemainingAmount ?? 0m,
                BudgetVarianceAmount = currentBudget?.VarianceAmount ?? 0m,
                BudgetGrossProfit = amountSummary.BudgetGrossProfit,
                BudgetGrossMarginRate = amountSummary.BudgetGrossMarginRate,
                BudgetCostExecutionRate = budgetTotalCost == 0m ? null : Math.Round(actualCostAmount / budgetTotalCost * 100m, 2),
                BudgetCostVarianceAmount = budgetCostVarianceAmount,
                BudgetCostVarianceRate = budgetTotalCost == 0m ? null : Math.Round(budgetCostVarianceAmount / budgetTotalCost * 100m, 2),
                ActualCostAmount = actualCostAmount,
                BudgetCategorySummaries = currentBudget?.CategorySummaries ?? Array.Empty<ProjectBudgetCategorySummaryDto>(),
                OwnerContracts = ownerContracts,
                Subcontracts = subcontracts,
                OtherContracts = otherContracts,
                BillingItems = billingItems,
                ValuationItems = valuationItems
            };
        }

        private static ProjectFinanceContractItemDto ToFinanceContractItem(ProjectContractListItemDto contract)
        {
            var finalAmount = contract.FinalContractAmount ?? contract.TotalAmount ?? contract.ContractAmount ?? 0m;
            var originalAmount = contract.ContractAmount ?? contract.TotalAmount ?? 0m;
            var billedAmount = contract.BilledAmount ?? 0m;
            var documentRequiredCount = contract.DocumentRequiredCount <= 0 ? 7 : contract.DocumentRequiredCount;
            var documentReadyCount = Math.Min(contract.DocumentReadyCount, documentRequiredCount);

            return new ProjectFinanceContractItemDto
            {
                Id = contract.Id,
                ContractTypeCode = contract.ContractTypeCode,
                ContractTypeName = contract.ContractTypeName,
                ContractNo = contract.ContractNo,
                ContractName = contract.ContractName,
                OwnerVendorName = contract.OwnerVendorName,
                ContractVendorName = contract.ContractVendorName ?? contract.VendorName,
                CurrencyCode = contract.CurrencyCode,
                ContractAmount = originalAmount,
                ChangeAmount = contract.ChangeAmount ?? 0m,
                FinalContractAmount = finalAmount,
                BilledAmount = billedAmount,
                BillingPercent = finalAmount == 0m ? 0m : Math.Round(billedAmount / finalAmount * 100m, 2),
                RemainingAmount = Math.Max(0m, finalAmount - billedAmount),
                BillingPeriodCount = contract.BillingPeriodCount ?? 0,
                InvoiceCount = contract.InvoiceCount ?? 0,
                ContractFileCount = contract.ContractFileCount,
                DocumentReadyCount = documentReadyCount,
                DocumentRequiredCount = documentRequiredCount,
                ContractStatusName = contract.ContractStatusName
            };
        }
    }
}
