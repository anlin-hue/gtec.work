using System.Security.Claims;
using GTec.Application.Common.Models;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Masters.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Masters.Controllers;

[Area("Masters")]
[Authorize]
[Route("Masters/[controller]/[action]")]
[Route("Masters/OfficeExtension/[action]")]
public class OfficeExtensionsController : Controller
{
    private readonly ApplicationDbContext _db;

    public OfficeExtensionsController(ApplicationDbContext db) => _db = db;

    [HttpGet]
    [Authorize(Policy = "Masters.Employees.View")]
    public async Task<IActionResult> Index(OfficeExtensionListFilterViewModel filter, CancellationToken ct)
    {
        filter.PageIndex = filter.PageIndex < 1 ? 1 : filter.PageIndex;
        filter.PageSize = filter.PageSize is 10 or 20 or 50 or 100 ? filter.PageSize : 20;

        var q = BuildListQuery();

        if (filter.OfficeId.HasValue)
            q = q.Where(x => x.OfficeId == filter.OfficeId.Value);

        if (filter.IsActive.HasValue)
            q = q.Where(x => x.IsActive == filter.IsActive.Value);

        if (!string.IsNullOrWhiteSpace(filter.Keyword))
        {
            var k = filter.Keyword.Trim();
            q = q.Where(x =>
                x.ExtensionNo.Contains(k) ||
                (x.EmployeeName ?? string.Empty).Contains(k) ||
                (x.EmployeeNo ?? string.Empty).Contains(k) ||
                (x.DepartmentName ?? string.Empty).Contains(k) ||
                (x.JobTitle ?? string.Empty).Contains(k) ||
                (x.DisplayName ?? string.Empty).Contains(k) ||
                x.OfficeName.Contains(k) ||
                x.OfficeCode.Contains(k));
        }

        var totalCount = await q.CountAsync(ct);
        var items = await q
            .OrderBy(x => x.OfficeId)
            .ThenBy(x => x.SortOrder)
            .ThenBy(x => x.ExtensionNo)
            .Skip((filter.PageIndex - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(ct);

        ViewBag.Filter = filter;
        await LoadOptions(ct);

        return View(new PagedResult<OfficeExtensionListItemViewModel>
        {
            Items = items,
            TotalCount = totalCount,
            PageIndex = filter.PageIndex,
            PageSize = filter.PageSize
        });
    }

    [HttpGet]
    [Authorize(Policy = "Masters.Employees.Create")]
    public async Task<IActionResult> Create(int? officeId, CancellationToken ct)
    {
        await LoadOptions(ct);
        return View(new OfficeExtensionEditViewModel
        {
            OfficeId = officeId ?? 0,
            IsActive = true
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "Masters.Employees.Create")]
    public async Task<IActionResult> Create(OfficeExtensionEditViewModel input, CancellationToken ct)
    {
        await ValidateModel(input, null, ct);
        if (!ModelState.IsValid)
        {
            await HydrateDisplayValues(input, ct);
            await LoadOptions(ct);
            return View(input);
        }

        var now = DateTime.UtcNow;
        var entity = new OfficeExtension
        {
            OfficeId = input.OfficeId,
            ExtensionNo = input.ExtensionNo.Trim(),
            EmployeeId = input.EmployeeId,
            DisplayName = Clean(input.DisplayName),
            Description = Clean(input.Description),
            SortOrder = input.SortOrder,
            SeatRow = input.SeatRow,
            SeatColumn = input.SeatColumn,
            SeatLabel = Clean(input.SeatLabel),
            IsActive = input.IsActive,
            CreatedBy = UserId(),
            CreatedAt = now
        };

        _db.OfficeExtensions.Add(entity);
        await _db.SaveChangesAsync(ct);
        TempData["OfficeExtensionSuccess"] = "分機新增成功。";
        return RedirectToAction(nameof(Details), new { id = entity.Id, key = "master_data_07" });
    }

    [HttpGet("{id:int}")]
    [Authorize(Policy = "Masters.Employees.View")]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var input = await GetEditModel(id, ct);
        if (input == null) return NotFound();
        ViewBag.IsReadonly = true;
        await LoadOptions(ct);
        return View(input);
    }

    [HttpGet("{id:int}")]
    [Authorize(Policy = "Masters.Employees.Edit")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var input = await GetEditModel(id, ct);
        if (input == null) return NotFound();
        await LoadOptions(ct);
        return View(input);
    }

    [HttpPost("{id:int}"), ValidateAntiForgeryToken]
    [Authorize(Policy = "Masters.Employees.Edit")]
    public async Task<IActionResult> Edit(int id, OfficeExtensionEditViewModel input, CancellationToken ct)
    {
        if (input.Id != id) return BadRequest();

        await ValidateModel(input, id, ct);
        if (!ModelState.IsValid)
        {
            await HydrateDisplayValues(input, ct);
            await LoadOptions(ct);
            return View(input);
        }

        var entity = await _db.OfficeExtensions.FindAsync([id], ct);
        if (entity == null) return NotFound();

        entity.OfficeId = input.OfficeId;
        entity.ExtensionNo = input.ExtensionNo.Trim();
        entity.EmployeeId = input.EmployeeId;
        entity.DisplayName = Clean(input.DisplayName);
        entity.Description = Clean(input.Description);
        entity.SortOrder = input.SortOrder;
        entity.SeatRow = input.SeatRow;
        entity.SeatColumn = input.SeatColumn;
        entity.SeatLabel = Clean(input.SeatLabel);
        entity.IsActive = input.IsActive;
        entity.UpdatedBy = UserId();
        entity.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        TempData["OfficeExtensionSuccess"] = "分機更新成功。";
        return RedirectToAction(nameof(Details), new { id, key = "master_data_07" });
    }

    [HttpGet("{id:int}")]
    [Authorize(Policy = "Masters.Employees.Delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var item = await BuildListQuery().FirstOrDefaultAsync(x => x.Id == id, ct);
        return item == null ? NotFound() : View(item);
    }

    [HttpPost("{id:int}"), ValidateAntiForgeryToken]
    [Authorize(Policy = "Masters.Employees.Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken ct)
    {
        var entity = await _db.OfficeExtensions.FindAsync([id], ct);
        if (entity == null) return NotFound();

        entity.IsActive = false;
        entity.UpdatedBy = UserId();
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        TempData["OfficeExtensionSuccess"] = "分機已停用。";
        return RedirectToAction(nameof(Index), new { key = "master_data_07" });
    }

    [HttpGet]
    [Authorize(Policy = "Masters.Employees.View")]
    public async Task<IActionResult> Print(int? officeId, CancellationToken ct)
    {
        ViewBag.OfficeId = officeId;
        ViewBag.AllOffices = await GetOfficeDirectory(ct);
        await LoadOptions(ct);
        return View(await QueryForOffice(officeId, ct));
    }

    [HttpGet]
    [Authorize(Policy = "Masters.Employees.View")]
    public async Task<IActionResult> SeatMap(int? officeId, CancellationToken ct)
    {
        ViewBag.OfficeId = officeId;
        ViewBag.AllOffices = await GetOfficeDirectory(ct);
        await LoadOptions(ct);
        return View(await QueryForOffice(officeId, ct));
    }

    [HttpGet]
    [Authorize(Policy = "Masters.Employees.View")]
    public async Task<IActionResult> EmployeeLookup(string? keyword, CancellationToken ct)
    {
        var q = _db.Employees.AsNoTracking().Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            q = q.Where(x => x.DisplayName.Contains(k) ||
                             (x.EmployeeNo ?? string.Empty).Contains(k) ||
                             x.Email.Contains(k) ||
                             (x.JobTitle ?? string.Empty).Contains(k));
        }

        var rows = await q.OrderBy(x => x.DisplayName).Take(50)
            .Select(x => new
            {
                id = x.Id,
                title = x.DisplayName,
                employeeNo = x.EmployeeNo,
                jobTitle = x.JobTitle,
                departmentId = x.DepartmentId
            }).ToListAsync(ct);

        var departmentCodes = rows.Where(x => !string.IsNullOrWhiteSpace(x.departmentId)).Select(x => x.departmentId!).Distinct().ToList();
        var departments = await _db.Departments.AsNoTracking()
            .Where(x => departmentCodes.Contains(x.DepartmentCode))
            .ToDictionaryAsync(x => x.DepartmentCode, x => x.DepartmentName, ct);

        return Json(rows.Select(x =>
        {
            departments.TryGetValue(x.departmentId ?? string.Empty, out var departmentName);
            return new
            {
                x.id,
                x.title,
                employeeNo = x.employeeNo,
                departmentName,
                jobTitle = x.jobTitle,
                description = string.Join("｜", new[] { x.employeeNo, departmentName, x.jobTitle }.Where(v => !string.IsNullOrWhiteSpace(v)))
            };
        }));
    }

    private IQueryable<OfficeExtensionListItemViewModel> BuildListQuery()
    {
        return from x in _db.OfficeExtensions.AsNoTracking()
               join o in _db.Offices.AsNoTracking() on x.OfficeId equals o.Id
               join e0 in _db.Employees.AsNoTracking() on x.EmployeeId equals e0.Id into eg
               from e in eg.DefaultIfEmpty()
               join d0 in _db.Departments.AsNoTracking() on e.DepartmentId equals d0.DepartmentCode into dg
               from d in dg.DefaultIfEmpty()
               select new OfficeExtensionListItemViewModel
               {
                   Id = x.Id,
                   OfficeId = o.Id,
                   OfficeCode = o.OfficeCode,
                   OfficeName = o.OfficeName,
                   LocationName = o.LocationName,
                   ExtensionNo = x.ExtensionNo,
                   EmployeeId = x.EmployeeId,
                   EmployeeNo = e != null ? e.EmployeeNo : null,
                   EmployeeName = e != null ? e.DisplayName : null,
                   DepartmentName = d != null ? d.DepartmentName : null,
                   JobTitle = e != null ? e.JobTitle : null,
                   DisplayName = x.DisplayName,
                   Description = x.Description,
                   SortOrder = x.SortOrder,
                   SeatRow = x.SeatRow,
                   SeatColumn = x.SeatColumn,
                   SeatLabel = x.SeatLabel,
                   IsActive = x.IsActive
               };
    }

    private async Task<OfficeExtensionEditViewModel?> GetEditModel(int id, CancellationToken ct)
    {
        var row = await (from x in _db.OfficeExtensions.AsNoTracking()
                         join o in _db.Offices.AsNoTracking() on x.OfficeId equals o.Id
                         join e0 in _db.Employees.AsNoTracking() on x.EmployeeId equals e0.Id into eg
                         from e in eg.DefaultIfEmpty()
                         join d0 in _db.Departments.AsNoTracking() on e.DepartmentId equals d0.DepartmentCode into dg
                         from d in dg.DefaultIfEmpty()
                         where x.Id == id
                         select new OfficeExtensionEditViewModel
                         {
                             Id = x.Id,
                             OfficeId = x.OfficeId,
                             OfficeDisplayName = o.OfficeCode + "｜" + o.OfficeName,
                             ExtensionNo = x.ExtensionNo,
                             EmployeeId = x.EmployeeId,
                             EmployeeDisplayName = e != null ? e.DisplayName : null,
                             DepartmentName = d != null ? d.DepartmentName : null,
                             JobTitle = e != null ? e.JobTitle : null,
                             DisplayName = x.DisplayName,
                             Description = x.Description,
                             SortOrder = x.SortOrder,
                             SeatRow = x.SeatRow,
                             SeatColumn = x.SeatColumn,
                             SeatLabel = x.SeatLabel,
                             IsActive = x.IsActive,
                             CreatedBy = x.CreatedBy,
                             CreatedAt = x.CreatedAt,
                             UpdatedBy = x.UpdatedBy,
                             UpdatedAt = x.UpdatedAt
                         }).FirstOrDefaultAsync(ct);
        return row;
    }

    private async Task HydrateDisplayValues(OfficeExtensionEditViewModel input, CancellationToken ct)
    {
        input.OfficeDisplayName = await _db.Offices.AsNoTracking()
            .Where(x => x.Id == input.OfficeId)
            .Select(x => x.OfficeCode + "｜" + x.OfficeName)
            .FirstOrDefaultAsync(ct);

        if (input.EmployeeId.HasValue)
        {
            var employee = await _db.Employees.AsNoTracking()
                .Where(x => x.Id == input.EmployeeId.Value)
                .Select(x => new { x.DisplayName, x.DepartmentId, x.JobTitle })
                .FirstOrDefaultAsync(ct);
            input.EmployeeDisplayName = employee?.DisplayName;
            input.JobTitle = employee?.JobTitle;
            if (!string.IsNullOrWhiteSpace(employee?.DepartmentId))
            {
                input.DepartmentName = await _db.Departments.AsNoTracking()
                    .Where(x => x.DepartmentCode == employee.DepartmentId)
                    .Select(x => x.DepartmentName)
                    .FirstOrDefaultAsync(ct);
            }
        }
    }

    private async Task ValidateModel(OfficeExtensionEditViewModel input, int? id, CancellationToken ct)
    {
        if (!await _db.Offices.AnyAsync(x => x.Id == input.OfficeId && x.IsActive, ct))
            ModelState.AddModelError(nameof(input.OfficeId), "請選擇有效辦公室。");

        if (string.IsNullOrWhiteSpace(input.ExtensionNo))
            return;

        var extensionNo = input.ExtensionNo.Trim();
        if (await _db.OfficeExtensions.AnyAsync(x => x.OfficeId == input.OfficeId && x.ExtensionNo == extensionNo && x.Id != (id ?? 0), ct))
            ModelState.AddModelError(nameof(input.ExtensionNo), "此辦公室已存在相同分機。");

        if (input.EmployeeId.HasValue && !await _db.Employees.AnyAsync(x => x.Id == input.EmployeeId && x.IsActive, ct))
            ModelState.AddModelError(nameof(input.EmployeeId), "請選擇有效員工。");
    }

    private async Task LoadOptions(CancellationToken ct)
    {
        ViewBag.OfficeOptions = await _db.Offices.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.SortOrder)
            .Select(x => new SelectListItem(x.OfficeCode + "｜" + x.OfficeName, x.Id.ToString()))
            .ToListAsync(ct);
    }

    private async Task<List<OfficeExtensionListItemViewModel>> QueryForOffice(int? officeId, CancellationToken ct)
    {
        var q = BuildListQuery().Where(x => x.IsActive);
        if (officeId.HasValue)
            q = q.Where(x => x.OfficeId == officeId.Value);

        return await q.OrderBy(x => x.OfficeId).ThenBy(x => x.SortOrder).ThenBy(x => x.ExtensionNo).ToListAsync(ct);
    }

    private async Task<List<OfficeDirectoryViewModel>> GetOfficeDirectory(CancellationToken ct)
    {
        return await _db.Offices.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.SortOrder)
            .Select(x => new OfficeDirectoryViewModel
            {
                Id = x.Id,
                OfficeCode = x.OfficeCode,
                OfficeName = x.OfficeName,
                LocationName = x.LocationName,
                Phone = x.Phone,
                Fax = x.Fax,
                Address = x.Address
            }).ToListAsync(ct);
    }

    private long? UserId()
    {
        var value = User.FindFirst("EmployeeID")?.Value
                    ?? User.FindFirst("EmployeeId")?.Value
                    ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return long.TryParse(value, out var id) ? id : null;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
