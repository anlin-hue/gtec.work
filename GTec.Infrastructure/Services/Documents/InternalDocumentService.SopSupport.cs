using GTec.Application.Common.Models;
using GTec.Application.Documents;
using GTec.Application.Documents.Dtos;
using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
namespace GTec.Infrastructure.Services.Documents;

public partial class InternalDocumentService
{
    public async Task<IReadOnlyList<InternalDocumentListItemDto>> GetSopSupportForParentsAsync(int[] parentIds, CancellationToken cancellationToken = default)
    {
        if (parentIds.Length == 0) return Array.Empty<InternalDocumentListItemDto>();
        // Same view/download predicate as InternalDocumentAccessService, projected in
        // one query for the entire parent page. No per-parent/per-child access calls.
        var items = await _db.InternalDocumentMasters.AsNoTracking().Where(x =>
            x.DocumentType == InternalDocumentConstants.SopSupport && x.ParentInternalDocumentId.HasValue
            && parentIds.Contains(x.ParentInternalDocumentId.Value) && x.DeletedAt == null && x.IsActive
            && (x.AccessScope == "INTERNAL" || x.AccessScope == "DEPARTMENT"
                || x.Permissions.Any(p => p.IsActive && p.DeletedAt == null && p.CanView)))
            .OrderBy(x => x.SortOrder).ThenBy(x => x.DocumentCode).Select(x => new InternalDocumentListItemDto {
                Id = x.Id, DocumentCode = x.DocumentCode, DocumentName = x.DocumentName,
                DocumentType = x.DocumentType, CategoryId = x.CategoryId, CategoryCode = x.Category.CategoryCode,
                ParentInternalDocumentId = x.ParentInternalDocumentId, SupportTypeCode = x.SupportTypeCode,
                CurrentVersionNo = x.CurrentVersionNo, CurrentPublishDate = x.CurrentPublishDate, Status = x.Status, IsActive = x.IsActive,
                IsDownloadable = x.IsDownloadable, CurrentFileMasterId = x.CurrentVersion == null ? null : x.CurrentVersion.FileMasterId,
                ApplicableParentVersionId = x.CurrentVersion == null ? null : x.CurrentVersion.ApplicableParentVersionId,
                ApplicableParentVersionNo = x.CurrentVersion == null || x.CurrentVersion.ApplicableParentVersion == null
                    ? null : x.CurrentVersion.ApplicableParentVersion.VersionNo,
                SupportCanDownload = x.IsDownloadable && (x.AccessScope == "INTERNAL" || x.AccessScope == "DEPARTMENT"
                    || x.Permissions.Any(p => p.IsActive && p.DeletedAt == null && p.CanDownload))
            }).ToListAsync(cancellationToken);
        var types = await _lookup.CodeListsAsync(new[] { InternalDocumentConstants.SopSupportType }, cancellationToken);
        foreach (var item in items) item.SupportTypeName = types.FirstOrDefault(x => x.Code == item.SupportTypeCode)?.Name ?? item.SupportTypeCode;
        return items;
    }

    public async Task<IReadOnlyList<InternalDocumentOptionDto>> GetSopParentOptionsAsync(int? retainedParentId = null, CancellationToken cancellationToken = default)
        => await _db.InternalDocumentMasters.AsNoTracking().Where(x => x.DocumentType == InternalDocumentConstants.Sop &&
            ((x.IsActive && x.DeletedAt == null && (x.Status == "Draft" || x.Status == "Published")) || x.Id == retainedParentId))
            .OrderBy(x => x.DocumentCode).Select(x => new InternalDocumentOptionDto { Id=x.Id, Code=x.DocumentCode ?? "", Name=x.DocumentName, Status=x.DeletedAt != null ? "Deleted" : !x.IsActive ? "Inactive" : x.Status }).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<InternalDocumentOptionDto>> GetSopVersionOptionsAsync(int parentId, int? retainedVersionId = null, CancellationToken cancellationToken = default)
    {
        var versions=await _db.InternalDocumentVersions.AsNoTracking().Where(x => x.DocumentId == parentId && x.DeletedAt == null &&
            (x.Status == "Draft" || x.Status == "Published" || x.Id == retainedVersionId))
            .OrderByDescending(x => x.PublishDate).ThenByDescending(x => x.Id)
            .Select(x => new { x.Id, x.VersionNo, x.PublishDate, x.Status }).ToListAsync(cancellationToken);
        return versions.Select(x => new InternalDocumentOptionDto { Id=x.Id, Code=x.VersionNo, Name=x.PublishDate.ToString("yyyy/MM/dd"), Status=x.Status }).ToArray();
    }

