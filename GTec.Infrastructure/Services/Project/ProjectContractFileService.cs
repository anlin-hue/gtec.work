using GTec.Application.Common.Validation;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Project
{
    public class ProjectContractFileService : IProjectContractFileService
    {
        private const string ModuleCode = "PROJECT_CONTRACT";
        private const string ReferenceType = "PROJECT_CONTRACT";
        private const string FileCategoryCodeType = "PROJECT_CONTRACT_FILE_CATEGORY";

        private readonly ApplicationDbContext _db;
        private readonly IFileStorageAppService _fileStorageAppService;

        public ProjectContractFileService(
            ApplicationDbContext db,
            IFileStorageAppService fileStorageAppService)
        {
            _db = db;
            _fileStorageAppService = fileStorageAppService;
        }

        public async Task<IReadOnlyList<ProjectContractFileListItemDto>> GetListByContractIdAsync(
            int projectContractId,
            CancellationToken cancellationToken = default)
        {
            var contract = await _db.ProjectContracts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == projectContractId && x.DeletedAt == null, cancellationToken);

            if (contract == null)
            {
                return Array.Empty<ProjectContractFileListItemDto>();
            }

            var categoryOptions = await GetFileCategoryOptionsAsync(cancellationToken);
            var categoryMap = categoryOptions
                .Where(x => !string.IsNullOrWhiteSpace(x.Code))
                .GroupBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => x.First().Name, StringComparer.OrdinalIgnoreCase);

            var files = await (from attachment in _db.ProjectContractAttachments.AsNoTracking()
                               join file in _db.FileMasters.AsNoTracking() on attachment.FileMasterId equals file.Id
                               where attachment.ProjectContractId == projectContractId
                                     && attachment.IsActive && attachment.DeletedAt == null
                                     && file.IsActive && file.DeletedAt == null
                               orderby attachment.AttachmentTypeCode, attachment.SortOrder, attachment.CreatedAt descending
                               select file).ToListAsync(cancellationToken);

            return files.Select(file => new ProjectContractFileListItemDto
            {
                FileMasterId = file.Id,
                ProjectContractId = contract.Id,
                ContractNo = contract.ContractNo,
                ContractName = contract.ContractName,
                FileCategory = file.FileCategory,
                FileCategoryName = GetCategoryName(file.FileCategory, categoryMap),
                DisplayName = string.IsNullOrWhiteSpace(file.DisplayName) ? file.OriginalFileName : file.DisplayName!,
                OriginalFileName = file.OriginalFileName,
                FileExtension = file.FileExtension,
                ContentType = file.ContentType,
                FileSizeBytes = file.FileSizeBytes,
                SizeText = FormatFileSize(file.FileSizeBytes),
                ObjectName = file.ObjectName,
                VersionNo = file.VersionNo,
                Description = file.Description,
                SortOrder = file.SortOrder,
                DownloadCount = file.DownloadCount,
                CreatedAt = file.CreatedAt,
                UpdatedAt = file.UpdatedAt
            }).ToList();
        }

        public async Task<ProjectContractFileUploadDto> GetForUploadAsync(
            int projectContractId,
            string? fileCategory = null,
            CancellationToken cancellationToken = default)
        {
            var contract = await _db.ProjectContracts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == projectContractId && x.DeletedAt == null, cancellationToken);

            if (contract == null)
            {
                throw new KeyNotFoundException("找不到指定的合約資料。");
            }

            return new ProjectContractFileUploadDto
            {
                ProjectContractId = contract.Id,
                ContractNo = contract.ContractNo,
                ContractName = contract.ContractName,
                FileCategory = NormalizeCategory(fileCategory),
                SortOrder = 0
            };
        }

        public async Task<IReadOnlyList<LookupOptionDto>> GetFileCategoryOptionsAsync(CancellationToken cancellationToken = default)
        {
            var codes = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.CodeType == FileCategoryCodeType && x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Code)
                .Select(x => new LookupOptionDto
                {
                    Id = (int)x.Id,
                    Code = x.Code,
                    Name = x.Name
                })
                .ToListAsync(cancellationToken);

            if (codes.Count > 0)
            {
                return codes;
            }

            return GetDefaultCategoryOptions();
        }

        public async Task<int> UploadAsync(
            ProjectContractFileUploadDto input,
            Stream content,
            string originalFileName,
            string? contentType,
            long fileSizeBytes,
            string? userId,
            int? currentEmployeeId,
            CancellationToken cancellationToken = default)
        {
            if (input.ProjectContractId <= 0)
            {
                throw new InvalidOperationException("缺少合約識別碼。");
            }

            if (content == null || content == Stream.Null)
            {
                throw new InvalidOperationException("請選擇要上傳的檔案。");
            }

            FileUploadValidator.ThrowIfInvalid(
                originalFileName,
                contentType,
                fileSizeBytes,
                FileUploadValidationPolicy.ProjectDocument,
                "合約附件");

            var contract = await _db.ProjectContracts
                .FirstOrDefaultAsync(x => x.Id == input.ProjectContractId && x.DeletedAt == null, cancellationToken);

            if (contract == null)
            {
                throw new KeyNotFoundException("找不到指定的合約資料。");
            }

            var category = NormalizeCategory(input.FileCategory);
            var uploadResult = await _fileStorageAppService.UploadAsync(new FileUploadRequestDto
            {
                Content = content,
                OriginalFileName = originalFileName,
                DisplayName = string.IsNullOrWhiteSpace(input.DisplayName) ? originalFileName : input.DisplayName.Trim(),
                ContentType = contentType,
                FileSizeBytes = fileSizeBytes,
                Prefix = $"project/contracts/{SanitizePathSegment(contract.ContractNo)}",
                ModuleCode = ModuleCode,
                ReferenceType = ReferenceType,
                ReferenceId = contract.Id.ToString(),
                FileCategory = category,
                VersionNo = input.VersionNo,
                Description = input.Description,
                SourceType = "UPLOAD",
                AccessScope = "INTERNAL",
                IsPublic = false,
                IsDownloadable = true,
                SortOrder = input.SortOrder,
                UserId = userId
            }, cancellationToken);

            _db.ProjectContractAttachments.Add(new ProjectContractAttachment
            {
                ProjectContractId = contract.Id,
                FileMasterId = uploadResult.FileMasterId,
                AttachmentTypeCode = category,
                Title = string.IsNullOrWhiteSpace(input.DisplayName) ? originalFileName : input.DisplayName.Trim(),
                Description = input.Description,
                SortOrder = input.SortOrder,
                IsActive = true,
                CreatedById = userId,
                CreatedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync(cancellationToken);
            await RefreshDocumentStatusAsync(contract.Id, currentEmployeeId, cancellationToken);

            return uploadResult.FileMasterId;
        }

        public async Task<CloudStorageDownloadResult> DownloadAsync(
            int fileMasterId,
            string? userId,
            string? ipAddress,
            string? userAgent,
            CancellationToken cancellationToken = default)
        {
            var file = await (from attachment in _db.ProjectContractAttachments.AsNoTracking()
                              join fileMaster in _db.FileMasters.AsNoTracking() on attachment.FileMasterId equals fileMaster.Id
                              where attachment.FileMasterId == fileMasterId && attachment.IsActive && attachment.DeletedAt == null
                                    && fileMaster.IsActive && fileMaster.DeletedAt == null
                              select fileMaster).FirstOrDefaultAsync(cancellationToken);

            if (file == null)
            {
                throw new KeyNotFoundException("找不到指定的合約附件。");
            }

            return await _fileStorageAppService.DownloadAsync(file.ObjectName, userId, ipAddress, userAgent, cancellationToken);
        }

        public async Task DeleteAsync(
            int projectContractId,
            int fileMasterId,
            string? userId,
            int? currentEmployeeId,
            CancellationToken cancellationToken = default)
        {
            var attachment = await _db.ProjectContractAttachments
                .FirstOrDefaultAsync(x => x.ProjectContractId == projectContractId && x.FileMasterId == fileMasterId
                                          && x.IsActive && x.DeletedAt == null, cancellationToken);
            if (attachment == null) throw new KeyNotFoundException("找不到指定的合約附件。");
            var file = await _db.FileMasters.AsNoTracking().FirstOrDefaultAsync(x => x.Id == fileMasterId && x.IsActive && x.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的合約附件檔案。");
            attachment.IsActive = false;
            attachment.DeletedAt = DateTime.UtcNow;
            attachment.DeletedById = userId;
            await _db.SaveChangesAsync(cancellationToken);
            await _fileStorageAppService.DeleteAsync(file.ObjectName, userId, cancellationToken);
            await RefreshDocumentStatusAsync(projectContractId, currentEmployeeId, cancellationToken);
        }

        private async Task RefreshDocumentStatusAsync(
            int projectContractId,
            int? currentEmployeeId,
            CancellationToken cancellationToken)
        {
            var referenceId = projectContractId.ToString();
            var categories = await _db.FileMasters.AsNoTracking()
                .Where(x => x.ModuleCode == ModuleCode
                            && x.ReferenceType == ReferenceType
                            && x.ReferenceId == referenceId
                            && x.IsActive
                            && x.DeletedAt == null)
                .Select(x => x.FileCategory)
                .Distinct()
                .ToListAsync(cancellationToken);

            var categorySet = new HashSet<string>(categories.Select(NormalizeCategory), StringComparer.OrdinalIgnoreCase);
            var now = DateTime.UtcNow;
            var status = await _db.ProjectContractDocumentStatuses
                .FirstOrDefaultAsync(x => x.ProjectContractId == projectContractId, cancellationToken);

            if (status == null)
            {
                status = new ProjectContractDocumentStatus
                {
                    ProjectContractId = projectContractId,
                    CreatedById = currentEmployeeId,
                    CreatedAt = now
                };
                _db.ProjectContractDocumentStatuses.Add(status);
            }

            status.HasPurchaseOrder = categorySet.Contains("PURCHASE_ORDER");
            status.HasContractDocument = categorySet.Contains("CONTRACT_DOCUMENT");
            status.HasValuationDocument = categorySet.Contains("VALUATION_DOCUMENT");
            status.HasChangeOrderDocument = categorySet.Contains("CHANGE_ORDER");
            status.HasRetentionDocument = categorySet.Contains("RETENTION_DOCUMENT");
            status.HasWarrantyBond = categorySet.Contains("WARRANTY_BOND");
            status.HasPerformanceBond = categorySet.Contains("PERFORMANCE_BOND");
            status.UpdatedById = currentEmployeeId;
            status.UpdatedAt = now;

            await _db.SaveChangesAsync(cancellationToken);
        }

        private static string NormalizeCategory(string? value)
        {
            var category = string.IsNullOrWhiteSpace(value)
                ? "CONTRACT_DOCUMENT"
                : value.Trim().ToUpperInvariant();

            return category.Length <= 50 ? category : category[..50];
        }

        private static string GetCategoryName(string code, IReadOnlyDictionary<string, string> categoryMap)
        {
            if (categoryMap.TryGetValue(code, out var name) && !string.IsNullOrWhiteSpace(name))
            {
                return name;
            }

            return code switch
            {
                "PURCHASE_ORDER" => "請採購單",
                "CONTRACT_DOCUMENT" => "合約文件",
                "VALUATION_DOCUMENT" => "估驗單",
                "CHANGE_ORDER" => "變更申請單",
                "RETENTION_DOCUMENT" => "尾款文件",
                "WARRANTY_BOND" => "保固票",
                "PERFORMANCE_BOND" => "履約票",
                "OTHER" => "其他附件",
                _ => code
            };
        }

        private static IReadOnlyList<LookupOptionDto> GetDefaultCategoryOptions()
        {
            return new List<LookupOptionDto>
            {
                new() { Id = 1, Code = "PURCHASE_ORDER", Name = "請採購單" },
                new() { Id = 2, Code = "CONTRACT_DOCUMENT", Name = "合約文件" },
                new() { Id = 3, Code = "VALUATION_DOCUMENT", Name = "估驗單" },
                new() { Id = 4, Code = "CHANGE_ORDER", Name = "變更申請單" },
                new() { Id = 5, Code = "RETENTION_DOCUMENT", Name = "尾款文件" },
                new() { Id = 6, Code = "WARRANTY_BOND", Name = "保固票" },
                new() { Id = 7, Code = "PERFORMANCE_BOND", Name = "履約票" },
                new() { Id = 8, Code = "OTHER", Name = "其他附件" }
            };
        }

        private static string FormatFileSize(long bytes)
        {
            if (bytes < 1024)
            {
                return $"{bytes:N0} B";
            }

            var kb = bytes / 1024m;
            if (kb < 1024)
            {
                return $"{kb:N1} KB";
            }

            var mb = kb / 1024m;
            if (mb < 1024)
            {
                return $"{mb:N1} MB";
            }

            var gb = mb / 1024m;
            return $"{gb:N1} GB";
        }

        private static string SanitizePathSegment(string value)
        {
            var text = string.IsNullOrWhiteSpace(value) ? "contract" : value.Trim();
            var chars = text.Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '-').ToArray();
            var sanitized = new string(chars).Trim('-');
            return string.IsNullOrWhiteSpace(sanitized) ? "contract" : sanitized;
        }
    }
}
