using GTec.Application.Masters;
using GTec.Application.Masters.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Masters.Controllers
{
    [Area("Masters")]
    [Authorize]
    [Route("Masters/[controller]/[action]")]
    [Route("Masters/Unit/[action]")]
    public sealed class UnitsController : Controller
    {
        private readonly IUnitMasterService _service;
        public UnitsController(IUnitMasterService service) => _service = service;

        [HttpGet]
        [Authorize(Policy = "Masters.Units.View")]
        public async Task<IActionResult> Index(UnitListFilterDto filter, CancellationToken cancellationToken)
        {
            var result = await _service.GetPagedListAsync(filter, cancellationToken);
            ViewBag.Filter = filter;
            return View(result);
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Units.View")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var dto = await _service.GetByIdAsync(id, cancellationToken);
            if (dto == null) return RedirectToAction(nameof(Index), new { key = "master_data_08" });
            return View(dto);
        }

        [HttpGet]
        [Authorize(Policy = "Masters.Units.Create")]
        public IActionResult Create() => View(new UnitEditDto { IsActive = true });

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Units.Create")]
        public async Task<IActionResult> Create(UnitEditDto model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid) return View(model);
            try
            {
                var id = await _service.CreateAsync(model, cancellationToken);
                TempData["UnitSuccess"] = "單位資料新增成功。";
                return RedirectToAction(nameof(Details), new { id, key = "master_data_08" });
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.ToUserMessage());
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Units.Edit")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try { return View(await _service.GetForEditAsync(id, cancellationToken)); }
            catch { return RedirectToAction(nameof(Index), new { key = "master_data_08" }); }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Units.Edit")]
        public async Task<IActionResult> Edit(int id, UnitEditDto model, CancellationToken cancellationToken)
        {
            model.Id ??= id;
            if (model.Id != id) return BadRequest();
            if (!ModelState.IsValid) return View(model);
            try
            {
                await _service.UpdateAsync(model, cancellationToken);
                TempData["UnitSuccess"] = "單位資料更新成功。";
                return RedirectToAction(nameof(Details), new { id, key = "master_data_08" });
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.ToUserMessage());
                return View(model);
            }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Units.Delete")]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            try { await _service.DeleteAsync(id, cancellationToken); TempData["UnitSuccess"] = "單位資料已停用。"; }
            catch (Exception ex) { TempData["UnitError"] = ex.ToUserMessage(); }
            return RedirectToAction(nameof(Index), new { key = "master_data_08" });
        }

        [HttpGet]
        public async Task<IActionResult> DisplayMap(CancellationToken cancellationToken)
        {
            var map = await _service.GetDisplayMapAsync(cancellationToken);
            var lookup=HttpContext.RequestServices.GetRequiredService<GTec.Application.Localization.ILocalizationLookupService>();
            return Json(await lookup.UnitDisplayMapAsync(map,cancellationToken));
        }
    }
}
