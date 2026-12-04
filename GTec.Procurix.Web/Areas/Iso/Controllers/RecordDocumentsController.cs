using System.Security.Claims;
using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Iso.Controllers
{
    [Area("Iso")]
    [Authorize(Policy = "Iso.RecordDocuments.View")]
    //[Authorize]
    [Route("Iso/[controller]/[action]")]
    public class RecordDocumentsController : Controller
    {
        private readonly IIsoRecordDocumentService _recordDocumentService;
        private readonly IIsoRecordAccessService _accessService;
        private readonly IIsoRecordDocumentDownloadService _downloadService;
        private readonly IIsoRecordDocumentVersionService _recordDocumentVersionService;

        public RecordDocumentsController(
            IIsoRecordDocumentService recordDocumentService,
            IIsoRecordAccessService accessService,
            IIsoRecordDocumentDownloadService downloadService,
            IIsoRecordDocumentVersionService recordDocumentVersionService)
        {
            _recordDocumentService = recordDocumentService;
            _accessService = accessService;
            _downloadService = downloadService;
            _recordDocumentVersionService = recordDocumentVersionService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(IsoRecordDocumentListFilterDto filter, CancellationToken cancellationToken)
        {
            var result = await _recordDocumentService.GetPagedListAsync(filter, GetCurrentUserId(), cancellationToken);
            ViewBag.Filter = filter;
            await LoadOptionsAsync(cancellationToken);
            return View(result);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var returnUrl = Request.Query["returnUrl"].ToString();
            ViewBag.DashboardReturnUrl = Url.IsLocalUrl(returnUrl) && returnUrl.StartsWith("/Iso/", StringComparison.OrdinalIgnoreCase) ? returnUrl : null;
            var dto = await _recordDocumentService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["IsoRecordDocumentError"] = "找不到指定的 ISO 記錄文件。";
                return RedirectToAction(nameof(Index), new { key = "iso_record_02" });
            }

            var access = await _accessService.GetRecordAccessAsync(id, GetCurrentUserId(), cancellationToken);
            if (!access.CanView)
            {
                TempData["IsoRecordDocumentError"] = "你沒有查看此 ISO 記錄文件的權限。";
                return RedirectToAction(nameof(Index), new { key = "iso_record_02" });
            }

            ViewBag.RecordAccess = access;
            return View(dto);
        }

        [HttpGet]
        public IActionResult Create()
        {
            TempData["IsoRecordDocumentSuccess"] = "新增記錄文件請使用『記錄文件歸檔』，系統會同步建立記錄主檔、第一版與檔案。";
            return RedirectToAction("Create", "RecordArchives", new { area = "Iso", key = "iso_record_03" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(IsoRecordDocumentEditDto model)
        {
            TempData["IsoRecordDocumentSuccess"] = "新增記錄文件請使用『記錄文件歸檔』，系統會同步建立記錄主檔、第一版與檔案。";
            return RedirectToAction("Create", "RecordArchives", new { area = "Iso", key = "iso_record_03" });
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var access = await _accessService.GetRecordAccessAsync(id, GetCurrentUserId(), cancellationToken);
                if (!access.CanEdit)
                {
                    TempData["IsoRecordDocumentError"] = "你沒有編輯此 ISO 記錄文件的權限。";
                    return RedirectToAction(nameof(Details), new { id, key = "iso_record_02" });
                }

                var model = await _recordDocumentService.GetForEditAsync(id, cancellationToken);
                await LoadEditOptionsAsync(id, cancellationToken);
                return View(model);
            }
            catch (KeyNotFoundException)
            {
                TempData["IsoRecordDocumentError"] = "找不到指定的 ISO 記錄文件。";
                return RedirectToAction(nameof(Index), new { key = "iso_record_02" });
            }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, IsoRecordDocumentEditDto model, CancellationToken cancellationToken)
        {
            if (!model.Id.HasValue)
            {
                model.Id = id;
            }

            if (model.Id != id)
            {
                return BadRequest();
            }

            var access = await _accessService.GetRecordAccessAsync(id, GetCurrentUserId(), cancellationToken);
            if (!access.CanEdit)
            {
                TempData["IsoRecordDocumentError"] = "你沒有編輯此 ISO 記錄文件的權限。";
                return RedirectToAction(nameof(Details), new { id, key = "iso_record_02" });
            }

            if (!ModelState.IsValid)
            {
                await LoadEditOptionsAsync(id, cancellationToken);
                return View(model);
            }

            try
            {
                await _recordDocumentService.UpdateAsync(model, GetCurrentUserId(), cancellationToken);
                TempData["IsoRecordDocumentSuccess"] = "ISO 記錄文件更新成功。";
                return RedirectToAction(nameof(Details), new { id = model.Id.Value, key = "iso_record_02" });
            }
            catch (InvalidOperationException ex)
            {
                this.AddFormError(ex);
                await LoadEditOptionsAsync(id, cancellationToken);
                return View(model);
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await LoadEditOptionsAsync(id, cancellationToken);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var dto = await _recordDocumentService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["IsoRecordDocumentError"] = "找不到指定的 ISO 記錄文件。";
                return RedirectToAction(nameof(Index), new { key = "iso_record_02" });
            }

            var access = await _accessService.GetRecordAccessAsync(id, GetCurrentUserId(), cancellationToken);
            if (!access.CanVoid)
            {
                TempData["IsoRecordDocumentError"] = "你沒有作廢此 ISO 記錄文件的權限。";
                return RedirectToAction(nameof(Details), new { id, key = "iso_record_02" });
            }

            return View(dto);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            var access = await _accessService.GetRecordAccessAsync(id, GetCurrentUserId(), cancellationToken);
            if (!access.CanVoid)
            {
                TempData["IsoRecordDocumentError"] = "你沒有作廢此 ISO 記錄文件的權限。";
                return RedirectToAction(nameof(Details), new { id, key = "iso_record_02" });
            }

            try
            {
                await _recordDocumentService.DeactivateAsync(id, GetCurrentUserId(), cancellationToken);
                TempData["IsoRecordDocumentSuccess"] = "ISO 記錄文件已作廢 / 停用。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { key = "iso_record_02" });
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Download(int id, int? versionId, CancellationToken cancellationToken)
        {
            try
            {
                var file = await _downloadService.DownloadAsync(
                    id,
                    versionId,
                    GetCurrentUserId(),
                    HttpContext.Connection.RemoteIpAddress?.ToString(),
                    Request.Headers.UserAgent.ToString(),
                    cancellationToken);

                file.File.Content.Position = 0;
                return File(file.File.Content.ToArray(), file.File.ContentType, file.DownloadFileName);
            }
            catch (UnauthorizedAccessException ex)
            {
                this.SetErrorMessage(ex);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Details), new { id, key = "iso_record_02" });
        }

        private async Task LoadEditOptionsAsync(int recordDocumentId, CancellationToken cancellationToken)
        {
            await LoadOptionsAsync(cancellationToken);
            ViewBag.NewVersion = await _recordDocumentVersionService.GetForCreateAsync(recordDocumentId, cancellationToken);
        }

        private async Task LoadOptionsAsync(CancellationToken cancellationToken)
        {
            ViewBag.SourceForms = await _recordDocumentService.GetSourceFormOptionsAsync(cancellationToken);
            ViewBag.SourceVersions = await _recordDocumentService.GetSourceVersionOptionsAsync(cancellationToken);
            ViewBag.Departments = await _recordDocumentService.GetDepartmentOptionsAsync(cancellationToken);
            ViewBag.Projects = await _recordDocumentService.GetProjectOptionsAsync(cancellationToken);
            ViewBag.Employees = await _recordDocumentService.GetEmployeeOptionsAsync(cancellationToken);
        }

        private string? GetCurrentUserId()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier);
        }
    }
}
