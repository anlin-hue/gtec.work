using System.Security.Claims;
using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Iso.Controllers
{
    [Area("Iso")]
    [Authorize(Policy = "Iso.RecordDocuments.View")]
    //[Authorize]
    [Route("Iso/[controller]/[action]")]
    public class RecordArchivesController : Controller
    {
        private readonly IIsoRecordArchiveService _archiveService;
        private readonly IFileStorageAppService _fileStorageAppService;
        private readonly IIsoRecordAccessService _accessService;

        public RecordArchivesController(
            IIsoRecordArchiveService archiveService,
            IFileStorageAppService fileStorageAppService,
            IIsoRecordAccessService accessService)
        {
            _archiveService = archiveService;
            _fileStorageAppService = fileStorageAppService;
            _accessService = accessService;
        }

        [HttpGet]
        public async Task<IActionResult> Create(int? projectId, string? returnUrl, CancellationToken cancellationToken)
        {
            await LoadOptionsAsync(cancellationToken);
            var model = await _archiveService.GetForCreateAsync(cancellationToken);

            if (projectId.HasValue && projectId.Value > 0)
            {
                model.ProjectId = projectId.Value;
                model.ReferenceType = "Project";
                model.AccessLevel = "Project";
            }

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                model.ReturnUrl = returnUrl;
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(IsoRecordArchiveEditDto model, IFormFile? uploadFile, CancellationToken cancellationToken)
        {
            ValidateArchiveModel(model, uploadFile);

            if (ModelState.IsValid)
            {
                var access = await _accessService.GetCreateAccessAsync(model.SourceDocumentId, GetCurrentUserId(), cancellationToken);
                if (!access.CanCreate)
                {
                    ModelState.AddModelError(string.Empty, "你沒有使用此標準表單歸檔 ISO 記錄文件的權限。");
                }
            }

            if (!ModelState.IsValid)
            {
                await LoadOptionsAsync(cancellationToken);
                return View(model);
            }

            FileUploadResultDto? uploadedFile = null;

            try
            {
                await using var stream = uploadFile!.OpenReadStream();

                uploadedFile = await _fileStorageAppService.UploadAsync(new FileUploadRequestDto
                {
                    Content = stream,
                    OriginalFileName = uploadFile.FileName,
                    DisplayName = string.IsNullOrWhiteSpace(model.DisplayFileName) ? uploadFile.FileName : model.DisplayFileName,
                    ContentType = uploadFile.ContentType,
                    FileSizeBytes = uploadFile.Length,
                    Prefix = "iso/record-archives",
                    ModuleCode = "ISO",
                    ReferenceType = "IsoRecordDocument",
                    ReferenceId = string.IsNullOrWhiteSpace(model.ReferenceNo) ? "PENDING" : model.ReferenceNo.Trim(),
                    FileCategory = "ISO_RECORD_ARCHIVE",
                    VersionNo = model.VersionNo,
                    Description = model.RecordTitle,
                    SourceType = "UPLOAD",
                    AccessScope = model.AccessLevel,
                    IsPublic = model.AccessLevel == "Public",
                    IsDownloadable = true,
                    UserId = GetCurrentUserId()
                }, cancellationToken);

                model.FileMasterId = uploadedFile.FileMasterId;
                model.OriginalFileName = uploadedFile.OriginalFileName;
                if (string.IsNullOrWhiteSpace(model.DisplayFileName))
                {
                    model.DisplayFileName = uploadedFile.OriginalFileName;
                }

                var result = await _archiveService.ArchiveAsync(model, GetCurrentUserId(), cancellationToken);

                if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                {
                    TempData["ProjectSuccess"] = $"ISO 記錄文件已歸檔：{result.RecordNo}";
                    return LocalRedirect(model.ReturnUrl);
                }

                TempData["IsoRecordDocumentSuccess"] = $"ISO 記錄文件已歸檔：{result.RecordNo}";
                return RedirectToAction("Details", "RecordDocuments", new { area = "Iso", id = result.RecordDocumentId, key = "iso_record_02" });
            }
            catch (Exception ex)
            {
                if (uploadedFile != null && !string.IsNullOrWhiteSpace(uploadedFile.ObjectName))
                {
                    try
                    {
                        await _fileStorageAppService.DeleteAsync(uploadedFile.ObjectName, GetCurrentUserId(), CancellationToken.None);
                    }
                    catch
                    {
                        // 刪除孤兒檔案失敗時不覆蓋原始錯誤訊息。
                    }
                }

                this.AddFormError(ex);
                await LoadOptionsAsync(cancellationToken);
                return View(model);
            }
        }


        private void ValidateArchiveModel(IsoRecordArchiveEditDto model, IFormFile? uploadFile)
        {
            if (model.SourceDocumentId <= 0)
            {
                ModelState.AddModelError(nameof(model.SourceDocumentId), "請選擇來源標準表單。");
            }

            if (uploadFile == null || uploadFile.Length <= 0)
            {
                ModelState.AddModelError("UploadFile", "請上傳已填寫完成的 ISO 記錄文件。");
            }

            var referenceType = string.IsNullOrWhiteSpace(model.ReferenceType) ? "General" : model.ReferenceType.Trim();
            if (referenceType.Equals("Project", StringComparison.OrdinalIgnoreCase) && !model.ProjectId.HasValue)
            {
                ModelState.AddModelError(nameof(model.ProjectId), "關聯類型為專案時，請選擇歸屬專案。");
            }
            else if (referenceType.Equals("Department", StringComparison.OrdinalIgnoreCase) && model.OwnerDepartmentId <= 0)
            {
                ModelState.AddModelError(nameof(model.OwnerDepartmentId), "關聯類型為部門時，請選擇歸屬部門。");
            }
            else if ((referenceType.Equals("Employee", StringComparison.OrdinalIgnoreCase) || referenceType.Equals("HR", StringComparison.OrdinalIgnoreCase)) && !model.EmployeeId.HasValue)
            {
                ModelState.AddModelError(nameof(model.EmployeeId), "關聯類型為員工時，請選擇歸屬員工。");
            }
        }

        private async Task LoadOptionsAsync(CancellationToken cancellationToken)
        {
            ViewBag.SourceForms = await _archiveService.GetSourceFormOptionsAsync(cancellationToken);
            ViewBag.SourceVersions = await _archiveService.GetSourceVersionOptionsAsync(cancellationToken);
            ViewBag.Departments = await _archiveService.GetDepartmentOptionsAsync(cancellationToken);
            ViewBag.Projects = await _archiveService.GetProjectOptionsAsync(cancellationToken);
            ViewBag.Employees = await _archiveService.GetEmployeeOptionsAsync(cancellationToken);
        }

        private string? GetCurrentUserId()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier);
        }
    }
}
