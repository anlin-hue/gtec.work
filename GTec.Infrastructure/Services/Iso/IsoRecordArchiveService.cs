using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Iso
{
    public class IsoRecordArchiveService : IIsoRecordArchiveService
    {
        private readonly ApplicationDbContext _db;

        public IsoRecordArchiveService(ApplicationDbContext db)
        {
            _db = db;
        }

        public Task<IsoRecordArchiveEditDto> GetForCreateAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new IsoRecordArchiveEditDto
            {
                RecordDate = DateTime.Today,
                SequenceNo = 0,
                ReferenceType = "General",
                AccessLevel = "Department",
                Status = "Archived",
                RetentionYears = 5,
                VersionNo = "1",
                ChangeReason = "首次歸檔"
            });
        }

        public async Task<IsoRecordArchiveResultDto> ArchiveAsync(IsoRecordArchiveEditDto model, string? currentUserId, CancellationToken cancellationToken = default)
        {
            if (!model.FileMasterId.HasValue)
            {
                throw new InvalidOperationException("請先上傳已填寫完成的記錄文件。 ");
            }

            await ApplySourceFormAsync(model, cancellationToken);
            await NormalizeModelAsync(model, cancellationToken);

            if (await _db.IsoRecordDocuments.AnyAsync(x => x.RecordNo == model.RecordNo, cancellationToken))
            {
                throw new InvalidOperationException("記錄編號已存在，請調整關聯編號、記錄日期或序號。 ");
            }

            var now = DateTime.UtcNow;
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

            var record = new IsoRecordDocument
            {
                RecordNo = model.RecordNo!,
                RecordTitle = model.RecordTitle.Trim(),
                SourceDocumentId = model.SourceDocumentId,
                SourceDocumentVersionId = model.SourceDocumentVersionId,
                FormCode = model.FormCode!.Trim(),
                FormName = model.FormName!.Trim(),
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
                IsActive = true,
                CreatedById = Truncate(currentUserId, 450),
                CreatedAt = now
            };

            var version = new IsoRecordDocumentVersion
            {
                VersionNo = model.VersionNo.Trim(),
                FileMasterId = model.FileMasterId.Value,
                OriginalFileName = Truncate(model.OriginalFileName, 260),
                DisplayFileName = Truncate(string.IsNullOrWhiteSpace(model.DisplayFileName) ? model.OriginalFileName : model.DisplayFileName, 260),
                ChangeReason = Truncate(model.ChangeReason, 500),
                ChangeSummary = Truncate(model.ChangeSummary, 1000),
                IsCurrent = true,
                Status = "Archived",
                ArchivedAt = now,
                Remark = Truncate(model.Remark, 1000),
                CreatedById = Truncate(currentUserId, 450),
                CreatedAt = now
            };

            record.Versions.Add(version);
            _db.IsoRecordDocuments.Add(record);
            await _db.SaveChangesAsync(cancellationToken);

            record.CurrentVersionId = version.Id;
            record.CurrentVersionNo = version.VersionNo;
            record.UpdatedById = Truncate(currentUserId, 450);
            record.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new IsoRecordArchiveResultDto
            {
                RecordDocumentId = record.Id,
                RecordDocumentVersionId = version.Id,
                RecordNo = record.RecordNo,
                VersionNo = version.VersionNo
            };
        }

        public async Task<IReadOnlyList<IsoRecordDocumentOptionDto>> GetSourceFormOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.IsoDocumentMasters
                .AsNoTracking()
                .Where(x => x.IsForm && x.IsActive && x.IsDownloadable)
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

        private async Task ApplySourceFormAsync(IsoRecordArchiveEditDto model, CancellationToken cancellationToken)
        {
            var source = await _db.IsoDocumentMasters
                .AsNoTracking()
                .Where(x => x.Id == model.SourceDocumentId && x.IsForm && x.IsActive)
                .Select(x => new
                {
                    x.Id,
                    x.DocumentCode,
                    x.DocumentName,
                    x.CurrentVersionId
                })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("找不到指定的來源標準表單。 ");

            model.FormCode = source.DocumentCode;
            model.FormName = source.DocumentName;

            if (!model.SourceDocumentVersionId.HasValue && source.CurrentVersionId.HasValue)
            {
                model.SourceDocumentVersionId = source.CurrentVersionId.Value;
            }
        }

        private async Task NormalizeModelAsync(IsoRecordArchiveEditDto model, CancellationToken cancellationToken)
        {
            model.RecordTitle = model.RecordTitle.Trim();
            model.ReferenceType = model.ReferenceType.Trim();
            model.ReferenceNo = model.ReferenceNo?.Trim() ?? string.Empty;
            model.AccessLevel = model.AccessLevel.Trim();
            model.Status = model.Status.Trim();
            model.VersionNo = string.IsNullOrWhiteSpace(model.VersionNo) ? "1" : model.VersionNo.Trim();
            model.RecordDate = model.RecordDate.Date;

            await ApplyOwnershipAsync(model, cancellationToken);

            if (!model.RetentionUntil.HasValue && model.RetentionYears.HasValue && model.RetentionYears.Value > 0)
            {
                model.RetentionUntil = model.RecordDate.AddYears(model.RetentionYears.Value);
            }

            if (model.SequenceNo <= 0)
            {
                model.SequenceNo = await GetNextSequenceNoAsync(model.SourceDocumentId, model.ReferenceNo, model.RecordDate, cancellationToken);
            }

            if (string.IsNullOrWhiteSpace(model.RecordNo))
            {
                model.RecordNo = BuildRecordNo(model.FormCode!, model.FormName!, model.ReferenceNo, model.RecordDate, model.SequenceNo);
            }
            else
            {
                model.RecordNo = model.RecordNo.Trim();
            }
        }

        private async Task ApplyOwnershipAsync(IsoRecordArchiveEditDto model, CancellationToken cancellationToken)
        {
            var referenceType = string.IsNullOrWhiteSpace(model.ReferenceType) ? "General" : model.ReferenceType.Trim();

            if (referenceType.Equals("Project", StringComparison.OrdinalIgnoreCase))
            {
                if (!model.ProjectId.HasValue)
                {
                    throw new InvalidOperationException("關聯類型為專案時，請選擇歸屬專案。 ");
                }

                var projectNo = await _db.Projects
                    .AsNoTracking()
                    .Where(x => x.Id == model.ProjectId.Value)
                    .Select(x => x.ProjectNo)
                    .FirstOrDefaultAsync(cancellationToken)
                    ?? throw new InvalidOperationException("找不到指定的歸屬專案。 ");

                model.ReferenceType = "Project";
                model.ReferenceNo = projectNo.Trim();
                return;
            }

            if (referenceType.Equals("Employee", StringComparison.OrdinalIgnoreCase) || referenceType.Equals("HR", StringComparison.OrdinalIgnoreCase))
            {
                if (!model.EmployeeId.HasValue)
                {
                    throw new InvalidOperationException("關聯類型為員工時，請選擇歸屬員工。 ");
                }

                var employeeNo = await _db.Employees
                    .AsNoTracking()
                    .Where(x => x.Id == model.EmployeeId.Value)
                    .Select(x => x.EmployeeNo ?? x.Email)
                    .FirstOrDefaultAsync(cancellationToken)
                    ?? throw new InvalidOperationException("找不到指定的歸屬員工。 ");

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
                    ?? throw new InvalidOperationException("找不到指定的歸屬部門。 ");

                model.ReferenceType = "Department";
                model.ReferenceNo = departmentCode.Trim();
                return;
            }

            model.ReferenceType = referenceType;
            model.ReferenceNo = string.IsNullOrWhiteSpace(model.ReferenceNo) ? "GENERAL" : model.ReferenceNo.Trim();
        }

        private async Task<int> GetNextSequenceNoAsync(int sourceDocumentId, string referenceNo, DateTime recordDate, CancellationToken cancellationToken)
        {
            var maxSequence = await _db.IsoRecordDocuments
                .AsNoTracking()
                .Where(x => x.SourceDocumentId == sourceDocumentId && x.ReferenceNo == referenceNo && x.RecordDate == recordDate.Date)
                .Select(x => (int?)x.SequenceNo)
                .MaxAsync(cancellationToken);

            return (maxSequence ?? 0) + 1;
        }

        private static string BuildRecordNo(string formCode, string formName, string referenceNo, DateTime recordDate, int sequenceNo)
        {
            return $"{formCode}-{formName}-{referenceNo}-{recordDate:yyyyMMdd}-{sequenceNo:000}";
        }

        private static string? Truncate(string? value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var text = value.Trim();
            return text.Length <= maxLength ? text : text[..maxLength];
        }
    }
}
