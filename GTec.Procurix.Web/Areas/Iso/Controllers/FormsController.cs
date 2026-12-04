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
    public class FormsController : Controller
    {
        private readonly IIsoFormService _formService;
        private readonly IIsoDocumentVersionService _versionService;
        private readonly IFileStorageAppService _fileStorageAppService;
        private readonly IAuthorizationService _authorizationService;

        public FormsController(
            IIsoFormService formService,
            IIsoDocumentVersionService versionService,
            IFileStorageAppService fileStorageAppService,
            IAuthorizationService authorizationService)
        {
            _formService = formService;
            _versionService = versionService;
            _fileStorageAppService = fileStorageAppService;
            _authorizationService = authorizationService;
        }

        [HttpGet]
        [Authorize(Policy = "Iso.Library.View")]
        public async Task<IActionResult> Index(IsoDocumentListFilterDto filter, CancellationToken cancellationToken)
        {
            filter.DocumentType = null;

            if (!await CanManageIsoDocumentsAsync())
            {
                filter.Status = "Published";
                filter.IsActive = true;
            }

            var result = await _formService.GetPagedListAsync(filter, cancellationToken);
            ViewBag.Filter = filter;
            await LoadOptionsAsync(cancellationToken);
            return View(result);
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Iso.Library.View")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var returnUrl = Request.Query["returnUrl"].ToString();
            ViewBag.DashboardReturnUrl = Url.IsLocalUrl(returnUrl) && returnUrl.StartsWith("/Iso/", StringComparison.OrdinalIgnoreCase) ? returnUrl : null;
            var dto = await _formService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["IsoFormError"] = "找不到指定的 ISO 標準表單。";
                return RedirectToAction(nameof(Index), new { key = "iso_03" });
            }

            if (!await CanManageIsoDocumentsAsync())
            {
                if (!IsPublishedLibraryDocument(dto))
                {
                    return NotFound();
                }

                var publishedVersions = await _versionService.GetPagedListAsync(new IsoDocumentVersionListFilterDto
                {
                    DocumentId = dto.Id,
                    Status = "Published",
                    PageIndex = 1,
                    PageSize = 1
                }, cancellationToken);
                dto.VersionCount = publishedVersions.TotalCount;
            }

            return View(dto);
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Iso.Library.Download")]
        public async Task<IActionResult> DownloadCurrentVersion(int id, CancellationToken cancellationToken)
        {
            var file = await _versionService.GetCurrentDownloadFileAsync(id, cancellationToken);
            if (file == null)
            {
                TempData["IsoFormError"] = "此 ISO 標準表單尚未設定可下載的目前有效檔案。";
                return RedirectToAction(nameof(Details), new { id, key = "iso_03" });
            }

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
                    "STANDARD_FORM_CURRENT_VERSION",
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
                return RedirectToAction(nameof(Details), new { id, key = "iso_03" });
            }
        }

        [HttpGet]
        [Authorize(Policy = "Iso.Documents.View")]
        public async Task<IActionResult> Create(int? parentDocumentId, CancellationToken cancellationToken)
        {
            await LoadOptionsAsync(cancellationToken);
            return View(new IsoDocumentEditDto
            {
                ParentDocumentId = parentDocumentId,
                DocumentType = "Form",
                IsForm = true,
                DocumentLevel = 2,
                Status = "Published",
                IsDownloadable = true,
                IsControlled = true,
                NeedReview = true,
                ReviewCycleMonths = 12,
                SortOrder = 0,
                IsActive = true,
                InitialVersionNo = "1",
                InitialPublishDate = DateTime.Today
            });
        }

        [Authorize(Policy = "Iso.Documents.View")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(IsoDocumentEditDto model, IFormFile? uploadFile, CancellationToken cancellationToken)
        {
            ValidateInitialVersion(model, uploadFile);

            if (!ModelState.IsValid)
            {
                await LoadOptionsAsync(cancellationToken);
                return View(model);
            }

            try
            {
                var id = await _formService.CreateAsync(model, GetCurrentUserId(), cancellationToken);
                var versionId = 0;

                try
                {
                    versionId = await CreateInitialVersionAsync(id, model, uploadFile!, cancellationToken);
                }
                catch
                {
                    if (versionId > 0)
                    {
                        await _versionService.DeleteAsync(versionId, GetCurrentUserId(), CancellationToken.None);
                    }

                    await _formService.DeleteAsync(id, GetCurrentUserId(), CancellationToken.None);
                    throw;
                }

                TempData["IsoFormSuccess"] = "ISO 標準表單新增成功，初版檔案已完成上傳。";
                return RedirectToAction(nameof(Details), new { id, key = "iso_03" });
            }
            catch (InvalidOperationException ex)
            {
                AddFormModelError(ex);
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

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Iso.Documents.View")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _formService.GetForEditAsync(id, cancellationToken);
                var nextVersion = await _versionService.GetForCreateAsync(id, cancellationToken);
                model.InitialVersionNo = nextVersion.VersionNo;
                model.InitialPublishDate = DateTime.Today;
                model.InitialVersionRemark = null;
                await LoadOptionsAsync(cancellationToken);
                return View(model);
            }
            catch (KeyNotFoundException)
            {
                TempData["IsoFormError"] = "找不到指定的 ISO 標準表單。";
                return RedirectToAction(nameof(Index), new { key = "iso_03" });
            }
        }

        [Authorize(Policy = "Iso.Documents.View")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, IsoDocumentEditDto model, IFormFile? uploadFile, CancellationToken cancellationToken)
        {
            if (!model.Id.HasValue)
            {
                model.Id = id;
            }

            if (model.Id != id)
            {
                return BadRequest();
            }

            ValidateOptionalNewVersion(model, uploadFile);

            if (!ModelState.IsValid)
            {
                await LoadOptionsAsync(cancellationToken);
                return View(model);
            }

            try
            {
                await _formService.UpdateAsync(model, GetCurrentUserId(), cancellationToken);
                if (uploadFile != null && uploadFile.Length > 0)
                {
                    await CreateInitialVersionAsync(id, model, uploadFile, cancellationToken);
                }
                TempData["IsoFormSuccess"] = uploadFile != null && uploadFile.Length > 0
                    ? "ISO 標準表單更新成功，新版本已建立並設為目前有效版本。"
                    : "ISO 標準表單更新成功。";
                return RedirectToAction(nameof(Details), new { id = model.Id.Value, key = "iso_03" });
            }
            catch (InvalidOperationException ex)
            {
                AddFormModelError(ex);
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

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Iso.Documents.View")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var dto = await _formService.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["IsoFormError"] = "找不到指定的 ISO 標準表單。";
                return RedirectToAction(nameof(Index), new { key = "iso_03" });
            }

            return View(dto);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Iso.Documents.View")]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            try
            {
                await _formService.DeleteAsync(id, GetCurrentUserId(), cancellationToken);
                TempData["IsoFormSuccess"] = "ISO 標準表單已停用。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { key = "iso_03" });
        }


        private void ValidateOptionalNewVersion(IsoDocumentEditDto model, IFormFile? uploadFile)
        {
            if (uploadFile == null || uploadFile.Length <= 0)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(model.InitialVersionNo))
            {
                ModelState.AddModelError(nameof(IsoDocumentEditDto.InitialVersionNo), "請輸入新版本版本號。");
            }

            if (!model.InitialPublishDate.HasValue)
            {
                ModelState.AddModelError(nameof(IsoDocumentEditDto.InitialPublishDate), "請選擇新版本發布日期。");
            }
        }

        private void ValidateInitialVersion(IsoDocumentEditDto model, IFormFile? uploadFile)
        {
            if (model.Id.HasValue)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(model.InitialVersionNo))
            {
                ModelState.AddModelError(nameof(IsoDocumentEditDto.InitialVersionNo), "請輸入初版版本。");
            }

            if (!model.InitialPublishDate.HasValue)
            {
                ModelState.AddModelError(nameof(IsoDocumentEditDto.InitialPublishDate), "請選擇初版發布日期。");
            }

            if (uploadFile == null || uploadFile.Length <= 0)
            {
                ModelState.AddModelError("uploadFile", "請選擇要上傳的初版檔案。");
            }
        }

        private async Task<int> CreateInitialVersionAsync(int documentId, IsoDocumentEditDto model, IFormFile uploadFile, CancellationToken cancellationToken)
        {
            var versionModel = new IsoDocumentVersionEditDto
            {
                DocumentId = documentId,
                VersionNo = string.IsNullOrWhiteSpace(model.InitialVersionNo) ? "1" : model.InitialVersionNo.Trim(),
                PublishDate = model.InitialPublishDate ?? DateTime.Today,
                EffectiveDate = model.InitialPublishDate ?? DateTime.Today,
                RevisionDate = model.InitialPublishDate ?? DateTime.Today,
                ChangeSummary = string.IsNullOrWhiteSpace(model.InitialVersionRemark)
                    ? (model.Id.HasValue ? "新增版本" : "建立初版")
                    : model.InitialVersionRemark.Trim(),
                OriginalFileName = uploadFile.FileName,
                DisplayFileName = uploadFile.FileName,
                Status = "Published",
                IsCurrent = true,
                PublishedAt = DateTime.UtcNow,
                Remark = model.InitialVersionRemark
            };

            var versionId = await _versionService.CreateAsync(versionModel, GetCurrentUserId(), cancellationToken);
            try
            {
                var fileMasterId = await UploadInitialVersionFileAsync(uploadFile, versionModel, versionId, cancellationToken);
                await _versionService.AttachFileAsync(versionId, fileMasterId, uploadFile.FileName, uploadFile.FileName, GetCurrentUserId(), cancellationToken);
                await _versionService.SetCurrentAsync(versionId, GetCurrentUserId(), cancellationToken);
                return versionId;
            }
            catch
            {
                await _versionService.DeleteAsync(versionId, GetCurrentUserId(), CancellationToken.None);
                throw;
            }
        }

        private async Task<int> UploadInitialVersionFileAsync(IFormFile uploadFile, IsoDocumentVersionEditDto versionModel, int versionId, CancellationToken cancellationToken)
        {
            await using var stream = uploadFile.OpenReadStream();
            var uploadResult = await _fileStorageAppService.UploadAsync(new FileUploadRequestDto
            {
                Content = stream,
                OriginalFileName = uploadFile.FileName,
                DisplayName = uploadFile.FileName,
                ContentType = uploadFile.ContentType,
                FileSizeBytes = uploadFile.Length,
                Prefix = "iso/standard-forms",
                ModuleCode = "ISO",
                ReferenceType = "IsoDocumentVersion",
                ReferenceId = versionId.ToString(),
                FileCategory = "ISO_STANDARD_FORM",
                VersionNo = versionModel.VersionNo,
                Description = versionModel.ChangeSummary,
                SourceType = "UPLOAD",
                AccessScope = "PRIVATE",
                IsPublic = false,
                IsDownloadable = true,
                SortOrder = 0,
                UserId = GetCurrentUserId()
            }, cancellationToken);

            return uploadResult.FileMasterId;
        }

        private async Task LoadOptionsAsync(CancellationToken cancellationToken)
        {
            ViewBag.Categories = await _formService.GetCategoryOptionsAsync(cancellationToken);
            ViewBag.Departments = await _formService.GetDepartmentOptionsAsync(cancellationToken);
            ViewBag.Employees = await _formService.GetEmployeeOptionsAsync(cancellationToken);
            ViewBag.ParentDocuments = await _formService.GetParentDocumentOptionsAsync(cancellationToken);
        }

        private void AddFormModelError(InvalidOperationException ex)
        {
            if (ex.Message.Contains("文件代碼"))
            {
                ModelState.AddModelError(nameof(IsoDocumentEditDto.DocumentCode), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("文件名稱"))
            {
                ModelState.AddModelError(nameof(IsoDocumentEditDto.DocumentName), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("文件類型"))
            {
                ModelState.AddModelError(nameof(IsoDocumentEditDto.DocumentType), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("文件分類"))
            {
                ModelState.AddModelError(nameof(IsoDocumentEditDto.CategoryId), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("上層辦法") || ex.Message.Contains("上層文件"))
            {
                ModelState.AddModelError(nameof(IsoDocumentEditDto.ParentDocumentId), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("文件階層"))
            {
                ModelState.AddModelError(nameof(IsoDocumentEditDto.DocumentLevel), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("保管部門"))
            {
                ModelState.AddModelError(nameof(IsoDocumentEditDto.OwnerDepartmentId), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("文件負責人"))
            {
                ModelState.AddModelError(nameof(IsoDocumentEditDto.OwnerEmployeeId), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("文件狀態"))
            {
                ModelState.AddModelError(nameof(IsoDocumentEditDto.Status), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("審查週期"))
            {
                ModelState.AddModelError(nameof(IsoDocumentEditDto.ReviewCycleMonths), ex.ToUserMessage());
                return;
            }

            if (ex.Message.Contains("排序"))
            {
                ModelState.AddModelError(nameof(IsoDocumentEditDto.SortOrder), ex.ToUserMessage());
                return;
            }

            this.AddFormError(ex);
        }


        private async Task<bool> CanManageIsoDocumentsAsync()
        {
            return (await _authorizationService.AuthorizeAsync(User, resource: null, policyName: "Iso.Documents.View")).Succeeded;
        }

        private static bool IsPublishedLibraryDocument(IsoDocumentDto document)
        {
            return document.IsActive && string.Equals(document.Status, "Published", StringComparison.OrdinalIgnoreCase);
        }

        private string? GetCurrentUserId()
        {
            return User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        }
    }
}
