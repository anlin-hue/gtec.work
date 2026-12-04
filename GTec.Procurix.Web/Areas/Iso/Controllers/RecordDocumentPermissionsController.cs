using System.Security.Claims;
using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Iso.Controllers
{
    [Area("Iso")]
    [Authorize(Policy = "Iso.RecordDocuments.View")]
    //[Authorize]
    [Route("Iso/[controller]/[action]")]
    public class RecordDocumentPermissionsController : Controller
    {
        private readonly IIsoRecordDocumentPermissionService _permissionService;
        private readonly IIsoRecordAccessService _accessService;
        private readonly ApplicationDbContext _db;

        public RecordDocumentPermissionsController(
            IIsoRecordDocumentPermissionService permissionService,
            IIsoRecordAccessService accessService,
            ApplicationDbContext db)
        {
            _permissionService = permissionService;
            _accessService = accessService;
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> Index(IsoRecordDocumentPermissionListFilterDto filter, CancellationToken cancellationToken)
        {
            if (filter.RecordDocumentId <= 0)
            {
                TempData["IsoRecordDocumentError"] = "缺少 ISO 記錄文件識別碼。";
                return RedirectToAction("Index", "RecordDocuments", new { area = "Iso", key = "iso_record_02" });
            }

            try
            {
                var recordDocument = await _permissionService.GetRecordDocumentAsync(filter.RecordDocumentId, cancellationToken);
                if (recordDocument == null)
                {
                    TempData["IsoRecordDocumentError"] = "找不到指定的 ISO 記錄文件。";
                    return RedirectToAction("Index", "RecordDocuments", new { area = "Iso", key = "iso_record_02" });
                }

                var access = await _accessService.GetRecordAccessAsync(filter.RecordDocumentId, GetCurrentUserId(), cancellationToken);
                if (!access.CanManagePermission)
                {
                    TempData["IsoRecordDocumentError"] = "你沒有管理此 ISO 記錄文件權限的權限。";
                    return RedirectToAction("Details", "RecordDocuments", new { area = "Iso", id = filter.RecordDocumentId, key = "iso_record_02" });
                }

                var result = await _permissionService.GetPagedListAsync(filter, cancellationToken);
                ViewBag.Filter = filter;
                ViewBag.RecordDocument = recordDocument;
                return View(result);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "RecordDocuments", new { area = "Iso", key = "iso_record_02" });
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var dto = await _permissionService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["IsoRecordDocumentPermissionError"] = "找不到指定的權限設定。";
                return RedirectToAction("Index", "RecordDocuments", new { area = "Iso", key = "iso_record_02" });
            }

            var access = await _accessService.GetRecordAccessAsync(dto.RecordDocumentId, GetCurrentUserId(), cancellationToken);
            if (!access.CanManagePermission)
            {
                TempData["IsoRecordDocumentError"] = "你沒有查看此 ISO 記錄文件權限設定的權限。";
                return RedirectToAction("Details", "RecordDocuments", new { area = "Iso", id = dto.RecordDocumentId, key = "iso_record_02" });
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
        public async Task<IActionResult> Create(int recordDocumentId, CancellationToken cancellationToken)
        {
            try
            {
                var access = await _accessService.GetRecordAccessAsync(recordDocumentId, GetCurrentUserId(), cancellationToken);
                if (!access.CanManagePermission)
                {
                    TempData["IsoRecordDocumentError"] = "你沒有新增此 ISO 記錄文件權限的權限。";
                    return RedirectToAction("Details", "RecordDocuments", new { area = "Iso", id = recordDocumentId, key = "iso_record_02" });
                }

                var model = await _permissionService.GetForCreateAsync(recordDocumentId, cancellationToken);
                return View(model);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "RecordDocuments", new { area = "Iso", key = "iso_record_02" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(IsoRecordDocumentPermissionEditDto model, CancellationToken cancellationToken)
        {
            var access = await _accessService.GetRecordAccessAsync(model.RecordDocumentId, GetCurrentUserId(), cancellationToken);
            if (!access.CanManagePermission)
            {
                ModelState.AddModelError(string.Empty, "你沒有新增此 ISO 記錄文件權限的權限。");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                var id = await _permissionService.CreateAsync(model, GetCurrentUserId(), cancellationToken);
                TempData["IsoRecordDocumentPermissionSuccess"] = "ISO 記錄文件權限新增成功。";
                return RedirectToAction(nameof(Details), new { id, key = "iso_record_02" });
            }
            catch (InvalidOperationException ex)
            {
                AddPermissionModelError(ex);
                return View(model);
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _permissionService.GetForEditAsync(id, cancellationToken);
                var access = await _accessService.GetRecordAccessAsync(model.RecordDocumentId, GetCurrentUserId(), cancellationToken);
                if (!access.CanManagePermission)
                {
                    TempData["IsoRecordDocumentError"] = "你沒有編輯此 ISO 記錄文件權限的權限。";
                    return RedirectToAction("Details", "RecordDocuments", new { area = "Iso", id = model.RecordDocumentId, key = "iso_record_02" });
                }

                return View(model);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "RecordDocuments", new { area = "Iso", key = "iso_record_02" });
            }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, IsoRecordDocumentPermissionEditDto model, CancellationToken cancellationToken)
        {
            if (model.Id != id)
            {
                return BadRequest();
            }

            var access = await _accessService.GetRecordAccessAsync(model.RecordDocumentId, GetCurrentUserId(), cancellationToken);
            if (!access.CanManagePermission)
            {
                ModelState.AddModelError(string.Empty, "你沒有編輯此 ISO 記錄文件權限的權限。");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                await _permissionService.UpdateAsync(model, GetCurrentUserId(), cancellationToken);
                TempData["IsoRecordDocumentPermissionSuccess"] = "ISO 記錄文件權限更新成功。";
                return RedirectToAction(nameof(Details), new { id = model.Id, key = "iso_record_02" });
            }
            catch (InvalidOperationException ex)
            {
                AddPermissionModelError(ex);
                return View(model);
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var dto = await _permissionService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["IsoRecordDocumentPermissionError"] = "找不到指定的權限設定。";
                return RedirectToAction("Index", "RecordDocuments", new { area = "Iso", key = "iso_record_02" });
            }

            var access = await _accessService.GetRecordAccessAsync(dto.RecordDocumentId, GetCurrentUserId(), cancellationToken);
            if (!access.CanManagePermission)
            {
                TempData["IsoRecordDocumentError"] = "你沒有停用此 ISO 記錄文件權限的權限。";
                return RedirectToAction("Details", "RecordDocuments", new { area = "Iso", id = dto.RecordDocumentId, key = "iso_record_02" });
            }

            return View(dto);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, int recordDocumentId, CancellationToken cancellationToken)
        {
            var access = await _accessService.GetRecordAccessAsync(recordDocumentId, GetCurrentUserId(), cancellationToken);
            if (!access.CanManagePermission)
            {
                TempData["IsoRecordDocumentPermissionError"] = "你沒有停用此 ISO 記錄文件權限的權限。";
                return RedirectToAction(nameof(Index), new { recordDocumentId, key = "iso_record_02" });
            }

            try
            {
                await _permissionService.DeleteAsync(id, GetCurrentUserId(), cancellationToken);
                TempData["IsoRecordDocumentPermissionSuccess"] = "ISO 記錄文件權限已停用。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { recordDocumentId, key = "iso_record_02" });
        }

        private void AddPermissionModelError(InvalidOperationException ex)
        {
            if (ex.Message.Contains("授權對象類型"))
            {
                ModelState.AddModelError(nameof(IsoRecordDocumentPermissionEditDto.PermissionTargetType), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("授權對象") || ex.Message.Contains("代碼"))
            {
                ModelState.AddModelError(nameof(IsoRecordDocumentPermissionEditDto.PermissionTargetId), ex.ToUserMessage());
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
