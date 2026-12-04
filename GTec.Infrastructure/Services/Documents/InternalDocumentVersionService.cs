using GTec.Application.Common.Models;
using GTec.Application.Documents;
using GTec.Application.Documents.Dtos;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Documents
{
    public class InternalDocumentVersionService : IInternalDocumentVersionService
    {
        private readonly ApplicationDbContext _db;
        private readonly IFileStorageAppService _fileStorage;
        private readonly GTec.Application.Common.Interfaces.IAuditLogService _audit;
        private static readonly HashSet<string> AllowedStatuses = new(InternalDocumentConstants.Statuses, StringComparer.OrdinalIgnoreCase);
        public InternalDocumentVersionService(ApplicationDbContext db, IFileStorageAppService fileStorage, GTec.Application.Common.Interfaces.IAuditLogService audit){_db=db;_fileStorage=fileStorage;_audit=audit;}
        public async Task<PagedResult<InternalDocumentVersionListItemDto>> GetPagedListAsync(InternalDocumentVersionListFilterDto filter, CancellationToken cancellationToken = default)
        {
            filter.PageIndex=filter.PageIndex<=0?1:filter.PageIndex; filter.PageSize=filter.PageSize<=0?20:filter.PageSize;
            var q=_db.InternalDocumentVersions.AsNoTracking().Include(x=>x.Document).Include(x=>x.FileMaster).Where(x=>x.DeletedAt==null).AsQueryable();
            q=q.Where(x => x.Document.DocumentType != InternalDocumentConstants.SopSupport || (x.Document.IsActive && x.Document.DeletedAt == null &&
                (x.Document.AccessScope == "INTERNAL" || x.Document.AccessScope == "DEPARTMENT" || x.Document.Permissions.Any(p => p.IsActive && p.DeletedAt == null && p.CanView))));
            if(filter.DocumentId.HasValue) q=q.Where(x=>x.DocumentId==filter.DocumentId.Value);
            if(!string.IsNullOrWhiteSpace(filter.Keyword)){var k=filter.Keyword.Trim(); q=q.Where(x=>x.VersionNo.Contains(k)||x.OriginalFileName.Contains(k)||(x.DisplayFileName!=null&&x.DisplayFileName.Contains(k))||(x.ChangeSummary!=null&&x.ChangeSummary.Contains(k)));}
            if(!string.IsNullOrWhiteSpace(filter.Status)){var s=filter.Status.Trim(); q=q.Where(x=>x.Status==s);} if(filter.IsCurrent.HasValue) q=q.Where(x=>x.IsCurrent==filter.IsCurrent.Value);
            var total=await q.CountAsync(cancellationToken);
            var desc=(filter.SortDirection??"desc").Equals("desc",StringComparison.OrdinalIgnoreCase);
            q=(filter.SortField??"PublishDate") switch {"VersionNo"=>desc?q.OrderByDescending(x=>x.VersionNo):q.OrderBy(x=>x.VersionNo),"Status"=>desc?q.OrderByDescending(x=>x.Status):q.OrderBy(x=>x.Status),_=>desc?q.OrderByDescending(x=>x.PublishDate).ThenByDescending(x=>x.Id):q.OrderBy(x=>x.PublishDate).ThenBy(x=>x.Id)};
            var items=await q.Skip((filter.PageIndex-1)*filter.PageSize).Take(filter.PageSize).Select(x=>new InternalDocumentVersionListItemDto{Id=x.Id,DocumentId=x.DocumentId,DocumentName=x.Document.DocumentName,ApplicableParentVersionId=x.ApplicableParentVersionId,ApplicableParentVersionNo=x.ApplicableParentVersion==null?null:x.ApplicableParentVersion.VersionNo,VersionNo=x.VersionNo,PublishDate=x.PublishDate,EffectiveDate=x.EffectiveDate,RevisionDate=x.RevisionDate,ChangeSummary=x.ChangeSummary,OriginalFileName=x.OriginalFileName,DisplayFileName=x.DisplayFileName,FileMasterId=x.FileMasterId,ObjectName=x.FileMaster==null?null:x.FileMaster.ObjectName,Status=x.Status,IsCurrent=x.IsCurrent,CreatedAt=x.CreatedAt}).ToListAsync(cancellationToken);
            return new PagedResult<InternalDocumentVersionListItemDto>{Items=items,TotalCount=total,PageIndex=filter.PageIndex,PageSize=filter.PageSize};
        }
        public async Task<InternalDocumentVersionDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => await _db.InternalDocumentVersions.AsNoTracking().Include(x=>x.Document).Include(x=>x.FileMaster).Where(x=>x.Id==id&&x.DeletedAt==null).Select(x=>new InternalDocumentVersionDto{Id=x.Id,DocumentId=x.DocumentId,DocumentName=x.Document.DocumentName,ApplicableParentVersionId=x.ApplicableParentVersionId,ApplicableParentVersionNo=x.ApplicableParentVersion==null?null:x.ApplicableParentVersion.VersionNo,VersionNo=x.VersionNo,PublishDate=x.PublishDate,EffectiveDate=x.EffectiveDate,RevisionDate=x.RevisionDate,ChangeSummary=x.ChangeSummary,OriginalFileName=x.OriginalFileName,DisplayFileName=x.DisplayFileName,FileMasterId=x.FileMasterId,ObjectName=x.FileMaster==null?null:x.FileMaster.ObjectName,Status=x.Status,IsCurrent=x.IsCurrent,Remark=x.Remark,CreatedAt=x.CreatedAt,UpdatedAt=x.UpdatedAt}).FirstOrDefaultAsync(cancellationToken);
        public async Task<InternalDocumentVersionEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        { var x=await _db.InternalDocumentVersions.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id&&x.DeletedAt==null,cancellationToken)??throw new KeyNotFoundException(); return new InternalDocumentVersionEditDto{Id=x.Id,DocumentId=x.DocumentId,ApplicableParentVersionId=x.ApplicableParentVersionId,VersionNo=x.VersionNo,PublishDate=x.PublishDate,EffectiveDate=x.EffectiveDate,RevisionDate=x.RevisionDate,ChangeSummary=x.ChangeSummary,DisplayFileName=x.DisplayFileName,Status=x.Status,IsCurrent=x.IsCurrent,Remark=x.Remark}; }
        public async Task<string> GetSuggestedNextVersionNoAsync(int documentId, CancellationToken cancellationToken = default)
        {
            var versionNos = await _db.InternalDocumentVersions.AsNoTracking()
                .Where(x => x.DocumentId == documentId && x.DeletedAt == null)
                .Select(x => x.VersionNo)
                .ToListAsync(cancellationToken);
            if (versionNos.Count == 0) return "1.0";

            var parsed = versionNos.Select(ParseVersionNo).Where(x => x.HasValue).Select(x => x!.Value).ToList();
            if (parsed.Count == 0) return "1.0";
            var latest = parsed.OrderByDescending(x => x.Major).ThenByDescending(x => x.Minor).First();
            return latest.Minor >= 9 ? $"{latest.Major + 1}.0" : $"{latest.Major}.{latest.Minor + 1}";
        }

        private static (int Major, int Minor)? ParseVersionNo(string? versionNo)
        {
            if (string.IsNullOrWhiteSpace(versionNo)) return null;
            var parts = versionNo.Trim().Split('.', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0 || !int.TryParse(parts[0], out var major)) return null;
            var minor = 0;
            if (parts.Length > 1 && !int.TryParse(parts[1], out minor)) return null;
            return (major, minor);
        }
        public async Task<int> CreateAsync(InternalDocumentVersionUploadDto m, string? userId=null, CancellationToken cancellationToken=default)
        {
            Validate(m);
            var isSupport=await _db.InternalDocumentMasters.AsNoTracking().AnyAsync(x => x.Id == m.DocumentId && x.DocumentType == InternalDocumentConstants.SopSupport, cancellationToken);
            await using var supportTransaction=isSupport && _db.Database.CurrentTransaction == null ? await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken) : null;
            var doc=await _db.InternalDocumentMasters.FirstOrDefaultAsync(x=>x.Id==m.DocumentId&&x.DeletedAt==null,cancellationToken)??throw new InvalidOperationException("找不到指定的文件主檔。");
            await ValidateApplicableAsync(doc, m.ApplicableParentVersionId, null, cancellationToken);
            var dup=await _db.InternalDocumentVersions.AnyAsync(x=>x.DocumentId==m.DocumentId&&x.VersionNo==m.VersionNo.Trim()&&x.DeletedAt==null,cancellationToken); if(dup) throw new InvalidOperationException("此文件版本號已存在。");
            var e=new InternalDocumentVersion{ApplicableParentVersionId=doc.DocumentType==InternalDocumentConstants.SopSupport?m.ApplicableParentVersionId:null,DocumentId=m.DocumentId,VersionNo=m.VersionNo.Trim(),PublishDate=m.PublishDate.Date,EffectiveDate=m.EffectiveDate?.Date,RevisionDate=m.RevisionDate?.Date,ChangeSummary=m.ChangeSummary?.Trim(),OriginalFileName=string.Empty,DisplayFileName=m.DisplayFileName?.Trim(),FileMasterId=null,Status=m.Status.Trim(),IsCurrent=false,Remark=m.Remark?.Trim(),CreatedById=userId,CreatedAt=DateTime.UtcNow};
            _db.InternalDocumentVersions.Add(e); await _db.SaveChangesAsync(cancellationToken);
            if (doc.DocumentType == InternalDocumentConstants.SopSupport && e.ApplicableParentVersionId.HasValue)
                await _audit.AddAsync(new AuditLogCreateDto { Action="SOP_SUPPORT_APPLICABLE_VERSION", TargetType="InternalDocumentVersion", TargetId=e.Id.ToString(), ActorUserId=userId,
                    OldValuesJson="{\"ApplicableParentVersionId\":null}", NewValuesJson=System.Text.Json.JsonSerializer.Serialize(new { e.ApplicableParentVersionId }) }, cancellationToken);
            if(m.FileContent!=Stream.Null && m.FileSizeBytes>0)
            {
                var category=doc.DocumentType.ToLowerInvariant();
                var upload=await _fileStorage.UploadAsync(new FileUploadRequestDto{Content=m.FileContent,OriginalFileName=m.OriginalFileName,DisplayName=string.IsNullOrWhiteSpace(m.DisplayFileName)?m.OriginalFileName:m.DisplayFileName,ContentType=m.ContentType,FileSizeBytes=m.FileSizeBytes,Prefix=$"documents/internal/{category}",ModuleCode="INTERNAL_DOCUMENT",ReferenceType="InternalDocumentVersion",ReferenceId=e.Id.ToString(),FileCategory=doc.DocumentType,VersionNo=m.VersionNo,Description=m.ChangeSummary,AccessScope="PRIVATE",IsPublic=false,IsDownloadable=doc.IsDownloadable,UserId=userId},cancellationToken);
                await AttachFileAsync(e.Id, upload.FileMasterId, m.OriginalFileName, m.DisplayFileName, userId, cancellationToken);
            }
            if(m.IsCurrent) await SetCurrentAsync(e.Id,userId,cancellationToken);
            if (supportTransaction != null) await supportTransaction.CommitAsync(cancellationToken);
            return e.Id;
        }
        public async Task AttachFileAsync(int versionId, int fileMasterId, string originalFileName, string? displayFileName, string? userId=null, CancellationToken cancellationToken=default)
        {
            var e=await _db.InternalDocumentVersions.FirstOrDefaultAsync(x=>x.Id==versionId&&x.DeletedAt==null,cancellationToken)??throw new KeyNotFoundException();
            e.FileMasterId=fileMasterId; e.OriginalFileName=originalFileName; e.DisplayFileName=string.IsNullOrWhiteSpace(displayFileName)?originalFileName:displayFileName.Trim(); e.UpdatedById=userId; e.UpdatedAt=DateTime.UtcNow;
            var fm=await _db.FileMasters.FirstOrDefaultAsync(x=>x.Id==fileMasterId,cancellationToken); if(fm!=null){fm.ReferenceType="InternalDocumentVersion";fm.ReferenceId=versionId.ToString();fm.DisplayName=e.DisplayFileName;fm.UpdatedById=userId;fm.UpdatedAt=DateTime.UtcNow;}
            await _db.SaveChangesAsync(cancellationToken);
        }
        public async Task UpdateAsync(InternalDocumentVersionEditDto m, string? userId=null, CancellationToken cancellationToken=default)
        { if(!m.Id.HasValue) throw new InvalidOperationException("缺少版本識別碼。"); Validate(m);
            var isSupport=await _db.InternalDocumentVersions.AsNoTracking().AnyAsync(x => x.Id == m.Id && x.Document.DocumentType == InternalDocumentConstants.SopSupport, cancellationToken);
            await using var supportTransaction=isSupport ? await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken) : null; var e=await _db.InternalDocumentVersions.Include(x=>x.Document).FirstOrDefaultAsync(x=>x.Id==m.Id.Value&&x.DeletedAt==null,cancellationToken)??throw new KeyNotFoundException(); var dup=await _db.InternalDocumentVersions.AnyAsync(x=>x.DocumentId==e.DocumentId&&x.VersionNo==m.VersionNo.Trim()&&x.Id!=e.Id&&x.DeletedAt==null,cancellationToken); if(dup) throw new InvalidOperationException("此文件版本號已存在。");
            await ValidateApplicableAsync(e.Document, m.ApplicableParentVersionId, e.ApplicableParentVersionId, cancellationToken);
            if (e.Document.DocumentType == InternalDocumentConstants.SopSupport && e.ApplicableParentVersionId != m.ApplicableParentVersionId)
            {
                await _audit.AddPendingAsync(new AuditLogCreateDto { Action="SOP_SUPPORT_APPLICABLE_VERSION", TargetType="InternalDocumentVersion", TargetId=e.Id.ToString(), ActorUserId=userId,
                    OldValuesJson=System.Text.Json.JsonSerializer.Serialize(new { e.ApplicableParentVersionId }), NewValuesJson=System.Text.Json.JsonSerializer.Serialize(new { m.ApplicableParentVersionId }) }, cancellationToken);
                e.ApplicableParentVersionId=m.ApplicableParentVersionId;
            }
            e.VersionNo=m.VersionNo.Trim(); e.PublishDate=m.PublishDate.Date; e.EffectiveDate=m.EffectiveDate?.Date; e.RevisionDate=m.RevisionDate?.Date; e.ChangeSummary=m.ChangeSummary?.Trim(); e.DisplayFileName=string.IsNullOrWhiteSpace(m.DisplayFileName)?e.OriginalFileName:m.DisplayFileName.Trim(); e.Status=m.Status.Trim(); e.Remark=m.Remark?.Trim(); e.UpdatedById=userId; e.UpdatedAt=DateTime.UtcNow; if(e.FileMasterId.HasValue){var fm=await _db.FileMasters.FirstOrDefaultAsync(x=>x.Id==e.FileMasterId.Value,cancellationToken); if(fm!=null){fm.DisplayName=e.DisplayFileName; fm.VersionNo=e.VersionNo; fm.Description=e.ChangeSummary; fm.IsDownloadable=e.Document.IsDownloadable; fm.UpdatedById=userId; fm.UpdatedAt=DateTime.UtcNow;}} if (e.IsCurrent && e.Document.DocumentType == InternalDocumentConstants.Sop)
            {
                e.Document.CurrentVersionNo = e.VersionNo;
                e.Document.CurrentPublishDate = e.PublishDate;
                e.Document.CurrentEffectiveDate = e.EffectiveDate;
                e.Document.UpdatedById = userId;
                e.Document.UpdatedAt = DateTime.UtcNow;
            }
            if (e.IsCurrent && e.Document.DocumentType == InternalDocumentConstants.SopSupport)
            {
                e.Document.CurrentVersionNo=e.VersionNo; e.Document.CurrentPublishDate=e.PublishDate; e.Document.CurrentEffectiveDate=e.EffectiveDate;
                e.Document.UpdatedById=userId; e.Document.UpdatedAt=DateTime.UtcNow;
            }
            await _db.SaveChangesAsync(cancellationToken); if(m.IsCurrent&&!e.IsCurrent) await SetCurrentAsync(e.Id,userId,cancellationToken); if (supportTransaction != null) await supportTransaction.CommitAsync(cancellationToken); }
        public async Task SetCurrentAsync(int id, string? userId=null, CancellationToken cancellationToken=default)
        {
            var e=await _db.InternalDocumentVersions.Include(x=>x.Document).FirstOrDefaultAsync(x=>x.Id==id&&x.DeletedAt==null,cancellationToken)??throw new KeyNotFoundException();
            var versions=await _db.InternalDocumentVersions.Where(x=>x.DocumentId==e.DocumentId&&x.DeletedAt==null).ToListAsync(cancellationToken);
            foreach(var v in versions){v.IsCurrent=false; if(v.Id!=e.Id&&v.Status=="Published"){} v.UpdatedById=userId; v.UpdatedAt=DateTime.UtcNow;}
            e.IsCurrent=true; e.Status="Published"; e.PublishedAt=DateTime.UtcNow; e.UpdatedById=userId; e.UpdatedAt=DateTime.UtcNow;
            e.Document.CurrentVersionId=e.Id; e.Document.CurrentVersionNo=e.VersionNo; e.Document.CurrentPublishDate=e.PublishDate; e.Document.CurrentEffectiveDate=e.EffectiveDate; e.Document.Status="Published"; e.Document.UpdatedById=userId; e.Document.UpdatedAt=DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }
        public async Task DeleteAsync(int id, string? userId=null, CancellationToken cancellationToken=default)
        { var e=await _db.InternalDocumentVersions.Include(x=>x.Document).FirstOrDefaultAsync(x=>x.Id==id&&x.DeletedAt==null,cancellationToken)??throw new KeyNotFoundException(); if(e.IsCurrent) throw new InvalidOperationException("目前版本不可停用，請先設定其他目前版本。"); e.Status="Archived"; e.DeletedById=userId; e.DeletedAt=DateTime.UtcNow; e.UpdatedById=userId; e.UpdatedAt=DateTime.UtcNow; await _db.SaveChangesAsync(cancellationToken); }
        public async Task<InternalDocumentDownloadFileDto?> GetCurrentDownloadFileAsync(int documentId, CancellationToken cancellationToken = default)
        { var doc=await _db.InternalDocumentMasters.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==documentId&&x.DeletedAt==null,cancellationToken); if(doc?.CurrentVersionId==null) return null; return await GetDownloadFileAsync(doc.CurrentVersionId.Value,cancellationToken); }
        public async Task<InternalDocumentDownloadFileDto?> GetDownloadFileAsync(int versionId, CancellationToken cancellationToken = default)
        {
            var file = await _db.InternalDocumentVersions
                .AsNoTracking()
                .Where(x =>
                    x.Id == versionId &&
                    x.DeletedAt == null &&
                    x.FileMasterId != null &&
                    x.FileMaster != null)
                .Select(x => new
                {
                    x.DocumentId,
                    VersionId = x.Id,
                    FileMasterId = x.FileMasterId!.Value,
                    x.FileMaster!.ObjectName,
                    x.OriginalFileName,
                    x.DisplayFileName,
                    x.FileMaster.ContentType,
                    IsDownloadable = x.Document.IsDownloadable && x.FileMaster.IsDownloadable
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (file == null)
            {
                return null;
            }

            return new InternalDocumentDownloadFileDto
            {
                DocumentId = file.DocumentId,
                VersionId = file.VersionId,
                FileMasterId = file.FileMasterId,
                ObjectName = file.ObjectName,
                DownloadFileName = BuildDownloadFileName(file.DisplayFileName, file.OriginalFileName),
                ContentType = file.ContentType,
                IsDownloadable = file.IsDownloadable
            };
        }

        private static string BuildDownloadFileName(string? displayFileName, string? originalFileName)
        {
            var downloadFileName = string.IsNullOrWhiteSpace(displayFileName)
                ? originalFileName?.Trim()
                : displayFileName.Trim();

            if (string.IsNullOrWhiteSpace(downloadFileName))
            {
                return "download";
            }

            var originalExtension = System.IO.Path.GetExtension(originalFileName);
            if (string.IsNullOrWhiteSpace(originalExtension) ||
                downloadFileName.EndsWith(originalExtension, StringComparison.OrdinalIgnoreCase))
            {
                return downloadFileName;
            }

            return downloadFileName + originalExtension;
        }

        private async Task ValidateApplicableAsync(InternalDocumentMaster doc, int? selectedId, int? retainedId, CancellationToken ct)
        {
            if (doc.DocumentType != InternalDocumentConstants.SopSupport || !selectedId.HasValue) return;
            if (!await _db.InternalDocumentVersions.AnyAsync(x => x.Id == selectedId && x.DocumentId == doc.ParentInternalDocumentId
                && x.DeletedAt == null && (x.Status == "Draft" || x.Status == "Published" || x.Id == retainedId), ct))
                throw new InvalidOperationException("Documents.SopSupport.InvalidApplicableVersion");
        }
        private static void Validate(InternalDocumentVersionEditDto m){ if(string.IsNullOrWhiteSpace(m.VersionNo)) throw new InvalidOperationException("版本號不可空白。"); if(!AllowedStatuses.Contains(m.Status)) throw new InvalidOperationException("版本狀態不正確。"); }
    }
}
