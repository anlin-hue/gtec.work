using System.Security.Claims;
using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Iso.Controllers
{
    [Area("Iso")]
    [Authorize(Policy = "Iso.RecordDocuments.View")]
    //[Authorize]
    [Route("Iso/[controller]/[action]")]
    public class RecordDocumentDefaultPermissionsController : Controller
    {
        private readonly IIsoRecordDocumentDefaultPermissionService _defaultPermissionService;
        private readonly ApplicationDbContext _db;

        public RecordDocumentDefaultPermissionsController(
            IIsoRecordDocumentDefaultPermissionService defaultPermissionService,
            ApplicationDbContext db)
        {
            _defaultPermissionService = defaultPermissionService;
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> Index(IsoRecordDocumentDefaultPermissionListFilterDto filter, CancellationToken cancellationToken)
        {
            var result = await _defaultPermissionService.GetPagedListAsync(filter, cancellationToken);
            ViewBag.Filter = filter;
            await PopulateOptionsAsync(cancellationToken);
            return View(result);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var dto = await _defaultPermissionService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["IsoRecordDocumentDefaultPermissionError"] = "找不到指定的預設權限設定。";
                return RedirectToAction(nameof(Index), new { key = "iso_record_04" });
            }

            return View(dto);
        }


        [HttpGet]
        public async Task<IActionResult> TargetLookup(string? targetType, string? keyword, CancellationToken cancellationToken)
        {
            var normalizedTargetType = (targetType ?? string.Empty).Trim();
            var normalizedKeyword = (keyword ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(normalizedKeyword))
            {
                return Json(Array.Empty<object>());
            }

            if (normalizedTargetType.Equals("Department", StringComparison.OrdinalIgnoreCase))
            {
                var items = await _db.Departments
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
                        id = x.Id.ToString(),
                        code = x.DepartmentCode,
                        text = x.DepartmentName,
                        meta = x.CostCenterCode == null || x.CostCenterCode == ""
                            ? "部門主檔"
                            : "成本中心：" + x.CostCenterCode
                    })
                    .ToListAsync(cancellationToken);

                return Json(items);
            }

            if (normalizedTargetType.Equals("Role", StringComparison.OrdinalIgnoreCase))
            {
                var items = await _db.Roles
                    .AsNoTracking()
                    .Where(x => (x.Name != null && x.Name.Contains(normalizedKeyword)) ||
                                (x.NormalizedName != null && x.NormalizedName.Contains(normalizedKeyword)) ||
                                x.Id.Contains(normalizedKeyword))
                    .OrderBy(x => x.Name)
                    .Take(20)
                    .Select(x => new
                    {
                        id = x.Name ?? x.Id,
                        code = x.Name ?? x.Id,
                        text = x.Name ?? x.Id,
                        meta = "角色權限"
                    })
                    .ToListAsync(cancellationToken);

                return Json(items);
            }

            if (normalizedTargetType.Equals("User", StringComparison.OrdinalIgnoreCase))
            {
                var items = await (from user in _db.Users.AsNoTracking()
                                   join profile in _db.UserProfiles.AsNoTracking() on user.Id equals profile.UserId into profileJoin
                                   from profile in profileJoin.DefaultIfEmpty()
                                   join employee in _db.Employees.AsNoTracking() on profile.EmployeeId equals employee.Id into employeeJoin
                                   from employee in employeeJoin.DefaultIfEmpty()
                                   where user.Id.Contains(normalizedKeyword) ||
                                         (user.Email != null && user.Email.Contains(normalizedKeyword)) ||
                                         (user.UserName != null && user.UserName.Contains(normalizedKeyword)) ||
                                         (profile != null && profile.DisplayNameOverride != null && profile.DisplayNameOverride.Contains(normalizedKeyword)) ||
                                         (employee != null && employee.DisplayName.Contains(normalizedKeyword)) ||
                                         (employee != null && employee.Email.Contains(normalizedKeyword)) ||
                                         (employee != null && employee.EmployeeNo != null && employee.EmployeeNo.Contains(normalizedKeyword))
                                   orderby user.Email
                                   select new
                                   {
                                       id = user.Id,
                                       code = user.Email ?? user.UserName ?? user.Id,
                                       text = profile != null && profile.DisplayNameOverride != null
                                           ? profile.DisplayNameOverride
                                           : employee != null
                                               ? employee.DisplayName
                                               : user.Email ?? user.UserName ?? user.Id,
                                       meta = employee != null
                                           ? ((employee.JobTitle ?? "使用者帳號") + " / " + employee.Email)
                                           : "使用者帳號"
                                   })
                    .Take(20)
                    .ToListAsync(cancellationToken);

                return Json(items);
            }

            return Json(Array.Empty<object>());
        }

        [HttpGet]
        public async Task<IActionResult> Create(CancellationToken cancellationToken)
        {
            var model = await _defaultPermissionService.GetForCreateAsync(cancellationToken);
            await PopulateOptionsAsync(cancellationToken);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(IsoRecordDocumentDefaultPermissionEditDto model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                await PopulateOptionsAsync(cancellationToken);
                return View(model);
            }

            try
            {
                var id = await _defaultPermissionService.CreateAsync(model, GetCurrentUserId(), cancellationToken);
                TempData["IsoRecordDocumentDefaultPermissionSuccess"] = "ISO 記錄文件預設權限新增成功。";
                return RedirectToAction(nameof(Details), new { id, key = "iso_record_04" });
            }
            catch (InvalidOperationException ex)
            {
                AddDefaultPermissionModelError(ex);
                await PopulateOptionsAsync(cancellationToken);
                return View(model);
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateOptionsAsync(cancellationToken);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _defaultPermissionService.GetForEditAsync(id, cancellationToken);
                await PopulateOptionsAsync(cancellationToken);
                return View(model);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Index), new { key = "iso_record_04" });
            }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, IsoRecordDocumentDefaultPermissionEditDto model, CancellationToken cancellationToken)
        {
            if (model.Id != id)
            {
                return BadRequest();
            }

            if (!ModelState.IsValid)
            {
                await PopulateOptionsAsync(cancellationToken);
                return View(model);
            }

            try
            {
                await _defaultPermissionService.UpdateAsync(model, GetCurrentUserId(), cancellationToken);
                TempData["IsoRecordDocumentDefaultPermissionSuccess"] = "ISO 記錄文件預設權限更新成功。";
                return RedirectToAction(nameof(Details), new { id = model.Id, key = "iso_record_04" });
            }
            catch (InvalidOperationException ex)
            {
                AddDefaultPermissionModelError(ex);
                await PopulateOptionsAsync(cancellationToken);
                return View(model);
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateOptionsAsync(cancellationToken);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var dto = await _defaultPermissionService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["IsoRecordDocumentDefaultPermissionError"] = "找不到指定的預設權限設定。";
                return RedirectToAction(nameof(Index), new { key = "iso_record_04" });
            }

            return View(dto);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            try
            {
                await _defaultPermissionService.DeleteAsync(id, GetCurrentUserId(), cancellationToken);
                TempData["IsoRecordDocumentDefaultPermissionSuccess"] = "ISO 記錄文件預設權限已停用。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { key = "iso_record_04" });
        }

        private async Task PopulateOptionsAsync(CancellationToken cancellationToken)
        {
            var categories = await _defaultPermissionService.GetCategoryOptionsAsync(cancellationToken);
            var documents = await _defaultPermissionService.GetSourceDocumentOptionsAsync(cancellationToken);

            ViewBag.CategoryOptions = categories
                .Select(x => new SelectListItem { Value = x.Id.ToString(), Text = x.DisplayName })
                .ToList();

            ViewBag.SourceDocumentOptions = documents
                .Select(x => new SelectListItem { Value = x.Id.ToString(), Text = x.DisplayName })
                .ToList();
        }

        private void AddDefaultPermissionModelError(InvalidOperationException ex)
        {
            if (ex.Message.Contains("分類"))
            {
                ModelState.AddModelError(nameof(IsoRecordDocumentDefaultPermissionEditDto.CategoryId), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("表單"))
            {
                ModelState.AddModelError(nameof(IsoRecordDocumentDefaultPermissionEditDto.SourceDocumentId), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("授權對象類型"))
            {
                ModelState.AddModelError(nameof(IsoRecordDocumentDefaultPermissionEditDto.PermissionTargetType), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("授權對象") || ex.Message.Contains("代碼") || ex.Message.Contains("部門") || ex.Message.Contains("角色") || ex.Message.Contains("使用者"))
            {
                ModelState.AddModelError(nameof(IsoRecordDocumentDefaultPermissionEditDto.PermissionTargetId), ex.ToUserMessage());
                return;
            }

            this.AddFormError(ex);
        }

        private string? GetCurrentUserId()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier);
        }
    }
}
