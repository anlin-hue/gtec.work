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
    [Route("Masters/Currency/[action]")]
    public class CurrenciesController : Controller
    {
        private readonly ICurrencyService _currencyService;

        public CurrenciesController(ICurrencyService currencyService)
        {
            _currencyService = currencyService;
        }

        [HttpGet]
        [Authorize(Policy = "Masters.Currencies.View")]
        public async Task<IActionResult> Index(CurrencyListFilterDto filter, CancellationToken cancellationToken)
        {
            var result = await _currencyService.GetPagedListAsync(filter, cancellationToken);
            ViewBag.Filter = filter;
            return View(result);
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Currencies.View")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var dto = await _currencyService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["CurrencyError"] = "找不到指定的幣別資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_06" });
            }

            return View(dto);
        }

        [HttpGet]
        [Authorize(Policy = "Masters.Currencies.Create")]
        public IActionResult Create()
        {
            return View(new CurrencyEditDto
            {
                DecimalPlaces = 2,
                SortOrder = 0,
                IsActive = true
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Currencies.Create")]
        public async Task<IActionResult> Create(CurrencyEditDto model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                var id = await _currencyService.CreateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["CurrencySuccess"] = "幣別資料新增成功。";
                return RedirectToAction(nameof(Details), new { id, key = "master_data_06" });
            }
            catch (InvalidOperationException ex)
            {
                AddCurrencyModelError(ex);
                return View(model);
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Currencies.Edit")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _currencyService.GetForEditAsync(id, cancellationToken);
                return View(model);
            }
            catch (KeyNotFoundException)
            {
                TempData["CurrencyError"] = "找不到指定的幣別資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_06" });
            }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Currencies.Edit")]
        public async Task<IActionResult> Edit(int id, CurrencyEditDto model, CancellationToken cancellationToken)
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
                await _currencyService.UpdateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["CurrencySuccess"] = "幣別資料更新成功。";
                return RedirectToAction(nameof(Details), new { id = model.Id.Value, key = "master_data_06" });
            }
            catch (InvalidOperationException ex)
            {
                AddCurrencyModelError(ex);
                return View(model);
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Currencies.Delete")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var dto = await _currencyService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["CurrencyError"] = "找不到指定的幣別資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_06" });
            }

            return View(dto);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Currencies.Delete")]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            try
            {
                await _currencyService.DeleteAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["CurrencySuccess"] = "幣別資料已停用。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { key = "master_data_06" });
        }

        private void AddCurrencyModelError(InvalidOperationException ex)
        {
            if (ex.Message.Contains("幣別代碼"))
            {
                ModelState.AddModelError(nameof(CurrencyEditDto.CurrencyCode), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("幣別中文名稱"))
            {
                ModelState.AddModelError(nameof(CurrencyEditDto.CurrencyName), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("幣別英文名稱"))
            {
                ModelState.AddModelError(nameof(CurrencyEditDto.CurrencyNameEn), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("幣別符號"))
            {
                ModelState.AddModelError(nameof(CurrencyEditDto.Symbol), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("小數位數"))
            {
                ModelState.AddModelError(nameof(CurrencyEditDto.DecimalPlaces), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("排序"))
            {
                ModelState.AddModelError(nameof(CurrencyEditDto.SortOrder), ex.ToUserMessage());
                return;
            }

            this.AddFormError(ex);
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
