using System.Security.Claims;
using GTec.Application.Documents;
using GTec.Application.Documents.Dtos;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Documents.Controllers
{
    [Area("Documents")]
    [Authorize]
    [Route("Documents/[controller]/[action]")]
    public class DocumentVersionsController : Controller
    {
        private readonly IInternalDocumentService _documentService;
        private readonly IInternalDocumentCategoryService _categoryService;
        private readonly IInternalDocumentVersionService _service;
        private readonly IInternalDocumentAccessService _accessService;
        private readonly IFileStorageAppService _fileStorage;
        private readonly GTec.Procurix.Web.Localization.ILocalizedMessages _messages;

        public DocumentVersionsController(
            IInternalDocumentService documentService,
            IInternalDocumentCategoryService categoryService,
            IInternalDocumentVersionService service,
            IInternalDocumentAccessService accessService,
            IFileStorageAppService fileStorage, GTec.Procurix.Web.Localization.ILocalizedMessages messages)
        {
            _documentService = documentService;
            _categoryService = categoryService;
            _service = service;
            _accessService = accessService;
            _fileStorage = fileStorage; _messages = messages;
        }

        [Authorize(Policy = "Documents.Versions.View")]
        [HttpGet]
        public async Task<IActionResult> Index(
            InternalDocumentVersionListFilterDto filter,
            CancellationToken cancellationToken)
        {
            ViewBag.Filter = filter;
            if (filter.DocumentId.HasValue)
            {
                var document = await _documentService.GetByIdAsync(filter.DocumentId.Value, cancellationToken);
                if (document?.DocumentType == InternalDocumentConstants.SopSupport && !await _accessService.CanViewAsync(document.Id, GetUserId(), cancellationToken)) return Forbid();
            ViewBag.Document = document;
            if (document?.DocumentType == InternalDocumentConstants.SopSupport && document.ParentInternalDocumentId.HasValue)
                ViewBag.ApplicableVersions = await _documentService.GetSopVersionOptionsAsync(document.ParentInternalDocumentId.Value, cancellationToken: cancellationToken);
                ViewBag.RootNavigation = await GetRootNavigationAsync(document, cancellationToken);
                ViewBag.CanManageCurrentDocument = CanManageDocument(document);
            }

            return View(await _service.GetPagedListAsync(filter, cancellationToken));
        }

        [Authorize(Policy = "Documents.Versions.View")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var dto = await _service.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["DocumentError"] = "找不到指定的文件版本。";
                return RedirectToAction(nameof(Index));
            }

            var document = await _documentService.GetByIdAsync(dto.DocumentId, cancellationToken);
            if (document?.DocumentType == InternalDocumentConstants.SopSupport && !await _accessService.CanViewAsync(document.Id, GetUserId(), cancellationToken)) return Forbid();
            ViewBag.Document = document;
            if (document?.DocumentType == InternalDocumentConstants.SopSupport && document.ParentInternalDocumentId.HasValue)
                ViewBag.ApplicableVersions = await _documentService.GetSopVersionOptionsAsync(document.ParentInternalDocumentId.Value, cancellationToken: cancellationToken);
            ViewBag.RootNavigation = await GetRootNavigationAsync(document, cancellationToken);
            ViewBag.CanManageCurrentDocument = CanManageDocument(document);
            return View(dto);
        }

        [Authorize(Policy = "Documents.Versions.Create")]
        [HttpGet]
        public async Task<IActionResult> Create(int documentId, CancellationToken cancellationToken)
        {
            var document = await _documentService.GetByIdAsync(documentId, cancellationToken);
            if (document == null)
            {
                TempData["DocumentError"] = "找不到指定的公司文件。";
                return RedirectToAction("Index", "Documents");
            }

            if (!CanManageDocument(document))
            {
                TempData["DocumentError"] = "目前角色不可新增此公司文件的版本。";
                return RedirectToAction(nameof(Index), new { documentId });
            }

            if (document?.DocumentType == InternalDocumentConstants.SopSupport && !await _accessService.CanViewAsync(document.Id, GetUserId(), cancellationToken)) return Forbid();
            ViewBag.Document = document;
            if (document?.DocumentType == InternalDocumentConstants.SopSupport && document.ParentInternalDocumentId.HasValue)
                ViewBag.ApplicableVersions = await _documentService.GetSopVersionOptionsAsync(document.ParentInternalDocumentId.Value, cancellationToken: cancellationToken);
            ViewBag.RootNavigation = await GetRootNavigationAsync(document, cancellationToken);
            ViewBag.CanManageCurrentDocument = true;
            return View(new InternalDocumentVersionUploadDto
            {
                DocumentId = documentId,
                PublishDate = DateTime.Today,
                EffectiveDate = DateTime.Today,
                VersionNo = await _service.GetSuggestedNextVersionNoAsync(documentId, cancellationToken),
                Status = "Draft"
            });
        }

        [Authorize(Policy = "Documents.Versions.Create")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            InternalDocumentVersionUploadDto model,
            IFormFile? uploadFile,
            CancellationToken cancellationToken)
        {
            var document = await _documentService.GetByIdAsync(model.DocumentId, cancellationToken);
            var rootNavigation = await GetRootNavigationAsync(document, cancellationToken);
            if (document?.DocumentType == InternalDocumentConstants.SopSupport && !await _accessService.CanViewAsync(document.Id, GetUserId(), cancellationToken)) return Forbid();
            ViewBag.Document = document;
            if (document?.DocumentType == InternalDocumentConstants.SopSupport && document.ParentInternalDocumentId.HasValue)
                ViewBag.ApplicableVersions = await _documentService.GetSopVersionOptionsAsync(document.ParentInternalDocumentId.Value, cancellationToken: cancellationToken);
            ViewBag.RootNavigation = rootNavigation;
            ViewBag.CanManageCurrentDocument = CanManageDocument(document);

            if (document == null)
            {
                ModelState.AddModelError(string.Empty, "找不到指定的公司文件。");
            }
            else if (!CanManageDocument(document))
            {
                ModelState.AddModelError(string.Empty, "目前角色不可新增此公司文件的版本。");
            }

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
                if (uploadFile != null && uploadFile.Length > 0)
                {
                    await using var stream = uploadFile.OpenReadStream();
                    model.FileContent = stream;
                    model.OriginalFileName = uploadFile.FileName;
                    model.ContentType = uploadFile.ContentType;
                    model.FileSizeBytes = uploadFile.Length;

                    if (model.FileSizeBytes <= 0)
                    {
                        model.IsCurrent = false;
                    }

                    var id = await _service.CreateAsync(model, GetUserId(), cancellationToken);
                    TempData["DocumentSuccess"] = "文件版本與檔案新增成功。";
                    return RedirectToAction(nameof(Details), new
                    {
                        id,
                        key = rootNavigation?.NavigationKey
                    });
                }

                ModelState.AddModelError("UploadFile", "請選擇版本檔案。");
                return View(model);
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message.StartsWith("Documents.SopSupport.", StringComparison.Ordinal) ? _messages.Text(ex.Message) : ex.Message);
                return View(model);
            }
        }

        [Authorize(Policy = "Documents.Versions.Edit")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _service.GetForEditAsync(id, cancellationToken);
                var document = await _documentService.GetByIdAsync(model.DocumentId, cancellationToken);
                if (!CanManageDocument(document))
                {
                    TempData["DocumentError"] = "目前角色不可編輯此公司文件的版本。";
                    return RedirectToAction(nameof(Details), new { id });
                }

                if (document?.DocumentType == InternalDocumentConstants.SopSupport && !await _accessService.CanViewAsync(document.Id, GetUserId(), cancellationToken)) return Forbid();
            ViewBag.Document = document;
            if (document?.DocumentType == InternalDocumentConstants.SopSupport && document.ParentInternalDocumentId.HasValue)
                ViewBag.ApplicableVersions = await _documentService.GetSopVersionOptionsAsync(document.ParentInternalDocumentId.Value, cancellationToken: cancellationToken);
                ViewBag.RootNavigation = await GetRootNavigationAsync(document, cancellationToken);
                ViewBag.CanManageCurrentDocument = true;
                ViewBag.CurrentVersion = await _service.GetByIdAsync(id, cancellationToken);
                if (document?.DocumentType == InternalDocumentConstants.SopSupport && document.ParentInternalDocumentId.HasValue)
                    ViewBag.ApplicableVersions = await _documentService.GetSopVersionOptionsAsync(document.ParentInternalDocumentId.Value, model.ApplicableParentVersionId, cancellationToken);
                return View(model);
            }
            catch
            {
                TempData["DocumentError"] = "找不到指定的文件版本。";
                return RedirectToAction(nameof(Index));
            }
        }

        [Authorize(Policy = "Documents.Versions.Edit")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            InternalDocumentVersionEditDto model,
            CancellationToken cancellationToken)
        {
            model.Id = id;
            var currentVersion = await _service.GetByIdAsync(id, cancellationToken);
            var effectiveDocumentId = currentVersion?.DocumentId ?? model.DocumentId;
            var document = await _documentService.GetByIdAsync(effectiveDocumentId, cancellationToken);
            var rootNavigation = await GetRootNavigationAsync(document, cancellationToken);
            if (document?.DocumentType == InternalDocumentConstants.SopSupport && !await _accessService.CanViewAsync(document.Id, GetUserId(), cancellationToken)) return Forbid();
            ViewBag.Document = document;
            if (document?.DocumentType == InternalDocumentConstants.SopSupport && document.ParentInternalDocumentId.HasValue)
                ViewBag.ApplicableVersions = await _documentService.GetSopVersionOptionsAsync(document.ParentInternalDocumentId.Value, cancellationToken: cancellationToken);
            ViewBag.RootNavigation = rootNavigation;
            ViewBag.CurrentVersion = currentVersion;
            if (document?.DocumentType == InternalDocumentConstants.SopSupport && document.ParentInternalDocumentId.HasValue)
                ViewBag.ApplicableVersions = await _documentService.GetSopVersionOptionsAsync(document.ParentInternalDocumentId.Value, currentVersion?.ApplicableParentVersionId, cancellationToken);
            ViewBag.CanManageCurrentDocument = CanManageDocument(document);

            if (currentVersion == null || document == null)
            {
                ModelState.AddModelError(string.Empty, "找不到指定的公司文件。");
            }
            else if (!CanManageDocument(document))
            {
                ModelState.AddModelError(string.Empty, "目前角色不可編輯此公司文件的版本。");
            }
            else
            {
                // DocumentId 不接受表單竄改，一律使用版本實際所屬文件。
                model.DocumentId = effectiveDocumentId;
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                await _service.UpdateAsync(model, GetUserId(), cancellationToken);
                TempData["DocumentSuccess"] = "文件版本更新成功。";
                return RedirectToAction(nameof(Details), new
                {
                    id,
                    key = rootNavigation?.NavigationKey
                });
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message.StartsWith("Documents.SopSupport.", StringComparison.Ordinal) ? _messages.Text(ex.Message) : ex.Message);
                return View(model);
            }
        }

        [Authorize(Policy = "Documents.Versions.Edit")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetCurrent(
            int id,
            int documentId,
            CancellationToken cancellationToken)
        {
            var version = await _service.GetByIdAsync(id, cancellationToken);
            var effectiveDocumentId = version?.DocumentId ?? documentId;
            var document = await _documentService.GetByIdAsync(effectiveDocumentId, cancellationToken);
            var rootNavigation = await GetRootNavigationAsync(document, cancellationToken);

            if (version == null || !CanManageDocument(document))
            {
                TempData["DocumentError"] = "目前角色不可發布此公司文件版本。";
                return RedirectToAction(nameof(Index), new
                {
                    documentId = effectiveDocumentId,
                    key = rootNavigation?.NavigationKey
                });
            }

            try
            {
                await _service.SetCurrentAsync(id, GetUserId(), cancellationToken);
                TempData["DocumentSuccess"] = "目前版本設定成功。";
            }
            catch (Exception ex)
            {
                TempData["DocumentError"] = ex.Message;
            }

            return RedirectToAction(nameof(Index), new
            {
                documentId = effectiveDocumentId,
                key = rootNavigation?.NavigationKey
            });
        }

        [Authorize(Policy = "Documents.Versions.Edit")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReplaceFile(int id, IFormFile? uploadFile, string? displayFileName, string? replaceReason, string? key, CancellationToken cancellationToken)
        {
            var version = await _service.GetByIdAsync(id, cancellationToken);
            if (version == null) return NotFound();
            var document = await _documentService.GetByIdAsync(version.DocumentId, cancellationToken);
            if (document == null) return NotFound();
            if (!CanManageDocument(document))
            {
                TempData["DocumentError"] = "目前角色不可置換此公司文件的版本檔案。";
                return RedirectToAction(nameof(Details), new { id, key });
            }

            if (uploadFile == null || uploadFile.Length <= 0)
            {
                TempData["DocumentError"] = "請選擇要置換的版本檔案。";
                return RedirectToAction(nameof(Details), new { id, key });
            }
            await using var stream = uploadFile.OpenReadStream();
            var upload = await _fileStorage.UploadAsync(new FileUploadRequestDto
            {
                Content = stream, OriginalFileName = uploadFile.FileName,
                DisplayName = string.IsNullOrWhiteSpace(displayFileName) ? uploadFile.FileName : displayFileName,
                ContentType = uploadFile.ContentType, FileSizeBytes = uploadFile.Length,
                Prefix = $"documents/internal/{document.DocumentType.ToLowerInvariant()}",
                ModuleCode = "INTERNAL_DOCUMENT", ReferenceType = "InternalDocumentVersion", ReferenceId = id.ToString(),
                FileCategory = document.DocumentType, VersionNo = version.VersionNo, Description = string.IsNullOrWhiteSpace(replaceReason) ? $"置換版本 {version.VersionNo} 檔案" : replaceReason.Trim(), AccessScope = "PRIVATE",
                IsPublic = false, IsDownloadable = document.IsDownloadable, UserId = GetUserId()
            }, cancellationToken);
            await _service.AttachFileAsync(id, upload.FileMasterId, uploadFile.FileName, displayFileName, GetUserId(), cancellationToken);
            TempData["DocumentSuccess"] = $"版本 {version.VersionNo} 的檔案已置換；版本號維持不變。";
            return RedirectToAction(nameof(Details), new { id, key });
        }

        [Authorize(Policy = "Documents.Documents.Download")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Download(int id, CancellationToken cancellationToken)
        {
            var file = await _service.GetDownloadFileAsync(id, cancellationToken);
            if (file == null)
            {
                TempData["DocumentError"] = "找不到可下載檔案。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var document = await _documentService.GetByIdAsync(file.DocumentId, cancellationToken);
            var rootNavigation = await GetRootNavigationAsync(document, cancellationToken);
            var canDownload = await _accessService.CanDownloadAsync(file.DocumentId, GetUserId(), cancellationToken);
            if (!canDownload)
            {
                TempData["DocumentError"] = "您沒有下載此文件的權限。";
                return RedirectToAction("Details", "Documents", new
                {
                    id = file.DocumentId,
                    key = rootNavigation?.NavigationKey
                });
            }

            var result = await _fileStorage.DownloadAsync(
                file.ObjectName,
                GetUserId(),
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                Request.Headers.UserAgent.ToString(),
                cancellationToken);

            result.FileName = file.DownloadFileName;
            return File(result.Content, result.ContentType, result.FileName);
        }

        [Authorize(Policy = "Documents.Versions.Delete")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var dto = await _service.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["DocumentError"] = "找不到指定的文件版本。";
                return RedirectToAction(nameof(Index));
            }

            var document = await _documentService.GetByIdAsync(dto.DocumentId, cancellationToken);
            if (!CanManageDocument(document))
            {
                TempData["DocumentError"] = "目前角色不可停用此公司文件版本。";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (document?.DocumentType == InternalDocumentConstants.SopSupport && !await _accessService.CanViewAsync(document.Id, GetUserId(), cancellationToken)) return Forbid();
            ViewBag.Document = document;
            if (document?.DocumentType == InternalDocumentConstants.SopSupport && document.ParentInternalDocumentId.HasValue)
                ViewBag.ApplicableVersions = await _documentService.GetSopVersionOptionsAsync(document.ParentInternalDocumentId.Value, cancellationToken: cancellationToken);
            ViewBag.RootNavigation = await GetRootNavigationAsync(document, cancellationToken);
            ViewBag.CanManageCurrentDocument = true;
            return View(dto);
        }

        [Authorize(Policy = "Documents.Versions.Delete")]
        [HttpPost("{id:int}"), ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(
            int id,
            int documentId,
            CancellationToken cancellationToken)
        {
            var version = await _service.GetByIdAsync(id, cancellationToken);
            var effectiveDocumentId = version?.DocumentId ?? documentId;
            var document = await _documentService.GetByIdAsync(effectiveDocumentId, cancellationToken);
            var rootNavigation = await GetRootNavigationAsync(document, cancellationToken);

            if (version == null || !CanManageDocument(document))
            {
                TempData["DocumentError"] = "目前角色不可停用此公司文件版本。";
                return RedirectToAction(nameof(Index), new
                {
                    documentId = effectiveDocumentId,
                    key = rootNavigation?.NavigationKey
                });
            }

            try
            {
                await _service.DeleteAsync(id, GetUserId(), cancellationToken);
                TempData["DocumentSuccess"] = "文件版本已停用。";
            }
            catch (Exception ex)
            {
                TempData["DocumentError"] = ex.Message;
            }

            return RedirectToAction(nameof(Index), new
            {
                documentId = effectiveDocumentId,
                key = rootNavigation?.NavigationKey
            });
        }

        private async Task<InternalDocumentRootNavigationDto?> GetRootNavigationAsync(
            InternalDocumentDto? document,
            CancellationToken cancellationToken)
        {
            return document == null
                ? null
                : await _categoryService.GetRootNavigationByCategoryIdAsync(document.CategoryId, cancellationToken);
        }

        private string? GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier);

        private bool CanManageDocument(InternalDocumentDto? document)
            => document != null
                && InternalDocumentManagementScope.FromPrincipal(User)
                    .CanManage(document.DocumentType, document.CategoryCode);
    }
}
