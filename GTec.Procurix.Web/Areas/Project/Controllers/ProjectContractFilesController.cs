using System.Security.Claims;
using GTec.Application.Common.Validation;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

using GTec.Domain.Authorization;
using GTec.Procurix.Web.Authorization;
namespace GTec.Procurix.Web.Areas.Project.Controllers
{
    [Area("Project")]
    [Authorize]
    [Route("Project/[controller]/[action]")]
    public class ProjectContractFilesController : Controller
    {
        private const long MaxRequestBytes = 200L * 1024L * 1024L;

        private readonly IProjectContractFileService _projectContractFileService;
        private readonly IProjectContractService _projectContractService;
        private readonly IProjectBusinessAttachmentService _projectBusinessAttachmentService;

        public ProjectContractFilesController(
            IProjectContractFileService projectContractFileService,
            IProjectContractService projectContractService,
            IProjectBusinessAttachmentService projectBusinessAttachmentService)
        {
            _projectContractFileService = projectContractFileService;
            _projectContractService = projectContractService;
            _projectBusinessAttachmentService = projectBusinessAttachmentService;
        }

        [ProjectPermission(ProjectPermissionCodes.ViewContracts, ProjectResourceType.ProjectContract, "projectContractId")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "projectContractId")]
        [HttpGet]
        public async Task<IActionResult> Index(int projectContractId, CancellationToken cancellationToken)
        {
            var contract = await _projectContractService.GetByIdAsync(projectContractId, cancellationToken);
            if (contract == null)
            {
                TempData["ProjectError"] = "找不到指定的合約資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            ViewBag.ProjectContractId = contract.Id;
            ViewBag.ProjectId = contract.ProjectId;
            ViewBag.ContractNo = contract.ContractNo;
            ViewBag.ContractName = contract.ContractName;
            ViewBag.ContractTypeName = contract.ContractTypeName;

            var files = await _projectContractFileService.GetListByContractIdAsync(projectContractId, cancellationToken);
            return View(files);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractFiles, ProjectResourceType.ProjectContract, "projectContractId")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "projectContractId")]
        [HttpGet]
        public async Task<IActionResult> Create(int projectContractId, string? fileCategory, CancellationToken cancellationToken)
        {
            var model = await _projectContractFileService.GetForUploadAsync(projectContractId, fileCategory, cancellationToken);
            await PopulateFileCategoryViewDataAsync(cancellationToken);
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractFiles, ProjectResourceType.ProjectContract, "model", PropertyName = nameof(ProjectContractFileUploadDto.ProjectContractId))]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "model", PropertyName = nameof(ProjectContractFileUploadDto.ProjectContractId))]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(MaxRequestBytes)]
        public async Task<IActionResult> Create(ProjectContractFileUploadDto model, List<IFormFile>? uploadFiles, CancellationToken cancellationToken)
        {
            ValidateUploadFiles(uploadFiles);

            if (!ModelState.IsValid)
            {
                var fallbackModel = await _projectContractFileService.GetForUploadAsync(model.ProjectContractId, model.FileCategory, cancellationToken);
                model.ContractNo = fallbackModel.ContractNo;
                model.ContractName = fallbackModel.ContractName;
                await PopulateFileCategoryViewDataAsync(cancellationToken);
                return View(model);
            }

            try
            {
                foreach (var uploadFile in uploadFiles!)
                {
                    await using var stream = uploadFile.OpenReadStream();
                    var itemModel = new ProjectContractFileUploadDto
                    {
                        ProjectContractId = model.ProjectContractId,
                        ContractNo = model.ContractNo,
                        ContractName = model.ContractName,
                        FileCategory = model.FileCategory,
                        DisplayName = uploadFiles.Count == 1 ? model.DisplayName : null,
                        VersionNo = model.VersionNo,
                        Description = model.Description,
                        SortOrder = model.SortOrder
                    };
                    await _projectContractFileService.UploadAsync(itemModel, stream, uploadFile.FileName,
                        uploadFile.ContentType, uploadFile.Length, GetCurrentUserId(), GetCurrentEmployeeId(), cancellationToken);
                }

                TempData["ProjectSuccess"] = "合約附件已上傳。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                var fallbackModel = await _projectContractFileService.GetForUploadAsync(model.ProjectContractId, model.FileCategory, cancellationToken);
                model.ContractNo = fallbackModel.ContractNo;
                model.ContractName = fallbackModel.ContractName;
                await PopulateFileCategoryViewDataAsync(cancellationToken);
                return View(model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ViewContracts, ProjectResourceType.ProjectContractFile, "fileMasterId")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractFile, "fileMasterId")]
        [HttpGet("{fileMasterId:int}")]
        public async Task<IActionResult> Download(int fileMasterId, CancellationToken cancellationToken)
        {
            try
            {
                var result = await _projectContractFileService.DownloadAsync(
                    fileMasterId,
                    GetCurrentUserId(),
                    HttpContext.Connection.RemoteIpAddress?.ToString(),
                    Request.Headers.UserAgent.ToString(),
                    cancellationToken);

                return File(result.Content.ToArray(), result.ContentType, result.FileName);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractFiles, ProjectResourceType.ProjectContractFile, "fileMasterId", ComparisonResourceType = ProjectResourceType.ProjectContract, ComparisonArgumentName = "projectContractId")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractFile, "fileMasterId")]
        [HttpGet]
        public async Task<IActionResult> Delete(int projectContractId, int fileMasterId, CancellationToken cancellationToken)
        {
            var contract = await _projectContractService.GetByIdAsync(projectContractId, cancellationToken);
            if (contract == null)
            {
                TempData["ProjectError"] = "找不到指定的合約資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            var files = await _projectContractFileService.GetListByContractIdAsync(projectContractId, cancellationToken);
            var file = files.FirstOrDefault(x => x.FileMasterId == fileMasterId);
            if (file == null)
            {
                TempData["ProjectError"] = "找不到指定的合約附件。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = projectContractId });
            }

            return View(file);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractFiles, ProjectResourceType.ProjectContractFile, "fileMasterId", ComparisonResourceType = ProjectResourceType.ProjectContract, ComparisonArgumentName = "projectContractId")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractFile, "fileMasterId")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int projectContractId, int fileMasterId, CancellationToken cancellationToken)
        {
            try
            {
                await _projectContractFileService.DeleteAsync(
                    projectContractId,
                    fileMasterId,
                    GetCurrentUserId(),
                    GetCurrentEmployeeId(),
                    cancellationToken);

                TempData["ProjectSuccess"] = "合約附件已刪除。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = projectContractId });
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractFiles, ProjectResourceType.ProjectContract, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "id")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(200L * 1024L * 1024L)]
        public async Task<IActionResult> UploadAttachments(int id, string fileCategory, string? description, List<IFormFile>? files, CancellationToken cancellationToken)
        {
            try
            {
                if (files == null || files.Count == 0) throw new InvalidOperationException("請選擇至少一個附件。");
                var uploadItems = files.Where(x => x.Length > 0).Select(x => (Content: (Stream)x.OpenReadStream(), FileName: x.FileName, ContentType: (string?)x.ContentType, Length: x.Length)).ToList();
                try { await _projectBusinessAttachmentService.UploadManyAsync("PROJECT_CONTRACT", id, fileCategory, description, uploadItems, GetCurrentUserId(), cancellationToken); }
                finally { foreach (var item in uploadItems) await item.Content.DisposeAsync(); }
                TempData["ProjectSuccess"] = "合約附件已上傳。";
            }
            catch (Exception ex) { this.SetErrorMessage(ex); }
            return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id });
        }

        [ProjectPermission(ProjectPermissionCodes.ViewContracts, ProjectResourceType.ProjectContract, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "id")]
        [HttpGet]
        public async Task<IActionResult> DownloadAttachment(int id, int fileMasterId, CancellationToken cancellationToken)
        {
            try
            {
                var result = await _projectBusinessAttachmentService.DownloadAsync("PROJECT_CONTRACT", id, fileMasterId, GetCurrentUserId(), HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString(), cancellationToken);
                return File(result.Content.ToArray(), result.ContentType, result.FileName);
            }
            catch (Exception ex) { this.SetErrorMessage(ex); return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id }); }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractFiles, ProjectResourceType.ProjectContract, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "id")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAttachment(int id, int fileMasterId, CancellationToken cancellationToken)
        {
            try { await _projectBusinessAttachmentService.DeleteAsync("PROJECT_CONTRACT", id, fileMasterId, GetCurrentUserId(), cancellationToken); TempData["ProjectSuccess"] = "附件已刪除。"; }
            catch (Exception ex) { this.SetErrorMessage(ex); }
            return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id });
        }

        private async Task PopulateFileCategoryViewDataAsync(CancellationToken cancellationToken)
        {
            var options = await _projectContractFileService.GetFileCategoryOptionsAsync(cancellationToken);
            ViewBag.FileCategories = options
                .Where(x => !string.IsNullOrWhiteSpace(x.Code))
                .Select(x => new SelectListItem
                {
                    Value = x.Code,
                    Text = x.Name
                })
                .ToList();
        }

        private void ValidateUploadFiles(IReadOnlyList<IFormFile>? uploadFiles)
        {
            if (uploadFiles == null || uploadFiles.Count == 0 || uploadFiles.All(x => x.Length <= 0))
            {
                ModelState.AddModelError("UploadFiles", "請選擇至少一個合約附件。");
                return;
            }
            foreach (var uploadFile in uploadFiles.Where(x => x.Length > 0))
            {
                foreach (var error in FileUploadValidator.Validate(uploadFile.FileName, uploadFile.ContentType,
                             uploadFile.Length, FileUploadValidationPolicy.ProjectDocument, "合約附件"))
                    ModelState.AddModelError("UploadFiles", $"{uploadFile.FileName}：{error}");
            }
        }

        private string? GetCurrentUserId()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier);
        }

        private int? GetCurrentEmployeeId()
        {
            var raw = User.FindFirst("EmployeeID")?.Value
                      ?? User.FindFirst("EmployeeId")?.Value
                      ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            return int.TryParse(raw, out var employeeId) ? employeeId : null;
        }
    }
}
