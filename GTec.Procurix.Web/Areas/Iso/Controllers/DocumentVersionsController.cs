using System.IO;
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
    [Authorize]
    //[Authorize]
    [Route("Iso/[controller]/[action]")]
    public class DocumentVersionsController : Controller
    {
        private readonly IIsoDocumentVersionService _versionService;
        private readonly IFileStorageAppService _fileStorageAppService;
        private readonly IAuthorizationService _authorizationService;

        public DocumentVersionsController(
            IIsoDocumentVersionService versionService,
            IFileStorageAppService fileStorageAppService,
            IAuthorizationService authorizationService)
        {
            _versionService = versionService;
            _fileStorageAppService = fileStorageAppService;
            _authorizationService = authorizationService;
        }

        [HttpGet]
        [Authorize(Policy = "Iso.Library.View")]
        public async Task<IActionResult> Index(IsoDocumentVersionListFilterDto filter, CancellationToken cancellationToken)
        {
            if (filter.DocumentId <= 0)
            {
                TempData["IsoDocumentError"] = "缺少 ISO 標準文件或標準表單識別碼。";
                return RedirectToAction("Index", "Documents", new { area = "Iso", key = "iso_02" });
            }

            try
            {
                var document = await _versionService.GetDocumentAsync(filter.DocumentId, cancellationToken);
                if (document == null)
                {
                    TempData["IsoDocumentError"] = "找不到指定的 ISO 標準文件或標準表單。";
                    return RedirectToAction("Index", "Documents", new { area = "Iso", key = "iso_02" });
                }

                if (!await CanManageIsoDocumentsAsync())
                {
                    if (!IsPublishedLibraryDocument(document))
                    {
                        return NotFound();
                    }

                    filter.Status = "Published";
                }

                var result = await _versionService.GetPagedListAsync(filter, cancellationToken);
                ViewBag.Filter = filter;
                ViewBag.Document = document;
                ViewBag.DocumentKey = GetDocumentKey(document);
                return View(result);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Documents", new { area = "Iso", key = "iso_02" });
            }
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Iso.Library.View")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var dto = await _versionService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["IsoDocumentVersionError"] = "找不到指定的 ISO 文件版本。";
                return RedirectToAction("Index", "Documents", new { area = "Iso", key = "iso_02" });
            }

            if (!await CanManageIsoDocumentsAsync())
            {
                var document = await _versionService.GetDocumentAsync(dto.DocumentId, cancellationToken);
                if (document == null || !IsPublishedLibraryDocument(document) || !string.Equals(dto.Status, "Published", StringComparison.OrdinalIgnoreCase))
                {
                    return NotFound();
                }
            }

            return View(dto);
        }

        [HttpGet]
        [Authorize(Policy = "Iso.Documents.View")]
        public async Task<IActionResult> Create(int documentId, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _versionService.GetForCreateAsync(documentId, cancellationToken);
                var document = await _versionService.GetDocumentAsync(documentId, cancellationToken);
                ViewBag.DocumentKey = GetDocumentKey(document);
                await LoadOptionsAsync(cancellationToken);
                return View(model);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Documents", new { area = "Iso", key = "iso_02" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Iso.Documents.View")]
        public async Task<IActionResult> Create(IsoDocumentVersionEditDto model, IFormFile? uploadFile, CancellationToken cancellationToken)
        {
            var document = await GetDocumentForModelAsync(model, cancellationToken);
            ViewBag.DocumentKey = GetDocumentKey(document);
            ApplyVersionFileName(model, uploadFile, document);

            if (uploadFile == null || uploadFile.Length <= 0)
            {
                ModelState.AddModelError("UploadFile", "請選擇版本檔案。");
            }

            if (!ModelState.IsValid || document == null)
            {
                if (document == null)
                {
                    ModelState.AddModelError(string.Empty, "找不到指定的 ISO 標準文件或標準表單。");
                }

                await LoadOptionsAsync(cancellationToken);
                return View(model);
            }

            try
            {
                model.IsCurrent = false;
                var id = await _versionService.CreateAsync(model, GetCurrentUserId(), cancellationToken);
                var fileMasterId = await UploadVersionFileAsync(uploadFile!, document, model, id, cancellationToken);
                await _versionService.AttachFileAsync(id, fileMasterId, uploadFile!.FileName, model.DisplayFileName, GetCurrentUserId(), cancellationToken);

                TempData["IsoDocumentVersionSuccess"] = document.IsForm
                    ? "ISO 標準表單版本與檔案新增成功。"
                    : "ISO 標準文件版本與檔案新增成功。";

                return RedirectToAction(nameof(Details), new { id, key = GetDocumentKey(document) });
            }
            catch (InvalidOperationException ex)
            {
                AddVersionModelError(ex);
                await LoadOptionsAsync(cancellationToken);
                return View(model);
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await LoadOptionsAsync(cancellationToken);
                return View(model);
            }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Iso.Documents.View")]
        public async Task<IActionResult> UploadFile(int id, IFormFile? uploadFile, string? replaceReason, string? key, CancellationToken cancellationToken)
        {
            var version = await _versionService.GetByIdAsync(id, cancellationToken);
            if (version == null) return NotFound();
            var document = await _versionService.GetDocumentAsync(version.DocumentId, cancellationToken);
            if (document == null) return NotFound();
            if (uploadFile == null || uploadFile.Length <= 0)
            {
                TempData["IsoDocumentVersionError"] = "請選擇要上傳的版本檔案。";
                return RedirectToAction(nameof(Details), new { id, key });
            }
            if (version.FileMasterId.HasValue && string.IsNullOrWhiteSpace(replaceReason))
            {
                TempData["IsoDocumentVersionError"] = "請填寫取代檔案原因。";
                return RedirectToAction(nameof(Details), new { id, key = key ?? GetDocumentKey(document) });
            }
            var edit = await _versionService.GetForEditAsync(id, cancellationToken);
            ApplyVersionFileName(edit, uploadFile, document);
            var fileMasterId = await UploadVersionFileAsync(uploadFile, document, edit, id, cancellationToken, replaceReason);
            await _versionService.AttachFileAsync(id, fileMasterId, uploadFile.FileName, edit.DisplayFileName, GetCurrentUserId(), cancellationToken);
            TempData["IsoDocumentVersionSuccess"] = version.FileMasterId.HasValue ? "版本檔案已置換，版本號維持不變。" : "版本檔案上傳成功。";
            return RedirectToAction(nameof(Details), new { id, key = key ?? GetDocumentKey(document) });
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Iso.Library.Download")]
        public async Task<IActionResult> Download(int id, CancellationToken cancellationToken)
        {
            var file = await _versionService.GetDownloadFileAsync(id, false, cancellationToken);
            if (file == null)
            {
                TempData["IsoDocumentVersionError"] = "此版本尚未設定可下載的檔案，或文件尚未發布 / 不允許下載。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var document = await _versionService.GetDocumentAsync(file.DocumentId, cancellationToken);
            var documentKey = GetDocumentKey(document);

            try
            {
                var result = await _fileStorageAppService.DownloadAsync(
                    file.ObjectName,
                    GetCurrentUserId(),
                    HttpContext.Connection.RemoteIpAddress?.ToString(),
                    Request.Headers.UserAgent.ToString(),
                    cancellationToken);

                await _versionService.WriteDownloadLogAsync(
                    file,
                    GetCurrentUserId(),
                    HttpContext.Connection.RemoteIpAddress?.ToString(),
                    Request.Headers.UserAgent.ToString(),
                    document?.IsForm == true ? "STANDARD_FORM_VERSION" : "STANDARD_DOCUMENT_VERSION",
                    cancellationToken);

                if (!string.IsNullOrWhiteSpace(file.DownloadFileName))
                {
                    result.FileName = file.DownloadFileName;
                }

                return File(result.Content, result.ContentType, result.FileName);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Details), new { id, key = documentKey });
            }
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Iso.Documents.View")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _versionService.GetForEditAsync(id, cancellationToken);
                var document = await _versionService.GetDocumentAsync(model.DocumentId ?? 0, cancellationToken);
                ViewBag.DocumentKey = GetDocumentKey(document);
                await LoadOptionsAsync(cancellationToken);
                return View(model);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Documents", new { area = "Iso", key = "iso_02" });
            }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Iso.Documents.View")]
        public async Task<IActionResult> Edit(int id, IsoDocumentVersionEditDto model, IFormFile? uploadFile, string? replaceReason, CancellationToken cancellationToken)
        {
            if (!model.Id.HasValue)
            {
                model.Id = id;
            }

            if (model.Id != id)
            {
                return BadRequest();
            }

            var document = await GetDocumentForModelAsync(model, cancellationToken);
            ViewBag.DocumentKey = GetDocumentKey(document);
            ApplyVersionFileName(model, uploadFile, document);

            var hasReplacementFile = uploadFile != null && uploadFile.Length > 0;
            ViewBag.ReplaceReason = replaceReason;
            if (hasReplacementFile && model.FileMasterId.HasValue && string.IsNullOrWhiteSpace(replaceReason))
            {
                ModelState.AddModelError("ReplaceReason", "請填寫取代檔案原因。");
            }

            if (!ModelState.IsValid || document == null)
            {
                if (document == null)
                {
                    ModelState.AddModelError(string.Empty, "找不到指定的 ISO 標準文件或標準表單。");
                }

                await LoadOptionsAsync(cancellationToken);
                return View(model);
            }

            try
            {

                await _versionService.UpdateAsync(model, GetCurrentUserId(), cancellationToken);

                if (hasReplacementFile)
                {
                    var fileMasterId = await UploadVersionFileAsync(uploadFile!, document, model, id, cancellationToken, replaceReason);
                    await _versionService.AttachFileAsync(
                        id,
                        fileMasterId,
                        uploadFile!.FileName,
                        model.DisplayFileName,
                        GetCurrentUserId(),
                        cancellationToken);
                }

                TempData["IsoDocumentVersionSuccess"] = hasReplacementFile
                    ? (model.FileMasterId.HasValue
                        ? "ISO 文件版本更新成功，版本檔案已取代，版本號維持不變。"
                        : "ISO 文件版本更新成功，版本檔案已上傳。")
                    : "ISO 文件版本更新成功。";

                return RedirectToAction(nameof(Details), new { id = model.Id.Value, key = GetDocumentKey(document) });
            }
            catch (InvalidOperationException ex)
            {
                AddVersionModelError(ex);
                await LoadOptionsAsync(cancellationToken);
                return View(model);
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await LoadOptionsAsync(cancellationToken);
                return View(model);
            }
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Iso.Documents.View")]
        public async Task<IActionResult> SetCurrent(int id, int documentId, CancellationToken cancellationToken)
        {
            var document = await _versionService.GetDocumentAsync(documentId, cancellationToken);

            try
            {
                await _versionService.SetCurrentAsync(id, GetCurrentUserId(), cancellationToken);
                TempData["IsoDocumentVersionSuccess"] = "已設定為目前有效版本。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { documentId, key = GetDocumentKey(document) });
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Iso.Documents.View")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var dto = await _versionService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["IsoDocumentVersionError"] = "找不到指定的 ISO 文件版本。";
                return RedirectToAction("Index", "Documents", new { area = "Iso", key = "iso_02" });
            }

            return View(dto);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Iso.Documents.View")]
        public async Task<IActionResult> DeleteConfirmed(int id, int documentId, CancellationToken cancellationToken)
        {
            var document = await _versionService.GetDocumentAsync(documentId, cancellationToken);

            try
            {
                await _versionService.DeleteAsync(id, GetCurrentUserId(), cancellationToken);
                TempData["IsoDocumentVersionSuccess"] = "ISO 文件版本已停用。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { documentId, key = GetDocumentKey(document) });
        }


        private async Task<bool> CanManageIsoDocumentsAsync()
        {
            return (await _authorizationService.AuthorizeAsync(User, resource: null, policyName: "Iso.Documents.View")).Succeeded;
        }

        private static bool IsPublishedLibraryDocument(IsoDocumentDto document)
        {
            return document.IsActive && string.Equals(document.Status, "Published", StringComparison.OrdinalIgnoreCase);
        }

        private async Task LoadOptionsAsync(CancellationToken cancellationToken)
        {
            ViewBag.Employees = await _versionService.GetEmployeeOptionsAsync(cancellationToken);
        }

        private async Task<IsoDocumentDto?> GetDocumentForModelAsync(IsoDocumentVersionEditDto model, CancellationToken cancellationToken)
        {
            if (!model.DocumentId.HasValue || model.DocumentId.Value <= 0)
            {
                return null;
            }

            return await _versionService.GetDocumentAsync(model.DocumentId.Value, cancellationToken);
        }

        private async Task<int> UploadVersionFileAsync(IFormFile uploadFile, IsoDocumentDto document, IsoDocumentVersionEditDto model, int versionId, CancellationToken cancellationToken, string? descriptionOverride = null)
        {
            await using var stream = uploadFile.OpenReadStream();
            var uploadResult = await _fileStorageAppService.UploadAsync(new FileUploadRequestDto
            {
                Content = stream,
                OriginalFileName = uploadFile.FileName,
                DisplayName = string.IsNullOrWhiteSpace(model.DisplayFileName) ? uploadFile.FileName : model.DisplayFileName,
                ContentType = uploadFile.ContentType,
                FileSizeBytes = uploadFile.Length,
                Prefix = document.IsForm ? "iso/standard-forms" : "iso/standard-documents",
                ModuleCode = "ISO",
                ReferenceType = "IsoDocumentVersion",
                ReferenceId = versionId.ToString(),
                FileCategory = document.IsForm ? "ISO_STANDARD_FORM" : "ISO_STANDARD_DOCUMENT",
                VersionNo = model.VersionNo,
                Description = string.IsNullOrWhiteSpace(descriptionOverride) ? model.ChangeSummary : descriptionOverride.Trim(),
                SourceType = "UPLOAD",
                AccessScope = "PRIVATE",
                IsPublic = false,
                IsDownloadable = true,
                SortOrder = 0,
                UserId = GetCurrentUserId()
            }, cancellationToken);

            return uploadResult.FileMasterId;
        }

        private static void ApplyVersionFileName(IsoDocumentVersionEditDto model, IFormFile? uploadFile, IsoDocumentDto? document)
        {
            if (document == null)
            {
                return;
            }

            if (uploadFile != null && uploadFile.Length > 0)
            {
                model.OriginalFileName = uploadFile.FileName;
            }

            var publishDate = model.PublishDate ?? DateTime.Today;
            var versionNo = string.IsNullOrWhiteSpace(model.VersionNo) ? "1" : model.VersionNo.Trim();
            var extension = ResolveFileExtension(uploadFile?.FileName, model.OriginalFileName, model.DisplayFileName);
            var standardFileName = BuildStandardVersionFileName(
                document.DocumentCode,
                document.DocumentName,
                versionNo,
                publishDate,
                extension);

            // DisplayFileName is a hidden field on the edit form. Do not trust the old hidden value,
            // because the user may change PublishDate / VersionNo after the form was initialized.
            model.DisplayFileName = standardFileName;

            if (string.IsNullOrWhiteSpace(model.OriginalFileName))
            {
                model.OriginalFileName = standardFileName;
            }
        }

        private static string ResolveFileExtension(params string?[] fileNames)
        {
            foreach (var fileName in fileNames)
            {
                if (string.IsNullOrWhiteSpace(fileName))
                {
                    continue;
                }

                var extension = Path.GetExtension(fileName.Trim());
                if (!string.IsNullOrWhiteSpace(extension))
                {
                    return extension;
                }
            }

            return string.Empty;
        }

        private static string BuildStandardVersionFileName(
            string documentCode,
            string documentName,
            string versionNo,
            DateTime publishDate,
            string extension)
        {
            var fileName = $"{documentCode}-{documentName}-{versionNo}-{publishDate:yyyyMMdd}";
            return string.IsNullOrWhiteSpace(extension) ? fileName : $"{fileName}{extension}";
        }

        private static string GetDocumentKey(IsoDocumentDto? document)
        {
            return document?.IsForm == true ? "iso_03" : "iso_02";
        }

        private void AddVersionModelError(InvalidOperationException ex)
        {
            if (ex.Message.Contains("版本"))
            {
                ModelState.AddModelError(nameof(IsoDocumentVersionEditDto.VersionNo), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("發布日期"))
            {
                ModelState.AddModelError(nameof(IsoDocumentVersionEditDto.PublishDate), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("原始檔名"))
            {
                ModelState.AddModelError(nameof(IsoDocumentVersionEditDto.OriginalFileName), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("顯示檔名"))
            {
                ModelState.AddModelError(nameof(IsoDocumentVersionEditDto.DisplayFileName), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("編製人"))
            {
                ModelState.AddModelError(nameof(IsoDocumentVersionEditDto.PreparedByEmployeeId), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("審查人"))
            {
                ModelState.AddModelError(nameof(IsoDocumentVersionEditDto.ReviewedByEmployeeId), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("核准人"))
            {
                ModelState.AddModelError(nameof(IsoDocumentVersionEditDto.ApprovedByEmployeeId), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("發布人"))
            {
                ModelState.AddModelError(nameof(IsoDocumentVersionEditDto.PublishedByEmployeeId), ex.ToUserMessage());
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
