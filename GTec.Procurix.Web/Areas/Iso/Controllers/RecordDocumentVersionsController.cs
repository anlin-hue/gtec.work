using System.Security.Claims;
using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Iso.Controllers
{
    [Area("Iso")]
    [Authorize(Policy = "Iso.RecordDocuments.View")]
    //[Authorize]
    [Route("Iso/[controller]/[action]")]
    public class RecordDocumentVersionsController : Controller
    {
        private readonly IIsoRecordDocumentVersionService _versionService;
        private readonly IIsoRecordAccessService _accessService;
        private readonly IFileStorageAppService _fileStorageAppService;

        public RecordDocumentVersionsController(
            IIsoRecordDocumentVersionService versionService,
            IIsoRecordAccessService accessService,
            IFileStorageAppService fileStorageAppService)
        {
            _versionService = versionService;
            _accessService = accessService;
            _fileStorageAppService = fileStorageAppService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(IsoRecordDocumentVersionListFilterDto filter, CancellationToken cancellationToken)
        {
            if (filter.RecordDocumentId <= 0)
            {
                TempData["IsoRecordDocumentError"] = "缺少 ISO 記錄文件識別碼。";
                return RedirectToAction("Index", "RecordDocuments", new { area = "Iso", key = "iso_record_02" });
            }

            try
            {
                var recordDocument = await _versionService.GetRecordDocumentAsync(filter.RecordDocumentId, cancellationToken);
                if (recordDocument == null)
                {
                    TempData["IsoRecordDocumentError"] = "找不到指定的 ISO 記錄文件。";
                    return RedirectToAction("Index", "RecordDocuments", new { area = "Iso", key = "iso_record_02" });
                }

                var access = await _accessService.GetRecordAccessAsync(filter.RecordDocumentId, GetCurrentUserId(), cancellationToken);
                if (!access.CanView)
                {
                    TempData["IsoRecordDocumentError"] = "你沒有查看此 ISO 記錄文件版本的權限。";
                    return RedirectToAction("Index", "RecordDocuments", new { area = "Iso", key = "iso_record_02" });
                }

                var result = await _versionService.GetPagedListAsync(filter, cancellationToken);
                ViewBag.Filter = filter;
                ViewBag.RecordDocument = recordDocument;
                return View(result);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "RecordDocuments", new { area = "Iso", key = "iso_record_02" });
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var dto = await _versionService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["IsoRecordDocumentVersionError"] = "找不到指定的 ISO 記錄文件版本。";
                return RedirectToAction("Index", "RecordDocuments", new { area = "Iso", key = "iso_record_02" });
            }

            var access = await _accessService.GetRecordAccessAsync(dto.RecordDocumentId, GetCurrentUserId(), cancellationToken);
            if (!access.CanView)
            {
                TempData["IsoRecordDocumentError"] = "你沒有查看此 ISO 記錄文件版本的權限。";
                return RedirectToAction("Index", "RecordDocuments", new { area = "Iso", key = "iso_record_02" });
            }

            return View(dto);
        }

        [HttpGet]
        public async Task<IActionResult> Create(int recordDocumentId, CancellationToken cancellationToken)
        {
            try
            {
                var access = await _accessService.GetRecordAccessAsync(recordDocumentId, GetCurrentUserId(), cancellationToken);
                if (!access.CanEdit)
                {
                    TempData["IsoRecordDocumentError"] = "你沒有新增此 ISO 記錄文件版本的權限。";
                    return RedirectToAction("Details", "RecordDocuments", new { area = "Iso", id = recordDocumentId, key = "iso_record_02" });
                }

                var model = await _versionService.GetForCreateAsync(recordDocumentId, cancellationToken);
                return View(model);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "RecordDocuments", new { area = "Iso", key = "iso_record_02" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(IsoRecordDocumentVersionEditDto model, IFormFile? uploadFile, CancellationToken cancellationToken)
        {
            var access = await _accessService.GetRecordAccessAsync(model.RecordDocumentId, GetCurrentUserId(), cancellationToken);
            if (!access.CanEdit)
            {
                ModelState.AddModelError(string.Empty, "你沒有新增此 ISO 記錄文件版本的權限。");
            }

            ApplyUploadFileName(model, uploadFile);

            if (uploadFile == null || uploadFile.Length <= 0)
            {
                ModelState.AddModelError("UploadFile", "請選擇版本檔案。");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                model.IsCurrent = false;
                var id = await _versionService.CreateAsync(model, GetCurrentUserId(), cancellationToken);
                var fileMasterId = await UploadVersionFileAsync(uploadFile!, model, id, cancellationToken);
                await _versionService.AttachFileAsync(id, fileMasterId, uploadFile!.FileName, model.DisplayFileName, GetCurrentUserId(), cancellationToken);

                TempData["IsoRecordDocumentVersionSuccess"] = "ISO 記錄文件版本與檔案新增成功。";
                return RedirectToAction(nameof(Details), new { id, key = "iso_record_02" });
            }
            catch (InvalidOperationException ex)
            {
                AddVersionModelError(ex);
                return View(model);
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                return View(model);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _versionService.GetForEditAsync(id, cancellationToken);
                var access = await _accessService.GetRecordAccessAsync(model.RecordDocumentId, GetCurrentUserId(), cancellationToken);
                if (!access.CanEdit)
                {
                    TempData["IsoRecordDocumentError"] = "你沒有編輯此 ISO 記錄文件版本的權限。";
                    return RedirectToAction("Details", "RecordDocuments", new { area = "Iso", id = model.RecordDocumentId, key = "iso_record_02" });
                }

                return View(model);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "RecordDocuments", new { area = "Iso", key = "iso_record_02" });
            }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, IsoRecordDocumentVersionEditDto model, CancellationToken cancellationToken)
        {
            if (!model.Id.HasValue)
            {
                model.Id = id;
            }

            if (model.Id != id)
            {
                return BadRequest();
            }

            var access = await _accessService.GetRecordAccessAsync(model.RecordDocumentId, GetCurrentUserId(), cancellationToken);
            if (!access.CanEdit)
            {
                ModelState.AddModelError(string.Empty, "你沒有編輯此 ISO 記錄文件版本的權限。");
            }

            ApplyUploadFileName(model, null);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {

                await _versionService.UpdateAsync(model, GetCurrentUserId(), cancellationToken);
                TempData["IsoRecordDocumentVersionSuccess"] = "ISO 記錄文件版本更新成功。";

                return RedirectToAction(nameof(Details), new { id = model.Id.Value, key = "iso_record_02" });
            }
            catch (InvalidOperationException ex)
            {
                AddVersionModelError(ex);
                return View(model);
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                return View(model);
            }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadFile(int id, IFormFile? uploadFile, string? replaceReason, string? key, CancellationToken cancellationToken)
        {
            var version = await _versionService.GetByIdAsync(id, cancellationToken);
            if (version == null) return NotFound();
            var access = await _accessService.GetRecordAccessAsync(version.RecordDocumentId, GetCurrentUserId(), cancellationToken);
            if (!access.CanEdit) return Forbid();
            if (uploadFile == null || uploadFile.Length <= 0)
            {
                TempData["IsoRecordDocumentError"] = "請選擇要上傳的版本檔案。";
                return RedirectToAction(nameof(Details), new { id, key });
            }
            var edit = await _versionService.GetForEditAsync(id, cancellationToken);
            ApplyUploadFileName(edit, uploadFile);
            var fileMasterId = await UploadVersionFileAsync(uploadFile, edit, id, cancellationToken);
            await _versionService.AttachFileAsync(id, fileMasterId, uploadFile.FileName, edit.DisplayFileName, GetCurrentUserId(), cancellationToken);
            TempData["IsoRecordDocumentVersionSuccess"] = version.FileMasterId.HasValue ? "版本檔案已置換，版本號維持不變。" : "版本檔案上傳成功。";
            return RedirectToAction(nameof(Details), new { id, key = key ?? "iso_record_02" });
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetCurrent(int id, int recordDocumentId, CancellationToken cancellationToken)
        {
            var access = await _accessService.GetRecordAccessAsync(recordDocumentId, GetCurrentUserId(), cancellationToken);
            if (!access.CanEdit)
            {
                TempData["IsoRecordDocumentVersionError"] = "你沒有設定目前版本的權限。";
                return RedirectToAction(nameof(Index), new { recordDocumentId, key = "iso_record_02" });
            }

            try
            {
                await _versionService.SetCurrentAsync(id, GetCurrentUserId(), cancellationToken);
                TempData["IsoRecordDocumentVersionSuccess"] = "已設定為目前有效版本。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { recordDocumentId, key = "iso_record_02" });
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var dto = await _versionService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["IsoRecordDocumentVersionError"] = "找不到指定的 ISO 記錄文件版本。";
                return RedirectToAction("Index", "RecordDocuments", new { area = "Iso", key = "iso_record_02" });
            }

            var access = await _accessService.GetRecordAccessAsync(dto.RecordDocumentId, GetCurrentUserId(), cancellationToken);
            if (!access.CanVoid)
            {
                TempData["IsoRecordDocumentError"] = "你沒有作廢此 ISO 記錄文件版本的權限。";
                return RedirectToAction("Details", "RecordDocuments", new { area = "Iso", id = dto.RecordDocumentId, key = "iso_record_02" });
            }

            return View(dto);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, int recordDocumentId, CancellationToken cancellationToken)
        {
            var access = await _accessService.GetRecordAccessAsync(recordDocumentId, GetCurrentUserId(), cancellationToken);
            if (!access.CanVoid)
            {
                TempData["IsoRecordDocumentVersionError"] = "你沒有作廢此 ISO 記錄文件版本的權限。";
                return RedirectToAction(nameof(Index), new { recordDocumentId, key = "iso_record_02" });
            }

            try
            {
                await _versionService.DeleteAsync(id, GetCurrentUserId(), cancellationToken);
                TempData["IsoRecordDocumentVersionSuccess"] = "ISO 記錄文件版本已作廢。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { recordDocumentId, key = "iso_record_02" });
        }

        private async Task<int> UploadVersionFileAsync(IFormFile uploadFile, IsoRecordDocumentVersionEditDto model, int versionId, CancellationToken cancellationToken)
        {
            await using var stream = uploadFile.OpenReadStream();
            var uploadResult = await _fileStorageAppService.UploadAsync(new FileUploadRequestDto
            {
                Content = stream,
                OriginalFileName = uploadFile.FileName,
                DisplayName = string.IsNullOrWhiteSpace(model.DisplayFileName) ? uploadFile.FileName : model.DisplayFileName,
                ContentType = uploadFile.ContentType,
                FileSizeBytes = uploadFile.Length,
                Prefix = "iso/record-documents",
                ModuleCode = "ISO",
                ReferenceType = "IsoRecordDocumentVersion",
                ReferenceId = versionId.ToString(),
                FileCategory = "ISO_RECORD_DOCUMENT_VERSION",
                VersionNo = model.VersionNo,
                Description = model.ChangeSummary,
                SourceType = "UPLOAD",
                AccessScope = "PRIVATE",
                IsPublic = false,
                IsDownloadable = true,
                SortOrder = 0,
                UserId = GetCurrentUserId()
            }, cancellationToken);

            return uploadResult.FileMasterId;
        }

        private static void ApplyUploadFileName(IsoRecordDocumentVersionEditDto model, IFormFile? uploadFile)
        {
            if (uploadFile == null || uploadFile.Length <= 0)
            {
                return;
            }

            model.OriginalFileName = uploadFile.FileName;
            if (string.IsNullOrWhiteSpace(model.DisplayFileName))
            {
                model.DisplayFileName = uploadFile.FileName;
            }
        }

        private void AddVersionModelError(InvalidOperationException ex)
        {
            if (ex.Message.Contains("版本"))
            {
                ModelState.AddModelError(nameof(IsoRecordDocumentVersionEditDto.VersionNo), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("狀態"))
            {
                ModelState.AddModelError(nameof(IsoRecordDocumentVersionEditDto.Status), ex.ToUserMessage());
                return;
            }

            this.AddFormError(ex);
        }

        private string? GetCurrentUserId()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier);
        }
    }
}
