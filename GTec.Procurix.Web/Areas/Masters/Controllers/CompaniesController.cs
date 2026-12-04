using System.Security.Claims;
using GTec.Application.Masters;
using GTec.Application.Masters.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Masters.Controllers
{
    [Area("Masters")]
    [Authorize]
    [Route("Masters/[controller]/[action]")]
    public class CompaniesController : Controller
    {
        private readonly ICompanyService _companyService;

        public CompaniesController(ICompanyService companyService)
        {
            _companyService = companyService;
        }

        [HttpGet]
        [Authorize(Policy = "Masters.Companies.View")]
        public async Task<IActionResult> Index(CompanyListFilterDto filter, CancellationToken cancellationToken)
        {
            var result = await _companyService.GetPagedListAsync(filter, cancellationToken);
            ViewBag.Filter = filter;
            return View(result);
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Companies.View")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var dto = await _companyService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["CompanyError"] = "找不到指定的公司資料。";
                return RedirectToAction(nameof(Index));
            }

            return View(dto);
        }

        [HttpGet]
        [Authorize(Policy = "Masters.Companies.Create")]
        public IActionResult Create()
        {
            return View(new CompanyEditDto
            {
                IsActive = true,
                SortOrder = 0
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Companies.Create")]
        public async Task<IActionResult> Create(CompanyEditDto model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                var id = await _companyService.CreateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["CompanySuccess"] = "公司主檔新增成功。";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Companies.Edit")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _companyService.GetForEditAsync(id, cancellationToken);
                return View(model);
            }
            catch (KeyNotFoundException)
            {
                TempData["CompanyError"] = "找不到指定的公司資料。";
                return RedirectToAction(nameof(Index));
            }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Companies.Edit")]
        public async Task<IActionResult> Edit(int id, CompanyEditDto model, CancellationToken cancellationToken)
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
                return View(model);
            }

            try
            {
                await _companyService.UpdateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["CompanySuccess"] = "公司主檔更新成功。";
                return RedirectToAction(nameof(Details), new { id = model.Id.Value });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Companies.Delete")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var dto = await _companyService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["CompanyError"] = "找不到指定的公司資料。";
                return RedirectToAction(nameof(Index));
            }

            return View(dto);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Companies.Delete")]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            try
            {
                await _companyService.DeleteAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["CompanySuccess"] = "公司主檔已停用。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index));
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
