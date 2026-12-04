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
    public class ProjectProgressesController : Controller
    {
        private readonly IProjectProgressService _projectProgressService;
        private readonly IProjectProgressTemplateService _projectProgressTemplateService;
        private readonly IProjectAuthorizationService _projectAuthorizationService;

        public ProjectProgressesController(
            IProjectProgressService projectProgressService,
            IProjectProgressTemplateService projectProgressTemplateService,
            IProjectAuthorizationService projectAuthorizationService)
        {
            _projectProgressService = projectProgressService;
            _projectProgressTemplateService = projectProgressTemplateService;
            _projectAuthorizationService = projectAuthorizationService;
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> Index(int projectId, CancellationToken cancellationToken)
        {
            var project = await _projectProgressService.GetProjectAsync(projectId, cancellationToken);
            if (project == null)
            {
                TempData["ProjectError"] = "找不到指定的專案資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            var bidRedirect = RedirectIfBidProject(project);
            if (bidRedirect != null)
            {
                return bidRedirect;
            }

            var progressItems = await _projectProgressService.GetListByProjectIdAsync(projectId, cancellationToken);
            ViewBag.ProjectDetail = project;
            ViewBag.ProgressSummary = await _projectProgressService.GetSummaryByProjectIdAsync(projectId, cancellationToken);
            return View(progressItems);
        }

        [HttpGet]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Logs(int? id, int? projectId, CancellationToken cancellationToken)
        {
            try
            {
                if (id.HasValue)
                {
                    var model = await _projectProgressService.GetForEditAsync(id.Value, cancellationToken);
                    if (!await _projectAuthorizationService.AuthorizeAsync(User, model.ProjectId, ProjectPermissionCodes.ViewProjectDetails, cancellationToken))
                    {
                        return Forbid();
                    }

                    var project = await _projectProgressService.GetProjectAsync(model.ProjectId, cancellationToken);
                    if (project == null)
                    {
                        TempData["ProjectError"] = "找不到指定的專案資料。";
                        return RedirectToAction("Index", "Projects", new { area = "Project" });
                    }

                    var bidRedirect = RedirectIfBidProject(project);
                    if (bidRedirect != null)
                    {
                        return bidRedirect;
                    }

                    ViewBag.ProjectDetail = project;
                    ViewBag.ProgressItem = (await _projectProgressService.GetListByProjectIdAsync(model.ProjectId, cancellationToken))
                        .FirstOrDefault(x => x.Id == id.Value);
                    ViewBag.IsProjectProgressLogList = false;

                    var progressLogs = await _projectProgressService.GetLogsByProgressIdAsync(id.Value, cancellationToken);
                    return View(progressLogs);
                }

                if (!projectId.HasValue)
                {
                    TempData["ProjectError"] = "請指定專案或進度項目。";
                    return RedirectToAction("Index", "Projects", new { area = "Project" });
                }

                if (!await _projectAuthorizationService.AuthorizeAsync(User, projectId.Value, ProjectPermissionCodes.ViewProjectDetails, cancellationToken))
                {
                    return Forbid();
                }

                var projectDetail = await _projectProgressService.GetProjectAsync(projectId.Value, cancellationToken);
                if (projectDetail == null)
                {
                    TempData["ProjectError"] = "找不到指定的專案資料。";
                    return RedirectToAction("Index", "Projects", new { area = "Project" });
                }

                var projectBidRedirect = RedirectIfBidProject(projectDetail);
                if (projectBidRedirect != null)
                {
                    return projectBidRedirect;
                }

                ViewBag.ProjectDetail = projectDetail;
                ViewBag.ProgressItem = null;
                ViewBag.IsProjectProgressLogList = true;

                var projectLogs = await _projectProgressService.GetRecentLogsByProjectIdAsync(projectId.Value, 20, cancellationToken);
                return View(projectLogs);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageProgress, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> ApplyTemplate(int projectId, CancellationToken cancellationToken)
        {
            var project = await _projectProgressService.GetProjectAsync(projectId, cancellationToken);
            if (project == null)
            {
                TempData["ProjectError"] = "找不到指定的專案資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            var bidRedirect = RedirectIfBidProject(project);
            if (bidRedirect != null)
            {
                return bidRedirect;
            }

            var model = new ProjectProgressTemplateApplyDto { ProjectId = projectId };
            await PopulateTemplateLookupViewDataAsync(model, cancellationToken);
            ViewBag.ProjectDetail = project;
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageProgress, ProjectResourceType.Project, "model", PropertyName = nameof(ProjectProgressTemplateApplyDto.ProjectId))]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApplyTemplate(ProjectProgressTemplateApplyDto model, CancellationToken cancellationToken)
        {
            var project = await _projectProgressService.GetProjectAsync(model.ProjectId, cancellationToken);
            if (project == null)
            {
                TempData["ProjectError"] = "找不到指定的專案資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            var bidRedirect = RedirectIfBidProject(project);
            if (bidRedirect != null)
            {
                return bidRedirect;
            }

            if (!ModelState.IsValid)
            {
                await PopulateTemplateLookupViewDataAsync(model, cancellationToken);
                ViewBag.ProjectDetail = project;
                return View(model);
            }

            try
            {
                await _projectProgressTemplateService.ApplyTemplateToProjectAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案進度範本套用成功。";
                return RedirectToAction(nameof(Index), new { projectId = model.ProjectId });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateTemplateLookupViewDataAsync(model, cancellationToken);
                ViewBag.ProjectDetail = project;
                return View(model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageProgress, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> Create(int projectId, CancellationToken cancellationToken)
        {
            var project = await _projectProgressService.GetProjectAsync(projectId, cancellationToken);
            if (project == null)
            {
                TempData["ProjectError"] = "找不到指定的專案資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            var bidRedirect = RedirectIfBidProject(project);
            if (bidRedirect != null)
            {
                return bidRedirect;
            }

            var model = await _projectProgressService.GetForCreateAsync(projectId, cancellationToken);
            await PopulateLookupViewDataAsync(model, cancellationToken);
            ViewBag.ProjectDetail = project;
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageProgress, ProjectResourceType.Project, "model", PropertyName = nameof(ProjectProgressEditDto.ProjectId))]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ProjectProgressEditDto model, CancellationToken cancellationToken)
        {
            var project = await _projectProgressService.GetProjectAsync(model.ProjectId, cancellationToken);
            if (project == null)
            {
                TempData["ProjectError"] = "找不到指定的專案資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            var bidRedirect = RedirectIfBidProject(project);
            if (bidRedirect != null)
            {
                return bidRedirect;
            }

            if (!ModelState.IsValid)
            {
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.ProjectDetail = project;
                return View(model);
            }

            try
            {
                await _projectProgressService.CreateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案進度新增成功。";
                return RedirectToAction(nameof(Index), new { projectId = model.ProjectId });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.ProjectDetail = project;
                return View(model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageProgress, ProjectResourceType.ProjectProgress, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _projectProgressService.GetForEditAsync(id, cancellationToken);
                var project = await _projectProgressService.GetProjectAsync(model.ProjectId, cancellationToken);
                if (project == null)
                {
                    TempData["ProjectError"] = "找不到指定的專案資料。";
                    return RedirectToAction("Index", "Projects", new { area = "Project" });
                }

                var bidRedirect = RedirectIfBidProject(project);
                if (bidRedirect != null)
                {
                    return bidRedirect;
                }

                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.ProjectDetail = project;
                ViewBag.ProgressLogs = await _projectProgressService.GetLogsByProgressIdAsync(id, cancellationToken);
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageProgress, ProjectResourceType.ProjectProgress, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "model", ComparisonPropertyName = nameof(ProjectProgressEditDto.ProjectId))]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ProjectProgressEditDto model, CancellationToken cancellationToken)
        {
            if (!model.Id.HasValue)
            {
                model.Id = id;
            }

            if (model.Id != id)
            {
                return BadRequest();
            }

            var project = await _projectProgressService.GetProjectAsync(model.ProjectId, cancellationToken);
            if (project == null)
            {
                TempData["ProjectError"] = "找不到指定的專案資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            var bidRedirect = RedirectIfBidProject(project);
            if (bidRedirect != null)
            {
                return bidRedirect;
            }

            if (!ModelState.IsValid)
            {
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.ProjectDetail = project;
                ViewBag.ProgressLogs = model.Id.HasValue
                    ? await _projectProgressService.GetLogsByProgressIdAsync(model.Id.Value, cancellationToken)
                    : Array.Empty<ProjectProgressLogListItemDto>();
                return View(model);
            }

            try
            {
                await _projectProgressService.UpdateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案進度更新成功。";
                return RedirectToAction(nameof(Index), new { projectId = model.ProjectId });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.ProjectDetail = project;
                ViewBag.ProgressLogs = model.Id.HasValue
                    ? await _projectProgressService.GetLogsByProgressIdAsync(model.Id.Value, cancellationToken)
                    : Array.Empty<ProjectProgressLogListItemDto>();
                return View(model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageProgress, ProjectResourceType.ProjectProgress, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _projectProgressService.GetForEditAsync(id, cancellationToken);
                var project = await _projectProgressService.GetProjectAsync(model.ProjectId, cancellationToken);
                if (project == null)
                {
                    TempData["ProjectError"] = "找不到指定的專案資料。";
                    return RedirectToAction("Index", "Projects", new { area = "Project" });
                }

                var bidRedirect = RedirectIfBidProject(project);
                if (bidRedirect != null)
                {
                    return bidRedirect;
                }

                ViewBag.ProjectDetail = project;
                ViewBag.ProgressListItem = (await _projectProgressService.GetListByProjectIdAsync(model.ProjectId, cancellationToken))
                    .FirstOrDefault(x => x.Id == id);
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageProgress, ProjectResourceType.ProjectProgress, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "projectId")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, int projectId, CancellationToken cancellationToken)
        {
            var project = await _projectProgressService.GetProjectAsync(projectId, cancellationToken);
            if (project == null)
            {
                TempData["ProjectError"] = "找不到指定的專案資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            var bidRedirect = RedirectIfBidProject(project);
            if (bidRedirect != null)
            {
                return bidRedirect;
            }

            try
            {
                await _projectProgressService.DeleteAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案進度已刪除。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { projectId });
        }


        private IActionResult? RedirectIfBidProject(ProjectDto project)
        {
            if (!IsBidProject(project.ProjectStageCode))
            {
                return null;
            }

            TempData["ProjectError"] = "備標案不適用專案進度功能；請在備標明細查看備標流程與投標資訊。";
            return RedirectToAction("Details", "Projects", new { area = "Project", id = project.Id });
        }

        private static bool IsBidProject(string? projectStageCode)
        {
            var code = (projectStageCode ?? string.Empty).Trim().ToUpperInvariant();
            return code == "BIDDING"
                || code == "SUBMITTED"
                || code == "AWARDED"
                || code == "LOST"
                || code == "CANCELLED"
                || code == "CONVERTED";
        }


        private async Task PopulateTemplateLookupViewDataAsync(ProjectProgressTemplateApplyDto model, CancellationToken cancellationToken)
        {
            ViewBag.TemplateOptions = ToSelectList(
                await _projectProgressTemplateService.GetActiveTemplateOptionsAsync(cancellationToken),
                model.TemplateId > 0 ? (long?)model.TemplateId : null,
                true);
        }

        private async Task PopulateLookupViewDataAsync(ProjectProgressEditDto model, CancellationToken cancellationToken)
        {
            ViewBag.ProgressTypeOptions = ToCodeSelectList(
                await _projectProgressService.GetProgressTypeOptionsAsync(cancellationToken),
                model.ProgressTypeCode,
                true);

            ViewBag.ProgressStatusOptions = ToCodeSelectList(
                await _projectProgressService.GetProgressStatusOptionsAsync(cancellationToken),
                model.ProgressStatusCode,
                true);

            ViewBag.ResponsibleEmployeeOptions = ToSelectList(
                await _projectProgressService.GetResponsibleEmployeeOptionsAsync(model.ProjectId, cancellationToken),
                model.ResponsibleEmployeeId.HasValue ? (long?)model.ResponsibleEmployeeId.Value : null,
                true);
        }

        private static List<SelectListItem> ToCodeSelectList(IReadOnlyList<LookupOptionDto> items, string? selectedValue, bool includeEmpty = false)
        {
            var result = new List<SelectListItem>();
            if (includeEmpty)
            {
                result.Add(new SelectListItem { Value = string.Empty, Text = "請選擇" });
            }

            result.AddRange(items.Select(x => new SelectListItem
            {
                Value = x.Code,
                Text = string.IsNullOrWhiteSpace(x.Code) ? x.Name : $"{x.Name}（{x.Code}）",
                Selected = !string.IsNullOrWhiteSpace(selectedValue) && x.Code == selectedValue
            }));

            return result;
        }

        private static List<SelectListItem> ToSelectList(IReadOnlyList<LookupOptionDto> items, long? selectedValue, bool includeEmpty = false)
        {
            var result = new List<SelectListItem>();
            if (includeEmpty)
            {
                result.Add(new SelectListItem { Value = string.Empty, Text = "請選擇" });
            }

            result.AddRange(items.Select(x => new SelectListItem
            {
                Value = x.Id.ToString(),
                Text = string.IsNullOrWhiteSpace(x.Code) ? x.Name : $"{x.Name}（{x.Code}）",
                Selected = selectedValue.HasValue && x.Id == selectedValue.Value
            }));

            return result;
        }

        private int? GetCurrentEmployeeId()
        {
            var raw = User.FindFirst("EmployeeID")?.Value
                      ?? User.FindFirst("EmployeeId")?.Value
                      ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            return int.TryParse(raw, out var employeeId) ? employeeId : null;
        }
    }
}
