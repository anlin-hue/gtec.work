using System.Security.Claims;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace GTec.Procurix.Web.Areas.Project.Controllers
{
    [Area("Project")]
    [Authorize(Policy = "Project.Projects.Details")]
    [Route("Project/[controller]/[action]")]
    public class ProjectProgressTemplatesController : Controller
    {
        private readonly IProjectProgressTemplateService _projectProgressTemplateService;

        public ProjectProgressTemplatesController(IProjectProgressTemplateService projectProgressTemplateService)
        {
            _projectProgressTemplateService = projectProgressTemplateService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var templates = await _projectProgressTemplateService.GetListAsync(cancellationToken);
            return View(templates);
        }

        [Authorize(Policy = "Project.Projects.Edit")]
        [HttpGet]
        public async Task<IActionResult> Create(CancellationToken cancellationToken)
        {
            var model = await _projectProgressTemplateService.GetTemplateForCreateAsync(cancellationToken);
            return View(model);
        }

        [Authorize(Policy = "Project.Projects.Edit")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ProjectProgressTemplateEditDto model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                var id = await _projectProgressTemplateService.CreateTemplateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案進度範本新增成功。";
                return RedirectToAction(nameof(Items), new { templateId = id });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                return View(model);
            }
        }

        [Authorize(Policy = "Project.Projects.Edit")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _projectProgressTemplateService.GetTemplateForEditAsync(id, cancellationToken);
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Index));
            }
        }

        [Authorize(Policy = "Project.Projects.Edit")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ProjectProgressTemplateEditDto model, CancellationToken cancellationToken)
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
                await _projectProgressTemplateService.UpdateTemplateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案進度範本更新成功。";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                return View(model);
            }
        }

        [Authorize(Policy = "Project.Projects.Edit")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _projectProgressTemplateService.GetTemplateForEditAsync(id, cancellationToken);
                ViewBag.TemplateListItem = (await _projectProgressTemplateService.GetListAsync(cancellationToken)).FirstOrDefault(x => x.Id == id);
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Index));
            }
        }

        [Authorize(Policy = "Project.Projects.Edit")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            try
            {
                await _projectProgressTemplateService.DeleteTemplateAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案進度範本已刪除。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Items(int templateId, CancellationToken cancellationToken)
        {
            try
            {
                var template = await _projectProgressTemplateService.GetTemplateForEditAsync(templateId, cancellationToken);
                var items = await _projectProgressTemplateService.GetItemsAsync(templateId, cancellationToken);
                ViewBag.TemplateDetail = template;
                ViewBag.TotalWeightPercent = items.Where(x => x.IsActive).Sum(x => x.WeightPercent);
                return View(items);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Index));
            }
        }

        [Authorize(Policy = "Project.Projects.Edit")]
        [HttpGet]
        public async Task<IActionResult> CreateItem(int templateId, CancellationToken cancellationToken)
        {
            try
            {
                var template = await _projectProgressTemplateService.GetTemplateForEditAsync(templateId, cancellationToken);
                var model = await _projectProgressTemplateService.GetItemForCreateAsync(templateId, cancellationToken);
                await PopulateItemLookupViewDataAsync(model, cancellationToken);
                ViewBag.TemplateDetail = template;
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Index));
            }
        }

        [Authorize(Policy = "Project.Projects.Edit")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateItem(ProjectProgressTemplateItemEditDto model, CancellationToken cancellationToken)
        {
            var template = await TryGetTemplateAsync(model.TemplateId, cancellationToken);
            if (template == null)
            {
                return RedirectToAction(nameof(Index));
            }

            if (!ModelState.IsValid)
            {
                await PopulateItemLookupViewDataAsync(model, cancellationToken);
                ViewBag.TemplateDetail = template;
                return View(model);
            }

            try
            {
                await _projectProgressTemplateService.CreateItemAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "進度範本項目新增成功。";
                return RedirectToAction(nameof(Items), new { templateId = model.TemplateId });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateItemLookupViewDataAsync(model, cancellationToken);
                ViewBag.TemplateDetail = template;
                return View(model);
            }
        }

        [Authorize(Policy = "Project.Projects.Edit")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> EditItem(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _projectProgressTemplateService.GetItemForEditAsync(id, cancellationToken);
                var template = await _projectProgressTemplateService.GetTemplateForEditAsync(model.TemplateId, cancellationToken);
                await PopulateItemLookupViewDataAsync(model, cancellationToken);
                ViewBag.TemplateDetail = template;
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Index));
            }
        }

        [Authorize(Policy = "Project.Projects.Edit")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditItem(int id, ProjectProgressTemplateItemEditDto model, CancellationToken cancellationToken)
        {
            if (!model.Id.HasValue)
            {
                model.Id = id;
            }

            if (model.Id != id)
            {
                return BadRequest();
            }

            var template = await TryGetTemplateAsync(model.TemplateId, cancellationToken);
            if (template == null)
            {
                return RedirectToAction(nameof(Index));
            }

            if (!ModelState.IsValid)
            {
                await PopulateItemLookupViewDataAsync(model, cancellationToken);
                ViewBag.TemplateDetail = template;
                return View(model);
            }

            try
            {
                await _projectProgressTemplateService.UpdateItemAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "進度範本項目更新成功。";
                return RedirectToAction(nameof(Items), new { templateId = model.TemplateId });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateItemLookupViewDataAsync(model, cancellationToken);
                ViewBag.TemplateDetail = template;
                return View(model);
            }
        }

        [Authorize(Policy = "Project.Projects.Edit")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> DeleteItem(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _projectProgressTemplateService.GetItemForEditAsync(id, cancellationToken);
                var template = await _projectProgressTemplateService.GetTemplateForEditAsync(model.TemplateId, cancellationToken);
                ViewBag.TemplateDetail = template;
                ViewBag.TemplateItemListItem = (await _projectProgressTemplateService.GetItemsAsync(model.TemplateId, cancellationToken)).FirstOrDefault(x => x.Id == id);
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Index));
            }
        }

        [Authorize(Policy = "Project.Projects.Edit")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteItemConfirmed(int id, int templateId, CancellationToken cancellationToken)
        {
            try
            {
                await _projectProgressTemplateService.DeleteItemAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "進度範本項目已刪除。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Items), new { templateId });
        }

        private async Task<ProjectProgressTemplateEditDto?> TryGetTemplateAsync(int templateId, CancellationToken cancellationToken)
        {
            try
            {
                return await _projectProgressTemplateService.GetTemplateForEditAsync(templateId, cancellationToken);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return null;
            }
        }

        private async Task PopulateItemLookupViewDataAsync(ProjectProgressTemplateItemEditDto model, CancellationToken cancellationToken)
        {
            ViewBag.ProgressTypeOptions = ToCodeSelectList(
                await _projectProgressTemplateService.GetProgressTypeOptionsAsync(cancellationToken),
                model.ProgressTypeCode,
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
