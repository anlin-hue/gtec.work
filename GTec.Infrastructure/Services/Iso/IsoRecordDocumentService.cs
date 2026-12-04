using GTec.Application.Common.Models;
using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Iso
{
    public class IsoRecordDocumentService : IIsoRecordDocumentService
    {
        private readonly ApplicationDbContext _db;
        private readonly IIsoRecordAccessService _accessService;

        public IsoRecordDocumentService(
            ApplicationDbContext db,
            IIsoRecordAccessService accessService)
        {
            _db = db;
            _accessService = accessService;
        }

        public async Task<PagedResult<IsoRecordDocumentListItemDto>> GetPagedListAsync(
            IsoRecordDocumentListFilterDto filter,
            string? currentUserId = null,
            CancellationToken cancellationToken = default)
        {
            NormalizeFilter(filter);

            var query = _db.IsoRecordDocuments
                .AsNoTracking()
                .Include(x => x.SourceDocumentVersion)
                .Include(x => x.OwnerDepartment)
                .Include(x => x.Project)
                .Include(x => x.Employee)
                .AsQueryable();


            var accessibleIds = await _accessService.GetAccessibleRecordDocumentIdsAsync(currentUserId, "View", cancellationToken);
            if (accessibleIds != null)
            {
                query = accessibleIds.Count == 0
                    ? query.Where(x => false)
                    : query.Where(x => accessibleIds.Contains(x.Id));
            }

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.RecordNo.Contains(keyword) ||
                    x.RecordTitle.Contains(keyword) ||
                    x.FormCode.Contains(keyword) ||
                    x.FormName.Contains(keyword) ||
                    x.ReferenceNo.Contains(keyword) ||
                    (x.Employee != null && ((x.Employee.EmployeeNo != null && x.Employee.EmployeeNo.Contains(keyword)) || x.Employee.DisplayName.Contains(keyword))) ||
                    (x.Remark != null && x.Remark.Contains(keyword)));
            }

            if (filter.SourceDocumentId.HasValue)
            {
                query = query.Where(x => x.SourceDocumentId == filter.SourceDocumentId.Value);
            }

            if (filter.OwnerDepartmentId.HasValue)
            {
                query = query.Where(x => x.OwnerDepartmentId == filter.OwnerDepartmentId.Value);
            }

            if (filter.ProjectId.HasValue)
            {
                query = query.Where(x => x.ProjectId == filter.ProjectId.Value);
            }

            if (filter.EmployeeId.HasValue)
            {
                query = query.Where(x => x.EmployeeId == filter.EmployeeId.Value);
            }

            if (!string.IsNullOrWhiteSpace(filter.ReferenceType))
            {
                var referenceType = filter.ReferenceType.Trim();
                query = query.Where(x => x.ReferenceType == referenceType);
            }

            if (!string.IsNullOrWhiteSpace(filter.AccessLevel))
            {
                var accessLevel = filter.AccessLevel.Trim();
                query = query.Where(x => x.AccessLevel == accessLevel);
            }

            if (!string.IsNullOrWhiteSpace(filter.Status))
            {
                var status = filter.Status.Trim();
                query = query.Where(x => x.Status == status);
            }

            if (filter.IsConfidential.HasValue)
            {
                query = query.Where(x => x.IsConfidential == filter.IsConfidential.Value);
            }

            if (filter.IsActive.HasValue)
            {
                query = query.Where(x => x.IsActive == filter.IsActive.Value);
            }
            else
            {
                query = query.Where(x => x.IsActive);
            }

            if (filter.RecordDateFrom.HasValue)
            {
                query = query.Where(x => x.RecordDate >= filter.RecordDateFrom.Value.Date);
            }

            if (filter.RecordDateTo.HasValue)
            {
                query = query.Where(x => x.RecordDate <= filter.RecordDateTo.Value.Date);
            }

            if (filter.RetentionUntilFrom.HasValue)
            {
                query = query.Where(x => x.RetentionUntil >= filter.RetentionUntilFrom.Value.Date);
            }

            if (filter.RetentionUntilTo.HasValue)
            {
                query = query.Where(x => x.RetentionUntil <= filter.RetentionUntilTo.Value.Date);
            }

            var totalCount = await query.CountAsync(cancellationToken);
            var sortField = (filter.SortField ?? "RecordDate").Trim();
            var sortDirection = (filter.SortDirection ?? "desc").Trim().ToLowerInvariant();
            var isDescending = sortDirection == "desc";

            query = sortField switch
            {
                "RecordNo" => isDescending ? query.OrderByDescending(x => x.RecordNo) : query.OrderBy(x => x.RecordNo),
                "RecordTitle" => isDescending ? query.OrderByDescending(x => x.RecordTitle) : query.OrderBy(x => x.RecordTitle),
                "FormCode" => isDescending ? query.OrderByDescending(x => x.FormCode) : query.OrderBy(x => x.FormCode),
                "OwnerDepartment" => isDescending ? query.OrderByDescending(x => x.OwnerDepartment.DepartmentCode) : query.OrderBy(x => x.OwnerDepartment.DepartmentCode),
                "Project" => isDescending ? query.OrderByDescending(x => x.Project!.ProjectNo) : query.OrderBy(x => x.Project!.ProjectNo),
                "ReferenceType" => isDescending ? query.OrderByDescending(x => x.ReferenceType) : query.OrderBy(x => x.ReferenceType),
                "RecordDate" => isDescending ? query.OrderByDescending(x => x.RecordDate) : query.OrderBy(x => x.RecordDate),
                "RetentionUntil" => isDescending ? query.OrderByDescending(x => x.RetentionUntil) : query.OrderBy(x => x.RetentionUntil),
                "AccessLevel" => isDescending ? query.OrderByDescending(x => x.AccessLevel) : query.OrderBy(x => x.AccessLevel),
                "Status" => isDescending ? query.OrderByDescending(x => x.Status) : query.OrderBy(x => x.Status),
                _ => query.OrderByDescending(x => x.RecordDate).ThenByDescending(x => x.Id)
            };

            var items = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new IsoRecordDocumentListItemDto
                {
                    Id = x.Id,
                    RecordNo = x.RecordNo,
                    RecordTitle = x.RecordTitle,
                    FormCode = x.FormCode,
                    FormName = x.FormName,
                    SourceVersionNo = x.SourceDocumentVersion == null ? null : x.SourceDocumentVersion.VersionNo,
                    OwnerDepartmentName = x.OwnerDepartment.DepartmentName,
                    ProjectNo = x.Project == null ? null : x.Project.ProjectNo,
                    ProjectName = x.Project == null ? null : x.Project.ProjectNameCN,
                    EmployeeId = x.EmployeeId,
                    EmployeeNo = x.Employee == null ? null : x.Employee.EmployeeNo,
                    EmployeeName = x.Employee == null ? null : x.Employee.DisplayName,
                    ReferenceType = x.ReferenceType,
                    ReferenceNo = x.ReferenceNo,
                    RecordDate = x.RecordDate,
                    SequenceNo = x.SequenceNo,
                    CurrentVersionNo = x.CurrentVersionNo,
                    CurrentFileMasterId = x.CurrentVersion == null ? null : x.CurrentVersion.FileMasterId,
                    CurrentFileExtension = x.CurrentVersion == null || x.CurrentVersion.FileMaster == null ? null : x.CurrentVersion.FileMaster.FileExtension,
                    VersionCount = _db.IsoRecordDocumentVersions.Count(v => v.RecordDocumentId == x.Id),
                    RetentionYears = x.RetentionYears,
                    RetentionUntil = x.RetentionUntil,
                    AccessLevel = x.AccessLevel,
                    IsConfidential = x.IsConfidential,
                    Status = x.Status,
                    IsActive = x.IsActive
                })
                .ToListAsync(cancellationToken);

            return new PagedResult<IsoRecordDocumentListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<IsoRecordDocumentDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            return await _db.IsoRecordDocuments
                .AsNoTracking()
                .Include(x => x.SourceDocumentVersion)
                .Include(x => x.OwnerDepartment)
                .Include(x => x.Project)
                .Include(x => x.Employee)
                .Where(x => x.Id == id)
                .Select(x => new IsoRecordDocumentDto
                {
                    Id = x.Id,
                    RecordNo = x.RecordNo,
                    RecordTitle = x.RecordTitle,
                    SourceDocumentId = x.SourceDocumentId,
                    SourceDocumentVersionId = x.SourceDocumentVersionId,
                    FormCode = x.FormCode,
                    FormName = x.FormName,
                    SourceVersionNo = x.SourceDocumentVersion == null ? null : x.SourceDocumentVersion.VersionNo,
                    SourcePublishDate = x.SourceDocumentVersion == null ? null : x.SourceDocumentVersion.PublishDate,
                    OwnerDepartmentId = x.OwnerDepartmentId,
                    OwnerDepartmentCode = x.OwnerDepartment.DepartmentCode,
                    OwnerDepartmentName = x.OwnerDepartment.DepartmentName,
                    ProjectId = x.ProjectId,
                    ProjectNo = x.Project == null ? null : x.Project.ProjectNo,
                    ProjectName = x.Project == null ? null : x.Project.ProjectNameCN,
                    EmployeeId = x.EmployeeId,
                    EmployeeNo = x.Employee == null ? null : x.Employee.EmployeeNo,
                    EmployeeName = x.Employee == null ? null : x.Employee.DisplayName,
                    ReferenceType = x.ReferenceType,
                    ReferenceNo = x.ReferenceNo,
                    RecordDate = x.RecordDate,
                    SequenceNo = x.SequenceNo,
                    CurrentVersionId = x.CurrentVersionId,
                    CurrentVersionNo = x.CurrentVersionNo,
                    CurrentFileMasterId = x.CurrentVersion == null ? null : x.CurrentVersion.FileMasterId,
                    CurrentFileExtension = x.CurrentVersion == null || x.CurrentVersion.FileMaster == null ? null : x.CurrentVersion.FileMaster.FileExtension,
                    VersionCount = _db.IsoRecordDocumentVersions.Count(v => v.RecordDocumentId == x.Id),
                    RetentionYears = x.RetentionYears,
                    RetentionUntil = x.RetentionUntil,
                    AccessLevel = x.AccessLevel,
                    IsConfidential = x.IsConfidential,
                    Status = x.Status,
                    Remark = x.Remark,
                    IsActive = x.IsActive,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<IsoRecordDocumentEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var model = await _db.IsoRecordDocuments
                .AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new IsoRecordDocumentEditDto
                {
                    Id = x.Id,
                    RecordNo = x.RecordNo,
                    RecordTitle = x.RecordTitle,
                    SourceDocumentId = x.SourceDocumentId,
                    SourceDocumentVersionId = x.SourceDocumentVersionId,
                    FormCode = x.FormCode,
                    FormName = x.FormName,
                    OwnerDepartmentId = x.OwnerDepartmentId,
                    ProjectId = x.ProjectId,
                    EmployeeId = x.EmployeeId,
                    ReferenceType = x.ReferenceType,
                    ReferenceNo = x.ReferenceNo,
                    RecordDate = x.RecordDate,
                    SequenceNo = x.SequenceNo,
                    RetentionYears = x.RetentionYears,
                    RetentionUntil = x.RetentionUntil,
                    AccessLevel = x.AccessLevel,
                    IsConfidential = x.IsConfidential,
                    Status = x.Status,
                    Remark = x.Remark,
                    IsActive = x.IsActive
                })
                .FirstOrDefaultAsync(cancellationToken);

            return model ?? throw new KeyNotFoundException("找不到指定的 ISO 記錄文件。");
        }

        public async Task<int> CreateAsync(IsoRecordDocumentEditDto model, string? currentUserId, CancellationToken cancellationToken = default)
        {
            await ApplySourceFormAsync(model, cancellationToken);
            await NormalizeModelAsync(model, cancellationToken);

            if (await _db.IsoRecordDocuments.AnyAsync(x => x.RecordNo == model.RecordNo, cancellationToken))
            {
                throw new InvalidOperationException("記錄編號已存在，請調整關聯編號、記錄日期或序號。");
            }

            var entity = new IsoRecordDocument
            {
                RecordNo = model.RecordNo!,
                RecordTitle = model.RecordTitle.Trim(),
                SourceDocumentId = model.SourceDocumentId,
                SourceDocumentVersionId = model.SourceDocumentVersionId,
                FormCode = model.FormCode.Trim(),
                FormName = model.FormName.Trim(),
                OwnerDepartmentId = model.OwnerDepartmentId,
                ProjectId = model.ProjectId,
                EmployeeId = model.EmployeeId,
                ReferenceType = model.ReferenceType.Trim(),
                ReferenceNo = model.ReferenceNo.Trim(),
                RecordDate = model.RecordDate.Date,
                SequenceNo = model.SequenceNo,
                RetentionYears = model.RetentionYears,
                RetentionUntil = model.RetentionUntil?.Date,
                AccessLevel = model.AccessLevel.Trim(),
                IsConfidential = model.IsConfidential,
                Status = model.Status.Trim(),
                Remark = model.Remark?.Trim(),
                IsActive = model.IsActive,
                CreatedById = currentUserId,
                CreatedAt = DateTime.UtcNow
            };

            _db.IsoRecordDocuments.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            return entity.Id;
        }

        public async Task UpdateAsync(IsoRecordDocumentEditDto model, string? currentUserId, CancellationToken cancellationToken = default)
        {
            if (!model.Id.HasValue)
            {
                throw new InvalidOperationException("缺少 ISO 記錄文件識別碼。");
            }

            await ApplySourceFormAsync(model, cancellationToken);
            await NormalizeModelAsync(model, cancellationToken);

            var entity = await _db.IsoRecordDocuments.FirstOrDefaultAsync(x => x.Id == model.Id.Value, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的 ISO 記錄文件。");

            if (await _db.IsoRecordDocuments.AnyAsync(x => x.Id != entity.Id && x.RecordNo == model.RecordNo, cancellationToken))
            {
                throw new InvalidOperationException("記錄編號已存在，請調整關聯編號、記錄日期或序號。");
            }

            entity.RecordNo = model.RecordNo!;
            entity.RecordTitle = model.RecordTitle.Trim();
            entity.SourceDocumentId = model.SourceDocumentId;
            entity.SourceDocumentVersionId = model.SourceDocumentVersionId;
            entity.FormCode = model.FormCode.Trim();
            entity.FormName = model.FormName.Trim();
            entity.OwnerDepartmentId = model.OwnerDepartmentId;
            entity.ProjectId = model.ProjectId;
            entity.EmployeeId = model.EmployeeId;
            entity.ReferenceType = model.ReferenceType.Trim();
            entity.ReferenceNo = model.ReferenceNo.Trim();
            entity.RecordDate = model.RecordDate.Date;
            entity.SequenceNo = model.SequenceNo;
            entity.RetentionYears = model.RetentionYears;
            entity.RetentionUntil = model.RetentionUntil?.Date;
            entity.AccessLevel = model.AccessLevel.Trim();
            entity.IsConfidential = model.IsConfidential;
            entity.Status = model.Status.Trim();
            entity.Remark = model.Remark?.Trim();
            entity.IsActive = model.IsActive;
            entity.UpdatedById = currentUserId;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeactivateAsync(int id, string? currentUserId, CancellationToken cancellationToken = default)
        {
            var entity = await _db.IsoRecordDocuments.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的 ISO 記錄文件。");

            entity.IsActive = false;
            entity.Status = "Voided";
            entity.DeletedById = currentUserId;
            entity.DeletedAt = DateTime.UtcNow;
            entity.UpdatedById = currentUserId;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<IsoRecordDocumentOptionDto>> GetSourceFormOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.IsoDocumentMasters
                .AsNoTracking()
                .Where(x => x.IsForm && x.IsActive)
                .OrderBy(x => x.DocumentCode)
                .Select(x => new IsoRecordDocumentOptionDto
                {
                    Id = x.Id,
                    Code = x.DocumentCode,
                    Name = x.DocumentName,
                    ExtraText = x.CurrentVersionNo
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<IsoRecordDocumentOptionDto>> GetSourceVersionOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.IsoDocumentVersions
                .AsNoTracking()
                .Include(x => x.Document)
                .Where(x => x.Document.IsForm && x.Document.IsActive && x.DeletedAt == null)
                .OrderBy(x => x.Document.DocumentCode)
                .ThenBy(x => x.VersionNo)
                .Select(x => new IsoRecordDocumentOptionDto
                {
                    Id = x.Id,
                    Code = x.Document.DocumentCode,
                    Name = x.Document.DocumentName,
                    ExtraText = $"第 {x.VersionNo} 版 / {x.PublishDate:yyyy/MM/dd}"
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<IsoRecordDocumentOptionDto>> GetDepartmentOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.Departments
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.DepartmentCode)
                .Select(x => new IsoRecordDocumentOptionDto
                {
                    Id = x.Id,
                    Code = x.DepartmentCode,
                    Name = x.DepartmentName
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<IsoRecordDocumentOptionDto>> GetProjectOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.Projects
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderByDescending(x => x.Year)
                .ThenBy(x => x.ProjectNo)
                .Select(x => new IsoRecordDocumentOptionDto
                {
                    Id = x.Id,
                    Code = x.ProjectNo,
                    Name = x.ProjectNameCN
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<IsoRecordDocumentOptionDto>> GetEmployeeOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.Employees
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.EmployeeNo ?? x.Email)
                .ThenBy(x => x.DisplayName)
                .Select(x => new IsoRecordDocumentOptionDto
                {
                    Id = x.Id,
                    Code = x.EmployeeNo ?? x.Email,
                    Name = x.DisplayName,
                    ExtraText = x.Email
                })
                .ToListAsync(cancellationToken);
        }

        private static void NormalizeFilter(IsoRecordDocumentListFilterDto filter)
        {
            if (filter.PageIndex <= 0) filter.PageIndex = 1;
            if (filter.PageSize <= 0) filter.PageSize = 20;
            if (filter.PageSize > 100) filter.PageSize = 100;
        }

        private async Task ApplySourceFormAsync(IsoRecordDocumentEditDto model, CancellationToken cancellationToken)
        {
            var source = await _db.IsoDocumentMasters
                .AsNoTracking()
                .Where(x => x.Id == model.SourceDocumentId && x.IsForm)
                .Select(x => new
                {
                    x.Id,
                    x.DocumentCode,
                    x.DocumentName,
                    x.CurrentVersionId
                })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("找不到指定的來源標準表單。");

            model.FormCode = source.DocumentCode;
            model.FormName = source.DocumentName;

            if (!model.SourceDocumentVersionId.HasValue && source.CurrentVersionId.HasValue)
            {
                model.SourceDocumentVersionId = source.CurrentVersionId.Value;
            }
        }

        private async Task NormalizeModelAsync(IsoRecordDocumentEditDto model, CancellationToken cancellationToken)
        {
            model.RecordTitle = model.RecordTitle.Trim();
            model.FormCode = model.FormCode.Trim();
            model.FormName = model.FormName.Trim();
            model.ReferenceType = model.ReferenceType.Trim();
            model.ReferenceNo = model.ReferenceNo?.Trim() ?? string.Empty;
            model.AccessLevel = model.AccessLevel.Trim();
            model.Status = model.Status.Trim();
            model.RecordDate = model.RecordDate.Date;

            await ApplyOwnershipAsync(model, cancellationToken);

            if (!model.RetentionUntil.HasValue && model.RetentionYears.HasValue && model.RetentionYears.Value > 0)
            {
                model.RetentionUntil = model.RecordDate.AddYears(model.RetentionYears.Value);
            }

            if (string.IsNullOrWhiteSpace(model.RecordNo))
            {
                model.RecordNo = BuildRecordNo(model.FormCode, model.FormName, model.ReferenceNo, model.RecordDate, model.SequenceNo);
            }
            else
            {
                model.RecordNo = model.RecordNo.Trim();
            }
        }

        private async Task ApplyOwnershipAsync(IsoRecordDocumentEditDto model, CancellationToken cancellationToken)
        {
            var referenceType = string.IsNullOrWhiteSpace(model.ReferenceType) ? "General" : model.ReferenceType.Trim();

            if (referenceType.Equals("Project", StringComparison.OrdinalIgnoreCase))
            {
                if (!model.ProjectId.HasValue)
                {
                    throw new InvalidOperationException("關聯類型為專案時，請選擇歸屬專案。");
                }

                var projectNo = await _db.Projects
                    .AsNoTracking()
                    .Where(x => x.Id == model.ProjectId.Value)
                    .Select(x => x.ProjectNo)
                    .FirstOrDefaultAsync(cancellationToken)
                    ?? throw new InvalidOperationException("找不到指定的歸屬專案。");

                model.ReferenceType = "Project";
                model.ReferenceNo = projectNo.Trim();
                return;
            }

            if (referenceType.Equals("Employee", StringComparison.OrdinalIgnoreCase) || referenceType.Equals("HR", StringComparison.OrdinalIgnoreCase))
            {
                if (!model.EmployeeId.HasValue)
                {
                    throw new InvalidOperationException("關聯類型為員工時，請選擇歸屬員工。");
                }

                var employeeNo = await _db.Employees
                    .AsNoTracking()
                    .Where(x => x.Id == model.EmployeeId.Value)
                    .Select(x => x.EmployeeNo ?? x.Email)
                    .FirstOrDefaultAsync(cancellationToken)
                    ?? throw new InvalidOperationException("找不到指定的歸屬員工。");

                model.ReferenceType = "Employee";
                model.ReferenceNo = employeeNo.Trim();
                return;
            }

            if (referenceType.Equals("Department", StringComparison.OrdinalIgnoreCase))
            {
                var departmentCode = await _db.Departments
                    .AsNoTracking()
                    .Where(x => x.Id == model.OwnerDepartmentId)
                    .Select(x => x.DepartmentCode)
                    .FirstOrDefaultAsync(cancellationToken)
                    ?? throw new InvalidOperationException("找不到指定的歸屬部門。");

                model.ReferenceType = "Department";
                model.ReferenceNo = departmentCode.Trim();
                return;
            }

            model.ReferenceType = referenceType;
            model.ReferenceNo = string.IsNullOrWhiteSpace(model.ReferenceNo) ? "GENERAL" : model.ReferenceNo.Trim();
        }

        private static string BuildRecordNo(string formCode, string formName, string referenceNo, DateTime recordDate, int sequenceNo)
        {
            return $"{formCode}-{formName}-{referenceNo}-{recordDate:yyyyMMdd}-{sequenceNo:000}";
        }
    }
}
