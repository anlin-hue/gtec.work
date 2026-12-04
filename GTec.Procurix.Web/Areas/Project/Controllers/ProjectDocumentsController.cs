using System.Security.Claims;
using GTec.Application.Common.Validation;
using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Domain.Authorization;
using GTec.Procurix.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace GTec.Procurix.Web.Areas.Project.Controllers;

[Area("Project")]
[Authorize]
[Route("Project/[controller]/[action]")]
public class ProjectDocumentsController : Controller
{
    private const long MaxUploadBytes = 50L * 1024L * 1024L;
    private readonly IProjectDocumentService _service;
    private readonly IProjectService _projectService;
    private readonly IIsoRecordDocumentService _isoRecordDocumentService;
    private readonly IIsoRecordDocumentDownloadService _isoRecordDocumentDownloadService;
    public ProjectDocumentsController(IProjectDocumentService service,IProjectService projectService,IIsoRecordDocumentService isoRecordDocumentService,IIsoRecordDocumentDownloadService isoRecordDocumentDownloadService)
    { _service=service;_projectService=projectService;_isoRecordDocumentService=isoRecordDocumentService;_isoRecordDocumentDownloadService=isoRecordDocumentDownloadService; }

    [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails,ProjectResourceType.Project,"projectId")]
    [HttpGet]
    public async Task<IActionResult> Index(int projectId,string? activeSection,CancellationToken ct)
    {
        if(projectId<=0)return RedirectToAction("Index","Projects",new{area="Project"});
        var project=await _projectService.GetByIdAsync(projectId,ct);if(project==null)return RedirectToAction("Index","Projects",new{area="Project"});
        ViewData["ActiveTab"]="PROJECT_DOCUMENTS";ViewBag.ProjectDetail=project;
        var files=await _service.GetListByProjectIdAsync(projectId,ct);
        var iso=await _isoRecordDocumentService.GetPagedListAsync(new IsoRecordDocumentListFilterDto{ProjectId=projectId,IsActive=true,PageIndex=1,PageSize=200,SortField="RecordDate",SortDirection="desc"},GetCurrentUserId(),ct);
        return View(new ProjectDocumentIndexDto{ProjectId=project.Id,ProjectNo=project.ProjectNo,ProjectNameCN=project.ProjectNameCN,ProjectDocuments=files,IsoRecordDocuments=iso,ActiveSection=string.IsNullOrWhiteSpace(activeSection)?"PROJECT_DOCUMENTS":activeSection.Trim()});
    }

    [ProjectPermission(ProjectPermissionCodes.ManageDocuments,ProjectResourceType.Project,"projectId")]
    [HttpGet]
    public async Task<IActionResult> Create(int projectId,string? documentCategory,CancellationToken ct)
    { var m=await _service.GetForCreateAsync(projectId,documentCategory,ct);await PrepareAsync(m.ProjectId,ct);return View(m); }

    [ProjectPermission(ProjectPermissionCodes.ManageDocuments,ProjectResourceType.Project,"model",PropertyName=nameof(ProjectDocumentEditDto.ProjectId))]
    [HttpPost,ValidateAntiForgeryToken,RequestSizeLimit(MaxUploadBytes)]
    public async Task<IActionResult> Create(ProjectDocumentEditDto model,IFormFile? uploadFile,CancellationToken ct)
    {
        ValidateInlineVersion(model,uploadFile,true);
        if(!ModelState.IsValid){await PrepareAsync(model.ProjectId,ct);return View(model);}
        try
        {
            var id=await _service.CreateAsync(model,GetCurrentUserId(),ct);
            try
            {
                await CreateInlineVersionAsync(id,model,uploadFile!,ct);
            }
            catch
            {
                await _service.DeleteDocumentAsync(id,GetCurrentUserId(),CancellationToken.None);
                throw;
            }
            TempData["ProjectSuccess"]="專案文件已建立，第一個有效版本與檔案已完成上傳。";
            return RedirectToAction(nameof(Details),new{id,projectId=model.ProjectId});
        }
        catch(Exception ex)
        {
            ModelState.AddModelError(string.Empty,ex.Message);
            await PrepareAsync(model.ProjectId,ct);
            return View(model);
        }
    }

    [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails,ProjectResourceType.Project,"projectId")]
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id,int? projectId,CancellationToken ct)
    { var m=await _service.GetDetailsAsync(id,ct);if(m==null)return NotFound();await PrepareAsync(m.ProjectId,ct);return View(m); }

    [ProjectPermission(ProjectPermissionCodes.ManageDocuments,ProjectResourceType.Project,"projectId")]
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Edit(int id,int projectId,CancellationToken ct)
    {
        var m=await _service.GetForEditAsync(id,ct);if(m==null)return NotFound();
        var next=await _service.GetForCreateVersionAsync(id,ct);
        m.NewVersionNo=next.VersionNo;
        m.NewVersionChangeSummary=null;
        await PrepareAsync(m.ProjectId,ct);return View(m);
    }

    [ProjectPermission(ProjectPermissionCodes.ManageDocuments,ProjectResourceType.Project,"model",PropertyName=nameof(ProjectDocumentEditDto.ProjectId))]
    [HttpPost,ValidateAntiForgeryToken,RequestSizeLimit(MaxUploadBytes)]
    public async Task<IActionResult> Edit(ProjectDocumentEditDto model,IFormFile? uploadFile,CancellationToken ct)
    {
        ValidateInlineVersion(model,uploadFile,false);
        if(!ModelState.IsValid){await PrepareAsync(model.ProjectId,ct);return View(model);}
        try
        {
            await _service.UpdateAsync(model,GetCurrentUserId(),ct);
            if(uploadFile!=null&&uploadFile.Length>0) await CreateInlineVersionAsync(model.Id,model,uploadFile,ct);
            TempData["ProjectSuccess"]=uploadFile!=null&&uploadFile.Length>0?"專案文件已更新，新版本已建立並設為目前有效版本。":"專案文件已更新。";
            return RedirectToAction(nameof(Details),new{id=model.Id,projectId=model.ProjectId});
        }
        catch(Exception ex)
        {
            ModelState.AddModelError(string.Empty,ex.Message);
            await PrepareAsync(model.ProjectId,ct);
            return View(model);
        }
    }

    [ProjectPermission(ProjectPermissionCodes.ManageDocuments,ProjectResourceType.Project,"projectId")]
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id,int projectId,CancellationToken ct)
    { await _service.DeleteDocumentAsync(id,GetCurrentUserId(),ct);TempData["ProjectSuccess"]="專案文件已停用。";return RedirectToAction(nameof(Index),new{projectId}); }

    [ProjectPermission(ProjectPermissionCodes.ManageDocuments,ProjectResourceType.Project,"projectId")]
    [HttpGet]
    public async Task<IActionResult> CreateVersion(int projectDocumentId,int projectId,CancellationToken ct)
    { var m=await _service.GetForCreateVersionAsync(projectDocumentId,ct);await PrepareAsync(m.ProjectId,ct);return View(m); }

    [ProjectPermission(ProjectPermissionCodes.ManageDocuments,ProjectResourceType.Project,"model",PropertyName=nameof(ProjectDocumentVersionEditDto.ProjectId))]
    [HttpPost,ValidateAntiForgeryToken,RequestSizeLimit(MaxUploadBytes)]
    public async Task<IActionResult> CreateVersion(ProjectDocumentVersionEditDto model,IFormFile? uploadFile,CancellationToken ct)
    {
        if(uploadFile==null||uploadFile.Length<=0)
        {
            ModelState.AddModelError("UploadFile","請選擇版本檔案。");
        }
        else
        {
            foreach(var error in FileUploadValidator.Validate(uploadFile.FileName,uploadFile.ContentType,uploadFile.Length,FileUploadValidationPolicy.ProjectDocument,"專案文件版本"))
            {
                ModelState.AddModelError("UploadFile",error);
            }
        }

        if(!ModelState.IsValid)
        {
            await PrepareAsync(model.ProjectId,ct);
            return View(model);
        }

        try
        {
            var id=await _service.CreateVersionAsync(model,GetCurrentUserId(),ct);
            await using var stream=uploadFile!.OpenReadStream();
            await _service.UploadVersionFileAsync(id,stream,uploadFile.FileName,uploadFile.ContentType,uploadFile.Length,GetCurrentUserId(),ct);
            TempData["ProjectSuccess"]="文件版本與版本檔案已建立。";
            return RedirectToAction(nameof(VersionDetails),new{id,projectId=model.ProjectId});
        }
        catch(Exception ex)
        {
            ModelState.AddModelError(string.Empty,ex.Message);
            await PrepareAsync(model.ProjectId,ct);
            return View(model);
        }
    }

    [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails,ProjectResourceType.Project,"projectId")]
    [HttpGet("{id:int}")]
    public async Task<IActionResult> VersionDetails(int id,int? projectId,CancellationToken ct)
    { var m=await _service.GetVersionDetailsAsync(id,ct);if(m==null)return NotFound();await PrepareAsync(m.ProjectId,ct);return View(m); }

    [ProjectPermission(ProjectPermissionCodes.ManageDocuments,ProjectResourceType.Project,"projectId")]
    [HttpPost,ValidateAntiForgeryToken,RequestSizeLimit(MaxUploadBytes)]
    public async Task<IActionResult> UploadVersionFile(int versionId,int projectId,IFormFile? uploadFile,string? replaceReason,CancellationToken ct)
    {
        if(uploadFile==null||uploadFile.Length<=0){TempData["ProjectError"]="請選擇版本檔案。";return RedirectToAction(nameof(VersionDetails),new{id=versionId,projectId});}
        foreach(var e in FileUploadValidator.Validate(uploadFile.FileName,uploadFile.ContentType,uploadFile.Length,FileUploadValidationPolicy.ProjectDocument,"專案文件版本")){TempData["ProjectError"]=e;return RedirectToAction(nameof(VersionDetails),new{id=versionId,projectId});}
        await using var stream=uploadFile.OpenReadStream();await _service.UploadVersionFileAsync(versionId,stream,uploadFile.FileName,uploadFile.ContentType,uploadFile.Length,GetCurrentUserId(),ct);TempData["ProjectSuccess"]="版本檔案已置換，版本號維持不變。";return RedirectToAction(nameof(VersionDetails),new{id=versionId,projectId});
    }

    [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails,ProjectResourceType.ProjectDocumentFile,"fileMasterId")]
    [HttpGet("{fileMasterId:int}")]
    public async Task<IActionResult> Download(int fileMasterId,CancellationToken ct)
    { var r=await _service.DownloadAsync(fileMasterId,GetCurrentUserId(),HttpContext.Connection.RemoteIpAddress?.ToString(),Request.Headers.UserAgent.ToString(),ct);return File(r.Content.ToArray(),r.ContentType,r.FileName); }

    [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails,ProjectResourceType.IsoRecordDocument,"id",ComparisonResourceType=ProjectResourceType.Project,ComparisonArgumentName="projectId")]
    [HttpGet("{id:int}")]
    public async Task<IActionResult> DownloadIsoRecord(int id,int projectId,int? versionId,CancellationToken ct)
    { var f=await _isoRecordDocumentDownloadService.DownloadAsync(id,versionId,GetCurrentUserId(),HttpContext.Connection.RemoteIpAddress?.ToString(),Request.Headers.UserAgent.ToString(),ct);f.File.Content.Position=0;return File(f.File.Content.ToArray(),f.File.ContentType,f.DownloadFileName); }

    private void ValidateInlineVersion(ProjectDocumentEditDto model,IFormFile? uploadFile,bool isRequired)
    {
        var hasFile=uploadFile!=null&&uploadFile.Length>0;
        if(isRequired&&!hasFile)
        {
            ModelState.AddModelError("uploadFile","請選擇第一個版本檔案。");
            return;
        }
        if(!hasFile)return;
        if(string.IsNullOrWhiteSpace(model.NewVersionNo))ModelState.AddModelError(nameof(model.NewVersionNo),"請輸入版本號。");
        foreach(var error in FileUploadValidator.Validate(uploadFile!.FileName,uploadFile.ContentType,uploadFile.Length,FileUploadValidationPolicy.ProjectDocument,"專案文件版本"))
            ModelState.AddModelError("uploadFile",error);
    }

    private async Task<int> CreateInlineVersionAsync(int projectDocumentId,ProjectDocumentEditDto model,IFormFile uploadFile,CancellationToken ct)
    {
        var version=new ProjectDocumentVersionEditDto
        {
            ProjectDocumentId=projectDocumentId,
            ProjectId=model.ProjectId,
            VersionNo=string.IsNullOrWhiteSpace(model.NewVersionNo)?"1.0":model.NewVersionNo.Trim(),
            ChangeSummary=string.IsNullOrWhiteSpace(model.NewVersionChangeSummary)?(model.Id>0?"新增版本":"建立初版"):model.NewVersionChangeSummary.Trim()
        };
        var versionId=await _service.CreateVersionAsync(version,GetCurrentUserId(),ct);
        await using var stream=uploadFile.OpenReadStream();
        await _service.UploadVersionFileAsync(versionId,stream,uploadFile.FileName,uploadFile.ContentType,uploadFile.Length,GetCurrentUserId(),ct);
        return versionId;
    }

    private async Task PrepareAsync(int projectId,CancellationToken ct)
    { ViewData["ActiveTab"]="PROJECT_DOCUMENTS";ViewBag.ProjectDetail=await _projectService.GetByIdAsync(projectId,ct);ViewBag.DocumentCategories=(await _service.GetDocumentCategoryOptionsAsync(ct)).Select(x=>new SelectListItem{Value=x.Code,Text=x.Name}).ToList(); }
    private string? GetCurrentUserId()=>User.FindFirstValue(ClaimTypes.NameIdentifier);
}
