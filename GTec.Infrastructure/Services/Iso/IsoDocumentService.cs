using GTec.Application.Common.Models;
using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Iso
{
    public class IsoDocumentService : IIsoDocumentService
    {
        private readonly ApplicationDbContext _db;

        private static readonly HashSet<string> AllowedDocumentTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "Manual",
            "Procedure",
            "Standard",
            "External"
        };

        private static readonly HashSet<string> AllowedStatuses = new(StringComparer.OrdinalIgnoreCase)
        {
            "Draft",
            "Reviewing",
            "Approved",
            "Published",
            "Disabled",
            "Obsolete"
        };

        public IsoDocumentService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<PagedResult<IsoDocumentListItemDto>> GetPagedListAsync(IsoDocumentListFilterDto filter, CancellationToken cancellationToken = default)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : filter.PageSize;

            var query = _db.IsoDocumentMasters
                .AsNoTracking()
                .Include(x => x.Category)
                .Include(x => x.OwnerDepartment)
                .Where(x => !x.IsForm)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.DocumentCode.Contains(keyword) ||
                    x.DocumentName.Contains(keyword) ||
                    (x.DocumentNameEn != null && x.DocumentNameEn.Contains(keyword)) ||
                    (x.ProcessCode != null && x.ProcessCode.Contains(keyword)) ||
                    (x.Description != null && x.Description.Contains(keyword)));
            }

            if (!string.IsNullOrWhiteSpace(filter.DocumentType))
            {
                var documentType = filter.DocumentType.Trim();
                query = query.Where(x => x.DocumentType == documentType);
            }

            if (filter.CategoryId.HasValue)
            {
                query = query.Where(x => x.CategoryId == filter.CategoryId.Value);
            }

            if (filter.DocumentLevel.HasValue)
            {
                query = query.Where(x => x.DocumentLevel == filter.DocumentLevel.Value);
            }

            if (!string.IsNullOrWhiteSpace(filter.Status))
            {
                var status = filter.Status.Trim();
                query = query.Where(x => x.Status == status);
            }

            if (filter.IsActive.HasValue)
            {
                query = query.Where(x => x.IsActive == filter.IsActive.Value);
            }
            else
            {
                query = query.Where(x => x.IsActive);
            }

            if (filter.IsDownloadable.HasValue)
            {
                query = query.Where(x => x.IsDownloadable == filter.IsDownloadable.Value);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var sortField = (filter.SortField ?? "SortOrder").Trim();
            var sortDirection = (filter.SortDirection ?? "asc").Trim().ToLowerInvariant();
            var isDescending = sortDirection == "desc";

            query = sortField switch
            {
                "DocumentCode" => isDescending ? query.OrderByDescending(x => x.DocumentCode) : query.OrderBy(x => x.DocumentCode),
                "DocumentName" => isDescending ? query.OrderByDescending(x => x.DocumentName) : query.OrderBy(x => x.DocumentName),
                "DocumentType" => isDescending ? query.OrderByDescending(x => x.DocumentType) : query.OrderBy(x => x.DocumentType),
                "Category" => isDescending ? query.OrderByDescending(x => x.Category.CategoryCode) : query.OrderBy(x => x.Category.CategoryCode),
                "CurrentVersionNo" => isDescending ? query.OrderByDescending(x => x.CurrentVersionNo) : query.OrderBy(x => x.CurrentVersionNo),
                "CurrentPublishDate" => isDescending ? query.OrderByDescending(x => x.CurrentPublishDate) : query.OrderBy(x => x.CurrentPublishDate),
                "Status" => isDescending ? query.OrderByDescending(x => x.Status) : query.OrderBy(x => x.Status),
                "IsActive" => isDescending ? query.OrderByDescending(x => x.IsActive) : query.OrderBy(x => x.IsActive),
                _ => isDescending
                    ? query.OrderByDescending(x => x.SortOrder).ThenByDescending(x => x.DocumentCode)
                    : query.OrderBy(x => x.SortOrder).ThenBy(x => x.DocumentCode)
            };

            var items = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new IsoDocumentListItemDto
                {
                    Id = x.Id,
                    DocumentCode = x.DocumentCode,
                    DocumentName = x.DocumentName,
                    DocumentNameEn = x.DocumentNameEn,
                    DocumentType = x.DocumentType,
                    CategoryCode = x.Category.CategoryCode,
                    CategoryName = x.Category.CategoryName,
                    DocumentLevel = x.DocumentLevel,
                    ProcessCode = x.ProcessCode,
                    CurrentVersionNo = x.CurrentVersionNo,
                    CurrentFileMasterId = x.CurrentVersion == null ? null : x.CurrentVersion.FileMasterId,
                    CurrentFileExtension = x.CurrentVersion == null || x.CurrentVersion.FileMaster == null ? null : x.CurrentVersion.FileMaster.FileExtension,
                    CurrentPublishDate = x.CurrentPublishDate,
                    CurrentEffectiveDate = x.CurrentEffectiveDate,
                    OwnerDepartmentName = x.OwnerDepartment == null ? null : x.OwnerDepartment.DepartmentName,
                    Status = x.Status,
                    IsDownloadable = x.IsDownloadable,
                    IsControlled = x.IsControlled,
                    NeedReview = x.NeedReview,
                    IsActive = x.IsActive,
                    VersionCount = _db.IsoDocumentVersions.Count(v => v.DocumentId == x.Id)
                })
                .ToListAsync(cancellationToken);

            if (items.Count > 0)
            {
                var parentIds = items.Select(x => x.Id).ToArray();
                var relatedForms = await _db.IsoDocumentMasters
                    .AsNoTracking()
                    .Where(x => x.IsForm && x.IsActive && x.DeletedAt == null && x.ParentDocumentId.HasValue && parentIds.Contains(x.ParentDocumentId.Value))
                    .OrderBy(x => x.SortOrder)
                    .ThenBy(x => x.DocumentCode)
                    .Select(x => new IsoDocumentListItemDto
                    {
                        Id = x.Id,
                        DocumentCode = x.DocumentCode,
                        DocumentName = x.DocumentName,
                        DocumentNameEn = x.DocumentNameEn,
                        DocumentType = x.DocumentType,
                        ParentDocumentId = x.ParentDocumentId,
                        CurrentVersionNo = x.CurrentVersionNo,
                        CurrentFileMasterId = x.CurrentVersion == null ? null : x.CurrentVersion.FileMasterId,
                        CurrentFileExtension = x.CurrentVersion == null || x.CurrentVersion.FileMaster == null ? null : x.CurrentVersion.FileMaster.FileExtension,
                        CurrentPublishDate = x.CurrentPublishDate,
                        Status = x.Status,
                        IsDownloadable = x.IsDownloadable,
                        IsActive = x.IsActive,
                        VersionCount = _db.IsoDocumentVersions.Count(v => v.DocumentId == x.Id)
                    })
                    .ToListAsync(cancellationToken);

                var relatedByParent = relatedForms
                    .Where(x => x.ParentDocumentId.HasValue)
                    .GroupBy(x => x.ParentDocumentId!.Value)
                    .ToDictionary(x => x.Key, x => (IReadOnlyList<IsoDocumentListItemDto>)x.ToList());

                foreach (var item in items)
                {
                    if (relatedByParent.TryGetValue(item.Id, out var forms))
                    {
                        item.RelatedForms = forms;
                    }
                }
            }

            return new PagedResult<IsoDocumentListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<IsoDocumentDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            var dto = await _db.IsoDocumentMasters
                .AsNoTracking()
                .Include(x => x.Category)
                .Include(x => x.OwnerDepartment)
                .Include(x => x.OwnerEmployee)
                .Where(x => x.Id == id && !x.IsForm)
                .Select(x => new IsoDocumentDto
                {
                    Id = x.Id,
                    DocumentCode = x.DocumentCode,
                    DocumentName = x.DocumentName,
                    DocumentNameEn = x.DocumentNameEn,
                    DocumentType = x.DocumentType,
                    IsForm = x.IsForm,
                    CategoryId = x.CategoryId,
                    CategoryCode = x.Category.CategoryCode,
                    CategoryName = x.Category.CategoryName,
                    DocumentLevel = x.DocumentLevel,
                    ProcessCode = x.ProcessCode,
                    FormNo = x.FormNo,
                    OwnerDepartmentId = x.OwnerDepartmentId,
                    OwnerDepartmentCode = x.OwnerDepartment == null ? null : x.OwnerDepartment.DepartmentCode,
                    OwnerDepartmentName = x.OwnerDepartment == null ? null : x.OwnerDepartment.DepartmentName,
                    OwnerEmployeeId = x.OwnerEmployeeId,
                    OwnerEmployeeName = x.OwnerEmployee == null ? null : x.OwnerEmployee.DisplayName,
                    CurrentVersionNo = x.CurrentVersionNo,
                    CurrentFileMasterId = x.CurrentVersion == null ? null : x.CurrentVersion.FileMasterId,
                    CurrentFileExtension = x.CurrentVersion == null || x.CurrentVersion.FileMaster == null ? null : x.CurrentVersion.FileMaster.FileExtension,
                    CurrentPublishDate = x.CurrentPublishDate,
                    CurrentEffectiveDate = x.CurrentEffectiveDate,
                    Status = x.Status,
                    IsDownloadable = x.IsDownloadable,
                    IsControlled = x.IsControlled,
                    NeedReview = x.NeedReview,
                    ReviewCycleMonths = x.ReviewCycleMonths,
                    LastReviewDate = x.LastReviewDate,
                    NextReviewDate = x.NextReviewDate,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive,
                    CurrentVersionId = x.CurrentVersionId,
                    CurrentFileName = _db.IsoDocumentVersions
                        .Where(v => v.Id == x.CurrentVersionId)
                        .Select(v => v.DisplayFileName == null || v.DisplayFileName == string.Empty ? v.OriginalFileName : v.DisplayFileName)
                        .FirstOrDefault(),
                    VersionCount = _db.IsoDocumentVersions.Count(v => v.DocumentId == x.Id),
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (dto == null)
            {
                return null;
            }

            dto.RelatedForms = await _db.IsoDocumentMasters
                .AsNoTracking()
                .Where(x => x.IsForm && x.IsActive && x.DeletedAt == null && x.ParentDocumentId == id)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.DocumentCode)
                .Select(x => new IsoDocumentListItemDto
                {
                    Id = x.Id,
                    DocumentCode = x.DocumentCode,
                    DocumentName = x.DocumentName,
                    DocumentNameEn = x.DocumentNameEn,
                    DocumentType = x.DocumentType,
                    ParentDocumentId = x.ParentDocumentId,
                    CurrentVersionNo = x.CurrentVersionNo,
                    CurrentFileMasterId = x.CurrentVersion == null ? null : x.CurrentVersion.FileMasterId,
                    CurrentFileExtension = x.CurrentVersion == null || x.CurrentVersion.FileMaster == null ? null : x.CurrentVersion.FileMaster.FileExtension,
                    CurrentPublishDate = x.CurrentPublishDate,
                    Status = x.Status,
                    IsDownloadable = x.IsDownloadable,
                    IsActive = x.IsActive,
                    VersionCount = _db.IsoDocumentVersions.Count(v => v.DocumentId == x.Id)
                })
                .ToListAsync(cancellationToken);

            return dto;
        }

        public async Task<IsoDocumentEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var model = await _db.IsoDocumentMasters
                .AsNoTracking()
                .Where(x => x.Id == id && !x.IsForm)
                .Select(x => new IsoDocumentEditDto
                {
                    Id = x.Id,
                    DocumentCode = x.DocumentCode,
                    DocumentName = x.DocumentName,
                    DocumentNameEn = x.DocumentNameEn,
                    DocumentType = x.DocumentType,
                    IsForm = x.IsForm,
                    CategoryId = x.CategoryId,
                    DocumentLevel = x.DocumentLevel,
                    ProcessCode = x.ProcessCode,
                    FormNo = x.FormNo,
                    OwnerDepartmentId = x.OwnerDepartmentId,
                    OwnerEmployeeId = x.OwnerEmployeeId,
                    Status = x.Status,
                    IsDownloadable = x.IsDownloadable,
                    IsControlled = x.IsControlled,
                    NeedReview = x.NeedReview,
                    ReviewCycleMonths = x.ReviewCycleMonths,
                    LastReviewDate = x.LastReviewDate,
                    NextReviewDate = x.NextReviewDate,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive,
                    CurrentVersionId = x.CurrentVersionId,
                    CurrentVersionNo = x.CurrentVersionNo,
                    CurrentFileMasterId = x.CurrentVersion == null ? null : x.CurrentVersion.FileMasterId,
                    CurrentFileExtension = x.CurrentVersion == null || x.CurrentVersion.FileMaster == null ? null : x.CurrentVersion.FileMaster.FileExtension,
                    CurrentPublishDate = x.CurrentPublishDate,
                    CurrentFileName = _db.IsoDocumentVersions
                        .Where(v => v.Id == x.CurrentVersionId)
                        .Select(v => v.DisplayFileName == null || v.DisplayFileName == string.Empty ? v.OriginalFileName : v.DisplayFileName)
                        .FirstOrDefault()
                })
                .FirstOrDefaultAsync(cancellationToken);

            return model ?? throw new KeyNotFoundException("找不到指定的 ISO 標準文件。");
        }

        public async Task<IReadOnlyList<IsoDocumentCategoryOptionDto>> GetCategoryOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.IsoDocumentCategories
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.CategoryCode)
                .Select(x => new IsoDocumentCategoryOptionDto
                {
                    Id = x.Id,
                    CategoryCode = x.CategoryCode,
                    CategoryName = x.CategoryName,
                    CategoryLevel = x.CategoryLevel
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<IsoDocumentOptionDto>> GetDepartmentOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.Departments
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.DepartmentCode)
                .Select(x => new IsoDocumentOptionDto
                {
                    Id = x.Id,
                    Code = x.DepartmentCode,
                    Name = x.DepartmentName
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<IsoDocumentOptionDto>> GetEmployeeOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.Employees
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.DisplayName)
                .Select(x => new IsoDocumentOptionDto
                {
                    Id = x.Id,
                    Code = x.EmployeeNo ?? string.Empty,
                    Name = x.DisplayName
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<int> CreateAsync(IsoDocumentEditDto model, string? userId = null, CancellationToken cancellationToken = default)
        {
            var documentType = NormalizeDocumentType(model.DocumentType);
            var status = NormalizeStatus(model.Status);
            var code = NormalizeRequired(model.DocumentCode, "文件代碼", 80);

            await EnsureDocumentCodeUniqueAsync(code, null, cancellationToken);
            await EnsureCategoryExistsAsync(model.CategoryId, cancellationToken);
            await EnsureDepartmentExistsAsync(model.OwnerDepartmentId, cancellationToken);
            await EnsureEmployeeExistsAsync(model.OwnerEmployeeId, cancellationToken);

            var entity = new IsoDocumentMaster
            {
                DocumentCode = code,
                DocumentName = NormalizeRequired(model.DocumentName, "文件名稱", 200),
                DocumentNameEn = NormalizeOptional(model.DocumentNameEn, 250),
                DocumentType = documentType,
                CategoryId = model.CategoryId!.Value,
                DocumentLevel = NormalizeLevel(model.DocumentLevel),
                ProcessCode = NormalizeOptional(model.ProcessCode, 20),
                FormNo = NormalizeOptional(model.FormNo, 20),
                OwnerDepartmentId = model.OwnerDepartmentId,
                OwnerEmployeeId = model.OwnerEmployeeId,
                Status = status,
                IsForm = false,
                IsDownloadable = model.IsDownloadable,
                IsControlled = model.IsControlled,
                NeedReview = model.NeedReview,
                ReviewCycleMonths = NormalizeReviewCycleMonths(model.ReviewCycleMonths),
                LastReviewDate = model.LastReviewDate,
                NextReviewDate = model.NextReviewDate,
                Description = NormalizeOptional(model.Description, 1000),
                SortOrder = NormalizeSortOrder(model.SortOrder),
                IsActive = model.IsActive,
                CreatedById = userId,
                CreatedAt = DateTime.UtcNow
            };

            _db.IsoDocumentMasters.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            return entity.Id;
        }

        public async Task UpdateAsync(IsoDocumentEditDto model, string? userId = null, CancellationToken cancellationToken = default)
        {
            if (!model.Id.HasValue)
            {
                throw new InvalidOperationException("缺少 ISO 標準文件識別碼。");
            }

            var entity = await _db.IsoDocumentMasters.FirstOrDefaultAsync(x => x.Id == model.Id.Value && !x.IsForm, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的 ISO 標準文件。");

            var documentType = NormalizeDocumentType(model.DocumentType);
            var status = NormalizeStatus(model.Status);
            var code = NormalizeRequired(model.DocumentCode, "文件代碼", 80);

            await EnsureDocumentCodeUniqueAsync(code, entity.Id, cancellationToken);
            await EnsureCategoryExistsAsync(model.CategoryId, cancellationToken);
            await EnsureDepartmentExistsAsync(model.OwnerDepartmentId, cancellationToken);
            await EnsureEmployeeExistsAsync(model.OwnerEmployeeId, cancellationToken);

            entity.DocumentCode = code;
            entity.DocumentName = NormalizeRequired(model.DocumentName, "文件名稱", 200);
            entity.DocumentNameEn = NormalizeOptional(model.DocumentNameEn, 250);
            entity.DocumentType = documentType;
            entity.CategoryId = model.CategoryId!.Value;
            entity.DocumentLevel = NormalizeLevel(model.DocumentLevel);
            entity.ProcessCode = NormalizeOptional(model.ProcessCode, 20);
            entity.FormNo = NormalizeOptional(model.FormNo, 20);
            entity.OwnerDepartmentId = model.OwnerDepartmentId;
            entity.OwnerEmployeeId = model.OwnerEmployeeId;
            entity.Status = status;
            entity.IsForm = false;
            entity.IsDownloadable = model.IsDownloadable;
            entity.IsControlled = model.IsControlled;
            entity.NeedReview = model.NeedReview;
            entity.ReviewCycleMonths = NormalizeReviewCycleMonths(model.ReviewCycleMonths);
            entity.LastReviewDate = model.LastReviewDate;
            entity.NextReviewDate = model.NextReviewDate;
            entity.Description = NormalizeOptional(model.Description, 1000);
            entity.SortOrder = NormalizeSortOrder(model.SortOrder);
            entity.IsActive = model.IsActive;
            entity.UpdatedById = userId;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteAsync(int id, string? userId = null, CancellationToken cancellationToken = default)
        {
            var entity = await _db.IsoDocumentMasters.FirstOrDefaultAsync(x => x.Id == id && !x.IsForm, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的 ISO 標準文件。");

            entity.IsActive = false;
            entity.Status = "Disabled";
            entity.DeletedById = userId;
            entity.DeletedAt = DateTime.UtcNow;
            entity.UpdatedById = userId;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        private async Task EnsureDocumentCodeUniqueAsync(string code, int? excludeId, CancellationToken cancellationToken)
        {
            var exists = await _db.IsoDocumentMasters.AnyAsync(x => x.DocumentCode == code && (!excludeId.HasValue || x.Id != excludeId.Value), cancellationToken);
            if (exists)
            {
                throw new InvalidOperationException($"文件代碼 {code} 已存在。");
            }
        }

        private async Task EnsureCategoryExistsAsync(int? categoryId, CancellationToken cancellationToken)
        {
            if (!categoryId.HasValue)
            {
                throw new InvalidOperationException("請選擇文件分類。");
            }

            var exists = await _db.IsoDocumentCategories.AnyAsync(x => x.Id == categoryId.Value && x.IsActive, cancellationToken);
            if (!exists)
            {
                throw new InvalidOperationException("指定的文件分類不存在或已停用。");
            }
        }

        private async Task EnsureDepartmentExistsAsync(int? departmentId, CancellationToken cancellationToken)
        {
            if (!departmentId.HasValue)
            {
                return;
            }

            var exists = await _db.Departments.AnyAsync(x => x.Id == departmentId.Value && x.IsActive, cancellationToken);
            if (!exists)
            {
                throw new InvalidOperationException("指定的保管部門不存在或已停用。");
            }
        }

        private async Task EnsureEmployeeExistsAsync(int? employeeId, CancellationToken cancellationToken)
        {
            if (!employeeId.HasValue)
            {
                return;
            }

            var exists = await _db.Employees.AnyAsync(x => x.Id == employeeId.Value && x.IsActive, cancellationToken);
            if (!exists)
            {
                throw new InvalidOperationException("指定的文件負責人不存在或已停用。");
            }
        }

        private static string NormalizeDocumentType(string? value)
        {
            var normalized = NormalizeRequired(value, "文件類型", 30);
            if (!AllowedDocumentTypes.Contains(normalized))
            {
                throw new InvalidOperationException("文件類型不正確。");
            }

            return normalized;
        }

        private static string NormalizeStatus(string? value)
        {
            var normalized = NormalizeRequired(value, "文件狀態", 30);
            if (!AllowedStatuses.Contains(normalized))
            {
                throw new InvalidOperationException("文件狀態不正確。");
            }

            return normalized;
        }

        private static int NormalizeLevel(int value)
        {
            if (value < 1 || value > 9)
            {
                throw new InvalidOperationException("文件階層必須介於 1 到 9。");
            }

            return value;
        }

        private static int? NormalizeReviewCycleMonths(int? value)
        {
            if (!value.HasValue)
            {
                return null;
            }

            if (value.Value < 0 || value.Value > 120)
            {
                throw new InvalidOperationException("審查週期必須介於 0 到 120 個月。");
            }

            return value.Value == 0 ? null : value.Value;
        }

        private static int NormalizeSortOrder(int value)
        {
            if (value < 0 || value > 999999)
            {
                throw new InvalidOperationException("排序必須介於 0 到 999999。");
            }

            return value;
        }

        private static string NormalizeRequired(string? value, string fieldName, int maxLength)
        {
            var normalized = value?.Trim();
            if (string.IsNullOrWhiteSpace(normalized))
            {
                throw new InvalidOperationException($"{fieldName}為必填欄位。");
            }

            if (normalized.Length > maxLength)
            {
                throw new InvalidOperationException($"{fieldName}不可超過 {maxLength} 字。");
            }

            return normalized;
        }

        private static string? NormalizeOptional(string? value, int maxLength)
        {
            var normalized = value?.Trim();
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return null;
            }

            if (normalized.Length > maxLength)
            {
                throw new InvalidOperationException($"欄位內容不可超過 {maxLength} 字。");
            }

            return normalized;
        }
    }
}
