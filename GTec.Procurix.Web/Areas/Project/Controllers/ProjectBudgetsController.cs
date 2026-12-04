using System.Security.Claims;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

using GTec.Domain.Authorization;
using GTec.Procurix.Web.Authorization;
namespace GTec.Procurix.Web.Areas.Project.Controllers
{
    [Area("Project")]
    [Authorize]
    [Route("Project/[controller]/[action]")]
    public class ProjectBudgetsController : Controller
    {
        private readonly IProjectBudgetService _projectBudgetService;
        private readonly IProjectService _projectService;
        private readonly IProjectPagePermissionService _projectPagePermissionService;

        public ProjectBudgetsController(
            IProjectBudgetService projectBudgetService,
            IProjectService projectService,
            IProjectPagePermissionService projectPagePermissionService)
        {
            _projectBudgetService = projectBudgetService;
            _projectService = projectService;
            _projectPagePermissionService = projectPagePermissionService;
        }

        [ProjectPermission(ProjectPermissionCodes.ViewBudgetCosts, ProjectResourceType.Project, "projectId")]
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
                var project = await _projectService.GetByIdAsync(projectId, cancellationToken);
                if (!IsFormalProjectStage(project?.ProjectStageCode))
                {
                    TempData["ProjectError"] = "此案件尚未轉為正式專案，備標階段不開放專案預算。";
                    return RedirectToAction("Details", "Projects", new { area = "Project", id = projectId });
                }

                var model = await _projectBudgetService.GetIndexAsync(projectId, cancellationToken);
                var projectPermissions = await _projectPagePermissionService.GetAsync(User, projectId, cancellationToken);
                ApplyBudgetFinancialAccess(model, projectPermissions);
                ViewData["ActiveTab"] = "PROJECT_BUDGET";
                ViewBag.ProjectDetail = project;
                ViewBag.ProjectPagePermissions = projectPermissions;
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ViewBudgetCosts, ProjectResourceType.ProjectBudget, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var model = await _projectBudgetService.GetDetailAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["ProjectError"] = "找不到指定的專案預算。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            var projectPermissions = await _projectPagePermissionService.GetAsync(User, model.ProjectId, cancellationToken);
            ApplyBudgetFinancialAccess(model, projectPermissions);
            ViewData["ActiveTab"] = "PROJECT_BUDGET";
            ViewBag.ProjectDetail = model.Project;
            ViewBag.ProjectPagePermissions = projectPermissions;
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageBudgets, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> Create(int projectId, CancellationToken cancellationToken)
        {
            try
            {
                var project = await _projectService.GetByIdAsync(projectId, cancellationToken);
                if (!IsFormalProjectStage(project?.ProjectStageCode))
                {
                    TempData["ProjectError"] = "此案件尚未轉為正式專案，備標階段不開放新增專案預算。";
                    return RedirectToAction("Details", "Projects", new { area = "Project", id = projectId });
                }

                var model = await _projectBudgetService.GetForCreateAsync(projectId, cancellationToken);
                ViewData["ActiveTab"] = "PROJECT_BUDGET";
                ViewBag.ProjectDetail = project;
                await PopulateBudgetViewDataAsync(cancellationToken);
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageBudgets, ProjectResourceType.Project, "model", PropertyName = nameof(ProjectBudgetEditDto.ProjectId))]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ProjectBudgetEditDto model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                await RehydrateBudgetViewAsync(model, cancellationToken);
                return View(model);
            }

