using System.Security.Claims;
using GTec.Application.Documents;
using GTec.Application.Documents.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Documents.Controllers
{
    [Area("Documents")]
    [Authorize]
    [Route("Documents/[controller]/[action]")]
    public class CategoriesController : Controller
    {
        private readonly IInternalDocumentCategoryService _service;
        public CategoriesController(IInternalDocumentCategoryService service){_service=service;}
        [Authorize(Policy = "Documents.Categories.View")]
        [HttpGet]
        public async Task<IActionResult> Index(InternalDocumentCategoryListFilterDto filter, CancellationToken cancellationToken){ViewBag.Filter=filter; var result=await _service.GetPagedListAsync(filter,cancellationToken); return View(result);}        
        [Authorize(Policy = "Documents.Categories.View")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id,CancellationToken cancellationToken){var dto=await _service.GetByIdAsync(id,cancellationToken); if(dto==null){TempData["DocumentError"]="找不到指定的文件分類。"; return RedirectToAction(nameof(Index));} return View(dto);}        
        [Authorize(Policy = "Documents.Categories.Create")]
        [HttpGet]
        public async Task<IActionResult> Create(string? documentType,CancellationToken cancellationToken){await LoadFormOptionsAsync(cancellationToken); return View(new InternalDocumentCategoryEditDto{DocumentType=string.IsNullOrWhiteSpace(documentType)?"REGULATION":documentType,IsActive=true});}
        [Authorize(Policy = "Documents.Categories.Create")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(InternalDocumentCategoryEditDto model,CancellationToken cancellationToken){if(!ModelState.IsValid){await LoadFormOptionsAsync(cancellationToken); return View(model);} try{var id=await _service.CreateAsync(model,GetUserId(),cancellationToken); TempData["DocumentSuccess"]="文件分類新增成功。"; return RedirectToAction(nameof(Details),new{id});}catch(Exception ex){ModelState.AddModelError(string.Empty,ex.Message); await LoadFormOptionsAsync(cancellationToken); return View(model);}}
        [Authorize(Policy = "Documents.Categories.Edit")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id,CancellationToken cancellationToken){try{var model=await _service.GetForEditAsync(id,cancellationToken); await LoadFormOptionsAsync(cancellationToken); return View(model);}catch{TempData["DocumentError"]="找不到指定的文件分類。"; return RedirectToAction(nameof(Index));}}
        [Authorize(Policy = "Documents.Categories.Edit")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id,InternalDocumentCategoryEditDto model,CancellationToken cancellationToken){model.Id=id; if(!ModelState.IsValid){await LoadFormOptionsAsync(cancellationToken); return View(model);} try{await _service.UpdateAsync(model,GetUserId(),cancellationToken); TempData["DocumentSuccess"]="文件分類更新成功。"; return RedirectToAction(nameof(Details),new{id});}catch(Exception ex){ModelState.AddModelError(string.Empty,ex.Message); await LoadFormOptionsAsync(cancellationToken); return View(model);}}
        [Authorize(Policy = "Documents.Categories.Delete")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id,CancellationToken cancellationToken){var dto=await _service.GetByIdAsync(id,cancellationToken); if(dto==null){TempData["DocumentError"]="找不到指定的文件分類。"; return RedirectToAction(nameof(Index));} return View(dto);}        
        [Authorize(Policy = "Documents.Categories.Delete")]
        [HttpPost("{id:int}"),ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id,CancellationToken cancellationToken){try{await _service.DeleteAsync(id,GetUserId(),cancellationToken); TempData["DocumentSuccess"]="文件分類已停用。"; return RedirectToAction(nameof(Index));}catch(Exception ex){TempData["DocumentError"]=ex.Message; return RedirectToAction(nameof(Delete),new{id});}}
        private async Task LoadOptionsAsync(string? documentType,CancellationToken cancellationToken){ViewBag.ParentCategories=await _service.GetOptionsAsync(documentType,cancellationToken); ViewBag.DocumentType=documentType;}
        private async Task LoadFormOptionsAsync(CancellationToken cancellationToken){ViewBag.ParentCategories=await _service.GetOptionsAsync(null,cancellationToken);}
        private string? GetUserId()=>User.FindFirstValue(ClaimTypes.NameIdentifier);
    }
}
