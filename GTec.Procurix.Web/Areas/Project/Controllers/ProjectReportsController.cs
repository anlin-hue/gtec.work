using GTec.Application.Common.Authorization;
using GTec.Application.Project;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using GTec.Domain.Authorization;
using GTec.Procurix.Web.Authorization;
namespace GTec.Procurix.Web.Areas.Project.Controllers
{
    [Area("Project")]
    [Authorize]
    [Route("Project/[controller]/[action]")]
    public class ProjectReportsController : Controller
    {
        private readonly IProjectReportService _projectReportService;
        private readonly IProjectPagePermissionService _projectPagePermissionService;
        private readonly IProjectDataScopeService _projectDataScopeService;

        public ProjectReportsController(
            IProjectReportService projectReportService,
            IProjectPagePermissionService projectPagePermissionService,
            IProjectDataScopeService projectDataScopeService)
        {
            _projectReportService = projectReportService;
            _projectPagePermissionService = projectPagePermissionService;
            _projectDataScopeService = projectDataScopeService;
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> Index(int projectId, CancellationToken cancellationToken)
        {
            if (projectId <= 0)
            {
                TempData["ProjectError"] = "缺少專案識別碼。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            try
            {
                var model = await _projectReportService.GetIndexAsync(projectId, cancellationToken);
                ViewData["ActiveTab"] = "PROJECT_REPORTS";
                ViewBag.ProjectDetail = model.Project;
                ViewBag.ProjectPagePermissions = await _projectPagePermissionService.GetAsync(User, projectId, cancellationToken);
                ViewBag.ContractDataScope = await _projectDataScopeService.GetScopeAsync(
                    User,
                    projectId,
                    ProjectScopedDataKind.Contract,
                    cancellationToken);
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }
        }

        [Authorize(Policy = ProjectPermissionCodes.ExportReports)]
        [Authorize(Policy = ProjectPermissionCodes.ViewContractAmounts)]
        [Authorize(Policy = ProjectPermissionCodes.ViewBudgetCosts)]
        [Authorize(Policy = ProjectPermissionCodes.ViewBillingPayments)]
        [Authorize(Policy = ProjectPermissionCodes.ViewProfitMargin)]
        [HttpGet]
        public async Task<IActionResult> ExportProjects(CancellationToken cancellationToken)
        {
            var report = await _projectReportService.ExportProjectsAsync(cancellationToken);
            return File(report.Content, report.ContentType, report.FileName);
        }

        [ProjectPermission(ProjectPermissionCodes.ExportReports, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> ExportContracts(int projectId, CancellationToken cancellationToken)
        {
            var permissions = await _projectPagePermissionService.GetAsync(User, projectId, cancellationToken);
            if (!permissions.CanViewContractAmounts || !permissions.CanViewBillingPayments)
            {
                return Forbid();
            }

            var access = await _projectDataScopeService.BuildContractAccessAsync(User, projectId, cancellationToken);
            if (access.GetScope(projectId) == ProjectDataScope.None)
            {
                return Forbid();
            }

            var report = await _projectReportService.ExportContractsAsync(projectId, access, cancellationToken);
            return File(report.Content, report.ContentType, report.FileName);
        }

        [ProjectPermission(ProjectPermissionCodes.ExportReports, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> ExportFinance(int projectId, CancellationToken cancellationToken)
        {
            var permissions = await _projectPagePermissionService.GetAsync(User, projectId, cancellationToken);
            var contractScope = await _projectDataScopeService.GetScopeAsync(
                User,
                projectId,
                ProjectScopedDataKind.Contract,
                cancellationToken);
            if (contractScope < ProjectDataScope.Project
                || !permissions.CanViewContractAmounts
                || !permissions.CanViewBudgetCosts
                || !permissions.CanViewBillingPayments
                || !permissions.CanViewProfitMargin)
            {
                return Forbid();
            }

            var report = await _projectReportService.ExportFinanceAsync(projectId, cancellationToken);
            return File(report.Content, report.ContentType, report.FileName);
        }

        [ProjectPermission(ProjectPermissionCodes.ExportReports, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> ExportBudget(int projectId, CancellationToken cancellationToken)
        {
            var permissions = await _projectPagePermissionService.GetAsync(User, projectId, cancellationToken);
            if (!permissions.CanViewBudgetCosts)
            {
                return Forbid();
            }

            var report = await _projectReportService.ExportBudgetAsync(projectId, cancellationToken);
            return File(report.Content, report.ContentType, report.FileName);
        }

        [ProjectPermission(ProjectPermissionCodes.ExportReports, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> ExportDocuments(int projectId, CancellationToken cancellationToken)
        {
            var report = await _projectReportService.ExportDocumentsAsync(projectId, cancellationToken);
            return File(report.Content, report.ContentType, report.FileName);
        }

        [ProjectPermission(ProjectPermissionCodes.ExportReports, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> ExportPhotos(int projectId, CancellationToken cancellationToken)
        {
            var report = await _projectReportService.ExportPhotosAsync(projectId, cancellationToken);
            return File(report.Content, report.ContentType, report.FileName);
        }
    }
}
