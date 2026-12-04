using System.Diagnostics;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using GTec.Application.AgentTools;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.AgentTools.Models;
using GTec.Procurix.Web.Areas.AgentTools.Services;
using GTec.Procurix.Web.Authorization;
using GTec.Procurix.Web.Infrastructure.Pdf;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.AgentTools.Controllers;

[Area("AgentTools")]
[Authorize(Policy = VendorDiscoveryConstants.Permission)]
[Route("AgentTools/[controller]/[action]")]
public sealed class VendorDiscoveryController(IVendorDiscoveryService service, IVendorDiscoveryExportService exportService, ApplicationDbContext db,
    IAuthorizationService authorization, IProjectAuthorizationService projectAuthorization,
    IFileStorageAppService fileStorage, ICompanyRegistryLookupService registryLookup, VendorDiscoveryPdfGenerator pdfGenerator, VendorDiscoveryTutorialRuntime tutorialRuntime) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
    private string UserName => User.Identity?.Name ?? "使用者";

    [HttpGet]
    public async Task<IActionResult> Index(
        [FromQuery] VendorDiscoveryFilterDto filter,
        string? search,
        string? createdBy,
        string? level,
        DateTime? createdDateFrom,
        DateTime? createdDateTo,
        string? sortField,
        string? sortDirection,
        bool? excludeFailed,
        int pageIndex = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var manageAll=await CanManageAllAsync();
        // 清單會由 KTUI Switch 透過 fetch 更新；使用者離頁時瀏覽器會中止該 HTTP request。
        // 這些清單查詢很短，刻意不綁 RequestAborted，避免 EF Core/SqlClient 將正常離頁轉成 TaskCanceledException。
        var queryToken = CancellationToken.None;
        var settings=await service.GetSettingsAsync(queryToken);
        var excludeFailedResolved = excludeFailed ?? true;
        if (string.Equals(filter.Status, "ExcludeFailed", StringComparison.OrdinalIgnoreCase))
        {
            excludeFailedResolved = true;
            filter.Status = null;
        }
        else if (string.Equals(filter.Status, "Failed", StringComparison.OrdinalIgnoreCase))
        {
            // 明確查詢失敗案件時，不套用「排除失敗」。
            excludeFailedResolved = false;
        }
        filter.From ??= createdDateFrom;
        filter.To ??= createdDateTo;
        if (!filter.IsProjectLevel.HasValue && !string.IsNullOrWhiteSpace(level))
        {
            filter.IsProjectLevel = level.Trim().ToLowerInvariant() switch
            {
                "project" or "true" => true,
                "company" or "false" => false,
                _ => null
            };
        }
        if (filter.IsProjectLevel == false) filter.ProjectId = null;
        else if (filter.ProjectId.HasValue) filter.IsProjectLevel = true;

        IEnumerable<VendorDiscoverySearch> items=await service.GetListAsync(filter,manageAll,UserId,excludeFailedResolved,queryToken);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim();
            items = items.Where(x => x.SearchNo.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || x.RequirementName.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }
        if (manageAll && !string.IsNullOrWhiteSpace(createdBy))
        {
            var creator = createdBy.Trim();
            items = items.Where(x => x.CreatedById.Contains(creator, StringComparison.OrdinalIgnoreCase)
                || x.CreatedByName.Contains(creator, StringComparison.OrdinalIgnoreCase));
        }

        var normalizedSortField = sortField is "SearchNo" or "RequirementName" or "CreatedAt" ? sortField : "CreatedAt";
        var ascending = string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        items = (normalizedSortField, ascending) switch
        {
            ("SearchNo", true) => items.OrderBy(x => x.SearchNo),
            ("SearchNo", false) => items.OrderByDescending(x => x.SearchNo),
            ("RequirementName", true) => items.OrderBy(x => x.RequirementName),
            ("RequirementName", false) => items.OrderByDescending(x => x.RequirementName),
            ("CreatedAt", true) => items.OrderBy(x => x.CreatedAt),
            _ => items.OrderByDescending(x => x.CreatedAt)
        };
        var filteredItems = items.ToList();

        // Index 顯示建立人時，優先使用系統使用者顯示名稱；
        // VendorDiscoverySearch.CreatedByName 仍保留建立當下 Snapshot，不回寫歷史資料。
        var creatorIds = filteredItems
            .Select(x => x.CreatedById)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct()
            .ToList();

        if (creatorIds.Count > 0)
        {
            var creatorDisplayNames = await (
                from user in db.Users.AsNoTracking()
                join profile in db.UserProfiles.AsNoTracking()
                    on user.Id equals profile.UserId into profileJoin
                from profile in profileJoin.DefaultIfEmpty()
                join employee in db.Employees.AsNoTracking()
                    on profile.EmployeeId equals (int?)employee.Id into employeeJoin
                from employee in employeeJoin.DefaultIfEmpty()
                where creatorIds.Contains(user.Id)
                select new
                {
                    user.Id,
                    DisplayName = profile != null && profile.DisplayNameOverride != null && profile.DisplayNameOverride != ""
                        ? profile.DisplayNameOverride
                        : employee != null && employee.DisplayName != ""
                            ? employee.DisplayName
                            : user.Email ?? user.UserName ?? user.Id
                })
                .ToDictionaryAsync(x => x.Id, x => x.DisplayName, queryToken);

            foreach (var item in filteredItems)
            {
                if (creatorDisplayNames.TryGetValue(item.CreatedById, out var displayName)
                    && !string.IsNullOrWhiteSpace(displayName))
                {
                    item.CreatedByName = displayName;
                }
            }
        }

        var projectIds=filteredItems.Where(x=>x.ProjectId.HasValue).Select(x=>x.ProjectId!.Value).Distinct().ToList();
        var displays=await db.Projects.AsNoTracking().Where(x=>projectIds.Contains(x.Id)).ToDictionaryAsync(x=>x.Id,x=>x.ProjectNo+" "+x.ProjectNameCN,queryToken);
        pageIndex = Math.Max(1, pageIndex); pageSize = Math.Clamp(pageSize, 10, 100);
        var totalCount = filteredItems.Count;
        pageIndex = Math.Min(pageIndex, Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize)));
        var selectedProjectText = string.Empty;
        if (filter.ProjectId.HasValue && (manageAll || await CanUseProjectAsync(filter.ProjectId.Value, queryToken)))
        {
            selectedProjectText = await db.Projects.AsNoTracking()
                .Where(x => x.Id == filter.ProjectId.Value)
                .Select(x => x.ProjectNo + " " + x.ProjectNameCN)
                .FirstOrDefaultAsync(queryToken) ?? string.Empty;
        }

        ViewBag.SelectedProjectText = selectedProjectText;
        ViewBag.Search = search?.Trim() ?? string.Empty;
        ViewBag.CreatedBy = createdBy?.Trim() ?? string.Empty;
        ViewBag.Level = filter.IsProjectLevel == true ? "project" : filter.IsProjectLevel == false ? "company" : string.Empty;
        ViewBag.CreatedDateFrom = filter.From;
        ViewBag.CreatedDateTo = filter.To;
        ViewBag.SortField = normalizedSortField;
        ViewBag.SortDirection = ascending ? "asc" : "desc";
        await tutorialRuntime.RecordAsync(UserId, "IndexViewed", ct: queryToken);
        ViewData["TutorialExecutionContext"] = await tutorialRuntime.GetActiveContextAsync(UserId, queryToken);
        return View(new VendorDiscoveryIndexViewModel { Items=filteredItems.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToList(),Filter=filter,Projects=Array.Empty<SelectListItem>(),
            ProjectDisplays=displays,Enabled=settings.Enabled,CanManageAll=manageAll,ExcludeFailed=excludeFailedResolved,PageIndex=pageIndex,PageSize=pageSize,TotalCount=totalCount });
    }

    [HttpGet]
    public async Task<IActionResult> ProjectLookup(string? keyword, CancellationToken ct)
    {
        var manageAll = await CanManageAllAsync();
        var term = keyword?.Trim() ?? string.Empty;

        // Project Picker 不做空白預載；只有輸入關鍵字才查詢。
        if (string.IsNullOrWhiteSpace(term))
        {
            return Json(Array.Empty<object>());
        }

        var query = db.Projects.AsNoTracking()
            .Where(x => x.IsActive)
            .Where(x => x.ProjectNo.Contains(term) || x.ProjectNameCN.Contains(term));

        var candidates = await query
            .OrderByDescending(x => x.Year)
            .ThenBy(x => x.ProjectNo)
            .Select(x => new
            {
                x.Id,
                x.ProjectNo,
                x.ProjectNameCN
            })
            .Take(manageAll ? 20 : 100)
            .ToListAsync(ct);

        var result = new List<object>(20);
        foreach (var project in candidates)
        {
            if (!manageAll && !await CanUseProjectAsync(project.Id, ct))
            {
                continue;
            }

            result.Add(new
            {
                id = project.Id,
                text = project.ProjectNo + " " + project.ProjectNameCN
            });

            if (result.Count >= 20)
            {
                break;
            }
        }

        return Json(result);
    }

    [HttpGet]
    public async Task<IActionResult> CreatorLookup(string? keyword, CancellationToken ct)
    {
        if (!await CanManageAllAsync()) return Forbid();
        if (string.IsNullOrWhiteSpace(keyword)) return Json(Array.Empty<object>());

        var term = keyword.Trim();
        var creatorIds = await db.VendorDiscoverySearches.AsNoTracking()
            .Select(x => x.CreatedById)
            .Distinct()
            .ToListAsync(ct);

        var items = await (
            from user in db.Users.AsNoTracking()
            join profile in db.UserProfiles.AsNoTracking()
                on user.Id equals profile.UserId into profileJoin
            from profile in profileJoin.DefaultIfEmpty()
            join employee in db.Employees.AsNoTracking()
                on profile.EmployeeId equals (int?)employee.Id into employeeJoin
            from employee in employeeJoin.DefaultIfEmpty()
            where creatorIds.Contains(user.Id)
               && ((user.Email != null && user.Email.Contains(term))
                   || (user.UserName != null && user.UserName.Contains(term))
                   || (profile != null && profile.DisplayNameOverride != null && profile.DisplayNameOverride.Contains(term))
                   || (employee != null && employee.DisplayName.Contains(term)))
            orderby employee != null ? employee.DisplayName : profile != null ? profile.DisplayNameOverride : user.Email
            select new
            {
                id = user.Id,
                code = employee != null ? employee.EmployeeNo ?? string.Empty : string.Empty,
                text = profile != null && profile.DisplayNameOverride != null && profile.DisplayNameOverride != ""
                    ? profile.DisplayNameOverride
                    : employee != null && employee.DisplayName != ""
                        ? employee.DisplayName
                        : user.Email ?? user.UserName ?? user.Id,
                meta = "建立人"
            })
            .Take(20)
            .ToListAsync(ct);

        return Json(items);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        if(!(await service.GetSettingsAsync(ct)).Enabled){TempData["Error"]="系統目前未啟用供應商探索。";return RedirectToAction(nameof(Index));}
        var id=await service.CreateDraftAsync(new VendorDiscoveryEditDto{RequirementName="未命名需求",CandidateCount=10},UserId,await ResolveUserDisplayNameAsync(UserId,UserName,ct),ct);
        await tutorialRuntime.RecordAsync(UserId, "SearchCreated", searchId:id, ct:ct);
        return RedirectToAction(nameof(Edit),new{id});
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Edit(int id,CancellationToken ct)
    {
        var entity=await service.GetAsync(id,false,ct); if(entity==null)return NotFound(); if(!await CanAccessAsync(entity,ct))return Forbid();
        if(entity.Status=="Analyzing")return RedirectToAction(nameof(Details),new{id});
        var model=await service.GetEditAsync(id,ct) ?? throw new InvalidOperationException();
        await tutorialRuntime.RecordAsync(UserId, "EditViewed", searchId:id, ct:ct);
        ViewData["TutorialExecutionContext"] = await tutorialRuntime.GetActiveContextAsync(UserId, ct);
        return View(await BuildEditAsync(model,entity,ct));
    }

    [HttpPost("{id:int}"),ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id,[Bind(Prefix="Input")]VendorDiscoveryEditDto input,List<IFormFile>? pdfFiles,CancellationToken ct)
    {
        if(input.Id!=id)return BadRequest(); var entity=await service.GetAsync(id,false,ct); if(entity==null)return NotFound(); if(!await CanAccessAsync(entity,ct))return Forbid();
        if(input.ProjectId.HasValue&&!await CanUseProjectAsync(input.ProjectId.Value,ct))ModelState.AddModelError("Input.ProjectId","無權限關聯此專案。");
        if(input.Specifications.Count==0&&!string.IsNullOrWhiteSpace(input.RequirementDescription))input.Specifications=ParseSpecifications(input.RequirementDescription);
        if(!ModelState.IsValid){ViewData["TutorialExecutionContext"] = await tutorialRuntime.GetActiveContextAsync(UserId, ct);return View(await BuildEditAsync(input,entity,ct));}
        await service.UpdateDraftAsync(input,UserId,ct);
        if(pdfFiles?.Count>0)await UploadAndParseAsync(id,pdfFiles,ct);
        await tutorialRuntime.RecordAsync(UserId, "DraftSaved", searchId:id, ct:ct);
        TempData["Success"]="草稿已保存。"; return RedirectToAction(nameof(Edit),new{id});
    }

    [HttpPost("{id:int}"),ValidateAntiForgeryToken]
    public async Task<IActionResult> AutoSave(int id,[Bind(Prefix="Input")]VendorDiscoveryEditDto input,CancellationToken ct)
    {
        input.Id=id;
        if(string.IsNullOrWhiteSpace(input.RequirementName))return BadRequest(new{message="需求名稱尚未填寫。"});
        try{await service.UpdateDraftAsync(input,UserId,ct);await tutorialRuntime.RecordAsync(UserId,"DraftSaved",searchId:id,ct:ct);return Json(new{savedAt=DateTime.Now.ToString("HH:mm:ss")});}
        catch(Exception ex){return BadRequest(new{message=ex.Message});}
    }

    [HttpPost("{id:int}"),ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(int id,[Bind(Prefix="Input")]VendorDiscoveryEditDto input,List<IFormFile>? pdfFiles,CancellationToken ct)
    {
        try
        {
            input.Id=id;
            var tutorialBlockReason = await tutorialRuntime.GetExecutionBlockReasonAsync(UserId, id, ct);
            if (!string.IsNullOrWhiteSpace(tutorialBlockReason))
            {
                if (IsAjaxRequest()) return BadRequest(new { message = tutorialBlockReason });
                TempData["Error"] = tutorialBlockReason;
                return RedirectToAction(nameof(Edit), new { id });
            }
            if(input.Specifications.Count==0&&!string.IsNullOrWhiteSpace(input.RequirementDescription))input.Specifications=ParseSpecifications(input.RequirementDescription);
            await service.UpdateDraftAsync(input,UserId,ct);
            if(pdfFiles?.Count>0)await UploadAndParseAsync(id,pdfFiles,ct);
            var executionId=await service.StartAsync(id,UserId,await ResolveUserDisplayNameAsync(UserId,UserName,ct),await CanManageAllAsync(),ct);
            await tutorialRuntime.RecordAsync(UserId,"ExecutionStarted",searchId:id,executionId:executionId,ct:ct);
            if(IsAjaxRequest())return Json(new{success=true,searchId=id,executionId,detailsUrl=Url.Action(nameof(Details),new{id})});
            TempData["Success"]="已送出背景分析，可離開此頁。";
        }
        catch(Exception ex){if(IsAjaxRequest())return BadRequest(new{message=ex.Message});TempData["Error"]=ex.Message;return RedirectToAction(nameof(Edit),new{id});}
        return RedirectToAction(nameof(Details),new{id});
    }

    [HttpPost("{id:int}"),ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadPdf(int id,IFormFile? file,CancellationToken ct)
    {
        var entity=await service.GetAsync(id,false,ct);if(entity==null)return NotFound();if(!await CanAccessAsync(entity,ct))return Forbid();if(entity.Status=="Analyzing")return BadRequest(new{message="分析執行中不可上傳附件。"});
        if(file==null||file.Length==0)return BadRequest(new{message="請選擇 PDF 檔案。"});
        if(!string.Equals(Path.GetExtension(file.FileName),".pdf",StringComparison.OrdinalIgnoreCase))return BadRequest(new{message="只允許上傳 PDF 檔案。"});
        if(file.Length>50L*1024L*1024L)return BadRequest(new{message="單一 PDF 檔案不可超過 50 MB。"});
        await using(var probe=file.OpenReadStream())
        {
            var signature=new byte[5];
            var read=await probe.ReadAsync(signature.AsMemory(0,signature.Length),ct);
            if(read<5||signature[0]!=(byte)'%'||signature[1]!=(byte)'P'||signature[2]!=(byte)'D'||signature[3]!=(byte)'F'||signature[4]!=(byte)'-')return BadRequest(new{message="檔案內容不是有效的 PDF。"});
        }
        try
        {
            await UploadAndParseAsync(id,new[]{file},ct);
            var uploaded=await db.VendorDiscoveryFiles.AsNoTracking().Where(x=>x.SearchId==id).OrderByDescending(x=>x.Id).FirstAsync(ct);
            await tutorialRuntime.RecordAsync(UserId,"PdfUploaded",searchId:id,ct:ct);
            return Json(new{success=true,id=uploaded.Id,name=uploaded.OriginalFileName,size=file.Length,parserStatus=PdfParserStatus(uploaded.ParserResultJson)});
        }
        catch(Exception ex){return BadRequest(new{message=ex.Message});}
    }

    [HttpPost("{id:int}/{fileId:int}"),ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePdf(int id,int fileId,CancellationToken ct)
    {
        var entity=await service.GetAsync(id,false,ct);if(entity==null)return NotFound();if(!await CanAccessAsync(entity,ct))return Forbid();if(entity.Status=="Analyzing")return BadRequest(new{message="分析執行中不可刪除附件。"});
        var file=await db.VendorDiscoveryFiles.SingleOrDefaultAsync(x=>x.Id==fileId&&x.SearchId==id,ct);if(file==null)return NotFound();
        var objectName=await db.FileMasters.AsNoTracking().Where(x=>x.Id==file.FileMasterId).Select(x=>x.ObjectName).FirstOrDefaultAsync(ct);
        db.VendorDiscoveryFiles.Remove(file);await db.SaveChangesAsync(ct);if(!string.IsNullOrWhiteSpace(objectName))await fileStorage.DeleteAsync(objectName,UserId,ct);
        return Json(new{success=true});
    }

    [HttpPost("{id:int}/{fileId:int}"),ValidateAntiForgeryToken]
    public async Task<IActionResult> RetryPdfParser(int id,int fileId,CancellationToken ct)
    {
        var entity=await service.GetAsync(id,false,ct);if(entity==null)return NotFound();if(!await CanAccessAsync(entity,ct))return Forbid();if(entity.Status=="Analyzing")return BadRequest(new{message="分析執行中不可重新解析附件。"});
        var file=await db.VendorDiscoveryFiles.SingleOrDefaultAsync(x=>x.Id==fileId&&x.SearchId==id,ct);if(file==null)return NotFound();
        var objectName=await db.FileMasters.AsNoTracking().Where(x=>x.Id==file.FileMasterId).Select(x=>x.ObjectName).FirstOrDefaultAsync(ct);if(string.IsNullOrWhiteSpace(objectName))return BadRequest(new{message="找不到附件儲存位置。"});
        try{var download=await fileStorage.ReadAsync(objectName,ct);await using var content=download.Content;content.Position=0;var text=await ExtractPdfTextAsync(content,ct);file.ParserResultJson=JsonSerializer.Serialize(new{rawText=text});await db.SaveChangesAsync(ct);return Json(new{success=true,parserStatus=PdfParserStatus(file.ParserResultJson)});}
        catch(Exception ex){return BadRequest(new{message=ex.Message});}
    }

    [HttpPost("{id:int}"),ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id,CancellationToken ct){try{await service.CancelAsync(id,UserId,await CanManageAllAsync(),ct);if(IsAjaxRequest())return Json(new{success=true});TempData["Success"]="已提出取消要求。";}catch(Exception ex){if(IsAjaxRequest())return BadRequest(new{message=ex.Message});TempData["Error"]=ex.Message;}return RedirectToAction(nameof(Details),new{id});}
    [HttpPost("{id:int}"),ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id,CancellationToken ct){try{var fileIds=await db.VendorDiscoveryFiles.AsNoTracking().Where(x=>x.SearchId==id).Select(x=>x.FileMasterId).ToListAsync(ct);var objects=await db.FileMasters.AsNoTracking().Where(x=>fileIds.Contains(x.Id)).Select(x=>x.ObjectName).ToListAsync(ct);await service.DeleteDraftAsync(id,UserId,await CanManageAllAsync(),ct);foreach(var objectName in objects)await fileStorage.DeleteAsync(objectName,UserId,ct);TempData["Success"]="草稿已刪除；搜尋編號不會回收。";}catch(Exception ex){TempData["Error"]=ex.Message;}return RedirectToAction(nameof(Index));}
    [HttpGet]
    public async Task<IActionResult> ResearchPreview(int id, CancellationToken ct)
    {
        var search = await db.VendorDiscoverySearches.AsNoTracking()
            .Include(x => x.Specifications.Where(spec => spec.ExecutionId == null))
            .Include(x => x.Files)
            .SingleOrDefaultAsync(x => x.Id == id, ct);
        if (search == null) return NotFound();
        if (!await CanAccessAsync(search, ct)) return Forbid();

        string? projectDisplay = null;
        if (search.ProjectId.HasValue)
        {
            projectDisplay = await db.Projects.AsNoTracking()
                .Where(x => x.Id == search.ProjectId.Value)
                .Select(x => x.ProjectNo + " " + x.ProjectNameCN)
                .FirstOrDefaultAsync(ct);
        }

        return Json(new
        {
            id = search.Id, searchNo = search.SearchNo, requirementName = search.RequirementName,
            level = search.ProjectId.HasValue ? "專案層級" : "公司層級", project = projectDisplay,
            costCategory = search.CostCategory, requirementDescription = search.RequirementDescription, quantity = search.Quantity,
            serviceArea = search.ServiceArea, preferredBrands = search.PreferredBrands, exclusionConditions = search.ExclusionConditions,
            candidateCount = search.CandidateCount, allowOverseas = search.AllowOverseas, naturalLanguageInput = search.NaturalLanguageInput,
            specifications = search.Specifications.OrderBy(x => x.SortOrder).Select(x => new { type = x.Type, text = x.Specification }),
            files = search.Files.OrderBy(x => x.Id).Select(x => x.OriginalFileName)
        });
    }

    [HttpPost("{id:int}"),ValidateAntiForgeryToken]
    public async Task<IActionResult> Research(int id,CancellationToken ct)
    {
        try
        {
            var tutorialBlockReason = await tutorialRuntime.GetExecutionBlockReasonAsync(UserId, id, ct);
            if (!string.IsNullOrWhiteSpace(tutorialBlockReason))
            {
                if (IsAjaxRequest()) return BadRequest(new { message = tutorialBlockReason });
                TempData["Error"] = tutorialBlockReason;
                return RedirectToAction(nameof(Details), new { id });
            }

            var executionId=await service.StartAsync(id,UserId,await ResolveUserDisplayNameAsync(UserId,UserName,ct),await CanManageAllAsync(),ct);
            await tutorialRuntime.RecordAsync(UserId,"ExecutionStarted",searchId:id,executionId:executionId,ct:ct);
            if(IsAjaxRequest())return Json(new{success=true,searchId=id,executionId,detailsUrl=Url.Action(nameof(Details),new{id})});
            TempData["Success"]="已建立新的探索執行，前次結果與成本紀錄均予保留。";
        }
        catch(Exception ex)
        {
            if(IsAjaxRequest())return BadRequest(new{message=ex.Message});
            TempData["Error"]=ex.Message;
        }
        return RedirectToAction(nameof(Details),new{id});
    }

    [HttpPost("{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Clone(int id, CancellationToken ct)
    {
        try
        {
            var source = await service.GetAsync(id, tracking: false, cancellationToken: ct)
                ?? throw new KeyNotFoundException("找不到來源搜尋案件。");
            if (!await CanAccessAsync(source, ct)) return Forbid();

            var model = new VendorDiscoveryEditDto
            {
                RequirementName = source.RequirementName,
                CostCategory = source.CostCategory,
                RequirementDescription = source.RequirementDescription,
                Quantity = source.Quantity,
                ServiceArea = source.ServiceArea,
                PreferredBrands = source.PreferredBrands,
                ExclusionConditions = source.ExclusionConditions,
                CandidateCount = source.CandidateCount,
                AllowOverseas = source.AllowOverseas,
                ProjectId = source.ProjectId,
                NaturalLanguageInput = source.NaturalLanguageInput,
                ParserResultJson = source.ParserResultJson,
                ConfirmedSpecificationJson = source.ConfirmedSpecificationJson,
                IsParserResultManuallyModified = source.IsParserResultManuallyModified,
                Specifications = source.Specifications
                    .Where(x => x.ExecutionId == null)
                    .OrderBy(x => x.SortOrder)
                    .Select(x => new VendorDiscoverySpecificationDto
                    {
                        Specification = x.Specification,
                        Type = x.Type,
                        SortOrder = x.SortOrder,
                        IsManuallyModified = x.IsManuallyModified
                    })
                    .ToList()
            };

            var displayName = await ResolveUserDisplayNameAsync(UserId, UserName, ct);
            var newId = await service.CreateDraftAsync(model, UserId, displayName, ct);

            var clone = await db.VendorDiscoverySearches.FirstAsync(x => x.Id == newId, ct);
            clone.ParentSearchId = source.Id;
            foreach (var file in source.Files.OrderBy(x => x.Id))
            {
                db.VendorDiscoveryFiles.Add(new VendorDiscoveryFile
                {
                    SearchId = newId,
                    FileMasterId = file.FileMasterId,
                    OriginalFileName = file.OriginalFileName,
                    ParserResultJson = file.ParserResultJson,
                    CreatedAt = DateTime.UtcNow
                });
            }
            await db.SaveChangesAsync(ct);
            await tutorialRuntime.RecordAsync(UserId,"CloneCreated",searchId:id,ct:ct);

            TempData["Success"] = "已複製為新的搜尋草稿，可調整條件後再執行。";
            return RedirectToAction(nameof(Edit), new { id = newId });
        }
        catch (Exception ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Details), new { id });
        }
    }

    [HttpGet]
    public async Task<IActionResult> ExecutionStatus(int executionId,CancellationToken ct)
    {
        var execution=await db.VendorDiscoveryExecutions.AsNoTracking().Include(x=>x.Search).Include(x=>x.Candidates).Include(x=>x.ProviderExecutions)
            .SingleOrDefaultAsync(x=>x.Id==executionId,ct);if(execution==null)return NotFound();if(!await CanAccessAsync(execution.Search,ct))return Forbid();
        var startedAtUtc = DateTime.SpecifyKind(execution.StartedAt, DateTimeKind.Utc);
        var completedAtUtc = execution.CompletedAt.HasValue
            ? DateTime.SpecifyKind(execution.CompletedAt.Value, DateTimeKind.Utc)
            : (DateTime?)null;
        var responseReceivedAtUtc = execution.ResponseReceivedAt.HasValue
            ? DateTime.SpecifyKind(execution.ResponseReceivedAt.Value, DateTimeKind.Utc)
            : (DateTime?)null;
        var endedAt = completedAtUtc ?? DateTime.UtcNow;
        var elapsedMilliseconds = Math.Max(0, (long)(endedAt - startedAtUtc).TotalMilliseconds);
        await tutorialRuntime.RecordAsync(UserId,"DetailsViewed",searchId:execution.SearchId,executionId:execution.Id,ct:ct);
        return Json(new{executionId=execution.Id,searchId=execution.SearchId,searchNo=execution.Search.SearchNo,sequenceNo=execution.SequenceNo,
            status=execution.Status,stage=execution.CurrentStage,progress=execution.ProgressPercent,provider=execution.Provider,model=execution.DeepSeekModel,
            startedAt=startedAtUtc.ToString("O"),completedAt=completedAtUtc?.ToString("O"),elapsedMilliseconds,inputTokens=execution.InputTokens,outputTokens=execution.OutputTokens,totalApiCost=execution.TotalApiCost,
            httpStatus=execution.HttpStatusCode,contentType=execution.ResponseContentType,receivedAt=responseReceivedAtUtc?.ToString("O"),parserStatus=execution.ParserStatus,parserError=execution.ParserError,
            failure=execution.FailureMessage,hasPartialErrors=execution.HasPartialErrors,hasRawResponse=!string.IsNullOrWhiteSpace(execution.RawResponse),
            canReparse=execution.ParserStatus=="Failed"&&!string.IsNullOrWhiteSpace(execution.RawResponse)&&execution.HttpStatusCode is >=200 and <300,
            candidateCount=execution.Candidates.Count,recommendedCount=execution.Candidates.Count(x=>x.ResultSection=="Recommended"),
            partialCount=execution.Candidates.Count(x=>x.ResultSection=="Partial"),pendingCount=execution.Candidates.Count(x=>x.ResultSection=="PendingVerification"),
            providerExecutions=execution.ProviderExecutions.OrderBy(x=>x.StartedAt).ThenBy(x=>x.Id).Select(x=>new{
                sourceCode=x.SourceCode,sourceName=x.SourceName,adapter=x.Adapter,status=x.Status,message=x.Message,aiProvider=x.AiProvider,aiModel=x.AiModel,
                httpStatus=x.HttpStatusCode,candidateCount=x.CandidateCount,durationMs=x.DurationMs,startedAt=DateTime.SpecifyKind(x.StartedAt,DateTimeKind.Utc).ToString("O"),completedAt=DateTime.SpecifyKind(x.CompletedAt,DateTimeKind.Utc).ToString("O")
            }).ToList(),
            detailsUrl=Url.Action(nameof(Details),new{id=execution.SearchId})});
    }

    [HttpGet]
    public async Task<IActionResult> ExecutionRawResponse(int executionId,CancellationToken ct)
    {
        var execution=await db.VendorDiscoveryExecutions.AsNoTracking().Include(x=>x.Search).SingleOrDefaultAsync(x=>x.Id==executionId,ct);
        if(execution==null)return NotFound();if(!await CanAccessAsync(execution.Search,ct))return Forbid();if(string.IsNullOrWhiteSpace(execution.RawResponse))return NotFound();
        return Content(execution.RawResponse,"text/plain",Encoding.UTF8);
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> ReparseExecution(int executionId,CancellationToken ct)
    {
        try{await service.RequestReparseAsync(executionId,UserId,await CanManageAllAsync(),ct);return Json(new{success=true,executionId});}
        catch(Exception ex){return BadRequest(new{message=ex.Message});}
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id,CancellationToken ct)
    {
        var search=await service.GetAsync(id,false,ct);
        if(search==null)return NotFound();
        if(!await CanAccessAsync(search,ct))return Forbid();

        var allCandidates = await db.VendorDiscoveryCandidates.AsNoTracking()
            .Where(x => x.SearchId == id && x.ExecutionId.HasValue)
            .Include(x => x.Score)
            .Include(x => x.Evidence)
            .Include(x => x.DecisionAudits)
            .OrderBy(x => x.ExecutionId)
            .ThenBy(x => x.Rank)
            .ToListAsync(ct);

        // 舊人工決策紀錄可能曾將登入 Email 存入 ChangedByName；歷史總覽同樣以 UserId 解析顯示名稱。
        var actorIds = allCandidates
            .SelectMany(x => x.DecisionAudits)
            .Where(x => !string.IsNullOrWhiteSpace(x.ChangedById))
            .Select(x => x.ChangedById)
            .Distinct()
            .ToList();
        var actorNames = await ResolveUserDisplayNamesAsync(actorIds, ct);
        foreach (var audit in allCandidates.SelectMany(x => x.DecisionAudits))
            if (actorNames.TryGetValue(audit.ChangedById, out var changedName)) audit.ChangedByName = changedName;

        var vendorIds = allCandidates.Where(x => x.VendorId.HasValue).Select(x => x.VendorId!.Value).Distinct().ToList();
        var existingVendorCodes = vendorIds.Count == 0
            ? new Dictionary<int, string>()
            : await db.Vendors.AsNoTracking().Where(x => vendorIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.VendorCode ?? string.Empty, ct);

        var project=search.ProjectId.HasValue?await db.Projects.AsNoTracking().Where(x=>x.Id==search.ProjectId).Select(x=>x.ProjectNo+" "+x.ProjectNameCN).FirstOrDefaultAsync(ct):null;
        await tutorialRuntime.RecordAsync(UserId,"DetailsViewed",searchId:id,executionId:search.CurrentExecutionId,ct:ct);
        ViewData["TutorialExecutionContext"] = await tutorialRuntime.GetActiveContextAsync(UserId, ct);
        return View(new VendorDiscoveryDetailsViewModel
        {
            Search=search,
            AllCandidates=allCandidates,
            ProjectDisplay=project,
            CanManageAll=await CanManageAllAsync(),
            ExistingVendorCodes=existingVendorCodes
        });
    }

    [HttpGet("{candidateId:int}")]
    public async Task<IActionResult> CandidateDetails(int candidateId, CancellationToken ct)
    {
        var candidate = await db.VendorDiscoveryCandidates.AsNoTracking()
            .Include(x => x.Search).ThenInclude(x => x.Executions)
            .Include(x => x.Execution)
            .Include(x => x.Score)
            .Include(x => x.SpecificationMatches).ThenInclude(x => x.Specification)
            .Include(x => x.Evidence)
            .Include(x => x.DecisionAudits)
            .Include(x => x.RegistrySnapshots)
            .Include(x => x.Sources)
            .SingleOrDefaultAsync(x => x.Id == candidateId, ct);
        if (candidate == null) return NotFound();
        if (!await CanAccessAsync(candidate.Search, ct)) return Forbid();
        if (candidate.Execution == null) return NotFound();

        var vendorId = candidate.ConvertedVendorId ?? candidate.VendorId;
        var linkedVendor = vendorId.HasValue ? await db.Vendors.AsNoTracking().SingleOrDefaultAsync(x => x.Id == vendorId.Value, ct) : null;

        // 舊 Snapshot/Audit 可能曾把登入 Email 存進 Name 欄；畫面一律依 UserId 即時轉成系統顯示名稱。
        var actorIds = candidate.RegistrySnapshots.Where(x => !string.IsNullOrWhiteSpace(x.ConfirmedById)).Select(x => x.ConfirmedById!)
            .Concat(candidate.DecisionAudits.Where(x => !string.IsNullOrWhiteSpace(x.ChangedById)).Select(x => x.ChangedById))
            .Distinct().ToList();
        var actorNames = await ResolveUserDisplayNamesAsync(actorIds, ct);
        foreach (var snapshot in candidate.RegistrySnapshots)
            if (!string.IsNullOrWhiteSpace(snapshot.ConfirmedById) && actorNames.TryGetValue(snapshot.ConfirmedById, out var confirmedName)) snapshot.ConfirmedByName = confirmedName;
        foreach (var audit in candidate.DecisionAudits)
            if (actorNames.TryGetValue(audit.ChangedById, out var changedName)) audit.ChangedByName = changedName;

        var latest = candidate.RegistrySnapshots.OrderByDescending(x => x.RetrievedAt).ThenByDescending(x => x.Id).FirstOrDefault();
        VendorDiscoverySettings? weights = null;
        try { weights = JsonSerializer.Deserialize<VendorDiscoverySettings>(candidate.Execution.SettingsSnapshotJson); } catch (JsonException) { }

        var candidateNavigation = await db.VendorDiscoveryCandidates.AsNoTracking()
            .Where(x => x.ExecutionId == candidate.ExecutionId)
            .OrderBy(x => x.Rank)
            .ThenBy(x => x.Id)
            .Select(x => x.Id)
            .ToListAsync(ct);
        var candidateIndex = candidateNavigation.IndexOf(candidate.Id);
        await tutorialRuntime.RecordAsync(UserId,"CandidateViewed",searchId:candidate.SearchId,candidateId:candidate.Id,executionId:candidate.ExecutionId,ct:ct);
        ViewData["TutorialExecutionContext"] = await tutorialRuntime.GetActiveContextAsync(UserId, ct);

        return View(new VendorDiscoveryCandidateDetailsViewModel
        {
            Candidate = candidate,
            Search = candidate.Search,
            Execution = candidate.Execution,
            WeightSnapshot = weights,
            LinkedVendor = linkedVendor,
            LatestRegistrySnapshot = latest,
            RegistrySnapshots = candidate.RegistrySnapshots.OrderByDescending(x => x.RetrievedAt).ThenByDescending(x => x.Id).ToList(),
            RegistryComparisons = latest == null ? Array.Empty<RegistryFieldComparisonViewModel>() : BuildRegistryComparisons(candidate, latest),
            CandidateIndex = candidateIndex >= 0 ? candidateIndex + 1 : 1,
            CandidateCount = candidateNavigation.Count,
            PreviousCandidateId = candidateIndex > 0 ? candidateNavigation[candidateIndex - 1] : null,
            NextCandidateId = candidateIndex >= 0 && candidateIndex < candidateNavigation.Count - 1 ? candidateNavigation[candidateIndex + 1] : null
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> LookupRegistry(int candidateId, CancellationToken ct)
    {
        var candidate = await db.VendorDiscoveryCandidates.Include(x => x.Search).SingleOrDefaultAsync(x => x.Id == candidateId, ct);
        if (candidate == null) return NotFound();
        if (!await CanAccessAsync(candidate.Search, ct)) return Forbid();
        if (!candidate.ExecutionId.HasValue) { TempData["Error"] = "候選供應商沒有可對應的探索執行。"; return RedirectToAction(nameof(CandidateDetails), new { candidateId }); }

        var result = await registryLookup.LookupAsync(
            candidate.TaxId,
            candidate.FullName ?? candidate.ShortName ?? candidate.AgentOriginalName,
            ct);
        var (verificationStatus, matchScore, matchReason) = VerifyRegistry(candidate, result);
        db.VendorDiscoveryCandidateRegistrySnapshots.Add(new()
        {
            CandidateId = candidate.Id, ExecutionId = candidate.ExecutionId.Value,
            SourceType = result.SourceType, SourceName = result.SourceName, SourceUrl = result.SourceUrl,
            BusinessNo = result.BusinessNo, RegisteredName = result.RegisteredName, CompanyStatus = result.CompanyStatus, CompanyType = result.CompanyType,
            ResponsiblePerson = result.ResponsiblePerson, RegisteredAddress = result.RegisteredAddress,
            CapitalAmount = result.CapitalAmount, PaidInCapitalAmount = result.PaidInCapitalAmount,
            EstablishmentDate = result.EstablishmentDate, LastApprovedDate = result.LastApprovedDate,
            VerificationStatus = verificationStatus, MatchScore = matchScore, MatchReason = result.ErrorMessage ?? matchReason,
            RetrievedAt = DateTime.UtcNow, RawResponse = result.RawResponse, CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await tutorialRuntime.RecordAsync(UserId,"RegistryLookedUp",searchId:candidate.SearchId,candidateId:candidate.Id,executionId:candidate.ExecutionId,ct:ct);
        TempData[verificationStatus == "Error" ? "Error" : "Success"] = verificationStatus == "Error"
            ? $"公司登記資料調閱失敗：{result.ErrorMessage ?? matchReason}"
            : verificationStatus == "NotFound"
                ? "公司登記公開資料查無符合資料，已保留查詢紀錄。"
                : "公司登記資料調閱完成。";
        return RedirectToAction(nameof(CandidateDetails), new { candidateId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmRegistrySnapshot(int candidateId, int snapshotId, CancellationToken ct)
    {
        var snapshot = await db.VendorDiscoveryCandidateRegistrySnapshots.Include(x => x.Candidate).ThenInclude(x => x.Search)
            .SingleOrDefaultAsync(x => x.Id == snapshotId && x.CandidateId == candidateId, ct);
        if (snapshot == null) return NotFound();
        if (!await CanAccessAsync(snapshot.Candidate.Search, ct)) return Forbid();
        if (snapshot.VerificationStatus is "Error" or "NotFound") { TempData["Error"] = "失敗或查無資料的 Snapshot 不可確認為正式主檔依據。"; return RedirectToAction(nameof(CandidateDetails), new { candidateId }); }
        snapshot.IsHumanConfirmed = true; snapshot.ConfirmedById = UserId; snapshot.ConfirmedByName = await ResolveUserDisplayNameAsync(UserId, UserName, ct); snapshot.ConfirmedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await tutorialRuntime.RecordAsync(UserId,"RegistryConfirmed",searchId:snapshot.Candidate.SearchId,candidateId:candidateId,executionId:snapshot.ExecutionId,ct:ct);
        TempData["Success"] = "已確認此公司登記 Snapshot，可作為 Vendor 建立資料依據。";
        return RedirectToAction(nameof(CandidateDetails), new { candidateId });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> CandidatePdf(int id, int candidateId, CancellationToken ct)
    {
        var model = await exportService.GetAsync(id, new[] { candidateId }, await CanManageAllAsync(), UserId, ct);
        var pdf = pdfGenerator.GenerateCandidate(model);
        return File(pdf, "application/pdf", $"{model.SearchNo}_Candidate_{model.Candidates[0].Id}_調查報告.pdf");
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> ComparisonPdf(int id, [FromQuery] int[] candidateIds, CancellationToken ct)
    {
        if (candidateIds.Distinct().Count() is < 2 or > 5) return BadRequest("候選供應商比較必須選擇 2～5 家。");
        var model = await exportService.GetAsync(id, candidateIds, await CanManageAllAsync(), UserId, ct);
        var pdf = pdfGenerator.GenerateComparison(model);
        await tutorialRuntime.RecordAsync(UserId,"ComparisonExported",searchId:id,ct:ct);
        return File(pdf, "application/pdf", $"{model.SearchNo}_候選供應商比較.pdf");
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> ComparisonExcel(int id, [FromQuery] int[] candidateIds, CancellationToken ct)
    {
        if (candidateIds.Distinct().Count() is < 2 or > 5) return BadRequest("候選供應商比較必須選擇 2～5 家。");
        var model = await exportService.GetAsync(id, candidateIds, await CanManageAllAsync(), UserId, ct);
        await tutorialRuntime.RecordAsync(UserId,"ComparisonExported",searchId:id,ct:ct);
        return File(exportService.BuildExcel(model), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{model.SearchNo}_候選供應商比較.xlsx");
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Decision(int candidateId,string status,string? note,CancellationToken ct)
    {
        var search=await db.VendorDiscoveryCandidates.AsNoTracking().Where(x=>x.Id==candidateId).Select(x=>x.Search).SingleOrDefaultAsync(ct);
        if(search==null)return NotFound();
        if(!await CanAccessAsync(search,ct))return Forbid();

        await service.UpdateDecisionAsync(candidateId,status,note,UserId,await ResolveUserDisplayNameAsync(UserId,UserName,ct),ct);
        await tutorialRuntime.RecordAsync(UserId,"DecisionSaved",searchId:search.Id,candidateId:candidateId,ct:ct);

        var decisionText = status switch
        {
            "Considering" => "列入考慮",
            "Rejected" => "不採用",
            _ => "待確認"
        };
        TempData["SuccessMessage"] = $"人工決策已儲存：{decisionText}。";

        return RedirectToAction(nameof(CandidateDetails),new{candidateId});
    }

    [HttpGet]
    public async Task<IActionResult> Convert(int candidateId,CancellationToken ct)
    {
        var candidate=await db.VendorDiscoveryCandidates.AsNoTracking().Include(x=>x.Search).SingleOrDefaultAsync(x=>x.Id==candidateId,ct);if(candidate==null)return NotFound();if(!await CanAccessAsync(candidate.Search,ct))return Forbid();
        if(candidate.SourceType!="External")return BadRequest();
        await tutorialRuntime.RecordAsync(UserId,"VendorComparisonOpened",searchId:candidate.SearchId,candidateId:candidateId,executionId:candidate.ExecutionId,ct:ct);
        var duplicates=await service.FindVendorDuplicatesAsync(candidateId,ct);
        if(duplicates.Count>0){ViewBag.Candidate=candidate;ViewData["TutorialExecutionContext"]=await tutorialRuntime.GetActiveContextAsync(UserId,ct);return View("DuplicateVendors",duplicates);}
        var registry = await db.VendorDiscoveryCandidateRegistrySnapshots.AsNoTracking().Where(x => x.CandidateId == candidateId && x.IsHumanConfirmed).OrderByDescending(x => x.ConfirmedAt).ThenByDescending(x => x.Id).FirstOrDefaultAsync(ct);
        return RedirectToAction("Create","Vendors",new{area="Masters",sourceCandidateId=candidateId,shortName=candidate.ShortName,vendorName=registry?.RegisteredName??candidate.FullName,taxIdNumber=registry?.BusinessNo??candidate.TaxId,website=candidate.Website,address=registry?.RegisteredAddress??candidate.Address,phone=candidate.Phone,email=candidate.Email,description=candidate.MainProductsServices});
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> LinkVendor(int candidateId,int vendorId,CancellationToken ct){var candidate=await db.VendorDiscoveryCandidates.AsNoTracking().Include(x=>x.Search).SingleAsync(x=>x.Id==candidateId,ct);if(!await CanAccessAsync(candidate.Search,ct))return Forbid();await service.LinkVendorAsync(candidateId,vendorId,ct);await tutorialRuntime.RecordAsync(UserId,"VendorLinked",searchId:candidate.SearchId,candidateId:candidateId,executionId:candidate.ExecutionId,ct:ct);return RedirectToAction(nameof(CandidateDetails),new{candidateId});}

    private static IReadOnlyList<RegistryFieldComparisonViewModel> BuildRegistryComparisons(VendorDiscoveryCandidate candidate, VendorDiscoveryCandidateRegistrySnapshot registry) => new[]
    {
        Compare("公司名稱", candidate.FullName ?? candidate.ShortName ?? candidate.AgentOriginalName, registry.RegisteredName),
        Compare("統一編號", candidate.TaxId, registry.BusinessNo),
        Compare("地址", candidate.Address, registry.RegisteredAddress)
    };

    private static RegistryFieldComparisonViewModel Compare(string label, string? explored, string? registered)
    {
        var status = string.IsNullOrWhiteSpace(explored) || string.IsNullOrWhiteSpace(registered) ? "待確認" : Normalize(explored) == Normalize(registered) ? "一致" : "不一致";
        return new(label, explored, registered, status);
    }

    private static (string Status, decimal? Score, string Reason) VerifyRegistry(VendorDiscoveryCandidate candidate, CompanyRegistryLookupResult result)
    {
        if (result.ProviderStatus == "Error") return ("Error", null, result.ErrorMessage ?? "Provider error");
        if (result.ProviderStatus == "NotFound") return ("NotFound", 0, "公開資料未查得公司登記資料。\n");
        var comparisons = new[] { (candidate.TaxId, result.BusinessNo, 50m), (candidate.FullName ?? candidate.ShortName ?? candidate.AgentOriginalName, result.RegisteredName, 35m), (candidate.Address, result.RegisteredAddress, 15m) };
        var available = comparisons.Where(x => !string.IsNullOrWhiteSpace(x.Item1) && !string.IsNullOrWhiteSpace(x.Item2)).ToArray();
        var score = available.Sum(x => Normalize(x.Item1!) == Normalize(x.Item2!) ? x.Item3 : 0m);
        var hasTaxMismatch = !string.IsNullOrWhiteSpace(candidate.TaxId) && !string.IsNullOrWhiteSpace(result.BusinessNo) && Normalize(candidate.TaxId) != Normalize(result.BusinessNo);
        var status = hasTaxMismatch ? "Mismatch" : score >= 50 ? "Matched" : score > 0 || available.Length > 0 ? "PossibleMatch" : "Pending";
        return (status, score, $"依公司名稱、統一編號及地址比對；{available.Length} 個欄位可供比對，得分 {score:N0}。" );
    }

    [HttpGet]
    public async Task<IActionResult> CreatorCard(int id, CancellationToken ct)
    {
        var search = await db.VendorDiscoverySearches.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (search == null) return NotFound();
        if (!await CanAccessAsync(search, ct)) return Forbid();

        var creator = await (
            from user in db.Users.AsNoTracking()
            join profile in db.UserProfiles.AsNoTracking() on user.Id equals profile.UserId into profileJoin
            from profile in profileJoin.DefaultIfEmpty()
            join employee in db.Employees.AsNoTracking() on profile.EmployeeId equals (int?)employee.Id into employeeJoin
            from employee in employeeJoin.DefaultIfEmpty()
            where user.Id == search.CreatedById
            select new
            {
                UserEmail = user.Email,
                UserName = user.UserName,
                ProfileDisplayName = profile != null ? profile.DisplayNameOverride : null,
                EmployeeId = employee != null ? (int?)employee.Id : null,
                EmployeeNo = employee != null ? employee.EmployeeNo : null,
                EmployeeDisplayName = employee != null ? employee.DisplayName : null,
                EmployeeEmail = employee != null ? employee.Email : null,
                DepartmentId = employee != null ? employee.DepartmentId : null,
                JobTitle = employee != null ? employee.JobTitle : null,
                Mobile = employee != null ? employee.Mobile : null
            }).FirstOrDefaultAsync(ct);

        if (creator == null)
        {
            return Json(new
            {
                displayName = search.CreatedByName,
                employeeNo = (string?)null,
                departmentName = (string?)null,
                jobTitle = (string?)null,
                email = (string?)null,
                extensionNo = (string?)null,
                officeName = (string?)null,
                mobile = (string?)null
            });
        }

        string? departmentName = null;
        if (!string.IsNullOrWhiteSpace(creator.DepartmentId))
        {
            var departmentKey = creator.DepartmentId.Trim();
            departmentName = await db.Departments.AsNoTracking()
                .Where(x => x.DepartmentCode == departmentKey)
                .Select(x => x.DepartmentName)
                .FirstOrDefaultAsync(ct);

            if (departmentName == null && int.TryParse(departmentKey, out var departmentId))
            {
                departmentName = await db.Departments.AsNoTracking()
                    .Where(x => x.Id == departmentId)
                    .Select(x => x.DepartmentName)
                    .FirstOrDefaultAsync(ct);
            }
        }

        string? extensionNo = null;
        string? officeName = null;
        if (creator.EmployeeId.HasValue)
        {
            var extension = await db.OfficeExtensions.AsNoTracking()
                .Where(x => x.EmployeeId == creator.EmployeeId.Value && x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Id)
                .Select(x => new { x.ExtensionNo, x.OfficeId })
                .FirstOrDefaultAsync(ct);

            if (extension != null)
            {
                extensionNo = extension.ExtensionNo;
                officeName = await db.Offices.AsNoTracking()
                    .Where(x => x.Id == extension.OfficeId)
                    .Select(x => x.OfficeName + (x.LocationName != null && x.LocationName != "" ? " / " + x.LocationName : ""))
                    .FirstOrDefaultAsync(ct);
            }
        }

        var displayName = !string.IsNullOrWhiteSpace(creator.ProfileDisplayName)
            ? creator.ProfileDisplayName
            : !string.IsNullOrWhiteSpace(creator.EmployeeDisplayName)
                ? creator.EmployeeDisplayName
                : !string.IsNullOrWhiteSpace(search.CreatedByName)
                    ? search.CreatedByName
                    : creator.UserEmail ?? creator.UserName ?? search.CreatedById;

        return Json(new
        {
            displayName,
            employeeNo = creator.EmployeeNo,
            departmentName,
            jobTitle = creator.JobTitle,
            email = !string.IsNullOrWhiteSpace(creator.EmployeeEmail) ? creator.EmployeeEmail : creator.UserEmail,
            extensionNo,
            officeName,
            mobile = creator.Mobile
        });
    }

    private async Task<Dictionary<string, string>> ResolveUserDisplayNamesAsync(IEnumerable<string> userIds, CancellationToken ct)
    {
        var ids = userIds.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
        if (ids.Count == 0) return new Dictionary<string, string>();

        return await (
            from user in db.Users.AsNoTracking()
            join profile in db.UserProfiles.AsNoTracking() on user.Id equals profile.UserId into profileJoin
            from profile in profileJoin.DefaultIfEmpty()
            join employee in db.Employees.AsNoTracking() on profile.EmployeeId equals (int?)employee.Id into employeeJoin
            from employee in employeeJoin.DefaultIfEmpty()
            where ids.Contains(user.Id)
            select new
            {
                user.Id,
                DisplayName = profile != null && profile.DisplayNameOverride != null && profile.DisplayNameOverride != ""
                    ? profile.DisplayNameOverride
                    : employee != null && employee.DisplayName != ""
                        ? employee.DisplayName
                        : user.Email ?? user.UserName ?? user.Id
            })
            .ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct);
    }

    private async Task<string> ResolveUserDisplayNameAsync(string userId, string? fallback, CancellationToken ct)
    {
        var names = await ResolveUserDisplayNamesAsync(new[] { userId }, ct);
        return names.TryGetValue(userId, out var displayName) && !string.IsNullOrWhiteSpace(displayName)
            ? displayName
            : fallback ?? "使用者";
    }

    private static string Normalize(string value) => new(value.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    private async Task<VendorDiscoveryEditViewModel> BuildEditAsync(VendorDiscoveryEditDto model,VendorDiscoverySearch entity,CancellationToken ct)
    {
        var manage=await CanManageAllAsync();var similar=await FindSimilarAsync(entity,manage,ct);
        var files=entity.Files.ToList();var fileMasterIds=files.Select(x=>x.FileMasterId).ToList();var fileSizes=await db.FileMasters.AsNoTracking().Where(x=>fileMasterIds.Contains(x.Id)).ToDictionaryAsync(x=>(long)x.Id,x=>x.FileSizeBytes,ct);
        return new(){Input=model,CostCategories=await CostCategoryOptionsAsync(model.CostCategory,ct),Projects=await ProjectOptionsAsync(manage,ct),Files=files,FileSizes=fileSizes,SimilarSearches=similar,Enabled=(await service.GetSettingsAsync(ct)).Enabled,Status=entity.Status,HasExecutions=entity.Executions.Count>0};
    }
    private async Task<IReadOnlyList<VendorDiscoverySearch>> FindSimilarAsync(VendorDiscoverySearch entity,bool manage,CancellationToken ct)
    {
        var requirementName=(entity.RequirementName??string.Empty).Trim();
        var costCategory=(entity.CostCategory??string.Empty).Trim();
        var q=db.VendorDiscoverySearches.AsNoTracking()
            .Where(x=>x.Id!=entity.Id
                && x.Status=="Draft"
                && !string.IsNullOrWhiteSpace(x.RequirementName)
                && x.RequirementName!="未命名需求"
                && (
                    (!string.IsNullOrWhiteSpace(requirementName) && (x.RequirementName.Contains(requirementName) || requirementName.Contains(x.RequirementName)))
                    || (!string.IsNullOrWhiteSpace(costCategory) && x.CostCategory==costCategory)
                    || (entity.ProjectId.HasValue && x.ProjectId==entity.ProjectId)
                ));
        if(!manage)q=q.Where(x=>x.CreatedById==UserId);
        return await q.OrderByDescending(x=>x.CreatedAt).Take(10).ToListAsync(ct);
    }
    private async Task UploadAndParseAsync(int id,IEnumerable<IFormFile> files,CancellationToken ct)
    {
        var search=await db.VendorDiscoverySearches.Include(x=>x.Specifications).SingleAsync(x=>x.Id==id,ct);var allText=new List<string>();
        foreach(var file in files.Where(x=>x.Length>0))
        {
            if(!string.Equals(Path.GetExtension(file.FileName),".pdf",StringComparison.OrdinalIgnoreCase)){ModelState.AddModelError("pdfFiles","第一版只支援 PDF。");continue;}
            await using var stream=file.OpenReadStream();var uploaded=await fileStorage.UploadAsync(new FileUploadRequestDto{Content=stream,OriginalFileName=Path.GetFileName(file.FileName),DisplayName=Path.GetFileName(file.FileName),ContentType="application/pdf",FileSizeBytes=file.Length,Prefix=$"agent-tools/vendor-discovery/{search.SearchNo}",ModuleCode="AGENT_TOOLS",ReferenceType="VENDOR_DISCOVERY",ReferenceId=search.SearchNo,FileCategory="specifications",AccessScope="PRIVATE",UserId=UserId},ct);
            stream.Position=0;var text=await ExtractPdfTextAsync(stream,ct);allText.Add(text);db.VendorDiscoveryFiles.Add(new(){SearchId=id,FileMasterId=uploaded.FileMasterId,OriginalFileName=file.FileName,ParserResultJson=JsonSerializer.Serialize(new{rawText=text}),CreatedAt=DateTime.UtcNow});
        }
        if(allText.Count>0){search.ParserResultJson=JsonSerializer.Serialize(new{files=allText});if(search.Specifications.Count==0)foreach(var spec in ParseSpecifications(string.Join("\n",allText)))search.Specifications.Add(new(){Specification=spec.Specification,Type=spec.Type,SortOrder=spec.SortOrder,IsAgentClassified=true});search.UpdatedAt=DateTime.UtcNow;await db.SaveChangesAsync(ct);}
    }
    private static async Task<string> ExtractPdfTextAsync(Stream stream,CancellationToken ct)
    {
        var dir=Path.Combine(Path.GetTempPath(),"gtec-vendor-discovery");Directory.CreateDirectory(dir);var token=Guid.NewGuid().ToString("N");var pdf=Path.Combine(dir,token+".pdf");var txt=Path.Combine(dir,token+".txt");await using(var fs=System.IO.File.Create(pdf)){await stream.CopyToAsync(fs,ct);}try{var psi=new ProcessStartInfo{FileName="pdftotext",RedirectStandardError=true,UseShellExecute=false,CreateNoWindow=true};psi.ArgumentList.Add("-layout");psi.ArgumentList.Add(pdf);psi.ArgumentList.Add(txt);using var process=Process.Start(psi)??throw new InvalidOperationException("無法啟動 PDF Parser。");await process.WaitForExitAsync(ct);return process.ExitCode==0&&System.IO.File.Exists(txt)?await System.IO.File.ReadAllTextAsync(txt,ct):"[PDF 文字層無法擷取，請人工輸入確認規格。]";}finally{try{System.IO.File.Delete(pdf);}catch{}try{System.IO.File.Delete(txt);}catch{}}}
    private static List<VendorDiscoverySpecificationDto> ParseSpecifications(string text)=>text.Split(new[]{'\r','\n','；',';'},StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Where(x=>x.Length>=3).Take(30).Select((x,i)=>new VendorDiscoverySpecificationDto{Specification=x[..Math.Min(x.Length,1000)],Type=i<3?"Required":"Normal",SortOrder=i+1}).ToList();
    private async Task<bool> CanManageAllAsync()=>(await authorization.AuthorizeAsync(User,null,VendorDiscoveryConstants.ManageAllPermission)).Succeeded;
    private async Task<bool> CanAccessAsync(VendorDiscoverySearch x,CancellationToken ct)=>await CanManageAllAsync()||x.CreatedById==UserId;
    private async Task<bool> CanUseProjectAsync(int id,CancellationToken ct)=>await CanManageAllAsync()||await projectAuthorization.AuthorizeAsync(User,id,"Project.Projects.Details",ct);
    private bool IsAjaxRequest()=>string.Equals(Request.Headers["X-Requested-With"].ToString(),"XMLHttpRequest",StringComparison.OrdinalIgnoreCase);
    private async Task<IReadOnlyList<SelectListItem>> ProjectOptionsAsync(bool manage,CancellationToken ct)
    {
        var projects=await db.Projects.AsNoTracking().Where(x=>x.IsActive).OrderByDescending(x=>x.Year).ThenBy(x=>x.ProjectNo).Select(x=>new{x.Id,x.ProjectNo,x.ProjectNameCN}).Take(500).ToListAsync(ct);var result=new List<SelectListItem>{new("公司層級","")};foreach(var p in projects)if(manage||await CanUseProjectAsync(p.Id,ct))result.Add(new($"{p.ProjectNo} {p.ProjectNameCN}",p.Id.ToString()));return result;
    }
    private static string PdfParserStatus(string? result)=>string.IsNullOrWhiteSpace(result)?"待解析":result.Contains("PDF 文字層無法擷取",StringComparison.Ordinal)?"失敗":"已完成";

    private async Task<IReadOnlyList<SelectListItem>> CostCategoryOptionsAsync(string? selectedValue,CancellationToken ct)
    {
        var categories=await db.CommonCodes.AsNoTracking()
            .Where(x=>x.IsActive&&(x.CodeType=="PURCHASE_REQUEST_CATEGORY"||x.CodeGroup=="PURCHASE_REQUEST_CATEGORY"))
            .OrderBy(x=>x.SortOrder).ThenBy(x=>x.Name)
            .Select(x=>x.Name)
            .ToListAsync(ct);
        categories=categories.Distinct(StringComparer.Ordinal).ToList();
        if(!string.IsNullOrWhiteSpace(selectedValue)&&!categories.Contains(selectedValue))categories.Insert(0,selectedValue);
        return categories.Select(x=>new SelectListItem(x,x,string.Equals(x,selectedValue,StringComparison.Ordinal))).ToList();
    }
}
