using System.Security.Claims;
using GTec.Procurix.Web.Localization;
using GTec.Application.Documents;
using GTec.Application.Documents.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Application.Storage.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using GTec.Infrastructure.Persistence;

namespace GTec.Procurix.Web.Areas.Documents.Controllers
{
    [Area("Documents")]
    [Authorize]
    [Route("Documents/[controller]/[action]")]
    public partial class DocumentsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly GTec.Procurix.Web.Areas.Documents.Services.SopSupportBatchService _sopBatch;
        private readonly IInternalDocumentService _service;
        private readonly IInternalDocumentCategoryService _categoryService;
        private readonly IInternalDocumentVersionService _versionService;
        private readonly IInternalDocumentAccessService _accessService;
        private readonly IFileStorageAppService _fileStorage;
        private readonly ILocalizedMessages _messages;
        private readonly GTec.Application.Localization.ILocalizationLookupService _lookup;

        public DocumentsController(
            ApplicationDbContext db,
            IInternalDocumentService service,
            IInternalDocumentCategoryService categoryService,
            IInternalDocumentVersionService versionService,
            IInternalDocumentAccessService accessService,
            IFileStorageAppService fileStorage, GTec.Procurix.Web.Areas.Documents.Services.SopSupportBatchService sopBatch, ILocalizedMessages messages, GTec.Application.Localization.ILocalizationLookupService lookup)
        {
            _db = db;
            _service = service;
            _categoryService = categoryService;
            _versionService = versionService;
            _accessService = accessService;
            _fileStorage = fileStorage; _sopBatch = sopBatch;
            _messages = messages; _lookup = lookup;
        }

        [Authorize(Policy = "Documents.Documents.View")]
        [HttpGet]
        public async Task<IActionResult> Index(
            InternalDocumentListFilterDto filter,
            CancellationToken cancellationToken)
        {
            var rootNavigation = await ResolveRootNavigationAsync(
                filter.RootCategoryId,
                filter.CategoryId,
                filter.DocumentType,
                Request.Query["key"].ToString(),
                cancellationToken);

            if (rootNavigation != null)
            {
                filter.RootCategoryId = rootNavigation.Id;
                filter.DocumentType = rootNavigation.DocumentType;
            }
            else
            {
                // 沒有可用根目錄時，不可退化成列出全部公司文件。
                filter.RootCategoryId = -1;
            }

            if (filter.DocumentType == InternalDocumentConstants.Sop && int.TryParse(Request.Query["expandSop"], out var parentToLocate))
            {
                var parentPage = await _service.GetSopPageIndexAsync(parentToLocate, filter, cancellationToken);
                if (parentPage.HasValue) filter.PageIndex = parentPage.Value;
            }
            ViewBag.Filter = filter;
            ViewBag.RootNavigation = rootNavigation;
            ViewBag.ManagementScope = GetManagementScope();
            await LoadIndexOptionsAsync(rootNavigation, cancellationToken);

            var list = await _service.GetPagedListAsync(filter, cancellationToken);
            if (filter.DocumentType == InternalDocumentConstants.Sop)
            {
                var supports = await _service.GetSopSupportForParentsAsync(list.Items.Select(x => x.Id).ToArray(), cancellationToken);
                foreach (var item in list.Items)
                    item.SopSupports = supports.Where(x => x.ParentInternalDocumentId == item.Id).ToArray();
            }
            return View(list);
        }

        [Authorize(Policy = "Documents.Documents.View")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, string? returnUrl, CancellationToken cancellationToken)
        {
            var dto = await _service.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["DocumentError"] = "找不到指定的公司文件。";
                return RedirectToAction(nameof(Index));
            }

            if (!await _accessService.CanViewAsync(id, GetUserId(), cancellationToken)) return Forbid();
            if (dto.DocumentType == InternalDocumentConstants.SopSupport && dto.ParentInternalDocumentId.HasValue)
                dto.ParentCanView = await _accessService.CanViewAsync(dto.ParentInternalDocumentId.Value, GetUserId(), cancellationToken);
            if (dto.DocumentType == InternalDocumentConstants.Sop)
                ViewBag.SopSupportDocuments = await _service.GetSopSupportDocumentsAsync(id, GetUserId(), cancellationToken);
            ViewBag.RootNavigation = await _categoryService.GetRootNavigationByCategoryIdAsync(dto.CategoryId, cancellationToken);
            ViewBag.ReturnUrl = NormalizeReturnUrl(returnUrl);
            ViewBag.CanManageCurrentDocument = GetManagementScope().CanManage(dto.DocumentType, dto.CategoryCode);
            ViewBag.Versions = await _versionService.GetPagedListAsync(
                new InternalDocumentVersionListFilterDto { DocumentId = id, PageSize = 100 },
                cancellationToken);

