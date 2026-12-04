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
    public class ProjectContractChangesController : Controller
    {
        private readonly IProjectContractService _projectContractService;
        private readonly IProjectContractChangeService _projectContractChangeService;

        public ProjectContractChangesController(
            IProjectContractService projectContractService,
            IProjectContractChangeService projectContractChangeService)
        {
            _projectContractService = projectContractService;
            _projectContractChangeService = projectContractChangeService;
        }

        [ProjectPermission(ProjectPermissionCodes.ViewContractAmounts, ProjectResourceType.ProjectContract, "projectContractId")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "projectContractId")]
        [HttpGet]
        public async Task<IActionResult> Index(int projectContractId, CancellationToken cancellationToken)
        {
            var contract = await _projectContractService.GetByIdAsync(projectContractId, cancellationToken);
            if (contract == null)
            {
                TempData["ProjectError"] = "找不到指定的合約資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            var model = await _projectContractChangeService.GetListByContractIdAsync(projectContractId, cancellationToken);
            ViewBag.Contract = contract;
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ViewContractAmounts, ProjectResourceType.ProjectContractChange, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractChange, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var model = await _projectContractChangeService.GetByIdAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["ProjectError"] = "找不到指定的合約變更資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractChanges, ProjectResourceType.ProjectContract, "projectContractId")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "projectContractId")]
        [HttpGet]
        public async Task<IActionResult> Create(int projectContractId, CancellationToken cancellationToken)
        {
            var contract = await _projectContractService.GetByIdAsync(projectContractId, cancellationToken);
            if (contract == null)
            {
                TempData["ProjectError"] = "找不到指定的合約資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            var model = await _projectContractChangeService.GetForCreateAsync(projectContractId, cancellationToken);
            await PopulateLookupViewDataAsync(model, cancellationToken);
            ViewBag.Contract = contract;
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractChanges, ProjectResourceType.ProjectContract, "model", PropertyName = nameof(ProjectContractChangeEditDto.ProjectContractId))]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "model", PropertyName = nameof(ProjectContractChangeEditDto.ProjectContractId))]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ProjectContractChangeEditDto model, CancellationToken cancellationToken)
        {
            var contract = await _projectContractService.GetByIdAsync(model.ProjectContractId, cancellationToken);
            if (contract == null)
            {
                TempData["ProjectError"] = "找不到指定的合約資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            if (!ModelState.IsValid)
            {
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.Contract = contract;
                return View(model);
            }

            try
            {
                await _projectContractChangeService.CreateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "合約變更新增成功，合約追加減與變更後金額已重新計算。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.Contract = contract;
                return View(model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractChanges, ProjectResourceType.ProjectContractChange, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractChange, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _projectContractChangeService.GetForEditAsync(id, cancellationToken);
                var contract = await _projectContractService.GetByIdAsync(model.ProjectContractId, cancellationToken);
                if (contract == null)
                {
                    TempData["ProjectError"] = "找不到指定的合約資料。";
                    return RedirectToAction("Index", "Projects", new { area = "Project" });
                }

                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.Contract = contract;
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractChanges, ProjectResourceType.ProjectContractChange, "id", ComparisonResourceType = ProjectResourceType.ProjectContract, ComparisonArgumentName = "model", ComparisonPropertyName = nameof(ProjectContractChangeEditDto.ProjectContractId))]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractChange, "id")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ProjectContractChangeEditDto model, CancellationToken cancellationToken)
        {
            if (!model.Id.HasValue)
            {
                model.Id = id;
            }

            if (model.Id != id)
            {
                return BadRequest();
            }

            var contract = await _projectContractService.GetByIdAsync(model.ProjectContractId, cancellationToken);
            if (contract == null)
            {
                TempData["ProjectError"] = "找不到指定的合約資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            if (!ModelState.IsValid)
            {
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.Contract = contract;
                return View(model);
            }

            try
            {
                await _projectContractChangeService.UpdateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "合約變更更新成功，合約追加減與變更後金額已重新計算。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.Contract = contract;
                return View(model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractChanges, ProjectResourceType.ProjectContractChange, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractChange, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var model = await _projectContractChangeService.GetByIdAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["ProjectError"] = "找不到指定的合約變更資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractChanges, ProjectResourceType.ProjectContractChange, "id", ComparisonResourceType = ProjectResourceType.ProjectContract, ComparisonArgumentName = "projectContractId")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractChange, "id")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, int projectContractId, CancellationToken cancellationToken)
        {
            try
            {
                await _projectContractChangeService.DeleteAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "合約變更已刪除，合約追加減與變更後金額已重新計算。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = projectContractId });
        }

        private async Task PopulateLookupViewDataAsync(ProjectContractChangeEditDto model, CancellationToken cancellationToken)
        {
            ViewBag.ChangeTypeOptions = ToCodeSelectList(
                await _projectContractChangeService.GetChangeTypeOptionsAsync(cancellationToken),
                model.ChangeTypeCode,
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

        private int? GetCurrentEmployeeId()
        {
            var raw = User.FindFirst("EmployeeID")?.Value
                      ?? User.FindFirst("EmployeeId")?.Value
                      ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            return int.TryParse(raw, out var employeeId) ? employeeId : null;
        }
    }
}
