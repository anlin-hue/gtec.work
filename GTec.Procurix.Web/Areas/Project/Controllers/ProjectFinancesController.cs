using GTec.Application.Common.Authorization;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Domain.Authorization;
using GTec.Procurix.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Project.Controllers
{
    [Area("Project")]
    [Authorize]
    [Route("Project/[controller]/[action]")]
    public class ProjectFinancesController : Controller
    {
        private readonly IProjectFinanceService _projectFinanceService;
        private readonly IProjectService _projectService;
        private readonly IProjectPagePermissionService _projectPagePermissionService;
        private readonly IProjectDataScopeService _projectDataScopeService;

        public ProjectFinancesController(
            IProjectFinanceService projectFinanceService,
            IProjectService projectService,
            IProjectPagePermissionService projectPagePermissionService,
            IProjectDataScopeService projectDataScopeService)
        {
            _projectFinanceService = projectFinanceService;
            _projectService = projectService;
            _projectPagePermissionService = projectPagePermissionService;
            _projectDataScopeService = projectDataScopeService;
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> Details(int projectId, CancellationToken cancellationToken)
        {
            if (projectId <= 0)
            {
                TempData["ProjectError"] = "缺少專案識別碼。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            try
            {
                var project = await _projectService.GetByIdAsync(projectId, cancellationToken);
                if (!IsFormalProjectStage(project?.ProjectStageCode))
                {
                    TempData["ProjectError"] = "此案件尚未轉為正式專案，備標階段不開放財務摘要。";
                    return RedirectToAction("Details", "Projects", new { area = "Project", id = projectId });
                }

                var projectPermissions = await _projectPagePermissionService.GetAsync(User, projectId, cancellationToken);
                var contractScope = await _projectDataScopeService.GetScopeAsync(
                    User,
                    projectId,
                    ProjectScopedDataKind.Contract,
                    cancellationToken);
                if (contractScope < ProjectDataScope.Project || !projectPermissions.CanViewAnyFinancialData)
                {
                    return Forbid();
                }

                var model = await _projectFinanceService.GetProjectFinanceDetailAsync(projectId, cancellationToken);
                ApplyFinancialAccess(model, projectPermissions);

                ViewData["ActiveTab"] = "PROJECT_FINANCE";
                ViewBag.ProjectPagePermissions = projectPermissions;
                return View(model);
            }
            catch (KeyNotFoundException)
            {
                TempData["ProjectError"] = "找不到指定的專案資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }
        }

        private static void ApplyFinancialAccess(ProjectFinanceDetailDto model, ProjectPagePermissions permissions)
        {
            SanitizeProjectAmounts(model.Project, permissions);

            if (!permissions.CanViewContractAmounts)
            {
                model.OwnerContractAmount = 0m;
                model.SubcontractAmount = 0m;
                model.ChangeAmount = 0m;
            }

            if (!permissions.CanViewBillingPayments)
            {
                model.OwnerBilledAmount = 0m;
                model.SubcontractValuationAmount = 0m;
                model.OwnerBillingPercent = null;
                model.SubcontractValuationPercent = null;
                model.BillingCompletionPercent = null;
                model.BillingItems = Array.Empty<ProjectContractBillingListItemDto>();
                model.ValuationItems = Array.Empty<ProjectContractValuationListItemDto>();
            }

            if (!permissions.CanViewContractAmounts || !permissions.CanViewBillingPayments)
            {
                model.OwnerRemainingAmount = 0m;
                model.SubcontractRemainingAmount = 0m;
            }

            if (!permissions.CanViewBudgetCosts)
            {
                model.HasCurrentBudget = false;
                model.CurrentBudgetId = null;
                model.CurrentBudgetNo = null;
                model.CurrentBudgetName = null;
                model.CurrentBudgetVersion = null;
                model.CurrentBudgetStatusName = null;
                model.BudgetContractAmount = 0m;
                model.BudgetTotalCost = 0m;
                model.BudgetAccumulatedCost = 0m;
                model.BudgetRemainingAmount = 0m;
                model.BudgetVarianceAmount = 0m;
                model.BudgetCoveragePercent = null;
                model.BudgetCostExecutionRate = null;
                model.BudgetCostVarianceAmount = 0m;
                model.BudgetCostVarianceRate = null;
                model.ActualCostAmount = 0m;
                model.BudgetCategorySummaries = Array.Empty<ProjectBudgetCategorySummaryDto>();
            }

            if (!permissions.CanViewProfitMargin)
            {
                model.EstimatedGrossProfit = 0m;
                model.EstimatedGrossMarginRate = null;
                model.BudgetGrossProfit = 0m;
                model.BudgetGrossMarginRate = null;
            }

            SanitizeContractItems(model.OwnerContracts, permissions);
            SanitizeContractItems(model.Subcontracts, permissions);
            SanitizeContractItems(model.OtherContracts, permissions);
        }

        private static void SanitizeProjectAmounts(ProjectDto project, ProjectPagePermissions permissions)
        {
            if (!permissions.CanViewContractAmounts)
            {
                project.BidAmount = null;
#pragma warning disable CS0618
                project.ContractAmountOrig = null;
                project.ContractAmountLocal = null;
#pragma warning restore CS0618
                project.OriginalContractAmountSummary = 0m;
                project.CurrentContractAmountSummary = 0m;
            }

            if (!permissions.CanViewBudgetCosts)
            {
#pragma warning disable CS0618
                project.BudgetAmount = null;
#pragma warning restore CS0618
                project.BudgetAmountSummary = 0m;
                project.CurrentBudgetItemCount = 0;
                project.CurrentBudgetReference = null;
            }

            if (!permissions.CanViewProfitMargin)
            {
                project.GrossMarginRate = null;
#pragma warning disable CS0618
                project.LegacyGrossMarginRate = null;
#pragma warning restore CS0618
            }
        }

        private static void SanitizeContractItems(
            IReadOnlyList<ProjectFinanceContractItemDto> items,
            ProjectPagePermissions permissions)
        {
            foreach (var item in items)
            {
                if (!permissions.CanViewContractAmounts)
                {
                    item.ContractAmount = 0m;
                    item.ChangeAmount = 0m;
                    item.FinalContractAmount = 0m;
                }

                if (!permissions.CanViewBillingPayments)
                {
                    item.BilledAmount = 0m;
                    item.BillingPercent = 0m;
                    item.BillingPeriodCount = 0;
                    item.InvoiceCount = 0;
                }

                if (!permissions.CanViewContractAmounts || !permissions.CanViewBillingPayments)
                {
                    item.RemainingAmount = 0m;
                }
            }
        }

        private static bool IsFormalProjectStage(string? stageCode)
        {
            var normalized = string.IsNullOrWhiteSpace(stageCode)
                ? "EXECUTING"
                : stageCode.Trim().ToUpperInvariant();

            return normalized == "CONTRACTED" || normalized == "EXECUTING" || normalized == "CLOSED";
        }
    }
}