            try
            {
                var id = await _projectBudgetService.CreateAsync(model, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案預算已建立。";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await RehydrateBudgetViewAsync(model, cancellationToken);
                return View(model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageBudgets, ProjectResourceType.ProjectBudget, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            var model = await _projectBudgetService.GetForEditAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["ProjectError"] = "找不到指定的專案預算。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            if (!model.CanEdit)
            {
                TempData["ProjectError"] = "此預算已鎖定或取消，不可編輯；請複製新版後再調整。";
                return RedirectToAction(nameof(Details), new { id = model.Id });
            }


            var project = await _projectService.GetByIdAsync(model.ProjectId, cancellationToken);
            ViewData["ActiveTab"] = "PROJECT_BUDGET";
            ViewBag.ProjectDetail = project;
            await PopulateBudgetViewDataAsync(cancellationToken);
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageBudgets, ProjectResourceType.ProjectBudget, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "model", ComparisonPropertyName = nameof(ProjectBudgetEditDto.ProjectId))]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ProjectBudgetEditDto model, CancellationToken cancellationToken)
        {
            if (id != model.Id)
            {
                TempData["ProjectError"] = "預算識別碼不一致。";
                return RedirectToAction(nameof(Index), new { projectId = model.ProjectId });
            }

            if (!ModelState.IsValid)
            {
                await RehydrateBudgetViewAsync(model, cancellationToken);
                return View(model);
            }

            try
            {
                await _projectBudgetService.UpdateAsync(model, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案預算已更新。";
                return RedirectToAction(nameof(Details), new { id = model.Id });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await RehydrateBudgetViewAsync(model, cancellationToken);
                return View(model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageBudgets, ProjectResourceType.ProjectBudget, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var model = await _projectBudgetService.GetDetailAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["ProjectError"] = "找不到指定的專案預算。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            ViewData["ActiveTab"] = "PROJECT_BUDGET";
            ViewBag.ProjectDetail = model.Project;
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageBudgets, ProjectResourceType.ProjectBudget, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "projectId")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, int projectId, CancellationToken cancellationToken)
        {
            try
            {
                await _projectBudgetService.DeleteAsync(id, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案預算已刪除。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { projectId });
        }

        [ProjectPermission(ProjectPermissionCodes.ManageBudgets, ProjectResourceType.ProjectBudget, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "projectId")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Submit(int id, int projectId, CancellationToken cancellationToken)
        {
            try
            {
                await _projectBudgetService.SubmitAsync(id, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案預算已送審。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { projectId });
        }

        [ProjectPermission(ProjectPermissionCodes.ApproveBudgets, ProjectResourceType.ProjectBudget, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "projectId")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id, int projectId, CancellationToken cancellationToken)
        {
            try
            {
                await _projectBudgetService.ApproveAsync(id, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案預算已核准。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { projectId });
        }

        [ProjectPermission(ProjectPermissionCodes.ApproveBudgets, ProjectResourceType.ProjectBudget, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "projectId")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Lock(int id, int projectId, CancellationToken cancellationToken)
        {
            try
            {
                await _projectBudgetService.LockAsync(id, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案預算已鎖定。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { projectId });
        }

        [ProjectPermission(ProjectPermissionCodes.ManageBudgets, ProjectResourceType.ProjectBudget, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "projectId")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id, int projectId, CancellationToken cancellationToken)
        {
            try
            {
                await _projectBudgetService.CancelAsync(id, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案預算已取消。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { projectId });
        }

        [ProjectPermission(ProjectPermissionCodes.ApproveBudgets, ProjectResourceType.ProjectBudget, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "projectId")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetCurrent(int id, int projectId, CancellationToken cancellationToken)
        {
            try
            {
                await _projectBudgetService.SetCurrentAsync(id, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案預算已設定為目前版本。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { projectId });
        }

        [ProjectPermission(ProjectPermissionCodes.ManageBudgets, ProjectResourceType.ProjectBudget, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "projectId")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Clone(int id, int projectId, CancellationToken cancellationToken)
        {
            try
            {
                var newId = await _projectBudgetService.CloneAsync(id, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "已複製新版預算，請確認後再送審。";
                return RedirectToAction(nameof(Details), new { id = newId });
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Index), new { projectId });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageBudgets, ProjectResourceType.ProjectBudget, "projectBudgetId")]
        [HttpGet]
        public async Task<IActionResult> CreateItem(int projectBudgetId, string? categoryCode, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _projectBudgetService.GetItemForCreateAsync(projectBudgetId, categoryCode, cancellationToken);
                if (model.IsBudgetLocked)
                {
                    TempData["ProjectError"] = "此預算已鎖定，不可新增預算項目；請複製新版後再調整。";
                    return RedirectToAction(nameof(Details), new { id = model.ProjectBudgetId });
                }

                var project = await _projectService.GetByIdAsync(model.ProjectId, cancellationToken);
                ViewData["ActiveTab"] = "PROJECT_BUDGET";
                ViewBag.ProjectDetail = project;
                await PopulateItemViewDataAsync(cancellationToken);
                return View(model);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageBudgets, ProjectResourceType.ProjectBudget, "model", PropertyName = nameof(ProjectBudgetItemEditDto.ProjectBudgetId), ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "model", ComparisonPropertyName = nameof(ProjectBudgetItemEditDto.ProjectId))]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateItem(ProjectBudgetItemEditDto model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                await RehydrateItemViewAsync(model, cancellationToken);
                return View(model);
            }

            try
            {
                await _projectBudgetService.CreateItemAsync(model, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "預算項目已新增。";
                return RedirectToAction(nameof(Details), new { id = model.ProjectBudgetId });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await RehydrateItemViewAsync(model, cancellationToken);
                return View(model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageBudgets, ProjectResourceType.ProjectBudgetItem, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> EditItem(int id, CancellationToken cancellationToken)
        {
            var model = await _projectBudgetService.GetItemForEditAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["ProjectError"] = "找不到指定的預算項目。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            if (model.IsBudgetLocked)
            {
                TempData["ProjectError"] = "此預算已鎖定，不可編輯預算項目；請複製新版後再調整。";
                return RedirectToAction(nameof(Details), new { id = model.ProjectBudgetId });
            }

            var project = await _projectService.GetByIdAsync(model.ProjectId, cancellationToken);
            ViewData["ActiveTab"] = "PROJECT_BUDGET";
            ViewBag.ProjectDetail = project;
            await PopulateItemViewDataAsync(cancellationToken);
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageBudgets, ProjectResourceType.ProjectBudgetItem, "id", ComparisonResourceType = ProjectResourceType.ProjectBudget, ComparisonArgumentName = "model", ComparisonPropertyName = nameof(ProjectBudgetItemEditDto.ProjectBudgetId))]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditItem(int id, ProjectBudgetItemEditDto model, CancellationToken cancellationToken)
        {
            if (id != model.Id)
            {
                TempData["ProjectError"] = "預算項目識別碼不一致。";
                return RedirectToAction(nameof(Details), new { id = model.ProjectBudgetId });
            }

            if (!ModelState.IsValid)
            {
                await RehydrateItemViewAsync(model, cancellationToken);
                return View(model);
            }

            try
            {
                await _projectBudgetService.UpdateItemAsync(model, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "預算項目已更新。";
                return RedirectToAction(nameof(Details), new { id = model.ProjectBudgetId });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await RehydrateItemViewAsync(model, cancellationToken);
                return View(model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageBudgets, ProjectResourceType.ProjectBudgetItem, "id", ComparisonResourceType = ProjectResourceType.ProjectBudget, ComparisonArgumentName = "projectBudgetId")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteItem(int id, int projectBudgetId, CancellationToken cancellationToken)
        {
            try
            {
                await _projectBudgetService.DeleteItemAsync(id, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "預算項目已刪除。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Details), new { id = projectBudgetId });
        }

        private async Task RehydrateBudgetViewAsync(ProjectBudgetEditDto model, CancellationToken cancellationToken)
        {
            var project = await _projectService.GetByIdAsync(model.ProjectId, cancellationToken);
            ViewData["ActiveTab"] = "PROJECT_BUDGET";
            ViewBag.ProjectDetail = project;
            await PopulateBudgetViewDataAsync(cancellationToken);
        }

        private async Task RehydrateItemViewAsync(ProjectBudgetItemEditDto model, CancellationToken cancellationToken)
        {
            var project = await _projectService.GetByIdAsync(model.ProjectId, cancellationToken);
            ViewData["ActiveTab"] = "PROJECT_BUDGET";
            ViewBag.ProjectDetail = project;
            await PopulateItemViewDataAsync(cancellationToken);
        }

        private async Task PopulateBudgetViewDataAsync(CancellationToken cancellationToken)
        {
            var statuses = await _projectBudgetService.GetStatusOptionsAsync(cancellationToken);
            ViewBag.BudgetStatusOptions = new SelectList(statuses, "Code", "Name");
        }

        private async Task PopulateItemViewDataAsync(CancellationToken cancellationToken)
        {
            var parents = await _projectBudgetService.GetParentCategoryOptionsAsync(cancellationToken);
            var categories = await _projectBudgetService.GetCategoryOptionsAsync(cancellationToken);
            var approvals = await _projectBudgetService.GetApprovalStatusOptionsAsync(cancellationToken);
            ViewBag.ParentCategoryOptions = new SelectList(parents, "Code", "Name");
            ViewBag.CategoryOptions = new SelectList(categories, "Code", "Name");
            ViewBag.ApprovalStatusOptions = new SelectList(approvals, "Code", "Name");
        }

        private static void ApplyBudgetFinancialAccess(
            ProjectBudgetIndexDto model,
            ProjectPagePermissions permissions)
        {
            foreach (var budget in model.Budgets)
            {
                if (!permissions.CanViewContractAmounts)
                {
                    budget.ContractAmountSnapshot = 0m;
                }

                if (!permissions.CanViewProfitMargin)
                {
                    budget.BudgetGrossProfit = 0m;
                    budget.BudgetGrossMarginRate = 0m;
                }
            }
        }

        private static void ApplyBudgetFinancialAccess(
            ProjectBudgetDetailDto model,
            ProjectPagePermissions permissions)
        {
            if (!permissions.CanViewContractAmounts)
            {
                model.ContractAmountSnapshot = 0m;
            }

            if (!permissions.CanViewProfitMargin)
            {
                model.BudgetGrossProfit = 0m;
                model.BudgetGrossMarginRate = 0m;
            }
        }

        private static bool IsFormalProjectStage(string? stageCode)
        {
            var normalized = string.IsNullOrWhiteSpace(stageCode)
                ? "EXECUTING"
                : stageCode.Trim().ToUpperInvariant();

            return normalized == "CONTRACTED" || normalized == "EXECUTING" || normalized == "CLOSED";
        }

        private string? GetCurrentUserId()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier);
        }
    }
}