    private async Task ValidateSupportAsync(InternalDocumentEditDto m, InternalDocumentMaster? existing, CancellationToken ct)
    {
        if (m.DocumentType != InternalDocumentConstants.SopSupport) return;
        if (m.DocumentCode == null || !System.Text.RegularExpressions.Regex.IsMatch(m.DocumentCode, @"^SOPS-[0-9]{3,}$")
            || !int.TryParse(m.DocumentCode[5..], out var n) || n <= 0)
            throw new InvalidOperationException("Documents.SopSupport.InvalidCode");
        if (string.IsNullOrWhiteSpace(m.SupportTypeCode) || !await _db.CommonCodes.AnyAsync(x => x.CodeType == InternalDocumentConstants.SopSupportType
            && x.Code == m.SupportTypeCode && (x.IsActive || (existing != null && existing.SupportTypeCode == x.Code)), ct))
            throw new InvalidOperationException("Documents.SopSupport.RequiredType");
        if (!m.ParentInternalDocumentId.HasValue || m.ParentInternalDocumentId == m.Id)
            throw new InvalidOperationException("Documents.SopSupport.RequiredParent");
        // Retain an existing relation when the SOP is later archived/inactive/soft deleted.
        if (existing != null && existing.ParentInternalDocumentId == m.ParentInternalDocumentId)
        {
            if (!await _db.InternalDocumentMasters.AnyAsync(x => x.Id == m.ParentInternalDocumentId && x.DocumentType == InternalDocumentConstants.Sop, ct))
                throw new InvalidOperationException("Documents.SopSupport.InvalidParent");
            return;
        }
        if (!await _db.InternalDocumentMasters.AnyAsync(x => x.Id == m.ParentInternalDocumentId && x.DocumentType == InternalDocumentConstants.Sop
            && x.IsActive && x.DeletedAt == null && (x.Status == "Draft" || x.Status == "Published"), ct))
            throw new InvalidOperationException("Documents.SopSupport.InvalidParent");
    }

    private async Task EnrichSupportAsync(IEnumerable<InternalDocumentListItemDto> items, CancellationToken ct)
    {
        var supports = items.Where(x => x.DocumentType == InternalDocumentConstants.SopSupport).ToArray();
        if (supports.Length == 0) return;
        var ids = supports.Select(x => x.Id).ToArray();
        var metadata = await _db.InternalDocumentMasters.AsNoTracking().Where(x => ids.Contains(x.Id))
            .Select(x => new { x.Id, x.SupportTypeCode, ParentVersionNo=x.ParentInternalDocument == null ? null : x.ParentInternalDocument.CurrentVersionNo,
                ParentVersionId=x.ParentInternalDocument == null ? null : x.ParentInternalDocument.CurrentVersionId,
                Lifecycle=x.ParentInternalDocument == null || x.ParentInternalDocument.DeletedAt != null ? "Deleted" : !x.ParentInternalDocument.IsActive ? "Inactive" : x.ParentInternalDocument.Status,
                ApplicableId=x.CurrentVersion == null ? null : x.CurrentVersion.ApplicableParentVersionId,
                ApplicableNo=x.CurrentVersion == null || x.CurrentVersion.ApplicableParentVersion == null ? null : x.CurrentVersion.ApplicableParentVersion.VersionNo }).ToListAsync(ct);
        var types = await _lookup.CodeListsAsync(new[] { InternalDocumentConstants.SopSupportType }, ct);
        foreach (var item in supports)
        {
            var m=metadata.Single(x => x.Id == item.Id);
            item.SupportTypeCode=m.SupportTypeCode; item.SupportTypeName=types.FirstOrDefault(x => x.Code == m.SupportTypeCode)?.Name ?? m.SupportTypeCode;
            item.ParentLifecycle=m.Lifecycle; item.ParentCurrentVersionNo=m.ParentVersionNo;
            item.ApplicableParentVersionId=m.ApplicableId; item.ApplicableParentVersionNo=m.ApplicableNo;
            item.NeedsParentVersionReview=m.ApplicableId.HasValue && m.ParentVersionId.HasValue && m.ApplicableId != m.ParentVersionId;
        }
    }

    public async Task<IReadOnlyList<InternalDocumentListItemDto>> GetSopSupportDocumentsAsync(int parentId, string? userId, CancellationToken cancellationToken = default)
    {
        var result = new List<InternalDocumentListItemDto>();
        // Fetch all siblings without silently limiting the related panel to one page.
        for (var page=1; ; page++)
        {
            var batch=await GetPagedListAsync(new InternalDocumentListFilterDto { DocumentType=InternalDocumentConstants.SopSupport,
                ParentInternalDocumentId=parentId, PageIndex=page, PageSize=100, IsActive=null }, cancellationToken);
            foreach (var item in batch.Items)
                if (await _access.CanViewAsync(item.Id, userId, cancellationToken)) result.Add(item);
            if (page * batch.PageSize >= batch.TotalCount) break;
        }
        return result;
    }

    private async Task AuditSupportChangesAsync(InternalDocumentMaster e, InternalDocumentEditDto m, string? userId, CancellationToken ct)
    {
        if (e.ParentInternalDocumentId == m.ParentInternalDocumentId && e.SortOrder == m.SortOrder) return;
        await _audit.AddPendingAsync(new AuditLogCreateDto { Action="SOP_SUPPORT_RELATION", TargetType="InternalDocumentMaster", TargetId=e.Id.ToString(),
            TargetCode=e.DocumentCode, TargetName=e.DocumentName, ActorUserId=userId, Summary="SOP support parent/sort update",
            OldValuesJson=System.Text.Json.JsonSerializer.Serialize(new { e.ParentInternalDocumentId, e.SortOrder }),
            NewValuesJson=System.Text.Json.JsonSerializer.Serialize(new { m.ParentInternalDocumentId, m.SortOrder }) }, ct);
    }

    public async Task SetSupportSortOrderAsync(int documentId, int sortOrder, string? userId, CancellationToken cancellationToken = default)
    {
        var e=await _db.InternalDocumentMasters.SingleAsync(x => x.Id == documentId && x.DeletedAt == null && x.DocumentType == InternalDocumentConstants.SopSupport, cancellationToken);
        await AuditSupportChangesAsync(e, new InternalDocumentEditDto { ParentInternalDocumentId=e.ParentInternalDocumentId, SortOrder=sortOrder }, userId, cancellationToken);
        e.SortOrder=sortOrder; e.UpdatedById=userId; e.UpdatedAt=DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }
}
