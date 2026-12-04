using System.Security.Claims;
using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Iso.Controllers
{
    [Area("Iso")]
    [Authorize(Policy = "Iso.Documents.View")]
    //[Authorize]
    [Route("Iso/[controller]/[action]")]
    public class CategoriesController : Controller
    {
        private readonly IIsoDocumentCategoryService _categoryService;

        public CategoriesController(IIsoDocumentCategoryService categoryService)
        {
            _categoryService = categoryService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(IsoDocumentCategoryListFilterDto filter, CancellationToken cancellationToken)
        {
            var result = await _categoryService.GetPagedListAsync(filter, cancellationToken);
            ViewBag.Filter = filter;
            ViewBag.ParentCategories = await _categoryService.GetParentOptionsAsync(null, cancellationToken);
            return View(result);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var dto = await _categoryService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["IsoCategoryError"] = "找不到指定的 ISO 文件分類。";
                return RedirectToAction(nameof(Index), new { key = "iso_05" });
            }

            return View(dto);
        }

        [HttpGet]
        public async Task<IActionResult> Create(CancellationToken cancellationToken)
        {
            await LoadParentCategoriesAsync(null, cancellationToken);
            return View(new IsoDocumentCategoryEditDto
            {
                CategoryLevel = 1,
                SortOrder = 0,
                IsActive = true
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(IsoDocumentCategoryEditDto model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                await LoadParentCategoriesAsync(null, cancellationToken);
                return View(model);
            }

            try
            {
                var id = await _categoryService.CreateAsync(model, GetCurrentUserId(), cancellationToken);
                TempData["IsoCategorySuccess"] = "ISO 文件分類新增成功。";
                return RedirectToAction(nameof(Details), new { id, key = "iso_05" });
            }
            catch (InvalidOperationException ex)
            {
                AddCategoryModelError(ex);
                await LoadParentCategoriesAsync(null, cancellationToken);
                return View(model);
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await LoadParentCategoriesAsync(null, cancellationToken);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _categoryService.GetForEditAsync(id, cancellationToken);
                await LoadParentCategoriesAsync(id, cancellationToken);
                return View(model);
            }
            catch (KeyNotFoundException)
            {
                TempData["IsoCategoryError"] = "找不到指定的 ISO 文件分類。";
                return RedirectToAction(nameof(Index), new { key = "iso_05" });
            }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, IsoDocumentCategoryEditDto model, CancellationToken cancellationToken)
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
                await LoadParentCategoriesAsync(id, cancellationToken);
                return View(model);
            }

            try
            {
                await _categoryService.UpdateAsync(model, GetCurrentUserId(), cancellationToken);
                TempData["IsoCategorySuccess"] = "ISO 文件分類更新成功。";
                return RedirectToAction(nameof(Details), new { id = model.Id.Value, key = "iso_05" });
            }
            catch (InvalidOperationException ex)
            {
                AddCategoryModelError(ex);
                await LoadParentCategoriesAsync(id, cancellationToken);
                return View(model);
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await LoadParentCategoriesAsync(id, cancellationToken);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var dto = await _categoryService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["IsoCategoryError"] = "找不到指定的 ISO 文件分類。";
                return RedirectToAction(nameof(Index), new { key = "iso_05" });
            }

            return View(dto);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            try
            {
                await _categoryService.DeleteAsync(id, GetCurrentUserId(), cancellationToken);
                TempData["IsoCategorySuccess"] = "ISO 文件分類已停用。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { key = "iso_05" });
        }

        private async Task LoadParentCategoriesAsync(int? excludeId, CancellationToken cancellationToken)
        {
            ViewBag.ParentCategories = await _categoryService.GetParentOptionsAsync(excludeId, cancellationToken);
        }

        private void AddCategoryModelError(InvalidOperationException ex)
        {
            if (ex.Message.Contains("分類代碼"))
            {
                ModelState.AddModelError(nameof(IsoDocumentCategoryEditDto.CategoryCode), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("分類名稱"))
            {
                ModelState.AddModelError(nameof(IsoDocumentCategoryEditDto.CategoryName), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("上層分類"))
            {
                ModelState.AddModelError(nameof(IsoDocumentCategoryEditDto.ParentCategoryId), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("分類階層"))
            {
                ModelState.AddModelError(nameof(IsoDocumentCategoryEditDto.CategoryLevel), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("排序"))
            {
                ModelState.AddModelError(nameof(IsoDocumentCategoryEditDto.SortOrder), ex.ToUserMessage());
                return;
            }

            this.AddFormError(ex);
        }

        private string? GetCurrentUserId()
        {
            return User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        }
    }
}
