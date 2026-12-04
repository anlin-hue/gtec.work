using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Infrastructure.Persistence;
using GTec.Domain.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Project.Controllers
{
    [Area("Project")]
    [Authorize(Policy = "Project.Projects.Details")]
    [Route("Project/[controller]/[action]")]
    public class ProjectOverviewController : Controller
    {
        private readonly IProjectService _projectService;
        private readonly IProjectAmountSummaryService _amountSummaryService;
        private readonly ApplicationDbContext _db;
        private readonly IAuthorizationService _authorizationService;

        public ProjectOverviewController(
            IProjectService projectService,
            IProjectAmountSummaryService amountSummaryService,
            ApplicationDbContext db,
            IAuthorizationService authorizationService)
        {
            _projectService = projectService;
            _amountSummaryService = amountSummaryService;
            _db = db;
            _authorizationService = authorizationService;
        }

        [HttpGet]
        public async Task<IActionResult> Index([FromQuery] ProjectListFilterDto filter, CancellationToken cancellationToken)
        {
            filter ??= new ProjectListFilterDto();
            filter.PageIndex = 1;
            filter.PageSize = 5;
            filter.SortField = string.IsNullOrWhiteSpace(filter.SortField) ? "ProjectNo" : filter.SortField;
            filter.SortDirection = string.IsNullOrWhiteSpace(filter.SortDirection) ? "desc" : filter.SortDirection;

            var recentProjects = await _projectService.GetPagedListAsync(filter, cancellationToken);
            var canViewContractAmounts = (await _authorizationService.AuthorizeAsync(User, ProjectPermissionCodes.ViewContractAmounts)).Succeeded;
            var canViewBudgetCosts = (await _authorizationService.AuthorizeAsync(User, ProjectPermissionCodes.ViewBudgetCosts)).Succeeded;
            var canViewBillingPayments = (await _authorizationService.AuthorizeAsync(User, ProjectPermissionCodes.ViewBillingPayments)).Succeeded;
            var canViewProfitMargin = (await _authorizationService.AuthorizeAsync(User, ProjectPermissionCodes.ViewProfitMargin)).Succeeded;
            var today = DateTime.Today;
            var dueSoonEndDate = today.AddDays(30);

            var activeProjects = await _db.Projects
                .AsNoTracking()
                .Where(x => x.IsActive)
                .Select(x => new
                {
                    x.Id,
                    x.ProjectStageCode,
                    x.ProjectManagerID,
                    x.StartDate,
                    x.EndDate,
                    x.ProgressPercent,
                    x.CloseDate,
                    x.ActualCompletionDate
                })
                .ToListAsync(cancellationToken);

            var activeProjectIds = activeProjects.Select(x => x.Id).ToList();
            var amountSummaryMap = await _amountSummaryService.GetSummariesAsync(activeProjectIds, cancellationToken);
            var amountSummaries = amountSummaryMap.Values.ToList();

            var activeProjectCount = activeProjects.Count;
            var inactiveProjectCount = await _db.Projects
                .AsNoTracking()
                .CountAsync(x => !x.IsActive, cancellationToken);
            var executingProjectCount = activeProjects.Count(x => string.Equals(x.ProjectStageCode, "EXECUTING", StringComparison.OrdinalIgnoreCase));
            var bidProjectCount = activeProjects.Count(x => string.Equals(x.ProjectStageCode, "BIDDING", StringComparison.OrdinalIgnoreCase));
            var notStartedProjectCount = activeProjects.Count(x => string.Equals(x.ProjectStageCode, "NOT_STARTED", StringComparison.OrdinalIgnoreCase));
            var completedProjectCount = activeProjects.Count(x => x.ActualCompletionDate.HasValue || x.CloseDate.HasValue || string.Equals(x.ProjectStageCode, "COMPLETED", StringComparison.OrdinalIgnoreCase));
            var averageProgress = activeProjects.Where(x => x.ProgressPercent.HasValue).Select(x => x.ProgressPercent!.Value).DefaultIfEmpty(0m).Average();

            var totalContractAmount = amountSummaries.Sum(x => x.RevenueContractAmount);
            var activeBudgetAmount = amountSummaries.Sum(x => x.BudgetAmount);
            var totalBilledAmount = amountSummaries.Sum(x => x.RevenueBilledAmount);

            var projectIdsWithBudgetSet = amountSummaries
                .Where(x => x.CurrentBudgetId.HasValue)
                .Select(x => x.ProjectId)
                .ToHashSet();

            var projectIdsWithContractSet = amountSummaries
                .Where(x => x.EffectiveContractCount > 0)
                .Select(x => x.ProjectId)
                .ToHashSet();

            var projectIdsWithProgress = await _db.ProjectProgresses
                .AsNoTracking()
                .Where(x => x.IsActive && activeProjectIds.Contains(x.ProjectId))
                .Select(x => x.ProjectId)
                .Distinct()
                .ToListAsync(cancellationToken);
            var projectIdsWithProgressSet = projectIdsWithProgress.ToHashSet();

            var projectIdsWithoutBudgetCount = activeProjects.Count(x => !projectIdsWithBudgetSet.Contains(x.Id));
            var projectsWithoutProgressPlanCount = activeProjects.Count(x => !projectIdsWithProgressSet.Contains(x.Id));
            var projectsWithoutContractCount = activeProjects.Count(x => !projectIdsWithContractSet.Contains(x.Id));
            var projectsWithoutManagerCount = activeProjects.Count(x => !x.ProjectManagerID.HasValue);
            var dueSoonProjectCount = activeProjects.Count(x =>
                x.EndDate.HasValue &&
                x.EndDate.Value.Date >= today &&
                x.EndDate.Value.Date <= dueSoonEndDate &&
                (x.ProgressPercent ?? 0m) < 100m);
            var overdueProjectCount = activeProjects.Count(x =>
                x.EndDate.HasValue &&
                x.EndDate.Value.Date < today &&
                (x.ProgressPercent ?? 0m) < 100m &&
                !x.ActualCompletionDate.HasValue &&
                !x.CloseDate.HasValue);
            var progressBehindCount = activeProjects.Count(x => IsProgressBehindSchedule(x.StartDate, x.EndDate, x.ProgressPercent, today));

            var unbilledContractCount = amountSummaries.Sum(x => x.UnbilledContractCount);
            var unbilledAmount = amountSummaries.Sum(x => x.UnbilledAmount);
            var overdueReceivableCount = amountSummaries.Sum(x => x.OverdueReceivableCount);
            var overdueReceivableAmount = amountSummaries.Sum(x => x.OverdueReceivableAmount);
            decimal? contractCoveragePercent = totalContractAmount > 0m ? Math.Round(activeBudgetAmount / totalContractAmount * 100m, 2) : null;
            decimal? billingCompletionPercent = totalContractAmount > 0m ? Math.Round(totalBilledAmount / totalContractAmount * 100m, 2) : null;

            var nextBillingDueSoonCount = await _db.ProjectContracts
                .AsNoTracking()
                .Where(x =>
                    x.IsActive &&
                    x.DeletedAt == null &&
                    activeProjectIds.Contains(x.ProjectId) &&
                    ProjectAmountSummaryRuleCodes.EffectiveContractStatusCodes.Contains(x.ContractStatusCode) &&
                    (x.ContractTypeCode == "OWNER" || !_db.ProjectContracts.AsNoTracking().Any(owner => owner.ProjectId == x.ProjectId && owner.IsActive && owner.DeletedAt == null && owner.ContractTypeCode == "OWNER" && ProjectAmountSummaryRuleCodes.EffectiveContractStatusCodes.Contains(owner.ContractStatusCode))) &&
                    x.NextBillingDate.HasValue &&
                    x.NextBillingDate.Value.Date >= today &&
                    x.NextBillingDate.Value.Date <= dueSoonEndDate)
                .CountAsync(cancellationToken);

            ViewBag.ActiveProjectCount = activeProjectCount;
            ViewBag.InactiveProjectCount = inactiveProjectCount;
            ViewBag.ExecutingProjectCount = executingProjectCount;
            ViewBag.BidProjectCount = bidProjectCount;
            ViewBag.NotStartedProjectCount = notStartedProjectCount;
            ViewBag.CompletedProjectCount = completedProjectCount;
            ViewBag.TotalContractAmount = canViewContractAmounts ? (decimal?)totalContractAmount : null;
            ViewBag.AverageProgress = averageProgress;
            ViewBag.ProjectsWithoutBudgetCount = projectIdsWithoutBudgetCount;
            ViewBag.ProjectsWithoutProgressPlanCount = projectsWithoutProgressPlanCount;
            ViewBag.ProgressBehindCount = progressBehindCount;
            ViewBag.ProjectsWithoutContractCount = projectsWithoutContractCount;
            ViewBag.ProjectsWithoutManagerCount = projectsWithoutManagerCount;
            ViewBag.DueSoonProjectCount = dueSoonProjectCount;
            ViewBag.OverdueProjectCount = overdueProjectCount;
            ViewBag.UnbilledContractCount = canViewBillingPayments ? (int?)unbilledContractCount : null;
            ViewBag.UnbilledAmount = canViewBillingPayments ? (decimal?)unbilledAmount : null;
            ViewBag.NextBillingDueSoonCount = canViewBillingPayments ? (int?)nextBillingDueSoonCount : null;
            ViewBag.OverdueReceivableCount = canViewBillingPayments ? (int?)overdueReceivableCount : null;
            ViewBag.OverdueReceivableAmount = canViewBillingPayments ? (decimal?)overdueReceivableAmount : null;
            ViewBag.ActiveBudgetAmount = canViewBudgetCosts ? (decimal?)activeBudgetAmount : null;
            ViewBag.ContractCoveragePercent = canViewContractAmounts && canViewBudgetCosts ? contractCoveragePercent : null;
            ViewBag.BillingCompletionPercent = canViewContractAmounts && canViewBillingPayments ? billingCompletionPercent : null;
            ViewBag.CanViewContractAmounts = canViewContractAmounts;
            ViewBag.CanViewBudgetCosts = canViewBudgetCosts;
            ViewBag.CanViewBillingPayments = canViewBillingPayments;
            ViewBag.CanViewProfitMargin = canViewProfitMargin;

            return View(recentProjects);
        }

        private static bool IsProgressBehindSchedule(DateTime? startDate, DateTime? endDate, decimal? progressPercent, DateTime today)
        {
            if (!startDate.HasValue || !endDate.HasValue)
            {
                return false;
            }

            var start = startDate.Value.Date;
            var end = endDate.Value.Date;

            if (end <= start || today <= start)
            {
                return false;
            }

            if (today > end)
            {
                return (progressPercent ?? 0m) < 100m;
            }

            var totalDays = (decimal)(end - start).TotalDays;
            var elapsedDays = (decimal)(today - start).TotalDays;
            var expectedProgress = Math.Min(100m, Math.Max(0m, elapsedDays / totalDays * 100m));
            var actualProgress = progressPercent ?? 0m;

            return actualProgress + 5m < expectedProgress;
        }
    }
}
