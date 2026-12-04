using System.Security.Claims;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Masters.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Masters.Controllers
{
    [Area("Masters")]
    [Authorize]
    [Route("Masters/[controller]/[action]")]
    [Route("Masters/Department/[action]")]
    public class DepartmentsController : Controller
    {
        private readonly ApplicationDbContext _dbContext;

        public DepartmentsController(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        [HttpGet]
        [Authorize(Policy = "Masters.Departments.View")]
        public async Task<IActionResult> Index(
            string? key,
            string? keyword,
            bool? isActive,
            string? sortField,
            string? sortDirection,
            int page = 1,
            int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            var normalizedSortField = string.IsNullOrWhiteSpace(sortField) ? "DepartmentName" : sortField.Trim();
            var normalizedSortDirection = string.Equals(sortDirection, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc";

            if (page < 1)
            {
                page = 1;
            }

            pageSize = pageSize switch
            {
                10 => 10,
                20 => 20,
                50 => 50,
                100 => 100,
                _ => 20
            };

            var query = _dbContext.Departments.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var normalizedKeyword = keyword.Trim();
                query = query.Where(x =>
                    x.DepartmentCode.Contains(normalizedKeyword) ||
                    x.DepartmentName.Contains(normalizedKeyword) ||
                    (x.DepartmentNameEn != null && x.DepartmentNameEn.Contains(normalizedKeyword)) ||
                    (x.CostCenterCode != null && x.CostCenterCode.Contains(normalizedKeyword)));
            }

            if (isActive.HasValue)
            {
                query = query.Where(x => x.IsActive == isActive.Value);
            }
            else
            {
                query = query.Where(x => x.IsActive);
            }

            var totalCount = await query.CountAsync(cancellationToken);
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));

            if (page > totalPages)
            {
                page = totalPages;
            }

            query = (normalizedSortField, normalizedSortDirection) switch
            {
                ("DepartmentCode", "desc") => query.OrderByDescending(x => x.DepartmentCode).ThenBy(x => x.Id),
                ("DepartmentCode", _) => query.OrderBy(x => x.DepartmentCode).ThenBy(x => x.Id),

                ("CostCenterCode", "desc") => query.OrderByDescending(x => x.CostCenterCode).ThenBy(x => x.Id),
                ("CostCenterCode", _) => query.OrderBy(x => x.CostCenterCode).ThenBy(x => x.Id),

                ("DepartmentName", "desc") => query.OrderByDescending(x => x.DepartmentName).ThenBy(x => x.Id),
                _ => query.OrderBy(x => x.DepartmentName).ThenBy(x => x.Id)
            };

            var departments = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            ViewBag.Key = string.IsNullOrWhiteSpace(key) ? "master_data_02" : key;
            ViewBag.Keyword = keyword ?? string.Empty;
            ViewBag.IsActive = isActive;
            ViewBag.SortField = normalizedSortField;
            ViewBag.SortDirection = normalizedSortDirection;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalCount = totalCount;
            ViewBag.TotalPages = totalPages;

            return View(departments);
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Departments.View")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var department = await _dbContext.Departments
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

            if (department == null)
            {
                TempData["DepartmentError"] = "找不到指定的部門資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_02" });
            }

            await PopulateDepartmentReferenceDisplayAsync(department, cancellationToken);

            return View(department);
        }

        [HttpGet]
        [Authorize(Policy = "Masters.Departments.Create")]
        public async Task<IActionResult> Create()
        {
            var model = new DepartmentEditViewModel
            {
                CompanyId = 1,
                IsActive = true,
                SortOrder = 0
            };

            await PopulateDepartmentFormDisplayAsync(model, CancellationToken.None);

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Departments.Create")]
        public async Task<IActionResult> Create(DepartmentEditViewModel model, CancellationToken cancellationToken)
        {
            await ValidateDepartmentAsync(model, null, cancellationToken);

            if (!ModelState.IsValid)
            {
                await PopulateDepartmentFormDisplayAsync(model, cancellationToken);
                return View(model);
            }

            var department = new Department
            {
                CompanyId = model.CompanyId,
                DepartmentCode = NormalizeRequiredText(model.DepartmentCode),
                DepartmentName = NormalizeRequiredText(model.DepartmentName),
                DepartmentNameEn = NormalizeOptionalText(model.DepartmentNameEn),
                ParentDepartmentId = model.ParentDepartmentId,
                ManagerEmployeeId = model.ManagerEmployeeId,
                CostCenterCode = NormalizeOptionalText(model.CostCenterCode),
                Phone = NormalizeOptionalText(model.Phone),
                Email = NormalizeOptionalText(model.Email),
                Description = NormalizeOptionalText(model.Description),
                SortOrder = model.SortOrder,
                IsActive = model.IsActive,
                CreatedBy = GetCurrentEmployeeId(),
                CreatedAt = DateTime.UtcNow
            };

            _dbContext.Departments.Add(department);

            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (IsUniqueIndexViolation(ex, "UX_Department_DepartmentCode"))
            {
                ModelState.AddModelError(nameof(model.DepartmentCode), "部門代碼已存在，請改用其他代碼。");
                await PopulateDepartmentFormDisplayAsync(model, cancellationToken);
                return View(model);
            }

            TempData["DepartmentSuccess"] = "部門主檔新增成功。";
            return RedirectToAction(nameof(Details), new { id = department.Id, key = "master_data_02" });
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Departments.Edit")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            var department = await _dbContext.Departments
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

            if (department == null)
            {
                TempData["DepartmentError"] = "找不到指定的部門資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_02" });
            }

            var model = ToEditViewModel(department);
            await PopulateDepartmentFormDisplayAsync(model, cancellationToken);

            return View(model);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Departments.Edit")]
        public async Task<IActionResult> Edit(int id, DepartmentEditViewModel model, CancellationToken cancellationToken)
        {
            if (!model.Id.HasValue)
            {
                model.Id = id;
            }

            if (model.Id != id)
            {
                return BadRequest();
            }

            await ValidateDepartmentAsync(model, id, cancellationToken);

            if (!ModelState.IsValid)
            {
                await PopulateDepartmentFormDisplayAsync(model, cancellationToken);
                return View(model);
            }

            var department = await _dbContext.Departments
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

            if (department == null)
            {
                TempData["DepartmentError"] = "找不到指定的部門資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_02" });
            }

            department.CompanyId = model.CompanyId;
            department.DepartmentCode = NormalizeRequiredText(model.DepartmentCode);
            department.DepartmentName = NormalizeRequiredText(model.DepartmentName);
            department.DepartmentNameEn = NormalizeOptionalText(model.DepartmentNameEn);
            department.ParentDepartmentId = model.ParentDepartmentId;
            department.ManagerEmployeeId = model.ManagerEmployeeId;
            department.CostCenterCode = NormalizeOptionalText(model.CostCenterCode);
            department.Phone = NormalizeOptionalText(model.Phone);
            department.Email = NormalizeOptionalText(model.Email);
            department.Description = NormalizeOptionalText(model.Description);
            department.SortOrder = model.SortOrder;
            department.IsActive = model.IsActive;
            department.UpdatedBy = GetCurrentEmployeeId();
            department.UpdatedAt = DateTime.UtcNow;

            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (IsUniqueIndexViolation(ex, "UX_Department_DepartmentCode"))
            {
                ModelState.AddModelError(nameof(model.DepartmentCode), "部門代碼已存在，請改用其他代碼。");
                await PopulateDepartmentFormDisplayAsync(model, cancellationToken);
                return View(model);
            }

            TempData["DepartmentSuccess"] = "部門主檔更新成功。";
            return RedirectToAction(nameof(Details), new { id, key = "master_data_02" });
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Departments.Delete")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var department = await _dbContext.Departments
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

            if (department == null)
            {
                TempData["DepartmentError"] = "找不到指定的部門資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_02" });
            }

            await PopulateDepartmentReferenceDisplayAsync(department, cancellationToken);

            return View(department);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Departments.Delete")]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            var department = await _dbContext.Departments
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

            if (department == null)
            {
                TempData["DepartmentError"] = "找不到指定的部門資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_02" });
            }

            department.IsActive = false;
            department.UpdatedBy = GetCurrentEmployeeId();
            department.UpdatedAt = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync(cancellationToken);

            TempData["DepartmentSuccess"] = "部門主檔已停用。";
            return RedirectToAction(nameof(Index), new { key = "master_data_02" });
        }


        [HttpGet]
        [Authorize(Policy = "Masters.Departments.View")]
        public async Task<IActionResult> CompanyLookup(string? keyword, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(keyword))
            {
                return Json(Array.Empty<object>());
            }

            var normalizedKeyword = keyword.Trim();

            var items = await _dbContext.Companies
                .AsNoTracking()
                .Where(x => x.IsActive &&
                    (x.CompanyCode.Contains(normalizedKeyword) ||
                     x.CompanyName.Contains(normalizedKeyword) ||
                     (x.CompanyNameEn != null && x.CompanyNameEn.Contains(normalizedKeyword)) ||
                     (x.TaxId != null && x.TaxId.Contains(normalizedKeyword))))
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.CompanyCode)
                .Take(20)
                .Select(x => new
                {
                    id = x.Id.ToString(),
                    title = x.CompanyCode + " " + x.CompanyName,
                    description = x.TaxId ?? string.Empty
                })
                .ToListAsync(cancellationToken);

            return Json(items);
        }

        [HttpGet]
        [Authorize(Policy = "Masters.Departments.View")]
        public async Task<IActionResult> DepartmentLookup(string? keyword, int? excludeId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(keyword))
            {
                return Json(Array.Empty<object>());
            }

            var normalizedKeyword = keyword.Trim();

            var query = _dbContext.Departments
                .AsNoTracking()
                .Where(x => x.IsActive &&
                    (x.DepartmentCode.Contains(normalizedKeyword) ||
                     x.DepartmentName.Contains(normalizedKeyword) ||
                     (x.DepartmentNameEn != null && x.DepartmentNameEn.Contains(normalizedKeyword)) ||
                     (x.CostCenterCode != null && x.CostCenterCode.Contains(normalizedKeyword))));

            if (excludeId.HasValue)
            {
                query = query.Where(x => x.Id != excludeId.Value);
            }

            var items = await query
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.DepartmentCode)
                .Take(20)
                .Select(x => new
                {
                    id = x.Id.ToString(),
                    title = x.DepartmentCode + " " + x.DepartmentName,
                    description = x.CostCenterCode ?? string.Empty
                })
                .ToListAsync(cancellationToken);

            return Json(items);
        }

        [HttpGet]
        [Authorize(Policy = "Masters.Departments.View")]
        public async Task<IActionResult> EmployeeLookup(string? keyword, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(keyword))
            {
                return Json(Array.Empty<object>());
            }

            var normalizedKeyword = keyword.Trim();

            var items = await _dbContext.Employees
                .AsNoTracking()
                .Where(x => x.IsActive &&
                    ((x.EmployeeNo != null && x.EmployeeNo.Contains(normalizedKeyword)) ||
                     x.DisplayName.Contains(normalizedKeyword) ||
                     x.Email.Contains(normalizedKeyword) ||
                     (x.DepartmentId != null && x.DepartmentId.Contains(normalizedKeyword)) ||
                     (x.JobTitle != null && x.JobTitle.Contains(normalizedKeyword))))
                .OrderBy(x => x.DisplayName)
                .Take(20)
                .Select(x => new
                {
                    id = x.Id.ToString(),
                    title = x.DisplayName,
                    description = ((x.EmployeeNo ?? string.Empty) + " " + x.Email).Trim()
                })
                .ToListAsync(cancellationToken);

            return Json(items);
        }

        private async Task ValidateDepartmentAsync(DepartmentEditViewModel model, int? currentId, CancellationToken cancellationToken)
        {
            var companyExists = await _dbContext.Companies
                .AsNoTracking()
                .AnyAsync(x => x.Id == model.CompanyId, cancellationToken);

            if (!companyExists)
            {
                ModelState.AddModelError(nameof(model.CompanyId), "找不到指定的公司資料。");
            }

            if (model.ParentDepartmentId.HasValue)
            {
                if (currentId.HasValue && model.ParentDepartmentId.Value == currentId.Value)
                {
                    ModelState.AddModelError(nameof(model.ParentDepartmentId), "上層部門不可設定為自己。");
                }
                else
                {
                    var parentExists = await _dbContext.Departments
                        .AsNoTracking()
                        .AnyAsync(x => x.Id == model.ParentDepartmentId.Value, cancellationToken);

                    if (!parentExists)
                    {
                        ModelState.AddModelError(nameof(model.ParentDepartmentId), "找不到指定的上層部門資料。");
                    }
                }
            }

            var departmentCode = NormalizeOptionalText(model.DepartmentCode);
            if (!string.IsNullOrWhiteSpace(departmentCode))
            {
                var codeExists = await _dbContext.Departments
                    .AsNoTracking()
                    .AnyAsync(x => x.DepartmentCode == departmentCode && (!currentId.HasValue || x.Id != currentId.Value), cancellationToken);

                if (codeExists)
                {
                    ModelState.AddModelError(nameof(model.DepartmentCode), "部門代碼已存在，請改用其他代碼。");
                }
            }
        }

        private static DepartmentEditViewModel ToEditViewModel(Department department)
        {
            return new DepartmentEditViewModel
            {
                Id = department.Id,
                CompanyId = department.CompanyId,
                DepartmentCode = department.DepartmentCode,
                DepartmentName = department.DepartmentName,
                DepartmentNameEn = department.DepartmentNameEn,
                ParentDepartmentId = department.ParentDepartmentId,
                ManagerEmployeeId = department.ManagerEmployeeId,
                CostCenterCode = department.CostCenterCode,
                Phone = department.Phone,
                Email = department.Email,
                Description = department.Description,
                SortOrder = department.SortOrder,
                IsActive = department.IsActive
            };
        }



        private async Task PopulateDepartmentFormDisplayAsync(DepartmentEditViewModel model, CancellationToken cancellationToken)
        {
            var company = await _dbContext.Companies
                .AsNoTracking()
                .Where(x => x.Id == model.CompanyId)
                .Select(x => new { x.CompanyCode, x.CompanyName })
                .FirstOrDefaultAsync(cancellationToken);

            model.CompanyDisplayName = company == null
                ? string.Empty
                : FormatCodeName(company.CompanyCode, company.CompanyName);

            if (model.ParentDepartmentId.HasValue)
            {
                var parentDepartment = await _dbContext.Departments
                    .AsNoTracking()
                    .Where(x => x.Id == model.ParentDepartmentId.Value)
                    .Select(x => new { x.DepartmentCode, x.DepartmentName })
                    .FirstOrDefaultAsync(cancellationToken);

                model.ParentDepartmentDisplayName = parentDepartment == null
                    ? string.Empty
                    : FormatCodeName(parentDepartment.DepartmentCode, parentDepartment.DepartmentName);
            }
            else
            {
                model.ParentDepartmentDisplayName = string.Empty;
            }

            if (model.ManagerEmployeeId.HasValue)
            {
                var managerEmployeeId = model.ManagerEmployeeId.Value;
                var managerEmployee = await _dbContext.Employees
                    .AsNoTracking()
                    .Where(x => x.Id == managerEmployeeId)
                    .Select(x => new { x.DisplayName, x.EmployeeNo, x.Email })
                    .FirstOrDefaultAsync(cancellationToken);

                model.ManagerEmployeeDisplayName = managerEmployee == null
                    ? string.Empty
                    : FormatEmployeeName(managerEmployee.DisplayName, managerEmployee.EmployeeNo, managerEmployee.Email);
            }
            else
            {
                model.ManagerEmployeeDisplayName = string.Empty;
            }
        }

        private async Task PopulateDepartmentReferenceDisplayAsync(Department department, CancellationToken cancellationToken)
        {
            var company = await _dbContext.Companies
                .AsNoTracking()
                .Where(x => x.Id == department.CompanyId)
                .Select(x => new { x.CompanyCode, x.CompanyName })
                .FirstOrDefaultAsync(cancellationToken);

            ViewBag.CompanyDisplayName = company == null
                ? string.Empty
                : FormatCodeName(company.CompanyCode, company.CompanyName);

            if (department.ParentDepartmentId.HasValue)
            {
                var parentDepartment = await _dbContext.Departments
                    .AsNoTracking()
                    .Where(x => x.Id == department.ParentDepartmentId.Value)
                    .Select(x => new { x.DepartmentCode, x.DepartmentName })
                    .FirstOrDefaultAsync(cancellationToken);

                ViewBag.ParentDepartmentDisplayName = parentDepartment == null
                    ? string.Empty
                    : FormatCodeName(parentDepartment.DepartmentCode, parentDepartment.DepartmentName);
            }
            else
            {
                ViewBag.ParentDepartmentDisplayName = string.Empty;
            }

            if (department.ManagerEmployeeId.HasValue)
            {
                var managerEmployeeId = department.ManagerEmployeeId.Value;
                var managerEmployee = await _dbContext.Employees
                    .AsNoTracking()
                    .Where(x => x.Id == managerEmployeeId)
                    .Select(x => new { x.DisplayName, x.EmployeeNo, x.Email })
                    .FirstOrDefaultAsync(cancellationToken);

                ViewBag.ManagerEmployeeDisplayName = managerEmployee == null
                    ? string.Empty
                    : FormatEmployeeName(managerEmployee.DisplayName, managerEmployee.EmployeeNo, managerEmployee.Email);
            }
            else
            {
                ViewBag.ManagerEmployeeDisplayName = string.Empty;
            }
        }

        private static string FormatCodeName(string? code, string? name)
        {
            var parts = new[] { code, name }
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x!.Trim());

            return string.Join(" ", parts);
        }

        private static string FormatEmployeeName(string? displayName, string? employeeNo, string? email)
        {
            var meta = new[] { employeeNo, email }
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x!.Trim());

            var metaText = string.Join(" / ", meta);
            var name = displayName?.Trim() ?? string.Empty;

            return string.IsNullOrWhiteSpace(metaText) ? name : $"{name}（{metaText}）";
        }

        private long? GetCurrentEmployeeId()
        {
            var raw = User.FindFirst("EmployeeID")?.Value
                      ?? User.FindFirst("EmployeeId")?.Value
                      ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            return long.TryParse(raw, out var employeeId) ? employeeId : null;
        }

        private static bool IsUniqueIndexViolation(DbUpdateException exception, string indexName)
        {
            var message = exception.GetBaseException().Message;
            return message.Contains(indexName, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeRequiredText(string? value)
        {
            return value?.Trim() ?? string.Empty;
        }

        private static string? NormalizeOptionalText(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
