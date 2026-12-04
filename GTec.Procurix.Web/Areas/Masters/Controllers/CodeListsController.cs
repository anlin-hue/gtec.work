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
    [Route("Masters/CodeList/[action]")]
    public class CodeListsController : Controller
    {
        private readonly ICodeListService _codeListService;

        public CodeListsController(ICodeListService codeListService)
        {
            _codeListService = codeListService;
        }

        [HttpGet]
        [Authorize(Policy = "Masters.CodeLists.View")]
        public async Task<IActionResult> Index(CodeListListFilterDto filter, CancellationToken cancellationToken)
        {
            var result = await _codeListService.GetPagedListAsync(filter, cancellationToken);
            ViewBag.Filter = filter;
            ViewBag.CodeTypes = await _codeListService.GetCodeTypesAsync(cancellationToken);
            ViewBag.CodeGroups = await _codeListService.GetCodeGroupsAsync(filter.CodeType, cancellationToken);
            return View(result);
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.CodeLists.View")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var dto = await _codeListService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["CodeListError"] = "找不到指定的代碼資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_05" });
            }

            return View(dto);
        }

        [HttpGet]
        [Authorize(Policy = "Masters.CodeLists.Create")]
        public IActionResult Create()
        {
            return View(new CodeListEditDto
            {
                IsActive = true,
                SortOrder = 0
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.CodeLists.Create")]
        public async Task<IActionResult> Create(CodeListEditDto model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                var id = await _codeListService.CreateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["CodeListSuccess"] = "代碼資料新增成功。";
                return RedirectToAction(nameof(Details), new { id, key = "master_data_05" });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.CodeLists.Edit")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _codeListService.GetForEditAsync(id, cancellationToken);
                return View(model);
            }
            catch (KeyNotFoundException)
            {
                TempData["CodeListError"] = "找不到指定的代碼資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_05" });
            }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.CodeLists.Edit")]
        public async Task<IActionResult> Edit(int id, CodeListEditDto model, CancellationToken cancellationToken)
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
                await _codeListService.UpdateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["CodeListSuccess"] = "代碼資料更新成功。";
                return RedirectToAction(nameof(Details), new { id = model.Id.Value, key = "master_data_05" });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.CodeLists.Delete")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var dto = await _codeListService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["CodeListError"] = "找不到指定的代碼資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_05" });
            }

            return View(dto);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.CodeLists.Delete")]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            try
            {
                await _codeListService.DeleteAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["CodeListSuccess"] = "代碼資料已停用。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { key = "master_data_05" });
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
