using GTec.Application.Masters;
using GTec.Application.Masters.Dtos;
using GTec.Application.AgentTools;
using GTec.Procurix.Web.Areas.AgentTools.Services;
using GTec.Procurix.Web.Areas.AgentTools.Models;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Masters.Controllers
{
    [Area("Masters")]
    [Authorize]
    [Route("Masters/[controller]/[action]")]
    public class VendorsController : Controller
    {
        private readonly IVendorService _vendorService;
        private readonly IVendorDiscoveryService _vendorDiscoveryService;
        private readonly VendorDiscoveryTutorialRuntime _tutorialRuntime;

        public VendorsController(IVendorService vendorService, IVendorDiscoveryService vendorDiscoveryService, VendorDiscoveryTutorialRuntime tutorialRuntime)
        {
            _vendorService = vendorService;
            _vendorDiscoveryService = vendorDiscoveryService;
            _tutorialRuntime = tutorialRuntime;
        }

        [HttpGet]
        [Authorize(Policy = "Masters.Vendors.View")]
        public async Task<IActionResult> Index(VendorListFilterDto filter, CancellationToken cancellationToken)
        {
            var result = await _vendorService.GetPagedListAsync(filter, cancellationToken);
            ViewBag.Filter = filter;
            ViewBag.CategoryOptions = await _vendorService.GetVendorCategoryOptionsAsync(cancellationToken);
            return View(result);
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Vendors.View")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var model = await _vendorService.GetDetailAsync(id, cancellationToken);

            if (model == null)
            {
                TempData["VendorError"] = "找不到指定的廠商資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_04" });
            }

            return View(model);
        }

        [HttpGet]
        [Authorize(Policy = "Masters.Vendors.Create")]
        public async Task<IActionResult> Create(long? sourceCandidateId, string? shortName, string? vendorName,
            string? taxIdNumber, string? website, string? address, string? phone, string? email,
            string? description, CancellationToken cancellationToken)
        {
            var model = new VendorEditDto
            {
                ShortName = shortName,
                VendorName = vendorName,
                TaxIdNumber = taxIdNumber,
                Website = website,
                Address = address,
                Phone = phone,
                Email = email,
                Description = description,
                IsActive = true,
                SortOrder = 0,
                CategoryOptions = await _vendorService.GetVendorCategoryOptionsAsync(cancellationToken)
            };

            ViewBag.SourceCandidateId = sourceCandidateId;
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!string.IsNullOrWhiteSpace(userId))
                ViewData["TutorialExecutionContext"] = await _tutorialRuntime.GetActiveContextAsync(userId, cancellationToken);

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Vendors.Create")]
        public async Task<IActionResult> Create(VendorEditDto input, int? sourceCandidateId, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                input.CategoryOptions = await _vendorService.GetVendorCategoryOptionsAsync(cancellationToken);
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!string.IsNullOrWhiteSpace(userId))
                    ViewData["TutorialExecutionContext"] = await _tutorialRuntime.GetActiveContextAsync(userId, cancellationToken);
                return View(input);
            }

            try
            {
                var vendorId = await _vendorService.CreateAsync(input, cancellationToken);
                if (sourceCandidateId.HasValue)
                {
                    await _vendorDiscoveryService.LinkVendorAsync(sourceCandidateId.Value, vendorId, cancellationToken);
                    var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                    if (!string.IsNullOrWhiteSpace(userId))
                        await _tutorialRuntime.RecordAsync(userId,"VendorLinked",candidateId:sourceCandidateId.Value,ct:cancellationToken);
                    TempData["VendorSuccess"] = "廠商主檔新增成功，已關聯來源 AGV Snapshot。";
                    return RedirectToAction(nameof(Details), new { id = vendorId, key = "master_data_04" });
                }
                TempData["VendorSuccess"] = "廠商主檔新增成功。";
                return RedirectToAction(nameof(Index), new { key = "master_data_04" });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                input.CategoryOptions = await _vendorService.GetVendorCategoryOptionsAsync(cancellationToken);
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!string.IsNullOrWhiteSpace(userId))
                    ViewData["TutorialExecutionContext"] = await _tutorialRuntime.GetActiveContextAsync(userId, cancellationToken);
                return View(input);
            }
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Vendors.Edit")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            var model = await _vendorService.GetEditAsync(id, cancellationToken);

            if (model == null)
            {
                TempData["VendorError"] = "找不到指定的廠商資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_04" });
            }

            return View(model);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Vendors.Edit")]
        public async Task<IActionResult> Edit(int id, VendorEditDto input, CancellationToken cancellationToken)
        {
            if (!input.Id.HasValue)
            {
                input.Id = id;
            }

            if (input.Id.Value != id)
            {
                return BadRequest("廠商主檔識別碼不一致。");
            }

            if (!ModelState.IsValid)
            {
                input.CategoryOptions = await _vendorService.GetVendorCategoryOptionsAsync(cancellationToken);
                return View(input);
            }

            try
            {
                await _vendorService.UpdateAsync(input, cancellationToken);
                TempData["VendorSuccess"] = "廠商主檔更新成功。";
                return RedirectToAction(nameof(Index), new { key = "master_data_04" });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                input.CategoryOptions = await _vendorService.GetVendorCategoryOptionsAsync(cancellationToken);
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!string.IsNullOrWhiteSpace(userId))
                    ViewData["TutorialExecutionContext"] = await _tutorialRuntime.GetActiveContextAsync(userId, cancellationToken);
                return View(input);
            }
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Vendors.Delete")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var model = await _vendorService.GetDetailAsync(id, cancellationToken);

            if (model == null)
            {
                TempData["VendorError"] = "找不到指定的廠商資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_04" });
            }

            return View(model);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Vendors.Delete")]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            try
            {
                await _vendorService.DeactivateAsync(id, cancellationToken);
                TempData["VendorSuccess"] = "廠商主檔已停用。";
                return RedirectToAction(nameof(Index), new { key = "master_data_04" });
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Delete), new { id, key = "master_data_04" });
            }
        }

        [HttpGet]
        [Authorize(Policy = "Masters.Vendors.Create")]
        public async Task<IActionResult> CreateContact(int vendorId, CancellationToken cancellationToken)
        {
            var model = await _vendorService.CreateContactModelAsync(vendorId, cancellationToken);

            if (model == null)
            {
                TempData["VendorError"] = "找不到指定的廠商資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_04" });
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Vendors.Create")]
        public async Task<IActionResult> CreateContact(VendorContactEditDto input, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return View(input);
            }

            try
            {
                await _vendorService.CreateContactAsync(input, cancellationToken);
                TempData["VendorSuccess"] = "廠商聯絡人新增成功。";
                return RedirectToAction(nameof(Details), new { id = input.VendorId, key = "master_data_04" });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                return View(input);
            }
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Vendors.Edit")]
        public async Task<IActionResult> EditContact(int id, CancellationToken cancellationToken)
        {
            var model = await _vendorService.GetContactEditAsync(id, cancellationToken);

            if (model == null)
            {
                TempData["VendorError"] = "找不到指定的廠商聯絡人資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_04" });
            }

            return View(model);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Vendors.Edit")]
        public async Task<IActionResult> EditContact(int id, VendorContactEditDto input, CancellationToken cancellationToken)
        {
            if (!input.Id.HasValue)
            {
                input.Id = id;
            }

            if (input.Id.Value != id)
            {
                return BadRequest("聯絡人識別碼不一致。");
            }

            if (!ModelState.IsValid)
            {
                return View(input);
            }

            try
            {
                await _vendorService.UpdateContactAsync(input, cancellationToken);
                TempData["VendorSuccess"] = "廠商聯絡人更新成功。";
                return RedirectToAction(nameof(Details), new { id = input.VendorId, key = "master_data_04" });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                return View(input);
            }
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Masters.Vendors.Delete")]
        public async Task<IActionResult> DeleteContact(int id, CancellationToken cancellationToken)
        {
            var model = await _vendorService.GetContactEditAsync(id, cancellationToken);

            if (model == null)
            {
                TempData["VendorError"] = "找不到指定的廠商聯絡人資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_04" });
            }

            return View(model);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Masters.Vendors.Delete")]
        public async Task<IActionResult> DeleteContactConfirmed(int id, CancellationToken cancellationToken)
        {
            var model = await _vendorService.GetContactEditAsync(id, cancellationToken);

            if (model == null)
            {
                TempData["VendorError"] = "找不到指定的廠商聯絡人資料。";
                return RedirectToAction(nameof(Index), new { key = "master_data_04" });
            }

            try
            {
                await _vendorService.DeactivateContactAsync(id, cancellationToken);
                TempData["VendorSuccess"] = "廠商聯絡人已停用。";
                return RedirectToAction(nameof(Details), new { id = model.VendorId, key = "master_data_04" });
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(DeleteContact), new { id, key = "master_data_04" });
            }
        }
    }
}
