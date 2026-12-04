using GTec.Application.Common.Validation;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Project;

public class ProjectDocumentService : IProjectDocumentService
{
    private const string ModuleCode = "PROJECT";
    private const string ReferenceType = "PROJECT_DOCUMENT_VERSION";
    private const string DocumentCategoryCodeType = "PROJECT_DOCUMENT_CATEGORY";
    private readonly ApplicationDbContext _db;
    private readonly IFileStorageAppService _fileStorageAppService;

    public ProjectDocumentService(ApplicationDbContext db, IFileStorageAppService fileStorageAppService)
    { _db = db; _fileStorageAppService = fileStorageAppService; }

    private static readonly HashSet<string> RestrictedBusinessDocumentCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        "CONTRACT", "CONTRACT_DOCUMENT", "CONTRACT_FILE", "QUOTATION", "NEGOTIATION", "CONTRACT_CHANGE", "CHANGE_ORDER",
        "BILLING", "BILLING_STATEMENT", "INVOICE_REQUEST", "INVOICE", "RECEIPT_PROOF", "VALUATION", "VALUATION_STATEMENT",
        "DEDUCTION_DETAIL", "PAYMENT_PROOF", "PAYMENT", "PAYABLE"
    };

    public async Task<IReadOnlyList<ProjectDocumentListItemDto>> GetListByProjectIdAsync(int projectId, CancellationToken ct=default)
    {
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==projectId,ct);
        if(project==null) return Array.Empty<ProjectDocumentListItemDto>();
        var map=(await GetDocumentCategoryOptionsAsync(ct)).Where(x=>!string.IsNullOrWhiteSpace(x.Code)).ToDictionary(x=>x.Code,x=>x.Name,StringComparer.OrdinalIgnoreCase);
        var docs=await _db.ProjectDocumentMasters.AsNoTracking()
            .Where(x=>x.ProjectId==projectId && x.IsActive && x.DeletedAt==null)
            .Include(x=>x.CurrentVersion).ThenInclude(x=>x!.FileMaster)
            .OrderBy(x=>x.SortOrder).ThenBy(x=>x.DocumentName).ToListAsync(ct);
        return docs.Select(x=>{
            var f=x.CurrentVersion?.FileMaster;
            return new ProjectDocumentListItemDto{
                DocumentId=x.Id, CurrentVersionId=x.CurrentVersionId, FileMasterId=f?.Id??0, ProjectId=projectId,
                ProjectNo=project.ProjectNo??"", ProjectNameCN=project.ProjectNameCN??"", DocumentCategory=x.DocumentCategory,
                DocumentCategoryName=GetCategoryName(x.DocumentCategory,map), DisplayName=x.DocumentName,
                OriginalFileName=f?.OriginalFileName??"", FileExtension=f?.FileExtension??"", ContentType=f?.ContentType??"",
                FileSizeBytes=f?.FileSizeBytes??0, SizeText=f==null?"-":FormatFileSize(f.FileSizeBytes), ObjectName=f?.ObjectName??"",
                VersionNo=x.CurrentVersionNo, Description=x.Description, SortOrder=x.SortOrder, DownloadCount=f?.DownloadCount??0,
                CreatedAt=x.CreatedAt, UpdatedAt=x.UpdatedAt
            };}).ToList();
    }

    public async Task<ProjectDocumentEditDto> GetForCreateAsync(int projectId,string? category=null,CancellationToken ct=default)
    {
        var p=await _db.Projects.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==projectId,ct)??throw new KeyNotFoundException("找不到指定的專案資料。");
        return new(){ProjectId=p.Id,ProjectNo=p.ProjectNo??"",ProjectNameCN=p.ProjectNameCN??"",DocumentCategory=NormalizeCategory(category)};
    }
    public async Task<ProjectDocumentEditDto?> GetForEditAsync(int id,CancellationToken ct=default)
    {
        var x=await _db.ProjectDocumentMasters.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id&&x.DeletedAt==null,ct); if(x==null)return null;
        var p=await _db.Projects.AsNoTracking().FirstAsync(p=>p.Id==x.ProjectId,ct);
        return new(){Id=x.Id,ProjectId=x.ProjectId,ProjectNo=p.ProjectNo??"",ProjectNameCN=p.ProjectNameCN??"",DocumentName=x.DocumentName,DocumentCategory=x.DocumentCategory,Description=x.Description,SortOrder=x.SortOrder};
    }
    public async Task<ProjectDocumentDetailsDto?> GetDetailsAsync(int id,CancellationToken ct=default)
    {
        var x=await _db.ProjectDocumentMasters.AsNoTracking().Include(x=>x.Versions.Where(v=>v.DeletedAt==null)).ThenInclude(v=>v.FileMaster).FirstOrDefaultAsync(x=>x.Id==id&&x.DeletedAt==null,ct); if(x==null)return null;
        var p=await _db.Projects.AsNoTracking().FirstAsync(p=>p.Id==x.ProjectId,ct);
        var map=(await GetDocumentCategoryOptionsAsync(ct)).Where(o=>!string.IsNullOrWhiteSpace(o.Code)).ToDictionary(o=>o.Code,o=>o.Name,StringComparer.OrdinalIgnoreCase);
        return new(){Id=x.Id,ProjectId=x.ProjectId,ProjectNo=p.ProjectNo??"",ProjectNameCN=p.ProjectNameCN??"",DocumentName=x.DocumentName,DocumentCategory=x.DocumentCategory,DocumentCategoryName=GetCategoryName(x.DocumentCategory,map),Description=x.Description,CurrentVersionId=x.CurrentVersionId,CurrentVersionNo=x.CurrentVersionNo,
            Versions=x.Versions.OrderByDescending(v=>v.CreatedAt).Select(v=>new ProjectDocumentVersionListItemDto{Id=v.Id,ProjectDocumentId=x.Id,ProjectId=x.ProjectId,VersionNo=v.VersionNo,ChangeSummary=v.ChangeSummary,IsCurrent=v.IsCurrent,FileMasterId=v.FileMasterId,OriginalFileName=v.FileMaster?.OriginalFileName,DisplayName=v.FileMaster?.DisplayName,SizeText=v.FileMaster==null?"-":FormatFileSize(v.FileMaster.FileSizeBytes),CreatedAt=v.CreatedAt}).ToList()};
    }
    public async Task<int> CreateAsync(ProjectDocumentEditDto input,string? userId,CancellationToken ct=default)
    {
        var category=NormalizeCategory(input.DocumentCategory); EnsureAllowed(category);
        var x=new ProjectDocumentMaster{ProjectId=input.ProjectId,DocumentName=input.DocumentName.Trim(),DocumentCategory=category,Description=input.Description?.Trim(),SortOrder=input.SortOrder,IsActive=true,CreatedById=userId,CreatedAt=DateTime.UtcNow};
        _db.ProjectDocumentMasters.Add(x); await _db.SaveChangesAsync(ct); return x.Id;
    }
    public async Task UpdateAsync(ProjectDocumentEditDto input,string? userId,CancellationToken ct=default)
    {
        var x=await _db.ProjectDocumentMasters.FirstOrDefaultAsync(x=>x.Id==input.Id&&x.DeletedAt==null,ct)??throw new KeyNotFoundException("找不到指定的專案文件。");
        var category=NormalizeCategory(input.DocumentCategory); EnsureAllowed(category); x.DocumentName=input.DocumentName.Trim();x.DocumentCategory=category;x.Description=input.Description?.Trim();x.SortOrder=input.SortOrder;x.UpdatedById=userId;x.UpdatedAt=DateTime.UtcNow;await _db.SaveChangesAsync(ct);
    }
    public async Task DeleteDocumentAsync(int id,string? userId,CancellationToken ct=default)
    { var x=await _db.ProjectDocumentMasters.FirstOrDefaultAsync(x=>x.Id==id&&x.DeletedAt==null,ct)??throw new KeyNotFoundException("找不到指定的專案文件。");x.IsActive=false;x.DeletedAt=DateTime.UtcNow;x.DeletedById=userId;await _db.SaveChangesAsync(ct); }

    public async Task<ProjectDocumentVersionEditDto> GetForCreateVersionAsync(int docId,CancellationToken ct=default)
    {
        var x=await _db.ProjectDocumentMasters.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==docId&&x.DeletedAt==null,ct)??throw new KeyNotFoundException("找不到指定的專案文件。");
        var versionNos=await _db.ProjectDocumentVersions.AsNoTracking().Where(v=>v.ProjectDocumentId==docId&&v.DeletedAt==null).Select(v=>v.VersionNo).ToListAsync(ct);
        return new(){ProjectDocumentId=docId,ProjectId=x.ProjectId,VersionNo=GetSuggestedNextVersionNo(versionNos)};
    }
    public async Task<int> CreateVersionAsync(ProjectDocumentVersionEditDto input,string? userId,CancellationToken ct=default)
    {
        var versionNo=(input.VersionNo??string.Empty).Trim();
        if(string.IsNullOrWhiteSpace(versionNo))throw new InvalidOperationException("請輸入版本號。");
        var exists=await _db.ProjectDocumentVersions.AnyAsync(v=>v.ProjectDocumentId==input.ProjectDocumentId&&v.DeletedAt==null&&v.VersionNo==versionNo,ct);
        if(exists)throw new InvalidOperationException($"版本 {versionNo} 已存在；若只需更新原版本檔案，請至版本明細使用「置換檔案」。");
        var x=new ProjectDocumentVersion{ProjectDocumentId=input.ProjectDocumentId,VersionNo=versionNo,ChangeSummary=input.ChangeSummary?.Trim(),IsCurrent=false,IsActive=true,CreatedById=userId,CreatedAt=DateTime.UtcNow};
        _db.ProjectDocumentVersions.Add(x);await _db.SaveChangesAsync(ct);return x.Id;
    }
    public async Task<ProjectDocumentVersionDetailsDto?> GetVersionDetailsAsync(int id,CancellationToken ct=default)
    {
        var v=await _db.ProjectDocumentVersions.AsNoTracking().Include(v=>v.ProjectDocument).Include(v=>v.FileMaster).FirstOrDefaultAsync(v=>v.Id==id&&v.DeletedAt==null,ct);if(v==null)return null;var p=await _db.Projects.AsNoTracking().FirstAsync(p=>p.Id==v.ProjectDocument.ProjectId,ct);
        return new(){Id=v.Id,ProjectDocumentId=v.ProjectDocumentId,ProjectId=v.ProjectDocument.ProjectId,VersionNo=v.VersionNo,ChangeSummary=v.ChangeSummary,IsCurrent=v.IsCurrent,FileMasterId=v.FileMasterId,OriginalFileName=v.FileMaster?.OriginalFileName,DisplayName=v.FileMaster?.DisplayName,SizeText=v.FileMaster==null?"-":FormatFileSize(v.FileMaster.FileSizeBytes),CreatedAt=v.CreatedAt,DocumentName=v.ProjectDocument.DocumentName,ProjectNo=p.ProjectNo??"",ProjectNameCN=p.ProjectNameCN??"",ContentType=v.FileMaster?.ContentType,FileSizeBytes=v.FileMaster?.FileSizeBytes??0};
    }
    public async Task UploadVersionFileAsync(int versionId,Stream content,string fileName,string? contentType,long size,string? userId,CancellationToken ct=default)
    {
        FileUploadValidator.ThrowIfInvalid(fileName,contentType,size,FileUploadValidationPolicy.ProjectDocument,"專案文件版本");
        var v=await _db.ProjectDocumentVersions.Include(v=>v.ProjectDocument).FirstOrDefaultAsync(v=>v.Id==versionId&&v.DeletedAt==null,ct)??throw new KeyNotFoundException("找不到指定版本。");
        var result=await _fileStorageAppService.UploadAsync(new FileUploadRequestDto{Content=content,OriginalFileName=fileName,DisplayName=fileName,ContentType=contentType,FileSizeBytes=size,Prefix=$"project/documents/{v.ProjectDocument.ProjectId}/{v.ProjectDocumentId}/versions/{v.Id}",ModuleCode=ModuleCode,ReferenceType=ReferenceType,ReferenceId=v.Id.ToString(),FileCategory=v.ProjectDocument.DocumentCategory,VersionNo=v.VersionNo,Description=v.ChangeSummary,SourceType="UPLOAD",AccessScope="INTERNAL",IsPublic=false,IsDownloadable=true,UserId=userId},ct);
        v.FileMasterId=result.FileMasterId; var prior=await _db.ProjectDocumentVersions.Where(x=>x.ProjectDocumentId==v.ProjectDocumentId&&x.Id!=v.Id&&x.IsCurrent).ToListAsync(ct);foreach(var p in prior)p.IsCurrent=false;v.IsCurrent=true;v.UpdatedAt=DateTime.UtcNow;v.UpdatedById=userId;v.ProjectDocument.CurrentVersionId=v.Id;v.ProjectDocument.CurrentVersionNo=v.VersionNo;v.ProjectDocument.UpdatedAt=DateTime.UtcNow;v.ProjectDocument.UpdatedById=userId;await _db.SaveChangesAsync(ct);
    }
    public async Task<IReadOnlyList<LookupOptionDto>> GetDocumentCategoryOptionsAsync(CancellationToken ct=default)
    { var codes=await _db.CommonCodes.AsNoTracking().Where(x=>x.CodeType==DocumentCategoryCodeType&&x.IsActive&&!RestrictedBusinessDocumentCategories.Contains(x.Code)).OrderBy(x=>x.SortOrder).ThenBy(x=>x.Code).Select(x=>new LookupOptionDto{Id=(int)x.Id,Code=x.Code,Name=x.Name}).ToListAsync(ct);return codes.Count>0?codes:GetDefaultCategoryOptions(); }
    public async Task<CloudStorageDownloadResult> DownloadAsync(int fileMasterId,string? userId,string? ip,string? ua,CancellationToken ct=default)
    { var f=await _db.FileMasters.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==fileMasterId&&x.IsActive&&x.DeletedAt==null,ct)??throw new KeyNotFoundException("找不到指定檔案。");return await _fileStorageAppService.DownloadAsync(f.ObjectName,userId,ip,ua,ct); }
    private static string GetSuggestedNextVersionNo(IEnumerable<string?> versionNos)
    {
        var parsed=versionNos.Select(v=>decimal.TryParse(v,System.Globalization.NumberStyles.Number,System.Globalization.CultureInfo.InvariantCulture,out var n)?(decimal?)n:null).Where(v=>v.HasValue).Select(v=>v!.Value).ToList();
        if(parsed.Count==0)return "1.0";
        var max=parsed.Max();
        var next=max+0.1m;
        return next.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture);
    }
    private static void EnsureAllowed(string c){if(RestrictedBusinessDocumentCategories.Contains(c))throw new InvalidOperationException("合約、請款及估驗相關文件請至對應業務附件區管理。");}
    private static string NormalizeCategory(string? v){var c=string.IsNullOrWhiteSpace(v)?"PROJECT_PLAN":v.Trim().ToUpperInvariant();return c.Length<=50?c:c[..50];}
    private static string GetCategoryName(string code,IReadOnlyDictionary<string,string> map)=>map.TryGetValue(code,out var n)?n:code;
    private static string FormatFileSize(long b){if(b<1024)return $"{b:N0} B";var kb=b/1024m;if(kb<1024)return $"{kb:N1} KB";return $"{kb/1024m:N1} MB";}
    private static IReadOnlyList<LookupOptionDto> GetDefaultCategoryOptions()=>new List<LookupOptionDto>{new(){Id=1,Code="PROJECT_PLAN",Name="專案計畫"},new(){Id=2,Code="DRAWING",Name="圖說文件"},new(){Id=3,Code="SUBMITTAL",Name="送審文件"},new(){Id=4,Code="MEETING_MINUTES",Name="會議紀錄"},new(){Id=5,Code="OWNER_DOCUMENT",Name="業主文件"},new(){Id=6,Code="VENDOR_DOCUMENT",Name="廠商文件"},new(){Id=7,Code="COMPLETION_DOCUMENT",Name="完工文件"},new(){Id=8,Code="ACCEPTANCE_DOCUMENT",Name="驗收文件"},new(){Id=9,Code="OTHER",Name="其他文件"}};
}
