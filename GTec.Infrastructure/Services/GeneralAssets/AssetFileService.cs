using GTec.Application.Common.Validation;
using GTec.Application.GeneralAssets;
using GTec.Application.GeneralAssets.Dtos;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.GeneralAssets
{
    public class AssetFileService : IAssetFileService
    {
        private const string ModuleCode = "GENERAL_ASSET";
        private const string ReferenceType = "ASSET";
        private const string FileCategoryCodeType = "ASSET_FILE_CATEGORY";

        private readonly ApplicationDbContext _db;
        private readonly IFileStorageAppService _fileStorageAppService;

        public AssetFileService(
            ApplicationDbContext db,
            IFileStorageAppService fileStorageAppService)
        {
            _db = db;
            _fileStorageAppService = fileStorageAppService;
        }

        public async Task<IReadOnlyList<AssetFileListItemDto>> GetListByAssetIdAsync(
            int assetId,
            CancellationToken cancellationToken = default)
        {
            var asset = await _db.Assets.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == assetId, cancellationToken);

            if (asset == null)
            {
                return Array.Empty<AssetFileListItemDto>();
            }

            var categoryOptions = await GetFileCategoryOptionsAsync(cancellationToken);
            var categoryMap = categoryOptions
                .Where(x => !string.IsNullOrWhiteSpace(x.Code))
                .GroupBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => x.First().Name, StringComparer.OrdinalIgnoreCase);

            var referenceId = assetId.ToString();
            var files = await _db.FileMasters.AsNoTracking()
                .Where(x => x.ModuleCode == ModuleCode
                            && x.ReferenceType == ReferenceType
                            && x.ReferenceId == referenceId
                            && x.IsActive
                            && x.DeletedAt == null)
                .OrderBy(x => x.FileCategory)
                .ThenBy(x => x.SortOrder)
                .ThenByDescending(x => x.CreatedAt)
                .ToListAsync(cancellationToken);

            return files.Select(file => new AssetFileListItemDto
            {
                FileMasterId = file.Id,
                AssetId = asset.Id,
                AssetNo = asset.AssetNo,
                AssetName = asset.AssetName,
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

        public async Task<AssetFileUploadDto> GetForUploadAsync(
            int assetId,
            string? fileCategory = null,
            CancellationToken cancellationToken = default)
        {
            var asset = await _db.Assets.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == assetId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的資產資料。");

            return new AssetFileUploadDto
            {
                AssetId = asset.Id,
                AssetNo = asset.AssetNo,
                AssetName = asset.AssetName,
                FileCategory = NormalizeCategory(fileCategory),
                SortOrder = 0
            };
        }

        public async Task<IReadOnlyList<AssetLookupOptionDto>> GetFileCategoryOptionsAsync(
            CancellationToken cancellationToken = default)
        {
            var codes = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.CodeType == FileCategoryCodeType && x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Code)
                .Select(x => new AssetLookupOptionDto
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
            AssetFileUploadDto input,
            Stream content,
            string originalFileName,
            string? contentType,
            long fileSizeBytes,
            string? userId,
            CancellationToken cancellationToken = default)
        {
            if (input.AssetId <= 0)
            {
                throw new InvalidOperationException("缺少資產識別碼。");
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
                "資產附件");

            var asset = await _db.Assets.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == input.AssetId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的資產資料。");

            var category = NormalizeCategory(input.FileCategory);
            var assetPath = string.IsNullOrWhiteSpace(asset.AssetNo)
                ? $"asset-{asset.Id}"
                : SanitizePathSegment(asset.AssetNo);

            var uploadResult = await _fileStorageAppService.UploadAsync(new FileUploadRequestDto
            {
                Content = content,
                OriginalFileName = originalFileName,
                DisplayName = string.IsNullOrWhiteSpace(input.DisplayName) ? originalFileName : input.DisplayName.Trim(),
                ContentType = contentType,
                FileSizeBytes = fileSizeBytes,
                Prefix = $"general-assets/{assetPath}",
                ModuleCode = ModuleCode,
                ReferenceType = ReferenceType,
                ReferenceId = asset.Id.ToString(),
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

            return uploadResult.FileMasterId;
        }

        public async Task<CloudStorageDownloadResult> DownloadAsync(
            int fileMasterId,
            string? userId,
            string? ipAddress,
            string? userAgent,
            CancellationToken cancellationToken = default)
        {
            var file = await _db.FileMasters.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == fileMasterId
                                          && x.ModuleCode == ModuleCode
                                          && x.ReferenceType == ReferenceType
                                          && x.IsActive
                                          && x.DeletedAt == null,
                    cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的資產附件。");

            return await _fileStorageAppService.DownloadAsync(
                file.ObjectName,
                userId,
                ipAddress,
                userAgent,
                cancellationToken);
        }

        public async Task DeleteAsync(
            int assetId,
            int fileMasterId,
            string? userId,
            CancellationToken cancellationToken = default)
        {
            var referenceId = assetId.ToString();
            var file = await _db.FileMasters.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == fileMasterId
                                          && x.ModuleCode == ModuleCode
                                          && x.ReferenceType == ReferenceType
                                          && x.ReferenceId == referenceId
                                          && x.IsActive
                                          && x.DeletedAt == null,
                    cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的資產附件。");

            await _fileStorageAppService.DeleteAsync(file.ObjectName, userId, cancellationToken);
        }

        private static string NormalizeCategory(string? value)
        {
            var category = string.IsNullOrWhiteSpace(value)
                ? "PURCHASE_DOCUMENT"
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
                "PURCHASE_DOCUMENT" => "採購文件",
                "INVOICE" => "發票 / 購買證明",
                "WARRANTY" => "保固文件",
                "ASSET_PHOTO" => "設備照片",
                "MAINTENANCE" => "維修文件",
                "OTHER" => "其他附件",
                _ => code
            };
        }

        private static IReadOnlyList<AssetLookupOptionDto> GetDefaultCategoryOptions()
        {
            return new List<AssetLookupOptionDto>
            {
                new() { Id = 1, Code = "PURCHASE_DOCUMENT", Name = "採購文件" },
                new() { Id = 2, Code = "INVOICE", Name = "發票 / 購買證明" },
                new() { Id = 3, Code = "WARRANTY", Name = "保固文件" },
                new() { Id = 4, Code = "ASSET_PHOTO", Name = "設備照片" },
                new() { Id = 5, Code = "MAINTENANCE", Name = "維修文件" },
                new() { Id = 6, Code = "OTHER", Name = "其他附件" }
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

            return $"{mb / 1024m:N1} GB";
        }

        private static string SanitizePathSegment(string value)
        {
            var text = string.IsNullOrWhiteSpace(value) ? "asset" : value.Trim();
            var chars = text.Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '-').ToArray();
            var sanitized = new string(chars).Trim('-');
            return string.IsNullOrWhiteSpace(sanitized) ? "asset" : sanitized;
        }
    }
}
