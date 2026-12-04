using GTec.Application.Masters;
using GTec.Application.Masters.Dtos;
using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Masters.Controllers
{
    [Area("Masters")]
    [Authorize]
    [Route("Masters/[controller]/[action]")]
    [Route("Masters/Employee/[action]")]
    public class EmployeesController : Controller
    {
        private readonly IEmployeeService _employeeService;
        private readonly ApplicationDbContext _dbContext;

        public EmployeesController(
            IEmployeeService employeeService,
            ApplicationDbContext dbContext)
        {
            _employeeService = employeeService;
            _dbContext = dbContext;
        }

        [HttpGet]
        [Authorize(Policy = "Masters.Employees.View")]
        public async Task<IActionResult> Index(EmployeeListFilterDto filter, CancellationToken cancellationToken)
        {
            await TryAutoSyncAsync(cancellationToken);

            var result = await _employeeService.GetPagedListAsync(filter, cancellationToken);
            ViewBag.Filter = filter;
            await LoadDepartmentOptionsAsync(filter.DepartmentId, cancellationToken);

            return View(result);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Employees.Edit")]
        public async Task<IActionResult> SyncGoogleWorkspace(CancellationToken cancellationToken)
        {
            try
            {
                var result = await _employeeService.SynchronizeGoogleWorkspaceAsync(cancellationToken);
                TempData["EmployeeSuccess"] = result.Message;
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex, "Google Workspace 同步失敗，請查看技術訊息。");
            }

            return RedirectToAction(nameof(Index), new { key = "master_data_03" });
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Employees.View")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var dto = await _employeeService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["EmployeeError"] = "找不到指定的員工資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_03" });
            }

            return View(dto);
        }

        [HttpGet]
        [Authorize(Policy = "Masters.Employees.Create")]
        public async Task<IActionResult> Create(CancellationToken cancellationToken)
        {
            await LoadDepartmentOptionsAsync(null, cancellationToken);

            return View(new EmployeeEditDto
            {
                IsActive = true
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Employees.Create")]
        public async Task<IActionResult> Create(EmployeeEditDto model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                await LoadDepartmentOptionsAsync(model.DepartmentId, cancellationToken);
                return View(model);
            }

            try
            {
                var id = await _employeeService.CreateAsync(model, cancellationToken);
                TempData["EmployeeSuccess"] = "員工主檔新增成功。";
                return RedirectToAction(nameof(Details), new { id, key = "master_data_03" });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await LoadDepartmentOptionsAsync(model.DepartmentId, cancellationToken);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Employees.Edit")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _employeeService.GetForEditAsync(id, cancellationToken);
                await LoadDepartmentOptionsAsync(model.DepartmentId, cancellationToken);
                return View(model);
            }
            catch (KeyNotFoundException)
            {
                TempData["EmployeeError"] = "找不到指定的員工資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_03" });
            }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Employees.Edit")]
        public async Task<IActionResult> Edit(int id, EmployeeEditDto model, CancellationToken cancellationToken)
        {
            if (!model.Id.HasValue)
            {
                model.Id = id;
            }

            if (model.Id != id)
            {
                return BadRequest();
            }

            if (!ModelState.IsValid)
            {
                await LoadDepartmentOptionsAsync(model.DepartmentId, cancellationToken);
                return View(model);
            }

            try
            {
                await _employeeService.UpdateAsync(model, cancellationToken);
                TempData["EmployeeSuccess"] = "員工主檔更新成功。";
                return RedirectToAction(nameof(Details), new { id = model.Id.Value, key = "master_data_03" });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await LoadDepartmentOptionsAsync(model.DepartmentId, cancellationToken);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Employees.Delete")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var dto = await _employeeService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["EmployeeError"] = "找不到指定的員工資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_03" });
            }

            return View(dto);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Employees.Delete")]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            try
            {
                await _employeeService.DeactivateAsync(id, cancellationToken);
                TempData["EmployeeSuccess"] = "員工主檔已停用。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { key = "master_data_03" });
        }


        [HttpGet]
        [Authorize(Policy = "Masters.Employees.View")]
        public async Task<IActionResult> DepartmentLookup(string? keyword, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(keyword))
            {
                return Json(Array.Empty<object>());
            }

            var normalizedKeyword = keyword.Trim();

            var items = await _dbContext.Departments
                .AsNoTracking()
                .Where(x => x.IsActive &&
                    (x.DepartmentCode.Contains(normalizedKeyword) ||
                     x.DepartmentName.Contains(normalizedKeyword) ||
                     (x.DepartmentNameEn != null && x.DepartmentNameEn.Contains(normalizedKeyword)) ||
                     (x.CostCenterCode != null && x.CostCenterCode.Contains(normalizedKeyword))))
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.DepartmentCode)
                .Take(20)
                .Select(x => new
                {
                    id = x.DepartmentCode,
                    title = x.DepartmentCode + " " + x.DepartmentName,
                    description = x.CostCenterCode ?? string.Empty
                })
                .ToListAsync(cancellationToken);

            return Json(items);
        }

        private async Task TryAutoSyncAsync(CancellationToken cancellationToken)
        {
            try
            {
                var result = await _employeeService.SynchronizeGoogleWorkspaceIfNeededAsync(cancellationToken);
                if (result != null)
                {
                    TempData["EmployeeSuccess"] = result.Message;
                }
            }
            catch (Exception ex)
            {
                TempData["EmployeeWarning"] = $"自動同步 Google Workspace 未完成：{ex.ToUserMessage()}";
            }
        }

        private async Task LoadDepartmentOptionsAsync(string? selectedValue, CancellationToken cancellationToken)
        {
            var departments = await _dbContext.Departments.AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.DepartmentCode)
                .Select(x => new SelectListItem
                {
                    Value = x.DepartmentCode,
                    Text = x.DepartmentCode + " " + x.DepartmentName,
                    Selected = x.DepartmentCode == selectedValue
                })
                .ToListAsync(cancellationToken);

            ViewBag.DepartmentOptions = departments;
        }
    }
}
