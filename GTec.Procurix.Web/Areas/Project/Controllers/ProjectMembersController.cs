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
    public class ProjectMembersController : Controller
    {
        private readonly IProjectMemberService _projectMemberService;
        private readonly IProjectAuthorizationService _projectAuthorizationService;

        public ProjectMembersController(
            IProjectMemberService projectMemberService,
            IProjectAuthorizationService projectAuthorizationService)
        {
            _projectMemberService = projectMemberService;
            _projectAuthorizationService = projectAuthorizationService;
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> Index(int projectId, CancellationToken cancellationToken)
        {
            var project = await _projectMemberService.GetProjectAsync(projectId, cancellationToken);
            if (project == null)
            {
                TempData["ProjectError"] = "找不到指定的專案資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            var members = await _projectMemberService.GetListByProjectIdAsync(projectId, cancellationToken);
            ViewBag.ProjectDetail = project;
            return View(members);
        }

        
        [ProjectPermission(ProjectPermissionCodes.ManageMembers, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> EmployeeLookup(int projectId, string? keyword, CancellationToken cancellationToken)
        {
            var items = await _projectMemberService.SearchEmployeeLookupOptionsAsync(keyword, 20, cancellationToken);

            return Json(items.Select(x => new
            {
                id = x.Id,
                code = x.Code,
                text = x.Name,
                meta = string.IsNullOrWhiteSpace(x.Code) ? "員工主檔" : "員工主檔｜員工編號：" + x.Code
            }));
        }

        [ProjectPermission(ProjectPermissionCodes.ManageMembers, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> Create(int projectId, CancellationToken cancellationToken)
        {
            var project = await _projectMemberService.GetProjectAsync(projectId, cancellationToken);
            if (project == null)
            {
                TempData["ProjectError"] = "找不到指定的專案資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            var model = await _projectMemberService.GetForCreateAsync(projectId, cancellationToken);
            await PopulateLookupViewDataAsync(model, cancellationToken);
            ViewBag.ProjectDetail = project;
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageMembers, ProjectResourceType.Project, "model", PropertyName = nameof(ProjectMemberEditDto.ProjectId))]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ProjectMemberEditDto model, CancellationToken cancellationToken)
        {
            var project = await _projectMemberService.GetProjectAsync(model.ProjectId, cancellationToken);
            if (project == null)
            {
                TempData["ProjectError"] = "找不到指定的專案資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            if (!ModelState.IsValid)
            {
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.ProjectDetail = project;
                return View(model);
            }

            try
            {
                await _projectMemberService.CreateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案成員新增成功。";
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

        [ProjectPermission(ProjectPermissionCodes.ManageMembers, ProjectResourceType.ProjectMember, "id")]
        [HttpGet("{id:long}")]
        public async Task<IActionResult> Edit(long id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _projectMemberService.GetForEditAsync(id, cancellationToken);
                var project = await _projectMemberService.GetProjectAsync(model.ProjectId, cancellationToken);
                if (project == null)
                {
                    TempData["ProjectError"] = "找不到指定的專案資料。";
                    return RedirectToAction("Index", "Projects", new { area = "Project" });
                }

                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.ProjectDetail = project;
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageMembers, ProjectResourceType.ProjectMember, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "model", ComparisonPropertyName = nameof(ProjectMemberEditDto.ProjectId))]
        [HttpPost("{id:long}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(long id, ProjectMemberEditDto model, CancellationToken cancellationToken)
        {
            if (!model.Id.HasValue)
            {
                model.Id = id;
            }

            if (model.Id != id)
            {
                return BadRequest();
            }

            var project = await _projectMemberService.GetProjectAsync(model.ProjectId, cancellationToken);
            if (project == null)
            {
                TempData["ProjectError"] = "找不到指定的專案資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            if (!ModelState.IsValid)
            {
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.ProjectDetail = project;
                return View(model);
            }

            try
            {
                await _projectMemberService.UpdateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案成員更新成功。";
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

        [ProjectPermission(ProjectPermissionCodes.ManageMembers, ProjectResourceType.ProjectMember, "id")]
        [HttpGet("{id:long}")]
        public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _projectMemberService.GetForEditAsync(id, cancellationToken);
                var project = await _projectMemberService.GetProjectAsync(model.ProjectId, cancellationToken);
                if (project == null)
                {
                    TempData["ProjectError"] = "找不到指定的專案資料。";
                    return RedirectToAction("Index", "Projects", new { area = "Project" });
                }

                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.ProjectDetail = project;
                var memberListItem = (await _projectMemberService.GetListByProjectIdAsync(model.ProjectId, cancellationToken))
                    .FirstOrDefault(x => x.Id == id);

                if (memberListItem == null)
                {
                    TempData["ProjectError"] = "找不到指定的專案成員資料。";
                    return RedirectToAction(nameof(Index), new { projectId = model.ProjectId });
                }

                if (!memberListItem.CanDelete)
                {
                    TempData["ProjectError"] = memberListItem.DeleteBlockedReason ?? "此專案成員目前不可刪除。";
                    return RedirectToAction(nameof(Index), new { projectId = model.ProjectId });
                }

                ViewBag.MemberListItem = memberListItem;
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageMembers, ProjectResourceType.ProjectMember, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "projectId")]
        [HttpPost("{id:long}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(long id, int projectId, CancellationToken cancellationToken)
        {
            try
            {
                var member = await _projectMemberService.GetForEditAsync(id, cancellationToken);
                var authorization = await _projectAuthorizationService.EvaluateAsync(User, member.ProjectId, cancellationToken);
                var currentEmployeeId = authorization.EmployeeId.HasValue
                    ? (long?)authorization.EmployeeId.Value
                    : GetCurrentEmployeeId();
                var deletingCurrentUser = currentEmployeeId.HasValue
                    && member.EmployeeId.HasValue
                    && member.EmployeeId.Value == currentEmployeeId.Value;

                await _projectMemberService.DeleteAsync(id, currentEmployeeId, cancellationToken);
                TempData["ProjectSuccess"] = "專案成員已刪除。";

                if (deletingCurrentUser)
                {
                    return RedirectToAction("Index", "Projects", new { area = "Project" });
                }
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { projectId });
        }

        private async Task PopulateLookupViewDataAsync(ProjectMemberEditDto model, CancellationToken cancellationToken)
        {
            ViewBag.MemberRoleOptions = await _projectMemberService.GetMemberRoleOptionsAsync(cancellationToken);
            ViewBag.EmployeeOptions = await BuildEmployeeOptionsAsync(model, cancellationToken);
        }

        private async Task<List<SelectListItem>> BuildEmployeeOptionsAsync(ProjectMemberEditDto model, CancellationToken cancellationToken)
        {
            var employees = (await _projectMemberService.SearchEmployeeLookupOptionsAsync(null, 50, cancellationToken)).ToList();

            if (model.EmployeeId.HasValue && model.EmployeeId.Value > 0 && employees.All(x => x.Id != model.EmployeeId.Value))
            {
                var selectedEmployee = await _projectMemberService.GetEmployeeLookupOptionByIdAsync(model.EmployeeId.Value, cancellationToken);
                if (selectedEmployee != null)
                {
                    employees.Insert(0, selectedEmployee);
                }
            }

            var result = new List<SelectListItem>
            {
                new SelectListItem { Value = string.Empty, Text = "請選擇" }
            };

            result.AddRange(employees.Select(x => new SelectListItem
            {
                Value = x.Id.ToString(),
                Text = string.IsNullOrWhiteSpace(x.Code) ? x.Name : $"{x.Name}（{x.Code}）",
                Selected = model.EmployeeId.HasValue && x.Id == model.EmployeeId.Value
            }));

            return result;
        }

        private long? GetCurrentEmployeeId()
        {
            var raw = User.FindFirst("EmployeeID")?.Value
                      ?? User.FindFirst("EmployeeId")?.Value
                      ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            return long.TryParse(raw, out var employeeId) ? employeeId : null;
        }
    }
}