            return View(dto);
        }

        [Authorize(Policy = "Documents.Documents.Create")]
        [HttpGet]
        public async Task<IActionResult> Create(
            int? rootCategoryId,
            string? documentType,
            int? parentInternalDocumentId,
            CancellationToken cancellationToken)
        {
            var rootNavigation = await ResolveRootNavigationAsync(
                rootCategoryId,
                null,
                documentType,
                Request.Query["key"].ToString(),
                cancellationToken);

            var managementScope = GetManagementScope();
            if (rootNavigation == null || !managementScope.CanManageRoot(rootNavigation.DocumentType))
            {
                rootNavigation = (await _categoryService.GetRootNavigationItemsAsync(cancellationToken))
                    .FirstOrDefault(x => managementScope.CanManageRoot(x.DocumentType));
            }

            if (rootNavigation == null)
            {
                TempData["DocumentError"] = "目前角色沒有可維護的公司文件分類。";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.RootNavigation = rootNavigation;
            ViewBag.CanManageCurrentDocument = true;
            await LoadFormOptionsAsync(rootNavigation, cancellationToken);
            var initialCategoryId = (await _categoryService
                    .GetOptionsByRootAsync(rootNavigation.Id, cancellationToken))
                .FirstOrDefault(x => managementScope.CanManage(x.DocumentType, x.CategoryCode))
                ?.Id;

            return View(new InternalDocumentEditDto
            {
                DocumentType = rootNavigation.DocumentType,
                ParentInternalDocumentId = rootNavigation.DocumentType == InternalDocumentConstants.SopSupport ? parentInternalDocumentId : null,
                SupportTypeCode = rootNavigation.DocumentType == InternalDocumentConstants.SopSupport ?
                    (await _lookup.CodeListsAsync(new[] { InternalDocumentConstants.SopSupportType }, cancellationToken)).FirstOrDefault(x => x.IsActive)?.Code : null,
                RootCategoryId = rootNavigation.Id,
                CategoryId = initialCategoryId,
                Status = "Draft",
                AccessScope = "INTERNAL",
                IsDownloadable = true,
                IsActive = true
            });
        }

        [Authorize(Policy = "Documents.Documents.Create")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GenerateNumber(
            string? documentType,
            int? categoryId,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(documentType) || !categoryId.HasValue)
            {
                return BadRequest(new { message = "請先選擇文件類型與文件分類。" });
            }

            try
            {
                if (!await CanManageCategoryAsync(categoryId.Value, cancellationToken))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        message = "目前角色不可在此文件分類取號。"
                    });
                }

                var documentCode = await _service.PreviewDocumentCodeAsync(documentType, categoryId.Value, cancellationToken);
                return Json(new { documentCode });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch
            {
                return StatusCode(StatusCodes.Status500InternalServerError, new { message = "文件編號取號失敗，請稍後再試。" });
            }
        }

        [Authorize(Policy = "Documents.Documents.Create")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            InternalDocumentEditDto model,
            IFormFile? uploadFile,
            CancellationToken cancellationToken)
        {
            var rootNavigation = model.CategoryId.HasValue
                ? await _categoryService.GetRootNavigationByCategoryIdAsync(model.CategoryId.Value, cancellationToken)
                : await ResolveRootNavigationAsync(
                    model.RootCategoryId,
                    null,
                    model.DocumentType,
                    Request.Query["key"].ToString(),
                    cancellationToken);

            if (rootNavigation != null)
            {
                model.RootCategoryId = rootNavigation.Id;
                ViewBag.RootNavigation = rootNavigation;
            }

            if (!await CanManageCategoryAsync(model.CategoryId, cancellationToken))
            {
                ModelState.AddModelError(nameof(model.CategoryId), "目前角色不可在此文件分類新增資料。");
            }

            // DocumentCode is only a preview candidate; CreateAsync validates the allocated code.
            ModelState.Remove(nameof(model.DocumentCode));
            ValidateInlineVersion(model, uploadFile, isRequired: true);

            if (!ModelState.IsValid)
            {
                await LoadFormOptionsAsync(rootNavigation, cancellationToken);
                ViewBag.SopParents = await _service.GetSopParentOptionsAsync(model.ParentInternalDocumentId, cancellationToken);
                return View(model);
            }

            FileUploadResultDto? preparedFile = null;
            try
            {
                preparedFile = await GTec.Procurix.Web.Areas.Documents.Services.DocumentInitialUpload.PrepareAsync(
                    _fileStorage, model, uploadFile!, GetUserId(), cancellationToken);
                await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
                var id = await _service.CreateAsync(model, GetUserId(), cancellationToken);
                await CreateInlineVersionAsync(id, model, uploadFile!, cancellationToken, preparedFile.FileMasterId);

                rootNavigation = model.CategoryId.HasValue
                    ? await _categoryService.GetRootNavigationByCategoryIdAsync(model.CategoryId.Value, cancellationToken)
                    : rootNavigation;

                await transaction.CommitAsync(cancellationToken);

                TempData["DocumentSuccess"] = "公司文件新增成功，第一個有效版本已建立。";
                return RedirectToAction(nameof(Details), new
                {
                    id,
                    key = rootNavigation?.NavigationKey
                });
            }
            catch (Exception ex)
            {
                // The create transaction has been disposed/rolled back before this catch.
                _db.ChangeTracker.Clear();
                if (preparedFile != null)
                {
                    try { await _fileStorage.DeleteAsync(preparedFile.ObjectName, GetUserId(), CancellationToken.None); }
                    catch { /* Retain file metadata if cleanup fails. */ }
                }

                ModelState.AddModelError(string.Empty, ex.Message.StartsWith("Documents.Sop", StringComparison.Ordinal) ? _messages.Text(ex.Message) : ex.Message);
                await LoadFormOptionsAsync(rootNavigation, cancellationToken);
                ViewBag.SopParents = await _service.GetSopParentOptionsAsync(model.ParentInternalDocumentId, cancellationToken);
                return View(model);
            }
        }

        [Authorize(Policy = "Documents.Documents.Edit")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, string? returnUrl, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _service.GetForEditAsync(id, cancellationToken);
                var rootNavigation = model.CategoryId.HasValue
                    ? await _categoryService.GetRootNavigationByCategoryIdAsync(model.CategoryId.Value, cancellationToken)
                    : null;

                if (!await CanManageCategoryAsync(model.CategoryId, cancellationToken))
                {
                    TempData["DocumentError"] = "目前角色不可編輯此公司文件。";
                    return RedirectToAction(nameof(Details), new { id, returnUrl });
                }

                model.RootCategoryId = rootNavigation?.Id;
                model.NewVersionNo = await _versionService.GetSuggestedNextVersionNoAsync(id, cancellationToken);
                model.NewVersionPublishDate = DateTime.Today;
                model.NewVersionChangeSummary = null;
                ViewBag.RootNavigation = rootNavigation;
                ViewBag.ReturnUrl = NormalizeReturnUrl(returnUrl);
                ViewBag.CanManageCurrentDocument = true;
                await LoadFormOptionsAsync(rootNavigation, cancellationToken);
                ViewBag.SopParents = await _service.GetSopParentOptionsAsync(model.ParentInternalDocumentId, cancellationToken);
                return View(model);
            }
            catch
            {
                TempData["DocumentError"] = "找不到指定的公司文件。";
                return RedirectToAction(nameof(Index));
            }
        }

        [Authorize(Policy = "Documents.Documents.Edit")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            InternalDocumentEditDto model,
            IFormFile? uploadFile,
            string? returnUrl,
            CancellationToken cancellationToken)
        {
            model.Id = id;
            var rootNavigation = model.CategoryId.HasValue
                ? await _categoryService.GetRootNavigationByCategoryIdAsync(model.CategoryId.Value, cancellationToken)
                : await ResolveRootNavigationAsync(
                    model.RootCategoryId,
                    null,
                    model.DocumentType,
                    Request.Query["key"].ToString(),
                    cancellationToken);

            if (rootNavigation != null)
            {
                model.RootCategoryId = rootNavigation.Id;
                ViewBag.RootNavigation = rootNavigation;
            }
            ViewBag.ReturnUrl = NormalizeReturnUrl(returnUrl);

            var currentDocument = await _service.GetByIdAsync(id, cancellationToken);
            if (currentDocument == null
                || !GetManagementScope().CanManage(currentDocument.DocumentType, currentDocument.CategoryCode))
            {
                TempData["DocumentError"] = "目前角色不可編輯此公司文件。";
                return RedirectToAction(nameof(Details), new { id, returnUrl });
            }

            if (!await CanManageCategoryAsync(model.CategoryId, cancellationToken))
            {
                ModelState.AddModelError(nameof(model.CategoryId), "目前角色不可將文件移至此分類。");
            }

            ValidateInlineVersion(model, uploadFile, isRequired: false);

            if (!ModelState.IsValid)
            {
                await LoadFormOptionsAsync(rootNavigation, cancellationToken);
                ViewBag.SopParents = await _service.GetSopParentOptionsAsync(model.ParentInternalDocumentId, cancellationToken);
                return View(model);
            }

            try
            {
                model.UpdateCurrentApplicableVersion = model.DocumentType == InternalDocumentConstants.SopSupport && (uploadFile == null || uploadFile.Length == 0);
                await _service.UpdateAsync(model, GetUserId(), cancellationToken);
                if (uploadFile != null && uploadFile.Length > 0)
                {
                    await CreateInlineVersionAsync(id, model, uploadFile, cancellationToken);
                }

                rootNavigation = model.CategoryId.HasValue
                    ? await _categoryService.GetRootNavigationByCategoryIdAsync(model.CategoryId.Value, cancellationToken)
                    : rootNavigation;

                TempData["DocumentSuccess"] = uploadFile != null && uploadFile.Length > 0
                    ? "公司文件更新成功，新版本已建立並設為目前有效版本。"
                    : "公司文件更新成功。";
                return RedirectToAction(nameof(Details), new
                {
                    id,
                    key = rootNavigation?.NavigationKey,
                    returnUrl = NormalizeReturnUrl(returnUrl)
                });
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message.StartsWith("Documents.Sop", StringComparison.Ordinal) ? _messages.Text(ex.Message) : ex.Message);
                await LoadFormOptionsAsync(rootNavigation, cancellationToken);
                ViewBag.SopParents = await _service.GetSopParentOptionsAsync(model.ParentInternalDocumentId, cancellationToken);
                return View(model);
            }
        }

        [Authorize(Policy = "Documents.Documents.Delete")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var dto = await _service.GetByIdAsync(id, cancellationToken);
            if (dto == null)
            {
                TempData["DocumentError"] = "找不到指定的公司文件。";
                return RedirectToAction(nameof(Index));
            }

            if (dto.DocumentType == InternalDocumentConstants.SopSupport && !await _accessService.CanViewAsync(id, GetUserId(), cancellationToken)) return Forbid();
            ViewBag.RootNavigation = await _categoryService.GetRootNavigationByCategoryIdAsync(dto.CategoryId, cancellationToken);
            if (!GetManagementScope().CanManage(dto.DocumentType, dto.CategoryCode))
            {
                TempData["DocumentError"] = "目前角色不可封存此公司文件。";
                return RedirectToAction(nameof(Details), new { id });
            }

            ViewBag.CanManageCurrentDocument = true;
            return View(dto);
        }

        [Authorize(Policy = "Documents.Documents.Delete")]
        [HttpPost("{id:int}"), ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            var document = await _service.GetByIdAsync(id, cancellationToken);
            var rootNavigation = document == null
                ? null
                : await _categoryService.GetRootNavigationByCategoryIdAsync(document.CategoryId, cancellationToken);

            if (document == null
                || !GetManagementScope().CanManage(document.DocumentType, document.CategoryCode))
            {
                TempData["DocumentError"] = "目前角色不可封存此公司文件。";
                return RedirectToAction(nameof(Details), new { id });
            }

            try
            {
                await _service.DeleteAsync(id, GetUserId(), cancellationToken);
                TempData["DocumentSuccess"] = "公司文件已封存。";
                return RedirectToAction(nameof(Index), new
                {
                    RootCategoryId = rootNavigation?.Id,
                    key = rootNavigation?.NavigationKey
                });
            }
            catch (Exception ex)
            {
                TempData["DocumentError"] = ex.Message;
                return RedirectToAction(nameof(Delete), new
                {
                    id,
                    key = rootNavigation?.NavigationKey
                });
            }
        }

        [Authorize(Policy = "Documents.Documents.Download")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> DownloadCurrentVersion(int id, CancellationToken cancellationToken)
        {
            var document = await _service.GetByIdAsync(id, cancellationToken);
            var rootNavigation = document == null
                ? null
                : await _categoryService.GetRootNavigationByCategoryIdAsync(document.CategoryId, cancellationToken);

            var canDownload = await _accessService.CanDownloadAsync(id, GetUserId(), cancellationToken);
            if (!canDownload)
            {
                TempData["DocumentError"] = "您沒有下載此文件的權限，或文件目前不可下載。";
                return RedirectToAction(nameof(Details), new { id, key = rootNavigation?.NavigationKey });
            }

            var file = await _versionService.GetCurrentDownloadFileAsync(id, cancellationToken);
            if (file == null || !file.IsDownloadable)
            {
                TempData["DocumentError"] = "此文件尚未設定可下載的目前版本。";
                return RedirectToAction(nameof(Details), new { id, key = rootNavigation?.NavigationKey });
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

        [Authorize(Policy = "Documents.Documents.View")]
        [HttpGet]
        public async Task<IActionResult> SopVersionOptions(int parentId, int? retainedVersionId, CancellationToken cancellationToken)
        {
            var parent=await _service.GetByIdAsync(parentId, cancellationToken);
            if (parent == null || parent.DocumentType != InternalDocumentConstants.Sop || !await _accessService.CanViewAsync(parentId, GetUserId(), cancellationToken)) return Forbid();
            return Json((await _service.GetSopVersionOptionsAsync(parentId, retainedVersionId, cancellationToken)).Select(x => new {
                x.Id, displayName=x.DisplayName + " | " + _messages.Text("Documents.SopSupport.Status." + x.Status) }));
        }

        [Authorize(Policy = "Documents.Documents.Edit")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetSupportSortOrder(int id, int sortOrder, CancellationToken cancellationToken)
        {
            var doc=await _service.GetByIdAsync(id, cancellationToken);
            if (doc == null || doc.DocumentType != InternalDocumentConstants.SopSupport || !GetManagementScope().CanManage(doc.DocumentType, doc.CategoryCode)) return Forbid();
            await _service.SetSupportSortOrderAsync(id, sortOrder, GetUserId(), cancellationToken);
            return RedirectToAction(nameof(Details), new { id=doc.ParentInternalDocumentId });
        }

        private void ValidateInlineVersion(InternalDocumentEditDto model, IFormFile? uploadFile, bool isRequired)
        {
            var hasFile = uploadFile != null && uploadFile.Length > 0;
            if (isRequired && !hasFile)
            {
                ModelState.AddModelError("uploadFile", "請選擇第一個版本檔案。");
                return;
            }

            if (!hasFile)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(model.NewVersionNo))
            {
                ModelState.AddModelError(nameof(model.NewVersionNo), "請輸入版本號。");
            }

            if (!model.NewVersionPublishDate.HasValue)
            {
                ModelState.AddModelError(nameof(model.NewVersionPublishDate), "請選擇發布日期。");
            }
        }

        private async Task<int> CreateInlineVersionAsync(
            int documentId,
            InternalDocumentEditDto model,
            IFormFile uploadFile,
            CancellationToken cancellationToken, int? preparedFileMasterId = null)
        {
            return await GTec.Procurix.Web.Areas.Documents.Services.DocumentInitialUpload.CreateVersionAsync(
                _versionService, documentId, model, uploadFile, GetUserId(), cancellationToken, preparedFileMasterId);
        }

        private async Task LoadIndexOptionsAsync(
            InternalDocumentRootNavigationDto? rootNavigation,
            CancellationToken cancellationToken)
        {
            ViewBag.Categories = rootNavigation == null
                ? Array.Empty<InternalDocumentCategoryOptionDto>()
                : await _categoryService.GetOptionsByRootAsync(rootNavigation.Id, cancellationToken);
            ViewBag.Departments = await _service.GetDepartmentOptionsAsync(cancellationToken);
            ViewBag.Employees = await _service.GetEmployeeOptionsAsync(cancellationToken);
            ViewBag.IsoParentDocuments = await _service.GetIsoParentDocumentOptionsAsync(cancellationToken);
            ViewBag.InternalParentDocuments = await _service.GetInternalParentDocumentOptionsAsync(cancellationToken: cancellationToken);
            ViewBag.SopParents = await _service.GetSopParentOptionsAsync(cancellationToken: cancellationToken);
            ViewBag.SupportTypes = await _lookup.CodeListsAsync(new[] { InternalDocumentConstants.SopSupportType }, cancellationToken);
        }

        private async Task LoadFormOptionsAsync(
            InternalDocumentRootNavigationDto? rootNavigation,
            CancellationToken cancellationToken)
        {
            var managementScope = GetManagementScope();
            var categories = await _categoryService.GetOptionsAsync(null, cancellationToken);
            var rootCategories = await _categoryService.GetRootNavigationItemsAsync(cancellationToken);

            // 僅將目前角色可維護的文件類型與分類送到前端。
            ViewBag.Categories = categories
                .Where(x => managementScope.CanManage(x.DocumentType, x.CategoryCode))
                .ToList();
            ViewBag.RootCategories = rootCategories
                .Where(x => managementScope.CanManageRoot(x.DocumentType))
                .ToList();
            ViewBag.AllowedDocumentTypes = managementScope.AllowedDocumentTypes;
            ViewBag.ManagementScope = managementScope;
            ViewBag.Departments = await _service.GetDepartmentOptionsAsync(cancellationToken);
            ViewBag.Employees = await _service.GetEmployeeOptionsAsync(cancellationToken);
            ViewBag.IsoParentDocuments = await _service.GetIsoParentDocumentOptionsAsync(cancellationToken);
            ViewBag.InternalParentDocuments = await _service.GetInternalParentDocumentOptionsAsync(cancellationToken: cancellationToken);
            ViewBag.SopParents = await _service.GetSopParentOptionsAsync(cancellationToken: cancellationToken);
            ViewBag.SupportTypes = await _lookup.CodeListsAsync(new[] { InternalDocumentConstants.SopSupportType }, cancellationToken);
        }

        private async Task<InternalDocumentRootNavigationDto?> ResolveRootNavigationAsync(
            int? rootCategoryId,
            int? categoryId,
            string? documentType,
            string? navigationKey,
            CancellationToken cancellationToken)
        {
            if (rootCategoryId.HasValue)
            {
                var byRootId = await _categoryService.GetRootNavigationItemAsync(rootCategoryId.Value, cancellationToken);
                if (byRootId != null)
                {
                    return byRootId;
                }
            }

            if (InternalDocumentConstants.TryGetRootCategoryIdFromNavigationKey(navigationKey, out var rootIdFromKey))
            {
                var byKey = await _categoryService.GetRootNavigationItemAsync(rootIdFromKey, cancellationToken);
                if (byKey != null)
                {
                    return byKey;
                }
            }

            if (categoryId.HasValue)
            {
                var byCategory = await _categoryService.GetRootNavigationByCategoryIdAsync(categoryId.Value, cancellationToken);
                if (byCategory != null)
                {
                    return byCategory;
                }
            }

            var roots = await _categoryService.GetRootNavigationItemsAsync(cancellationToken);
            var normalizedType = string.IsNullOrWhiteSpace(documentType)
                ? InternalDocumentConstants.GetDocumentTypeFromNavigationKey(navigationKey)
                : documentType.Trim();

            return roots.FirstOrDefault(x => x.DocumentType.Equals(normalizedType, StringComparison.OrdinalIgnoreCase))
                ?? roots.FirstOrDefault();
        }

        private string? GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier);

        private InternalDocumentManagementScope GetManagementScope()
            => InternalDocumentManagementScope.FromPrincipal(User);

        private async Task<bool> CanManageCategoryAsync(
            int? categoryId,
            CancellationToken cancellationToken)
        {
            if (!categoryId.HasValue)
            {
                return false;
            }

            var category = await _categoryService.GetByIdAsync(categoryId.Value, cancellationToken);
            return category != null
                && GetManagementScope().CanManage(category.DocumentType, category.CategoryCode);
        }

        private string? NormalizeReturnUrl(string? returnUrl)
            => !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? returnUrl
                : null;
    }
}
