using System.Security.Claims;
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
    public class ProjectPhotosController : Controller
    {
        private const long MaxSinglePhotoBytes = 20L * 1024L * 1024L;
        private const long MaxTotalUploadBytes = 300L * 1024L * 1024L;
        private const int MaxPhotoCount = 20;

        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".webp", ".gif", ".heic", ".heif"
        };

        private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "image/jpeg", "image/png", "image/webp", "image/gif", "image/heic", "image/heif"
        };

        private readonly IProjectPhotoService _projectPhotoService;
        private readonly IProjectPhotoAlbumService _projectPhotoAlbumService;
        private readonly IProjectService _projectService;

        public ProjectPhotosController(
            IProjectPhotoService projectPhotoService,
            IProjectPhotoAlbumService projectPhotoAlbumService,
            IProjectService projectService)
        {
            _projectPhotoService = projectPhotoService;
            _projectPhotoAlbumService = projectPhotoAlbumService;
            _projectService = projectService;
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> Index(int projectId, int? albumId, string? groupName, CancellationToken cancellationToken)
        {
            if (projectId <= 0)
            {
                TempData["ProjectError"] = "缺少專案識別碼。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            try
            {
                var model = await _projectPhotoService.GetIndexAsync(projectId, albumId, cancellationToken);
                var project = await _projectService.GetByIdAsync(projectId, cancellationToken);
                ViewData["ActiveTab"] = "PROJECT_PHOTOS";
                ViewBag.ProjectDetail = project;
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }
        }


        [ProjectPermission(ProjectPermissionCodes.ManagePhotos, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> CreateAlbum(int projectId, CancellationToken cancellationToken)
        {
            var project = await _projectService.GetByIdAsync(projectId, cancellationToken);
            if (project == null)
            {
                TempData["ProjectError"] = "找不到指定的專案資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            var model = new ProjectPhotoAlbumEditDto
            {
                ProjectId = project.Id,
                ProjectNo = project.ProjectNo ?? string.Empty,
                ProjectNameCN = project.ProjectNameCN ?? string.Empty,
                SortOrder = 0,
                IsActive = true
            };

            ViewData["ActiveTab"] = "PROJECT_PHOTOS";
            ViewBag.ProjectDetail = project;
            await PopulateAlbumCoverOptionsAsync(model.ProjectId, model.CoverProjectPhotoId, model.Id > 0 ? model.Id : null, cancellationToken);
            return View("EditAlbum", model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManagePhotos, ProjectResourceType.Project, "model", PropertyName = nameof(ProjectPhotoAlbumEditDto.ProjectId))]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateAlbum(ProjectPhotoAlbumEditDto model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                await RehydrateAlbumViewAsync(model, cancellationToken);
                return View("EditAlbum", model);
            }

            try
            {
                var id = await _projectPhotoAlbumService.CreateAsync(model, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "照片輯已建立。";
                return RedirectToAction(nameof(Index), new { projectId = model.ProjectId, albumId = id });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await RehydrateAlbumViewAsync(model, cancellationToken);
                return View("EditAlbum", model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManagePhotos, ProjectResourceType.ProjectPhotoAlbum, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> EditAlbum(int id, CancellationToken cancellationToken)
        {
            var model = await _projectPhotoAlbumService.GetForEditAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["ProjectError"] = "找不到指定的照片輯。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            await RehydrateAlbumViewAsync(model, cancellationToken);
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManagePhotos, ProjectResourceType.ProjectPhotoAlbum, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "model", ComparisonPropertyName = nameof(ProjectPhotoAlbumEditDto.ProjectId))]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditAlbum(int id, ProjectPhotoAlbumEditDto model, CancellationToken cancellationToken)
        {
            if (id != model.Id)
            {
                TempData["ProjectError"] = "照片輯識別碼不一致。";
                return RedirectToAction(nameof(Index), new { projectId = model.ProjectId });
            }

            if (!ModelState.IsValid)
            {
                await RehydrateAlbumViewAsync(model, cancellationToken);
                return View(model);
            }

            try
            {
                await _projectPhotoAlbumService.UpdateAsync(model, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "照片輯資料已更新。";
                return RedirectToAction(nameof(Index), new { projectId = model.ProjectId, albumId = model.Id });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await RehydrateAlbumViewAsync(model, cancellationToken);
                return View(model);
            }
        }


        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.ProjectPhotoAlbum, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> AlbumDetails(int id, CancellationToken cancellationToken)
        {
            var album = await _projectPhotoAlbumService.GetForEditAsync(id, cancellationToken);
            if (album == null)
            {
                TempData["ProjectError"] = "找不到指定的照片輯。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            try
            {
                var model = await _projectPhotoService.GetIndexAsync(album.ProjectId, album.Id, cancellationToken);
                var project = await _projectService.GetByIdAsync(album.ProjectId, cancellationToken);
                ViewData["ActiveTab"] = "PROJECT_PHOTOS";
                ViewBag.ProjectDetail = project;
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Index), new { projectId = album.ProjectId });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManagePhotos, ProjectResourceType.ProjectPhotoAlbum, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> DeleteAlbum(int id, CancellationToken cancellationToken)
        {
            var album = await _projectPhotoAlbumService.GetForEditAsync(id, cancellationToken);
            if (album == null)
            {
                TempData["ProjectError"] = "找不到指定的照片輯。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            try
            {
                var model = await _projectPhotoService.GetIndexAsync(album.ProjectId, album.Id, cancellationToken);
                var project = await _projectService.GetByIdAsync(album.ProjectId, cancellationToken);
                ViewData["ActiveTab"] = "PROJECT_PHOTOS";
                ViewBag.ProjectDetail = project;
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Index), new { projectId = album.ProjectId });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManagePhotos, ProjectResourceType.ProjectPhotoAlbum, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "projectId")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAlbum(int id, int projectId, CancellationToken cancellationToken)
        {
            try
            {
                await _projectPhotoAlbumService.DeleteAsync(projectId, id, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "照片輯已停用。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { projectId });
        }

        [ProjectPermission(ProjectPermissionCodes.ManagePhotos, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> Create(int projectId, string? photoCategory, int? albumId, string? groupName, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _projectPhotoService.GetForUploadAsync(projectId, photoCategory, albumId, cancellationToken);
                if (!string.IsNullOrWhiteSpace(groupName) && !albumId.HasValue)
                {
                    model.GroupName = groupName.Trim();
                    model.AlbumName = groupName.Trim();
                }

                var project = await _projectService.GetByIdAsync(projectId, cancellationToken);
                ViewData["ActiveTab"] = "PROJECT_PHOTOS";
                ViewBag.ProjectDetail = project;
                await PopulatePhotoCategoryViewDataAsync(cancellationToken);
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManagePhotos, ProjectResourceType.Project, "model", PropertyName = nameof(ProjectPhotoUploadDto.ProjectId))]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(MaxTotalUploadBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxTotalUploadBytes)]
        public async Task<IActionResult> Create(ProjectPhotoUploadDto model, List<IFormFile> uploadFiles, bool returnToGroupAfterCreate, CancellationToken cancellationToken)
        {
            ValidateUploadFiles(uploadFiles);

            if (!ModelState.IsValid)
            {
                await RehydrateCreateViewAsync(model, cancellationToken);
                return View(model);
            }

            var uploadFileDtos = new List<ProjectPhotoUploadFileDto>();

            try
            {
                foreach (var file in uploadFiles)
                {
                    var memoryStream = new MemoryStream();
                    await file.CopyToAsync(memoryStream, cancellationToken);
                    memoryStream.Position = 0;

                    uploadFileDtos.Add(new ProjectPhotoUploadFileDto
                    {
                        Content = memoryStream,
                        OriginalFileName = file.FileName,
                        ContentType = file.ContentType,
                        FileSizeBytes = file.Length
                    });
                }

                var createdIds = await _projectPhotoService.UploadManyAsync(
                    model,
                    uploadFileDtos,
                    GetCurrentUserId(),
                    cancellationToken);

                TempData["ProjectSuccess"] = returnToGroupAfterCreate
                    ? $"已新增 {createdIds.Count} 張照片。"
                    : $"已建立照片輯並上傳 {createdIds.Count} 張照片。";

                return RedirectToAction(nameof(Index), new
                {
                    projectId = model.ProjectId,
                    albumId = returnToGroupAfterCreate ? model.ProjectPhotoAlbumId : null
                });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await RehydrateCreateViewAsync(model, cancellationToken);
                return View(model);
            }
            finally
            {
                foreach (var file in uploadFileDtos)
                {
                    await file.Content.DisposeAsync();
                }
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.ProjectPhoto, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var photo = await _projectPhotoService.GetByIdAsync(id, cancellationToken);
            if (photo == null)
            {
                TempData["ProjectError"] = "找不到指定的專案照片。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            var project = await _projectService.GetByIdAsync(photo.ProjectId, cancellationToken);
            ViewData["ActiveTab"] = "PROJECT_PHOTOS";
            ViewBag.ProjectDetail = project;
            return View(photo);
        }

        [ProjectPermission(ProjectPermissionCodes.ManagePhotos, ProjectResourceType.ProjectPhoto, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            var model = await _projectPhotoService.GetForEditAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["ProjectError"] = "找不到指定的專案照片。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            var project = await _projectService.GetByIdAsync(model.ProjectId, cancellationToken);
            ViewData["ActiveTab"] = "PROJECT_PHOTOS";
            ViewBag.ProjectDetail = project;
            await PopulatePhotoCategoryViewDataAsync(cancellationToken);
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManagePhotos, ProjectResourceType.ProjectPhoto, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "model", ComparisonPropertyName = nameof(ProjectPhotoEditDto.ProjectId))]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ProjectPhotoEditDto model, CancellationToken cancellationToken)
        {
            if (id != model.Id)
            {
                TempData["ProjectError"] = "照片識別碼不一致。";
                return RedirectToAction(nameof(Index), new { projectId = model.ProjectId, albumId = model.ProjectPhotoAlbumId });
            }

            if (!ModelState.IsValid)
            {
                await RehydrateEditViewAsync(model, cancellationToken);
                return View(model);
            }

            try
            {
                await _projectPhotoService.UpdateAsync(model, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案照片資料已更新。";
                return RedirectToAction(nameof(Details), new { id = model.Id });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await RehydrateEditViewAsync(model, cancellationToken);
                return View(model);
            }
        }


        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.Project, "projectId")]
        [HttpGet("/Project/ProjectPhotos/Cover/{projectId:int}")]
        public async Task<IActionResult> Cover(int projectId, CancellationToken cancellationToken)
        {
            var file = await _projectPhotoService.TryDownloadProjectCoverAsync(
                projectId,
                GetCurrentUserId(),
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                Request.Headers.UserAgent.ToString(),
                cancellationToken);

            if (file == null)
            {
                return Redirect("/assets/media/avatars/blank.png");
            }

            Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
            Response.Headers.Pragma = "no-cache";
            Response.Headers.Expires = "0";

            return File(file.Content.ToArray(), file.ContentType);
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.ProjectPhoto, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Preview(int id, CancellationToken cancellationToken)
        {
            var file = await _projectPhotoService.TryDownloadAsync(
                id,
                GetCurrentUserId(),
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                Request.Headers.UserAgent.ToString(),
                cancellationToken);

            if (file == null)
            {
                return NotFound();
            }

            return File(file.Content.ToArray(), file.ContentType);
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.ProjectPhoto, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Download(int id, CancellationToken cancellationToken)
        {
            try
            {
                var file = await _projectPhotoService.DownloadAsync(
                    id,
                    GetCurrentUserId(),
                    HttpContext.Connection.RemoteIpAddress?.ToString(),
                    Request.Headers.UserAgent.ToString(),
                    cancellationToken);

                return File(file.Content.ToArray(), file.ContentType, file.FileName);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManagePhotos, ProjectResourceType.ProjectPhoto, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "projectId")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetCover(int projectId, int id, string? groupName, CancellationToken cancellationToken)
        {
            int? albumId = null;

            try
            {
                var photo = await _projectPhotoService.GetByIdAsync(id, cancellationToken);
                albumId = photo?.ProjectPhotoAlbumId;

                await _projectPhotoService.SetCoverAsync(projectId, id, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "已設定照片輯封面。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { projectId, albumId });
        }

        [ProjectPermission(ProjectPermissionCodes.ManagePhotos, ProjectResourceType.ProjectPhoto, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "projectId")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetProjectCover(int projectId, int id, string? groupName, CancellationToken cancellationToken)
        {
            int? albumId = null;

            try
            {
                var photo = await _projectPhotoService.GetByIdAsync(id, cancellationToken);
                albumId = photo?.ProjectPhotoAlbumId;

                await _projectPhotoService.SetProjectCoverAsync(projectId, id, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "已設定專案封面。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { projectId, albumId });
        }

        [ProjectPermission(ProjectPermissionCodes.ManagePhotos, ProjectResourceType.ProjectPhoto, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "projectId")]
        [HttpGet]
        public async Task<IActionResult> Delete(int projectId, int id, CancellationToken cancellationToken)
        {
            var photo = await _projectPhotoService.GetByIdAsync(id, cancellationToken);
            if (photo == null || photo.ProjectId != projectId)
            {
                TempData["ProjectError"] = "找不到指定的專案照片。";
                return RedirectToAction(nameof(Index), new { projectId });
            }

            var project = await _projectService.GetByIdAsync(projectId, cancellationToken);
            ViewData["ActiveTab"] = "PROJECT_PHOTOS";
            ViewBag.ProjectDetail = project;
            return View(photo);
        }

        [ProjectPermission(ProjectPermissionCodes.ManagePhotos, ProjectResourceType.ProjectPhoto, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "projectId")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int projectId, int id, CancellationToken cancellationToken)
        {
            int? albumId = null;

            try
            {
                var photo = await _projectPhotoService.GetByIdAsync(id, cancellationToken);
                albumId = photo?.ProjectPhotoAlbumId;

                await _projectPhotoService.DeleteAsync(projectId, id, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "專案照片已刪除。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { projectId, albumId });
        }

        private void ValidateUploadFiles(IReadOnlyList<IFormFile>? uploadFiles)
        {
            if (uploadFiles == null || uploadFiles.Count == 0)
            {
                ModelState.AddModelError("UploadFiles", "請至少選擇一張照片。");
                return;
            }

            if (uploadFiles.Count > MaxPhotoCount)
            {
                ModelState.AddModelError("UploadFiles", $"單次最多可上傳 {MaxPhotoCount} 張照片。");
            }

            var totalBytes = uploadFiles.Sum(x => x.Length);
            if (totalBytes > MaxTotalUploadBytes)
            {
                ModelState.AddModelError("UploadFiles", "單次上傳總容量不可超過 300 MB。");
            }

            foreach (var file in uploadFiles)
            {
                if (file.Length <= 0)
                {
                    ModelState.AddModelError("UploadFiles", $"{file.FileName} 檔案大小不可為 0。 ");
                    continue;
                }

                if (file.Length > MaxSinglePhotoBytes)
                {
                    ModelState.AddModelError("UploadFiles", $"{file.FileName} 超過單檔 20 MB 限制。");
                }

                var extension = Path.GetExtension(file.FileName);
                if (!AllowedExtensions.Contains(extension))
                {
                    ModelState.AddModelError("UploadFiles", $"{file.FileName} 格式不支援，僅允許 JPG、PNG、WebP、GIF、HEIC、HEIF。");
                }

                if (!string.IsNullOrWhiteSpace(file.ContentType) && !AllowedContentTypes.Contains(file.ContentType))
                {
                    ModelState.AddModelError("UploadFiles", $"{file.FileName} Content-Type 不支援：{file.ContentType}。");
                }
            }
        }


        private async Task RehydrateAlbumViewAsync(ProjectPhotoAlbumEditDto model, CancellationToken cancellationToken)
        {
            var project = await _projectService.GetByIdAsync(model.ProjectId, cancellationToken);
            if (project != null)
            {
                model.ProjectNo = project.ProjectNo ?? string.Empty;
                model.ProjectNameCN = project.ProjectNameCN ?? string.Empty;
                ViewBag.ProjectDetail = project;
            }

            await PopulateAlbumCoverOptionsAsync(model.ProjectId, model.CoverProjectPhotoId, model.Id > 0 ? model.Id : null, cancellationToken);
            ViewData["ActiveTab"] = "PROJECT_PHOTOS";
        }

        private async Task RehydrateCreateViewAsync(ProjectPhotoUploadDto model, CancellationToken cancellationToken)
        {
            var fallbackModel = await _projectPhotoService.GetForUploadAsync(model.ProjectId, model.PhotoCategory, model.ProjectPhotoAlbumId, cancellationToken);
            model.ProjectNo = fallbackModel.ProjectNo;
            model.ProjectNameCN = fallbackModel.ProjectNameCN;

            var project = await _projectService.GetByIdAsync(model.ProjectId, cancellationToken);
            ViewData["ActiveTab"] = "PROJECT_PHOTOS";
            ViewBag.ProjectDetail = project;
            await PopulatePhotoCategoryViewDataAsync(cancellationToken);
        }

        private async Task RehydrateEditViewAsync(ProjectPhotoEditDto model, CancellationToken cancellationToken)
        {
            var fallbackModel = await _projectPhotoService.GetForEditAsync(model.Id, cancellationToken);
            if (fallbackModel != null)
            {
                model.ProjectNo = fallbackModel.ProjectNo;
                model.ProjectNameCN = fallbackModel.ProjectNameCN;
            }

            var project = await _projectService.GetByIdAsync(model.ProjectId, cancellationToken);
            ViewData["ActiveTab"] = "PROJECT_PHOTOS";
            ViewBag.ProjectDetail = project;
            await PopulatePhotoCategoryViewDataAsync(cancellationToken);
        }

        private async Task PopulateAlbumCoverOptionsAsync(int projectId, int? selectedPhotoId, int? albumId, CancellationToken cancellationToken)
        {
            var photos = await _projectPhotoService.GetListByProjectIdAsync(projectId, cancellationToken);
            photos = photos
                .Where(x => !albumId.HasValue ||
                            x.ProjectPhotoAlbumId == albumId.Value ||
                            (selectedPhotoId.HasValue && x.Id == selectedPhotoId.Value))
                .OrderByDescending(x => selectedPhotoId.HasValue && x.Id == selectedPhotoId.Value)
                .ThenByDescending(x => x.IsCover)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.Title)
                .ToList();
            ViewBag.AlbumCoverPhotos = photos;
            var options = new List<SelectListItem>
            {
                new SelectListItem { Value = string.Empty, Text = "自動使用第一張照片", Selected = !selectedPhotoId.HasValue }
            };

            options.AddRange(photos
                .OrderBy(x => x.ProjectPhotoAlbumId)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.Title)
                .Select(x => new SelectListItem
                {
                    Value = x.Id.ToString(),
                    Text = $"{x.Title}｜{x.OriginalFileName}",
                    Selected = selectedPhotoId.HasValue && selectedPhotoId.Value == x.Id
                }));

            ViewBag.AlbumCoverPhotoOptions = options;
        }

        private async Task PopulatePhotoCategoryViewDataAsync(CancellationToken cancellationToken)
        {
            var options = await _projectPhotoService.GetPhotoCategoryOptionsAsync(cancellationToken);
            ViewBag.PhotoCategories = options
                .Where(x => !string.IsNullOrWhiteSpace(x.Code))
                .Select(x => new SelectListItem
                {
                    Value = x.Code,
                    Text = x.Name
                })
                .ToList();
        }

        private string? GetCurrentUserId()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier);
        }
    }
}
