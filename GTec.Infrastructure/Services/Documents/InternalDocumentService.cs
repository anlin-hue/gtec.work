using System.Data;
using GTec.Application.Common.Models;
using GTec.Application.Documents;
using GTec.Application.Documents.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace GTec.Infrastructure.Services.Documents
{
    public partial class InternalDocumentService : IInternalDocumentService
    {
        private readonly ApplicationDbContext _db;
        private static readonly HashSet<string> AllowedTypes = new(InternalDocumentConstants.DocumentTypes, StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> AllowedStatuses = new(InternalDocumentConstants.Statuses, StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> AllowedScopes = new(InternalDocumentConstants.AccessScopes, StringComparer.OrdinalIgnoreCase);
        private readonly GTec.Application.Common.Interfaces.IAuditLogService _audit;
        private readonly IInternalDocumentAccessService _access;
        private readonly GTec.Application.Localization.ILocalizationLookupService _lookup;
        public InternalDocumentService(ApplicationDbContext db, GTec.Application.Common.Interfaces.IAuditLogService audit,
            IInternalDocumentAccessService access, GTec.Application.Localization.ILocalizationLookupService lookup)
        { _db = db; _audit = audit; _access = access; _lookup = lookup; }
        public async Task<PagedResult<InternalDocumentListItemDto>> GetPagedListAsync(InternalDocumentListFilterDto filter, CancellationToken cancellationToken = default)
        {
            filter.PageIndex = Math.Max(1, filter.PageIndex); filter.PageSize = new[] { 10, 20, 50, 100 }.Contains(filter.PageSize) ? filter.PageSize : 20;
            var q = await BuildListQueryAsync(filter, cancellationToken);
            var total=await q.CountAsync(cancellationToken);
            filter.PageIndex = Math.Min(filter.PageIndex, Math.Max(1, (int)Math.Ceiling(total / (double)filter.PageSize)));
            q = SortListQuery(q, filter.SortField, filter.SortDirection);
            var items=await q.Skip((filter.PageIndex-1)*filter.PageSize).Take(filter.PageSize).Select(x=>new InternalDocumentListItemDto{Id=x.Id,SortOrder=x.SortOrder,DocumentCode=x.DocumentCode,DocumentName=x.DocumentName,DocumentType=x.DocumentType,CategoryId=x.CategoryId,CategoryCode=x.Category.CategoryCode,CategoryName=x.Category.CategoryName,CurrentVersionNo=x.CurrentVersionNo,CurrentPublishDate=x.CurrentPublishDate,CurrentEffectiveDate=x.CurrentEffectiveDate,OwnerDepartmentName=x.OwnerDepartment==null?null:x.OwnerDepartment.DepartmentName,ParentIsoDocumentId=x.ParentIsoDocumentId,ParentIsoDocumentCode=x.ParentIsoDocument==null?null:x.ParentIsoDocument.DocumentCode,ParentIsoDocumentName=x.ParentIsoDocument==null?null:x.ParentIsoDocument.DocumentName,ParentInternalDocumentId=x.ParentInternalDocumentId,ParentInternalDocumentCode=x.ParentInternalDocument==null?null:x.ParentInternalDocument.DocumentCode,ParentInternalDocumentName=x.ParentInternalDocument==null?null:x.ParentInternalDocument.DocumentName,Status=x.Status,AccessScope=x.AccessScope,IsDownloadable=x.IsDownloadable,IsActive=x.IsActive,VersionCount=_db.InternalDocumentVersions.Count(v=>v.DocumentId==x.Id&&v.DeletedAt==null),CurrentFileMasterId=_db.InternalDocumentVersions.Where(v=>v.Id==x.CurrentVersionId&&v.DeletedAt==null).Select(v=>v.FileMasterId).FirstOrDefault(),CurrentFileExtension=_db.InternalDocumentVersions.Where(v=>v.Id==x.CurrentVersionId&&v.DeletedAt==null).Select(v=>v.FileMaster==null?null:v.FileMaster.FileExtension).FirstOrDefault(),CurrentFileName=_db.InternalDocumentVersions.Where(v=>v.Id==x.CurrentVersionId&&v.DeletedAt==null).Select(v=>string.IsNullOrWhiteSpace(v.DisplayFileName)?v.OriginalFileName:v.DisplayFileName).FirstOrDefault()}).ToListAsync(cancellationToken);

            if (items.Count > 0)
            {
                var parentIds = items.Select(x => x.Id).ToArray();
                var relatedForms = await _db.InternalDocumentMasters.AsNoTracking()
                    .Where(x => x.DocumentType == InternalDocumentConstants.Form && x.IsActive && x.DeletedAt == null
                        && (x.AccessScope == "INTERNAL" || x.AccessScope == "DEPARTMENT" || x.Permissions.Any(p => p.IsActive && p.DeletedAt == null && p.CanView)) && x.ParentInternalDocumentId.HasValue && parentIds.Contains(x.ParentInternalDocumentId.Value))
                    .OrderBy(x => x.SortOrder).ThenBy(x => x.DocumentCode)
                    .Select(x => new InternalDocumentListItemDto
                    {
                        Id=x.Id,SortOrder=x.SortOrder,DocumentCode=x.DocumentCode,DocumentName=x.DocumentName,DocumentType=x.DocumentType,CategoryId=x.CategoryId,CategoryCode=x.Category.CategoryCode,CategoryName=x.Category.CategoryName,
                        CurrentVersionNo=x.CurrentVersionNo,CurrentPublishDate=x.CurrentPublishDate,CurrentEffectiveDate=x.CurrentEffectiveDate,
                        ParentIsoDocumentId=x.ParentIsoDocumentId,ParentIsoDocumentCode=x.ParentIsoDocument==null?null:x.ParentIsoDocument.DocumentCode,ParentIsoDocumentName=x.ParentIsoDocument==null?null:x.ParentIsoDocument.DocumentName,
                        ParentInternalDocumentId=x.ParentInternalDocumentId,ParentInternalDocumentCode=x.ParentInternalDocument==null?null:x.ParentInternalDocument.DocumentCode,ParentInternalDocumentName=x.ParentInternalDocument==null?null:x.ParentInternalDocument.DocumentName,
                        Status=x.Status,AccessScope=x.AccessScope,IsDownloadable=x.IsDownloadable,IsActive=x.IsActive,
                        VersionCount=_db.InternalDocumentVersions.Count(v=>v.DocumentId==x.Id&&v.DeletedAt==null),
                        CurrentFileMasterId=_db.InternalDocumentVersions.Where(v=>v.Id==x.CurrentVersionId&&v.DeletedAt==null).Select(v=>v.FileMasterId).FirstOrDefault(),
                        CurrentFileExtension=_db.InternalDocumentVersions.Where(v=>v.Id==x.CurrentVersionId&&v.DeletedAt==null).Select(v=>v.FileMaster==null?null:v.FileMaster.FileExtension).FirstOrDefault(),
                        CurrentFileName=_db.InternalDocumentVersions.Where(v=>v.Id==x.CurrentVersionId&&v.DeletedAt==null).Select(v=>string.IsNullOrWhiteSpace(v.DisplayFileName)?v.OriginalFileName:v.DisplayFileName).FirstOrDefault()
                    }).ToListAsync(cancellationToken);

                foreach (var item in items)
                {
                    item.RelatedForms = relatedForms.Where(x => x.ParentInternalDocumentId == item.Id).ToList();
                }
            }

            await EnrichSupportAsync(items, cancellationToken);
            return new PagedResult<InternalDocumentListItemDto>{Items=items,TotalCount=total,PageIndex=filter.PageIndex,PageSize=filter.PageSize};
        }
        private async Task<IQueryable<InternalDocumentMaster>> BuildListQueryAsync(InternalDocumentListFilterDto filter, CancellationToken cancellationToken)
        {
            var q=_db.InternalDocumentMasters.AsNoTracking().Include(x=>x.Category).Include(x=>x.OwnerDepartment).Where(x=>x.DeletedAt==null).AsQueryable();
            if(!string.IsNullOrWhiteSpace(filter.Keyword)){var k=filter.Keyword.Trim(); q=q.Where(x=>(x.DocumentCode!=null&&x.DocumentCode.Contains(k))||x.DocumentName.Contains(k)||(x.DocumentNameEn!=null&&x.DocumentNameEn.Contains(k))||(x.Description!=null&&x.Description.Contains(k))||(x.CurrentVersionNo!=null&&x.CurrentVersionNo.Contains(k)));}
            if(!string.IsNullOrWhiteSpace(filter.DocumentType)){var t=filter.DocumentType.Trim(); q=q.Where(x=>x.DocumentType==t);}
            if(filter.RootCategoryId.HasValue)
            {
                var categoryIds = await GetCategoryTreeIdsAsync(filter.RootCategoryId.Value, cancellationToken);
                q = categoryIds.Count == 0 ? q.Where(_ => false) : q.Where(x => categoryIds.Contains(x.CategoryId));
            }
            if(filter.CategoryId.HasValue) q=q.Where(x=>x.CategoryId==filter.CategoryId.Value);
            if(!string.IsNullOrWhiteSpace(filter.Status)){var s=filter.Status.Trim(); q=q.Where(x=>x.Status==s);}            
            if(!string.IsNullOrWhiteSpace(filter.AccessScope)){var a=filter.AccessScope.Trim(); q=q.Where(x=>x.AccessScope==a);}            
            if(filter.IsActive.HasValue) q=q.Where(x=>x.IsActive==filter.IsActive.Value); else q=q.Where(x=>x.IsActive);
            if(filter.IsDownloadable.HasValue) q=q.Where(x=>x.IsDownloadable==filter.IsDownloadable.Value);
            q=q.Where(x => x.IsActive && (x.AccessScope == "INTERNAL" || x.AccessScope == "DEPARTMENT"
                || x.Permissions.Any(p => p.IsActive && p.DeletedAt == null && p.CanView)));
            if (filter.ParentInternalDocumentId.HasValue) q = q.Where(x => x.ParentInternalDocumentId == filter.ParentInternalDocumentId);
            if (!string.IsNullOrWhiteSpace(filter.SupportTypeCode)) q = q.Where(x => x.SupportTypeCode == filter.SupportTypeCode);
            if (filter.DateFrom.HasValue) { var start = filter.DateFrom.Value.Date.AddHours(-8); q = q.Where(x => (x.UpdatedAt ?? x.CreatedAt) >= start); }
            if (filter.DateTo.HasValue) { var end = filter.DateTo.Value.Date.AddDays(1).AddHours(-8); q = q.Where(x => (x.UpdatedAt ?? x.CreatedAt) < end); }
            return q;
        }
        private static IQueryable<InternalDocumentMaster> SortListQuery(IQueryable<InternalDocumentMaster> q, string? field, string? direction)
        {
            var desc=(direction??"asc").Equals("desc",StringComparison.OrdinalIgnoreCase);
            q=(field??"SortOrder") switch {
                "DocumentCode"=>desc?q.OrderByDescending(x=>x.DocumentCode).ThenByDescending(x=>x.Id):q.OrderBy(x=>x.DocumentCode).ThenBy(x=>x.Id),
                "DocumentName"=>desc?q.OrderByDescending(x=>x.DocumentName).ThenByDescending(x=>x.Id):q.OrderBy(x=>x.DocumentName).ThenBy(x=>x.Id),
                "DocumentType"=>desc?q.OrderByDescending(x=>x.DocumentType).ThenByDescending(x=>x.Id):q.OrderBy(x=>x.DocumentType).ThenBy(x=>x.Id),
                "Status"=>desc?q.OrderByDescending(x=>x.Status).ThenByDescending(x=>x.Id):q.OrderBy(x=>x.Status).ThenBy(x=>x.Id),
                "CurrentVersionNo"=>desc?q.OrderByDescending(x=>x.CurrentVersionNo).ThenByDescending(x=>x.Id):q.OrderBy(x=>x.CurrentVersionNo).ThenBy(x=>x.Id),
                "UpdatedAt"=>desc?q.OrderByDescending(x=>x.UpdatedAt??x.CreatedAt).ThenByDescending(x=>x.Id):q.OrderBy(x=>x.UpdatedAt??x.CreatedAt).ThenBy(x=>x.Id),
                "CurrentPublishDate"=>desc?q.OrderByDescending(x=>x.CurrentPublishDate).ThenByDescending(x=>x.Id):q.OrderBy(x=>x.CurrentPublishDate).ThenBy(x=>x.Id),
                _=>desc?q.OrderByDescending(x=>x.SortOrder).ThenByDescending(x=>x.Id):q.OrderBy(x=>x.SortOrder).ThenBy(x=>x.Id)
            };
            return q;
        }
        public async Task<int?> GetSopPageIndexAsync(int parentId, InternalDocumentListFilterDto filter, CancellationToken cancellationToken = default)
        {
            var q = await BuildListQueryAsync(filter, cancellationToken);
            var ids = await SortListQuery(q, filter.SortField, filter.SortDirection).Select(x => x.Id).ToListAsync(cancellationToken);
            var index = ids.IndexOf(parentId);
            var size = new[] { 10, 20, 50, 100 }.Contains(filter.PageSize) ? filter.PageSize : 20;
            return index < 0 ? null : index / size + 1;
        }
        public async Task<InternalDocumentDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            var result = await _db.InternalDocumentMasters.AsNoTracking().Include(x=>x.Category).Include(x=>x.OwnerDepartment).Include(x=>x.OwnerEmployee).Include(x=>x.ParentIsoDocument).Include(x=>x.ParentInternalDocument).Where(x=>x.Id==id&&x.DeletedAt==null).Select(x=>new InternalDocumentDto{Id=x.Id,DocumentCode=x.DocumentCode,DocumentName=x.DocumentName,DocumentNameEn=x.DocumentNameEn,DocumentType=x.DocumentType,CategoryId=x.CategoryId,CategoryCode=x.Category.CategoryCode,CategoryName=x.Category.CategoryName,OwnerDepartmentId=x.OwnerDepartmentId,OwnerDepartmentName=x.OwnerDepartment==null?null:x.OwnerDepartment.DepartmentName,OwnerEmployeeId=x.OwnerEmployeeId,OwnerEmployeeName=x.OwnerEmployee==null?null:x.OwnerEmployee.DisplayName,ParentIsoDocumentId=x.ParentIsoDocumentId,ParentIsoDocumentCode=x.ParentIsoDocument==null?null:x.ParentIsoDocument.DocumentCode,ParentIsoDocumentName=x.ParentIsoDocument==null?null:x.ParentIsoDocument.DocumentName,ParentInternalDocumentId=x.ParentInternalDocumentId,ParentInternalDocumentCode=x.ParentInternalDocument==null?null:x.ParentInternalDocument.DocumentCode,ParentInternalDocumentName=x.ParentInternalDocument==null?null:x.ParentInternalDocument.DocumentName,CurrentFileMasterId=x.CurrentVersion==null?null:x.CurrentVersion.FileMasterId,CurrentVersionId=x.CurrentVersionId,CurrentVersionNo=x.CurrentVersionNo,CurrentPublishDate=x.CurrentPublishDate,CurrentEffectiveDate=x.CurrentEffectiveDate,Status=x.Status,AccessScope=x.AccessScope,IsDownloadable=x.IsDownloadable,Description=x.Description,SortOrder=x.SortOrder,IsActive=x.IsActive,VersionCount=_db.InternalDocumentVersions.Count(v=>v.DocumentId==x.Id&&v.DeletedAt==null),CurrentFileName=_db.InternalDocumentVersions.Where(v=>v.Id==x.CurrentVersionId).Select(v=>string.IsNullOrWhiteSpace(v.DisplayFileName)?v.OriginalFileName:v.DisplayFileName).FirstOrDefault(),CreatedAt=x.CreatedAt,UpdatedAt=x.UpdatedAt}).FirstOrDefaultAsync(cancellationToken);
            if (result != null) await EnrichSupportAsync(new[] { result }, cancellationToken);
            return result;
        }
        public async Task<InternalDocumentEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        { var x=await _db.InternalDocumentMasters.AsNoTracking().Include(x=>x.CurrentVersion).FirstOrDefaultAsync(x=>x.Id==id&&x.DeletedAt==null,cancellationToken)??throw new KeyNotFoundException(); return new InternalDocumentEditDto{Id=x.Id,NewApplicableParentVersionId=x.CurrentVersion?.ApplicableParentVersionId,SupportTypeCode=x.SupportTypeCode,DocumentCode=x.DocumentCode,DocumentName=x.DocumentName,DocumentNameEn=x.DocumentNameEn,DocumentType=x.DocumentType,CategoryId=x.CategoryId,OwnerDepartmentId=x.OwnerDepartmentId,OwnerEmployeeId=x.OwnerEmployeeId,ParentIsoDocumentId=x.ParentIsoDocumentId,ParentInternalDocumentId=x.ParentInternalDocumentId,Status=x.Status,AccessScope=x.AccessScope,IsDownloadable=x.IsDownloadable,Description=x.Description,SortOrder=x.SortOrder,IsActive=x.IsActive}; }
        public async Task<IReadOnlyList<InternalDocumentOptionDto>> GetDepartmentOptionsAsync(CancellationToken cancellationToken = default)
            => await _db.Departments.AsNoTracking().Where(x=>x.IsActive).OrderBy(x=>x.SortOrder).ThenBy(x=>x.DepartmentCode).Select(x=>new InternalDocumentOptionDto{Id=x.Id,Code=x.DepartmentCode,Name=x.DepartmentName}).ToListAsync(cancellationToken);
        public async Task<IReadOnlyList<InternalDocumentOptionDto>> GetEmployeeOptionsAsync(CancellationToken cancellationToken = default)
            => await _db.Employees.AsNoTracking().Where(x=>x.IsActive).OrderBy(x=>x.EmployeeNo).Select(x=>new InternalDocumentOptionDto{Id=x.Id,Code=x.EmployeeNo??string.Empty,Name=x.DisplayName}).ToListAsync(cancellationToken);
        public async Task<IReadOnlyList<InternalDocumentOptionDto>> GetIsoParentDocumentOptionsAsync(CancellationToken cancellationToken = default)
            => await _db.IsoDocumentMasters.AsNoTracking()
                .Where(x => !x.IsForm && x.IsActive && x.DeletedAt == null)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.DocumentCode)
                .Select(x => new InternalDocumentOptionDto { Id = x.Id, Code = x.DocumentCode, Name = x.DocumentName })
                .ToListAsync(cancellationToken);
        public async Task<IReadOnlyList<InternalDocumentOptionDto>> GetInternalParentDocumentOptionsAsync(int? excludeDocumentId = null, CancellationToken cancellationToken = default)
            => await _db.InternalDocumentMasters.AsNoTracking()
                .Where(x => x.DocumentType != InternalDocumentConstants.Form && x.IsActive && x.DeletedAt == null && (!excludeDocumentId.HasValue || x.Id != excludeDocumentId.Value))
                .OrderBy(x => x.SortOrder).ThenBy(x => x.DocumentCode)
                .Select(x => new InternalDocumentOptionDto { Id = x.Id, Code = x.DocumentCode ?? string.Empty, Name = x.DocumentName })
                .ToListAsync(cancellationToken);
        // Compatibility entry point: requesting a number is now a read-only preview.
        public Task<string> GenerateDocumentCodeAsync(string documentType, int categoryId, CancellationToken cancellationToken = default)
            => PreviewDocumentCodeAsync(documentType, categoryId, cancellationToken);

        public Task<string> PreviewDocumentCodeAsync(string documentType, int categoryId, CancellationToken cancellationToken = default)
            => GetNextDocumentCodeAsync(documentType, categoryId, allocate: false, cancellationToken: cancellationToken);

        private Task<string> AllocateDocumentCodeAsync(string documentType, int categoryId, CancellationToken cancellationToken)
        {
            if (_db.Database.CurrentTransaction == null ||
                _db.Database.CurrentTransaction.GetDbTransaction().IsolationLevel != IsolationLevel.Serializable)
                throw new InvalidOperationException("Document number allocation requires a Serializable create transaction.");
            return GetNextDocumentCodeAsync(documentType, categoryId, allocate: true, cancellationToken: cancellationToken);
        }

        private async Task<string> GetNextDocumentCodeAsync(string documentType, int categoryId, bool allocate, CancellationToken cancellationToken)
        {
            var normalizedType = (documentType ?? string.Empty).Trim().ToUpperInvariant();
            if (!AllowedTypes.Contains(normalizedType))
                throw new InvalidOperationException("請先選擇正確的文件類型。");
            var category = await _db.InternalDocumentCategories.AsNoTracking()
                .Where(x => x.Id == categoryId && x.DocumentType == normalizedType && x.IsActive && x.DeletedAt == null)
                .Select(x => new { x.CategoryCode }).FirstOrDefaultAsync(cancellationToken);
            if (category == null)
                throw new InvalidOperationException("請先選擇目前文件類型可用的文件分類。");

            var sequenceKey = GetDocumentSequenceKey(normalizedType);
            // Lock the unique DocType/Year row (or missing-row key range) before reading document maxima.
            // Preview deliberately uses neither these locks nor a tracking query.
            var sequence = allocate
                ? await _db.NumberingSequences.FromSqlInterpolated(
                    $"SELECT * FROM [com].[NumberingSequence] WITH (UPDLOCK,HOLDLOCK) WHERE [DocType]={sequenceKey} AND [Year]=0")
                    .SingleOrDefaultAsync(cancellationToken)
                : await _db.NumberingSequences.AsNoTracking()
                    .SingleOrDefaultAsync(x => x.DocType == sequenceKey && x.Year == 0, cancellationToken);
            if (normalizedType == InternalDocumentConstants.SopSupport && sequence != null
                && (sequence.Prefix != "SOPS" || sequence.Padding != 3 || !sequence.IsActive || sequence.CurrentNo < 0))
                throw new InvalidOperationException("Documents.SopSupport.SequenceConflict");
            var existingCodes = await _db.InternalDocumentMasters.AsNoTracking()
                .Where(x => x.DocumentType == normalizedType && (x.DeletedAt == null || normalizedType == InternalDocumentConstants.Sop || normalizedType == InternalDocumentConstants.SopSupport)
                    && x.DocumentCode != null && x.DocumentCode != string.Empty)
                .Select(x => x.DocumentCode!).ToListAsync(cancellationToken);
            var existingMax = existingCodes.Count == 0 ? 0 : existingCodes.Max(ExtractTrailingSequence);
            var nextSequence = checked(Math.Max(sequence?.CurrentNo ?? 0, existingMax) + 1);
            var prefix = GetDocumentCodePrefix(normalizedType, category.CategoryCode);
            if (allocate)
            {
                if (sequence == null)
                {
                    sequence = new NumberingSequence { DocType = sequenceKey, Prefix = prefix, Year = 0,
                        CurrentNo = nextSequence, Padding = 3, IsActive = true, CreatedAt = DateTime.UtcNow };
                    _db.NumberingSequences.Add(sequence);
                }
                else
                {
                    sequence.Prefix = prefix;
                    sequence.CurrentNo = nextSequence;
                    sequence.Padding = 3;
                    sequence.IsActive = true;
                    sequence.UpdatedAt = DateTime.UtcNow;
                }
            }
            // The owning Create saves the document and sequence together; preview never saves or commits.
            return $"{prefix}-{nextSequence:D3}";
        }
        private async Task EnsureParentInternalDocumentAsync(InternalDocumentEditDto model, CancellationToken cancellationToken)
        {
            if (!model.DocumentType.Equals(InternalDocumentConstants.Form, StringComparison.OrdinalIgnoreCase) || !model.ParentInternalDocumentId.HasValue)
                return;
            if (model.Id.HasValue && model.ParentInternalDocumentId.Value == model.Id.Value)
                throw new InvalidOperationException("上層公司文件不可指定為自己。");
            var exists = await _db.InternalDocumentMasters.AsNoTracking().AnyAsync(
                x => x.Id == model.ParentInternalDocumentId.Value && x.DocumentType != InternalDocumentConstants.Form && x.IsActive && x.DeletedAt == null,
                cancellationToken);
            if (!exists)
                throw new InvalidOperationException("指定的上層公司文件不存在、已停用或不是可關聯的公司文件。");
        }

        private async Task EnsureParentIsoDocumentAsync(InternalDocumentEditDto model, CancellationToken cancellationToken)
        {
            if (!model.DocumentType.Equals(InternalDocumentConstants.Form, StringComparison.OrdinalIgnoreCase) || !model.ParentIsoDocumentId.HasValue)
            {
                return;
            }

            var exists = await _db.IsoDocumentMasters.AsNoTracking().AnyAsync(
                x => x.Id == model.ParentIsoDocumentId.Value && !x.IsForm && x.IsActive && x.DeletedAt == null,
                cancellationToken);
            if (!exists)
            {
                throw new InvalidOperationException("指定的上層辦法／文件不存在、已停用或不是可關聯的標準文件。");
            }
        }

        public async Task<int> CreateAsync(InternalDocumentEditDto m, string? userId=null, CancellationToken cancellationToken=default)
        {
            await using var transaction = _db.Database.CurrentTransaction == null
                ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken) : null;
            try
            {
                if (!m.CategoryId.HasValue) throw new InvalidOperationException("請選擇文件分類。");
                m.DocumentType = (m.DocumentType ?? string.Empty).Trim().ToUpperInvariant();
                // Never validate uniqueness or insert using the posted preview candidate.
                m.DocumentCode = await AllocateDocumentCodeAsync(m.DocumentType, m.CategoryId.Value, cancellationToken);
                Validate(m);
                await ValidateSupportAsync(m, null, cancellationToken);
                await EnsureUniqueAsync(m, null, cancellationToken);
                await EnsureCategoryAsync(m, cancellationToken);
                await EnsureParentIsoDocumentAsync(m, cancellationToken);
                await EnsureParentInternalDocumentAsync(m, cancellationToken);
                var e=new InternalDocumentMaster{SupportTypeCode=m.DocumentType==InternalDocumentConstants.SopSupport?m.SupportTypeCode:null,DocumentCode=NormalizeNullable(m.DocumentCode),DocumentName=m.DocumentName.Trim(),DocumentNameEn=NormalizeNullable(m.DocumentNameEn),DocumentType=m.DocumentType.Trim(),CategoryId=m.CategoryId!.Value,OwnerDepartmentId=m.OwnerDepartmentId,OwnerEmployeeId=m.OwnerEmployeeId,ParentIsoDocumentId=m.DocumentType.Equals(InternalDocumentConstants.Form,StringComparison.OrdinalIgnoreCase)?m.ParentIsoDocumentId:null,ParentInternalDocumentId=(m.DocumentType.Equals(InternalDocumentConstants.Form,StringComparison.OrdinalIgnoreCase)||m.DocumentType.Equals(InternalDocumentConstants.SopSupport,StringComparison.OrdinalIgnoreCase))?m.ParentInternalDocumentId:null,Status=m.Status.Trim(),AccessScope=m.AccessScope.Trim(),IsDownloadable=m.IsDownloadable,Description=NormalizeNullable(m.Description),SortOrder=m.SortOrder,IsActive=m.IsActive,CreatedById=userId,CreatedAt=DateTime.UtcNow}; if (m.DocumentType == InternalDocumentConstants.SopSupport)
                e.SortOrder = (await _db.InternalDocumentMasters.Where(x => x.DocumentType == InternalDocumentConstants.SopSupport
                    && x.ParentInternalDocumentId == m.ParentInternalDocumentId && x.DeletedAt == null).MaxAsync(x => (int?)x.SortOrder, cancellationToken) ?? 0) + 10;
                _db.InternalDocumentMasters.Add(e);
                await _db.SaveChangesAsync(cancellationToken);
                if (transaction != null) await transaction.CommitAsync(cancellationToken);
                return e.Id;
            }
            catch
            {
                if (transaction != null)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    _db.ChangeTracker.Clear();
                }
                throw;
            }
        }
        public async Task UpdateAsync(InternalDocumentEditDto m, string? userId=null, CancellationToken cancellationToken=default)
        { if(!m.Id.HasValue) throw new InvalidOperationException("缺少文件識別碼。");
            await using var supportTransaction = m.DocumentType == InternalDocumentConstants.SopSupport ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken) : null;
            Validate(m); await EnsureUniqueAsync(m,m.Id.Value,cancellationToken); await EnsureCategoryAsync(m,cancellationToken); await EnsureParentIsoDocumentAsync(m,cancellationToken); await EnsureParentInternalDocumentAsync(m,cancellationToken); var e=await _db.InternalDocumentMasters.FirstOrDefaultAsync(x=>x.Id==m.Id.Value&&x.DeletedAt==null,cancellationToken)??throw new KeyNotFoundException(); if (e.DocumentType == InternalDocumentConstants.Sop
                && (!string.Equals(m.DocumentType, e.DocumentType, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(NormalizeNullable(m.DocumentCode), e.DocumentCode, StringComparison.Ordinal)))
                throw new InvalidOperationException("Documents.SopImmutableCode");
            await ValidateSupportAsync(m, e, cancellationToken);
            if (e.DocumentType == InternalDocumentConstants.SopSupport)
            {
                if (m.DocumentType != e.DocumentType || NormalizeNullable(m.DocumentCode) != e.DocumentCode)
                    throw new InvalidOperationException("Documents.SopSupport.ImmutableCode");
                await AuditSupportChangesAsync(e, m, userId, cancellationToken);
                if (e.ParentInternalDocumentId != m.ParentInternalDocumentId)
                {
                    var versions = await _db.InternalDocumentVersions.Where(x => x.DocumentId == e.Id && x.ApplicableParentVersionId != null).ToListAsync(cancellationToken);
                    foreach (var version in versions)
                    {
                        await _audit.AddPendingAsync(new AuditLogCreateDto { Action="SOP_SUPPORT_REBIND_VERSION", TargetType="InternalDocumentVersion", TargetId=version.Id.ToString(), ActorUserId=userId,
                            OldValuesJson=System.Text.Json.JsonSerializer.Serialize(new { version.ApplicableParentVersionId }), NewValuesJson="{\"ApplicableParentVersionId\":null}", Summary="Clear applicable parent version after SOP rebind" }, cancellationToken);
                        version.ApplicableParentVersionId = null;
                        version.UpdatedById = userId; version.UpdatedAt = DateTime.UtcNow;
                    }
                }
            }
            if (e.DocumentType == InternalDocumentConstants.SopSupport && m.UpdateCurrentApplicableVersion && e.CurrentVersionId.HasValue)
            {
                var current = await _db.InternalDocumentVersions.SingleAsync(x => x.Id == e.CurrentVersionId && x.DeletedAt == null, cancellationToken);
                if (m.NewApplicableParentVersionId.HasValue && !await _db.InternalDocumentVersions.AnyAsync(x =>
                    x.Id == m.NewApplicableParentVersionId && x.DocumentId == m.ParentInternalDocumentId && x.DeletedAt == null
                    && (x.Status == "Draft" || x.Status == "Published" || x.Id == current.ApplicableParentVersionId), cancellationToken))
                    throw new InvalidOperationException("Documents.SopSupport.InvalidApplicableVersion");
                if (current.ApplicableParentVersionId != m.NewApplicableParentVersionId)
                {
                    await _audit.AddPendingAsync(new AuditLogCreateDto { Action="SOP_SUPPORT_APPLICABLE_VERSION",
                        TargetType="InternalDocumentVersion", TargetId=current.Id.ToString(), ActorUserId=userId,
                        OldValuesJson=System.Text.Json.JsonSerializer.Serialize(new { current.ApplicableParentVersionId }),
                        NewValuesJson=System.Text.Json.JsonSerializer.Serialize(new { ApplicableParentVersionId=m.NewApplicableParentVersionId }) }, cancellationToken);
                    current.ApplicableParentVersionId=m.NewApplicableParentVersionId;
                    current.UpdatedById=userId; current.UpdatedAt=DateTime.UtcNow;
                }
            }
            e.SupportTypeCode = m.DocumentType == InternalDocumentConstants.SopSupport ? m.SupportTypeCode : null;
            e.DocumentCode=NormalizeNullable(m.DocumentCode); e.DocumentName=m.DocumentName.Trim(); e.DocumentNameEn=NormalizeNullable(m.DocumentNameEn); e.DocumentType=m.DocumentType.Trim(); e.CategoryId=m.CategoryId!.Value; e.OwnerDepartmentId=m.OwnerDepartmentId; e.OwnerEmployeeId=m.OwnerEmployeeId; e.ParentIsoDocumentId=m.DocumentType.Equals(InternalDocumentConstants.Form,StringComparison.OrdinalIgnoreCase)?m.ParentIsoDocumentId:null; e.ParentInternalDocumentId=(m.DocumentType.Equals(InternalDocumentConstants.Form,StringComparison.OrdinalIgnoreCase)||m.DocumentType.Equals(InternalDocumentConstants.SopSupport,StringComparison.OrdinalIgnoreCase))?m.ParentInternalDocumentId:null; e.Status=m.Status.Trim(); e.AccessScope=m.AccessScope.Trim(); e.IsDownloadable=m.IsDownloadable; e.Description=NormalizeNullable(m.Description); e.SortOrder=m.SortOrder; e.IsActive=m.IsActive; e.UpdatedById=userId; e.UpdatedAt=DateTime.UtcNow; await _db.SaveChangesAsync(cancellationToken); if (supportTransaction != null) await supportTransaction.CommitAsync(cancellationToken); }
        public async Task DeleteAsync(int id, string? userId=null, CancellationToken cancellationToken=default)
        { var e=await _db.InternalDocumentMasters.FirstOrDefaultAsync(x=>x.Id==id&&x.DeletedAt==null,cancellationToken)??throw new KeyNotFoundException(); e.IsActive=false; e.Status="Archived"; e.DeletedById=userId; e.DeletedAt=DateTime.UtcNow; e.UpdatedById=userId; e.UpdatedAt=DateTime.UtcNow; await _db.SaveChangesAsync(cancellationToken); }
        private static string GetDocumentSequenceKey(string documentType) => documentType switch
        {
            InternalDocumentConstants.Regulation => "IDOC_REG",
            InternalDocumentConstants.FinancePolicy => "IDOC_FIN_POLICY",
            InternalDocumentConstants.Presentation => "IDOC_PPT",
            InternalDocumentConstants.Form => "IDOC_FORM",
            InternalDocumentConstants.General => "IDOC_GEN",
            InternalDocumentConstants.Sop => "IDOC_SOP",
            InternalDocumentConstants.SopSupport => "IDOC_SOP_SUPPORT",
            _ => throw new InvalidOperationException("文件類型不正確。")
        };

        private static string GetDocumentCodePrefix(string documentType, string categoryCode) => documentType switch
        {
            InternalDocumentConstants.Regulation => "HR-REG",
            InternalDocumentConstants.FinancePolicy => "FIN-POL",
            InternalDocumentConstants.Presentation => "PPT",
            InternalDocumentConstants.Form => $"FRM-{GetCategoryNumberToken(categoryCode)}",
            InternalDocumentConstants.General => "GEN",
            InternalDocumentConstants.Sop => "SOP",
            InternalDocumentConstants.SopSupport => "SOPS",
            _ => throw new InvalidOperationException("文件類型不正確。")
        };

        private static string GetCategoryNumberToken(string categoryCode)
        {
            var token = (categoryCode ?? string.Empty).Trim().ToUpperInvariant();
            if (token.EndsWith("_FORM", StringComparison.Ordinal)) token = token[..^5];
            if (token.EndsWith("-FORM", StringComparison.Ordinal)) token = token[..^5];
            if (token == "ADMIN") token = "ADM";

            var chars = token.Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray();
            token = new string(chars).Trim('-');
            while (token.Contains("--", StringComparison.Ordinal)) token = token.Replace("--", "-", StringComparison.Ordinal);
            if (string.IsNullOrWhiteSpace(token)) token = "GEN";
            return token.Length <= 12 ? token : token[..12];
        }

        private static int ExtractTrailingSequence(string? documentCode)
        {
            if (string.IsNullOrWhiteSpace(documentCode)) return 0;
            var value = documentCode.Trim();
            var index = value.Length - 1;
            while (index >= 0 && char.IsDigit(value[index])) index--;
            if (index == value.Length - 1) return 0;
            return int.TryParse(value[(index + 1)..], out var sequence) ? sequence : 0;
        }


        private async Task<HashSet<int>> GetCategoryTreeIdsAsync(int rootCategoryId, CancellationToken cancellationToken)
        {
            var nodes = await _db.InternalDocumentCategories
                .AsNoTracking()
                .Where(x => x.IsActive && x.DeletedAt == null)
                .Select(x => new { x.Id, x.ParentCategoryId })
                .ToListAsync(cancellationToken);

            if (!nodes.Any(x => x.Id == rootCategoryId && !x.ParentCategoryId.HasValue))
            {
                return new HashSet<int>();
            }

            var result = new HashSet<int> { rootCategoryId };
            var pending = new Queue<int>();
            pending.Enqueue(rootCategoryId);

            while (pending.Count > 0)
            {
                var parentId = pending.Dequeue();
                foreach (var child in nodes.Where(x => x.ParentCategoryId == parentId))
                {
                    if (result.Add(child.Id))
                    {
                        pending.Enqueue(child.Id);
                    }
                }
            }

            return result;
        }

        private static string? NormalizeNullable(string? v)=>string.IsNullOrWhiteSpace(v)?null:v.Trim();
        private static void Validate(InternalDocumentEditDto m){ if (string.Equals(m.DocumentType, InternalDocumentConstants.Sop, StringComparison.OrdinalIgnoreCase))
            {
                var code = NormalizeNullable(m.DocumentCode);
                if (code == null || !System.Text.RegularExpressions.Regex.IsMatch(code, @"^SOP-[0-9]{3,}$")
                    || !int.TryParse(code[4..], out var number) || number <= 0)
                    throw new InvalidOperationException("Documents.SopInvalidCode");
            }
            if(!AllowedTypes.Contains(m.DocumentType)) throw new InvalidOperationException("文件類型不正確。"); if(!AllowedStatuses.Contains(m.Status)) throw new InvalidOperationException("文件狀態不正確。"); if(!AllowedScopes.Contains(m.AccessScope)) throw new InvalidOperationException("存取範圍不正確。"); if(!m.CategoryId.HasValue) throw new InvalidOperationException("請選擇文件分類。"); if(string.IsNullOrWhiteSpace(m.DocumentName)) throw new InvalidOperationException("文件名稱不可空白。"); }
        private async Task EnsureUniqueAsync(InternalDocumentEditDto m,int? id,CancellationToken ct){ var code=NormalizeNullable(m.DocumentCode); if(code==null) return; var exists=await _db.InternalDocumentMasters.AnyAsync(x=>x.DocumentCode==code&&(x.DeletedAt==null||m.DocumentType==InternalDocumentConstants.Sop||m.DocumentType==InternalDocumentConstants.SopSupport)&&(!id.HasValue||x.Id!=id.Value),ct); if(exists) throw new InvalidOperationException("文件編號不可重複。");}
        private async Task EnsureCategoryAsync(InternalDocumentEditDto m,CancellationToken ct){ var ok=await _db.InternalDocumentCategories.AnyAsync(x=>x.Id==m.CategoryId&&x.DocumentType==m.DocumentType&&x.IsActive&&x.DeletedAt==null,ct); if(!ok) throw new InvalidOperationException("文件分類不存在或不屬於目前文件類型。"); }
    }
}
