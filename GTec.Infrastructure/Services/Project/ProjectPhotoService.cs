using System.Globalization;
using System.Text.RegularExpressions;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Project
{
    public class ProjectPhotoService : IProjectPhotoService
    {
        private const string ModuleCode = "PROJECT";
        private const string ReferenceType = "PROJECT_PHOTO";
        private const string PhotoCategoryCodeType = "PROJECT_PHOTO_CATEGORY";

        private readonly ApplicationDbContext _db;
        private readonly IFileStorageAppService _fileStorageAppService;

        public ProjectPhotoService(
            ApplicationDbContext db,
            IFileStorageAppService fileStorageAppService)
        {
            _db = db;
            _fileStorageAppService = fileStorageAppService;
        }

        public async Task<ProjectPhotoIndexDto> GetIndexAsync(int projectId, int? albumId = null, CancellationToken cancellationToken = default)
        {
            var project = await _db.Projects.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == projectId, cancellationToken);

            if (project == null)
            {
                throw new KeyNotFoundException("找不到指定的專案資料。");
            }

            var photos = await GetListByProjectIdAsync(projectId, cancellationToken);
            var albums = await BuildAlbumListAsync(project, photos, cancellationToken);
            var selectedAlbum = albumId.HasValue ? albums.FirstOrDefault(x => x.Id == albumId.Value) : null;

            if (albumId.HasValue && selectedAlbum == null)
            {
                throw new KeyNotFoundException("找不到指定的照片輯。");
            }

            if (albumId.HasValue)
            {
                photos = photos.Where(x => x.ProjectPhotoAlbumId == albumId.Value).ToList();
            }

            return new ProjectPhotoIndexDto
            {
                ProjectId = project.Id,
                ProjectNo = project.ProjectNo ?? string.Empty,
                ProjectNameCN = project.ProjectNameCN ?? string.Empty,
                SelectedAlbumId = albumId,
                SelectedAlbum = selectedAlbum,
                Albums = albums,
                Photos = photos
            };
        }

        public async Task<IReadOnlyList<ProjectPhotoListItemDto>> GetListByProjectIdAsync(
            int projectId,
            CancellationToken cancellationToken = default)
        {
            var project = await _db.Projects.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == projectId, cancellationToken);

            if (project == null)
            {
                return Array.Empty<ProjectPhotoListItemDto>();
            }

            var categoryOptions = await GetPhotoCategoryOptionsAsync(cancellationToken);
            var categoryMap = categoryOptions
                .Where(x => !string.IsNullOrWhiteSpace(x.Code))
                .GroupBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => x.First().Name, StringComparer.OrdinalIgnoreCase);

            var rows = await _db.ProjectPhotos.AsNoTracking()
                .Where(x => x.ProjectId == projectId && x.IsActive && x.DeletedAt == null)
                .Join(_db.FileMasters.AsNoTracking(),
                    photo => photo.FileMasterId,
                    file => file.Id,
                    (photo, file) => new { photo, file })
                .Where(x => x.file.IsActive && x.file.DeletedAt == null)
                .OrderByDescending(x => x.photo.IsCover)
                .ThenBy(x => x.photo.SortOrder)
                .ThenByDescending(x => x.photo.CreatedAt)
                .ToListAsync(cancellationToken);

            return rows.Select(x => ToListItem(x.photo, x.file, project, categoryMap)).ToList();
        }

        public async Task<ProjectPhotoListItemDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            var row = await _db.ProjectPhotos.AsNoTracking()
                .Where(x => x.Id == id && x.IsActive && x.DeletedAt == null)
                .Join(_db.FileMasters.AsNoTracking(),
                    photo => photo.FileMasterId,
                    file => file.Id,
                    (photo, file) => new { photo, file })
                .Join(_db.Projects.AsNoTracking(),
                    row => row.photo.ProjectId,
                    project => project.Id,
                    (row, project) => new { row.photo, row.file, project })
                .FirstOrDefaultAsync(x => x.file.IsActive && x.file.DeletedAt == null, cancellationToken);

            if (row == null)
            {
                return null;
            }

            var categoryOptions = await GetPhotoCategoryOptionsAsync(cancellationToken);
            var categoryMap = categoryOptions
                .Where(x => !string.IsNullOrWhiteSpace(x.Code))
                .GroupBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => x.First().Name, StringComparer.OrdinalIgnoreCase);

            return ToListItem(row.photo, row.file, row.project, categoryMap);
        }

        public async Task<ProjectPhotoUploadDto> GetForUploadAsync(
            int projectId,
            string? photoCategory = null,
            int? albumId = null,
            CancellationToken cancellationToken = default)
        {
            var project = await _db.Projects.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == projectId, cancellationToken);

            if (project == null)
            {
                throw new KeyNotFoundException("找不到指定的專案資料。");
            }

            var album = albumId.HasValue
                ? await _db.ProjectPhotoAlbums.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.Id == albumId.Value && x.ProjectId == projectId && x.IsActive && x.DeletedAt == null, cancellationToken)
                : null;

            return new ProjectPhotoUploadDto
            {
                ProjectId = project.Id,
                ProjectNo = project.ProjectNo ?? string.Empty,
                ProjectNameCN = project.ProjectNameCN ?? string.Empty,
                ProjectPhotoAlbumId = album?.Id,
                AlbumName = album?.AlbumName,
                GroupName = album?.AlbumName,
                PhotoCategory = NormalizeCategory(photoCategory),
                TakenAt = null
            };
        }

        public async Task<ProjectPhotoEditDto?> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var row = await _db.ProjectPhotos.AsNoTracking()
                .Where(x => x.Id == id && x.IsActive && x.DeletedAt == null)
                .Join(_db.Projects.AsNoTracking(),
                    photo => photo.ProjectId,
                    project => project.Id,
                    (photo, project) => new { photo, project })
                .FirstOrDefaultAsync(cancellationToken);

            if (row == null)
            {
                return null;
            }

            var albumName = row.photo.ProjectPhotoAlbumId.HasValue
                ? await _db.ProjectPhotoAlbums.AsNoTracking()
                    .Where(a => a.Id == row.photo.ProjectPhotoAlbumId.Value && a.DeletedAt == null)
                    .Select(a => a.AlbumName)
                    .FirstOrDefaultAsync(cancellationToken)
                : row.photo.GroupName;

            return new ProjectPhotoEditDto
            {
                Id = row.photo.Id,
                ProjectId = row.photo.ProjectId,
                ProjectNo = row.project.ProjectNo ?? string.Empty,
                ProjectNameCN = row.project.ProjectNameCN ?? string.Empty,
                PhotoCategory = row.photo.PhotoCategory,
                ProjectPhotoAlbumId = row.photo.ProjectPhotoAlbumId,
                AlbumName = albumName,
                GroupName = albumName ?? row.photo.GroupName,
                Title = row.photo.Title,
                Description = row.photo.Description,
                TakenAt = row.photo.TakenAt,
                LocationName = row.photo.LocationName,
                Latitude = row.photo.Latitude,
                Longitude = row.photo.Longitude,
                ImageWidth = row.photo.ImageWidth,
                ImageHeight = row.photo.ImageHeight,
                CameraMake = row.photo.CameraMake,
                CameraModel = row.photo.CameraModel,
                Orientation = row.photo.Orientation,
                ExifTakenAt = row.photo.ExifTakenAt,
                ExifLatitude = row.photo.ExifLatitude,
                ExifLongitude = row.photo.ExifLongitude,
                IsCover = row.photo.IsCover,
                IsPublic = row.photo.IsPublic,
                SortOrder = row.photo.SortOrder
            };
        }

        public async Task<IReadOnlyList<LookupOptionDto>> GetPhotoCategoryOptionsAsync(CancellationToken cancellationToken = default)
        {
            var codes = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.CodeType == PhotoCategoryCodeType && x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Code)
                .Select(x => new LookupOptionDto
                {
                    Id = (int)x.Id,
                    Code = x.Code,
                    Name = x.Name
                })
                .ToListAsync(cancellationToken);

            return codes.Count > 0 ? codes : GetDefaultCategoryOptions();
        }

        public async Task<IReadOnlyList<int>> UploadManyAsync(
            ProjectPhotoUploadDto input,
            IReadOnlyList<ProjectPhotoUploadFileDto> files,
            string? userId,
            CancellationToken cancellationToken = default)
        {
            if (input.ProjectId <= 0)
            {
                throw new InvalidOperationException("缺少專案識別碼。");
            }

            if (files == null || files.Count == 0)
            {
                throw new InvalidOperationException("請選擇要上傳的專案照片。");
            }

            var project = await _db.Projects.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == input.ProjectId, cancellationToken);

            if (project == null)
            {
                throw new KeyNotFoundException("找不到指定的專案資料。");
            }

            var category = NormalizeCategory(input.PhotoCategory);
            var groupName = NormalizeGroupName(input.GroupName ?? input.AlbumName);
            var album = await EnsureAlbumAsync(project.Id, input.ProjectPhotoAlbumId, groupName, input.Description, userId, cancellationToken);
            groupName = album.AlbumName;
            input.ProjectPhotoAlbumId = album.Id;
            input.AlbumName = album.AlbumName;
            var createdIds = new List<int>();
            var shouldSetFirstAsCover = input.IsCover;

            var maxSortOrder = await _db.ProjectPhotos.AsNoTracking()
                .Where(x => x.ProjectId == input.ProjectId && x.IsActive && x.DeletedAt == null)
                .Select(x => (int?)x.SortOrder)
                .MaxAsync(cancellationToken) ?? 0;

            if (shouldSetFirstAsCover)
            {
                var existingCovers = await _db.ProjectPhotos
                    .Where(x => x.ProjectId == input.ProjectId &&
                                x.PhotoCategory == category &&
                                x.ProjectPhotoAlbumId == input.ProjectPhotoAlbumId &&
                                x.IsCover &&
                                x.IsActive &&
                                x.DeletedAt == null)
                    .ToListAsync(cancellationToken);

                foreach (var cover in existingCovers)
                {
                    cover.IsCover = false;
                    cover.UpdatedById = userId;
                    cover.UpdatedAt = DateTime.UtcNow;
                }
            }

            for (var index = 0; index < files.Count; index++)
            {
                var file = files[index];
                var metadata = ExtractImageMetadata(file.Content);
                file.Content.Position = 0;

                var displayTitle = BuildTitleFromFileName(file.OriginalFileName);
                var sortOrder = maxSortOrder + ((index + 1) * 10);
                var uploadResult = await _fileStorageAppService.UploadAsync(new FileUploadRequestDto
                {
                    Content = file.Content,
                    OriginalFileName = file.OriginalFileName,
                    DisplayName = displayTitle,
                    ContentType = file.ContentType,
                    FileSizeBytes = file.FileSizeBytes,
                    Prefix = $"project/photos/{SanitizePathSegment(project.ProjectNo ?? project.Id.ToString())}",
                    ModuleCode = ModuleCode,
                    ReferenceType = ReferenceType,
                    ReferenceId = project.Id.ToString(),
                    FileCategory = category,
                    VersionNo = null,
                    Description = input.Description,
                    SourceType = "UPLOAD",
                    AccessScope = input.IsPublic ? "PUBLIC" : "INTERNAL",
                    IsPublic = input.IsPublic,
                    IsDownloadable = true,
                    SortOrder = sortOrder,
                    UserId = userId
                }, cancellationToken);

                var photo = new ProjectPhoto
                {
                    ProjectId = project.Id,
                    FileMasterId = uploadResult.FileMasterId,
                    ProjectPhotoAlbumId = album.Id,
                    PhotoCategory = category,
                    GroupName = groupName,
                    Title = displayTitle,
                    Description = input.Description?.Trim(),
                    TakenAt = metadata.ExifTakenAt ?? input.TakenAt ?? DateTime.UtcNow,
                    LocationName = input.LocationName?.Trim(),
                    Latitude = metadata.ExifLatitude,
                    Longitude = metadata.ExifLongitude,
                    ImageWidth = metadata.ImageWidth,
                    ImageHeight = metadata.ImageHeight,
                    CameraMake = Truncate(metadata.CameraMake, 100),
                    CameraModel = Truncate(metadata.CameraModel, 100),
                    Orientation = metadata.Orientation,
                    ExifTakenAt = metadata.ExifTakenAt,
                    ExifLatitude = metadata.ExifLatitude,
                    ExifLongitude = metadata.ExifLongitude,
                    IsCover = shouldSetFirstAsCover && index == 0,
                    IsPublic = input.IsPublic,
                    SortOrder = sortOrder,
                    IsActive = true,
                    CreatedById = userId,
                    CreatedAt = DateTime.UtcNow
                };

                _db.ProjectPhotos.Add(photo);
                await _db.SaveChangesAsync(cancellationToken);
                createdIds.Add(photo.Id);
            }

            if (createdIds.Count > 0 && (!album.CoverProjectPhotoId.HasValue || input.IsCover))
            {
                album.CoverProjectPhotoId = createdIds[0];
                album.UpdatedById = userId;
                album.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(cancellationToken);
            }

            return createdIds;
        }

        public async Task UpdateAsync(ProjectPhotoEditDto input, string? userId, CancellationToken cancellationToken = default)
        {
            var photo = await _db.ProjectPhotos
                .FirstOrDefaultAsync(x => x.Id == input.Id && x.ProjectId == input.ProjectId && x.IsActive && x.DeletedAt == null, cancellationToken);

            if (photo == null)
            {
                throw new KeyNotFoundException("找不到指定的專案照片。");
            }

            var album = await EnsureAlbumAsync(input.ProjectId, input.ProjectPhotoAlbumId, input.GroupName ?? input.AlbumName, input.Description, userId, cancellationToken);
            photo.ProjectPhotoAlbumId = album.Id;
            photo.PhotoCategory = NormalizeCategory(input.PhotoCategory);
            photo.GroupName = album.AlbumName;
            photo.Title = input.Title.Trim();
            photo.Description = input.Description?.Trim();
            photo.TakenAt = input.TakenAt;
            photo.LocationName = input.LocationName?.Trim();
            photo.Latitude = input.Latitude;
            photo.Longitude = input.Longitude;
            photo.ImageWidth = input.ImageWidth;
            photo.ImageHeight = input.ImageHeight;
            photo.CameraMake = Truncate(input.CameraMake?.Trim(), 100);
            photo.CameraModel = Truncate(input.CameraModel?.Trim(), 100);
            photo.Orientation = input.Orientation;
            photo.ExifTakenAt = input.ExifTakenAt;
            photo.ExifLatitude = input.ExifLatitude;
            photo.ExifLongitude = input.ExifLongitude;
            photo.IsPublic = input.IsPublic;
            photo.SortOrder = input.SortOrder;
            photo.UpdatedById = userId;
            photo.UpdatedAt = DateTime.UtcNow;

            if (input.IsCover)
            {
                var groupPhotos = await _db.ProjectPhotos
                    .Where(x => x.ProjectId == input.ProjectId &&
                                x.PhotoCategory == photo.PhotoCategory &&
                                x.ProjectPhotoAlbumId == photo.ProjectPhotoAlbumId &&
                                x.IsActive &&
                                x.DeletedAt == null)
                    .ToListAsync(cancellationToken);

                foreach (var item in groupPhotos)
                {
                    item.IsCover = item.Id == input.Id;
                    item.UpdatedById = userId;
                    item.UpdatedAt = DateTime.UtcNow;
                }
            }
            else
            {
                photo.IsCover = false;
            }

            if (input.IsCover)
            {
                album.CoverProjectPhotoId = input.Id;
                album.UpdatedById = userId;
                album.UpdatedAt = DateTime.UtcNow;
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<CloudStorageDownloadResult> DownloadAsync(
            int photoId,
            string? userId,
            string? ipAddress,
            string? userAgent,
            CancellationToken cancellationToken = default)
        {
            var row = await _db.ProjectPhotos.AsNoTracking()
                .Where(x => x.Id == photoId && x.IsActive && x.DeletedAt == null)
                .Join(_db.FileMasters.AsNoTracking(),
                    photo => photo.FileMasterId,
                    file => file.Id,
                    (photo, file) => new { photo, file })
                .FirstOrDefaultAsync(x => x.file.IsActive && x.file.DeletedAt == null, cancellationToken);

            if (row == null)
            {
                throw new KeyNotFoundException("找不到指定的專案照片。");
            }

            return await _fileStorageAppService.DownloadAsync(row.file.ObjectName, userId, ipAddress, userAgent, cancellationToken);
        }



        public async Task<CloudStorageDownloadResult?> TryDownloadAsync(
            int photoId,
            string? userId,
            string? ipAddress,
            string? userAgent,
            CancellationToken cancellationToken = default)
        {
            var row = await _db.ProjectPhotos.AsNoTracking()
                .Where(x => x.Id == photoId && x.IsActive && x.DeletedAt == null)
                .Join(_db.FileMasters.AsNoTracking(),
                    photo => photo.FileMasterId,
                    file => file.Id,
                    (photo, file) => new { photo, file })
                .FirstOrDefaultAsync(x => x.file.IsActive && x.file.DeletedAt == null, cancellationToken);

            if (row == null)
            {
                return null;
            }

            return await _fileStorageAppService.TryReadAsync(row.file.ObjectName, cancellationToken);
        }

        public async Task<CloudStorageDownloadResult> DownloadProjectCoverAsync(
            int projectId,
            string? userId,
            string? ipAddress,
            string? userAgent,
            CancellationToken cancellationToken = default)
        {
            var project = await _db.Projects.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == projectId && x.IsActive, cancellationToken);

            if (project == null)
            {
                throw new KeyNotFoundException("找不到指定的專案資料。");
            }

            if (!project.CoverProjectPhotoId.HasValue)
            {
                throw new KeyNotFoundException("此專案尚未指定專案封面照片。");
            }

            var row = await _db.ProjectPhotos.AsNoTracking()
                .Where(x => x.Id == project.CoverProjectPhotoId.Value && x.ProjectId == projectId && x.IsActive && x.DeletedAt == null)
                .Join(_db.FileMasters.AsNoTracking(),
                    photo => photo.FileMasterId,
                    file => file.Id,
                    (photo, file) => new { photo, file })
                .FirstOrDefaultAsync(x => x.file.IsActive && x.file.DeletedAt == null, cancellationToken);

            if (row == null)
            {
                throw new KeyNotFoundException("找不到指定的專案封面照片。");
            }

            var result = await _fileStorageAppService.ReadAsync(row.file.ObjectName, cancellationToken);
            result.FileName = string.IsNullOrWhiteSpace(row.file.OriginalFileName)
                ? result.FileName
                : row.file.OriginalFileName;

            return result;
        }

        public async Task<CloudStorageDownloadResult?> TryDownloadProjectCoverAsync(
            int projectId,
            string? userId,
            string? ipAddress,
            string? userAgent,
            CancellationToken cancellationToken = default)
        {
            var project = await _db.Projects.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == projectId && x.IsActive, cancellationToken);

            if (project == null || !project.CoverProjectPhotoId.HasValue)
            {
                return null;
            }

            var row = await _db.ProjectPhotos.AsNoTracking()
                .Where(x => x.Id == project.CoverProjectPhotoId.Value && x.ProjectId == projectId && x.IsActive && x.DeletedAt == null)
                .Join(_db.FileMasters.AsNoTracking(),
                    photo => photo.FileMasterId,
                    file => file.Id,
                    (photo, file) => new { photo, file })
                .FirstOrDefaultAsync(x => x.file.IsActive && x.file.DeletedAt == null, cancellationToken);

            if (row == null)
            {
                return null;
            }

            var result = await _fileStorageAppService.TryReadAsync(row.file.ObjectName, cancellationToken);
            if (result == null)
            {
                return null;
            }

            result.FileName = string.IsNullOrWhiteSpace(row.file.OriginalFileName)
                ? result.FileName
                : row.file.OriginalFileName;

            return result;
        }

        public async Task SetCoverAsync(int projectId, int photoId, string? userId, CancellationToken cancellationToken = default)
        {
            var target = await _db.ProjectPhotos
                .FirstOrDefaultAsync(x => x.Id == photoId && x.ProjectId == projectId && x.IsActive && x.DeletedAt == null, cancellationToken);

            if (target == null)
            {
                throw new KeyNotFoundException("找不到指定的專案照片。");
            }

            var photos = await _db.ProjectPhotos
                .Where(x => x.ProjectId == projectId &&
                            x.PhotoCategory == target.PhotoCategory &&
                            x.ProjectPhotoAlbumId == target.ProjectPhotoAlbumId &&
                            x.IsActive &&
                            x.DeletedAt == null)
                .ToListAsync(cancellationToken);

            foreach (var photo in photos)
            {
                photo.IsCover = photo.Id == photoId;
                photo.UpdatedById = userId;
                photo.UpdatedAt = DateTime.UtcNow;
            }

            if (target.ProjectPhotoAlbumId.HasValue)
            {
                var album = await _db.ProjectPhotoAlbums
                    .FirstOrDefaultAsync(x => x.Id == target.ProjectPhotoAlbumId.Value && x.IsActive && x.DeletedAt == null, cancellationToken);
                if (album != null)
                {
                    album.CoverProjectPhotoId = photoId;
                    album.UpdatedById = userId;
                    album.UpdatedAt = DateTime.UtcNow;
                }
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task SetProjectCoverAsync(int projectId, int photoId, string? userId, CancellationToken cancellationToken = default)
        {
            var project = await _db.Projects
                .FirstOrDefaultAsync(x => x.Id == projectId && x.IsActive, cancellationToken);

            if (project == null)
            {
                throw new KeyNotFoundException("找不到指定的專案資料。");
            }

            var target = await _db.ProjectPhotos.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == photoId && x.ProjectId == projectId && x.IsActive && x.DeletedAt == null, cancellationToken);

            if (target == null)
            {
                throw new KeyNotFoundException("找不到指定的專案照片。");
            }

            project.CoverProjectPhotoId = photoId;
            project.LastModifiedDate = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteAsync(int projectId, int photoId, string? userId, CancellationToken cancellationToken = default)
        {
            var row = await _db.ProjectPhotos
                .Where(x => x.Id == photoId && x.ProjectId == projectId && x.IsActive && x.DeletedAt == null)
                .Join(_db.FileMasters,
                    photo => photo.FileMasterId,
                    file => file.Id,
                    (photo, file) => new { photo, file })
                .FirstOrDefaultAsync(x => x.file.IsActive && x.file.DeletedAt == null, cancellationToken);

            if (row == null)
            {
                throw new KeyNotFoundException("找不到指定的專案照片。");
            }

            row.photo.IsActive = false;
            row.photo.DeletedById = userId;
            row.photo.DeletedAt = DateTime.UtcNow;
            row.photo.UpdatedById = userId;
            row.photo.UpdatedAt = DateTime.UtcNow;

            var coverProjects = await _db.Projects
                .Where(x => x.CoverProjectPhotoId == photoId)
                .ToListAsync(cancellationToken);

            foreach (var project in coverProjects)
            {
                project.CoverProjectPhotoId = null;
                project.LastModifiedDate = DateTime.UtcNow;
            }

            if (row.photo.ProjectPhotoAlbumId.HasValue)
            {
                var album = await _db.ProjectPhotoAlbums
                    .FirstOrDefaultAsync(x => x.Id == row.photo.ProjectPhotoAlbumId.Value && x.DeletedAt == null, cancellationToken);

                if (album != null && album.CoverProjectPhotoId == photoId)
                {
                    album.CoverProjectPhotoId = await _db.ProjectPhotos.AsNoTracking()
                        .Where(x => x.ProjectPhotoAlbumId == album.Id &&
                                    x.Id != photoId &&
                                    x.IsActive &&
                                    x.DeletedAt == null)
                        .OrderByDescending(x => x.IsCover)
                        .ThenBy(x => x.SortOrder)
                        .ThenBy(x => x.Id)
                        .Select(x => (int?)x.Id)
                        .FirstOrDefaultAsync(cancellationToken);
                    album.UpdatedById = userId;
                    album.UpdatedAt = DateTime.UtcNow;
                }
            }

            await _db.SaveChangesAsync(cancellationToken);

            await _fileStorageAppService.DeleteAsync(row.file.ObjectName, userId, cancellationToken);
        }

        private async Task<ProjectPhotoAlbum> EnsureAlbumAsync(
            int projectId,
            int? albumId,
            string? albumName,
            string? description,
            string? userId,
            CancellationToken cancellationToken)
        {
            if (albumId.HasValue)
            {
                var existing = await _db.ProjectPhotoAlbums
                    .FirstOrDefaultAsync(x => x.Id == albumId.Value && x.ProjectId == projectId && x.IsActive && x.DeletedAt == null, cancellationToken);
                if (existing != null)
                {
                    return existing;
                }
            }

            var normalizedAlbumName = NormalizeGroupName(albumName);
            var album = await _db.ProjectPhotoAlbums
                .FirstOrDefaultAsync(x => x.ProjectId == projectId && x.AlbumName == normalizedAlbumName && x.IsActive && x.DeletedAt == null, cancellationToken);

            if (album != null)
            {
                return album;
            }

            var maxSortOrder = await _db.ProjectPhotoAlbums.AsNoTracking()
                .Where(x => x.ProjectId == projectId && x.IsActive && x.DeletedAt == null)
                .Select(x => (int?)x.SortOrder)
                .MaxAsync(cancellationToken) ?? 0;

            album = new ProjectPhotoAlbum
            {
                ProjectId = projectId,
                AlbumName = normalizedAlbumName,
                Description = description?.Trim(),
                SortOrder = maxSortOrder + 10,
                IsActive = true,
                CreatedById = userId,
                CreatedAt = DateTime.UtcNow
            };

            _db.ProjectPhotoAlbums.Add(album);
            await _db.SaveChangesAsync(cancellationToken);
            return album;
        }

        private async Task<IReadOnlyList<ProjectPhotoAlbumListItemDto>> BuildAlbumListAsync(
            GTec.Domain.Entities.Project project,
            IReadOnlyList<ProjectPhotoListItemDto> photos,
            CancellationToken cancellationToken)
        {
            var albums = await _db.ProjectPhotoAlbums.AsNoTracking()
                .Where(x => x.ProjectId == project.Id && x.IsActive && x.DeletedAt == null)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.AlbumName)
                .Select(x => new ProjectPhotoAlbumListItemDto
                {
                    Id = x.Id,
                    ProjectId = x.ProjectId,
                    ProjectNo = project.ProjectNo ?? string.Empty,
                    ProjectNameCN = project.ProjectNameCN ?? string.Empty,
                    AlbumName = x.AlbumName,
                    Description = x.Description,
                    CoverProjectPhotoId = x.CoverProjectPhotoId,
                    SortOrder = x.SortOrder,
                    CreatedAt = x.CreatedAt
                })
                .ToListAsync(cancellationToken);

            foreach (var album in albums)
            {
                var albumPhotos = photos.Where(x => x.ProjectPhotoAlbumId == album.Id).ToList();
                album.PhotoCount = albumPhotos.Count;
                album.TotalBytes = albumPhotos.Sum(x => x.FileSizeBytes);
                album.TotalSizeText = FormatFileSize(album.TotalBytes);
                album.LatestTakenAt = albumPhotos.Where(x => x.TakenAt.HasValue).Select(x => x.TakenAt).DefaultIfEmpty().Max();
                album.LatestCreatedAt = albumPhotos.Select(x => (DateTime?)x.CreatedAt).DefaultIfEmpty().Max();
                album.LocationSummary = string.Join("、", albumPhotos.Select(x => x.LocationName).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().Take(3));
                album.IsProjectCoverAlbum = albumPhotos.Any(x => x.IsProjectCover);
                if (!album.CoverProjectPhotoId.HasValue)
                {
                    album.CoverProjectPhotoId = albumPhotos
                        .OrderByDescending(x => x.IsCover)
                        .ThenBy(x => x.SortOrder)
                        .ThenBy(x => x.Id)
                        .Select(x => (int?)x.Id)
                        .FirstOrDefault();
                }
            }

            return albums;
        }

        private static ProjectPhotoListItemDto ToListItem(
            ProjectPhoto photo,
            FileMaster file,
            GTec.Domain.Entities.Project project,
            IReadOnlyDictionary<string, string> categoryMap)
        {
            return new ProjectPhotoListItemDto
            {
                Id = photo.Id,
                ProjectId = photo.ProjectId,
                FileMasterId = photo.FileMasterId,
                ProjectPhotoAlbumId = photo.ProjectPhotoAlbumId,
                AlbumName = photo.ProjectPhotoAlbum?.AlbumName ?? photo.GroupName,
                ProjectNo = project.ProjectNo ?? string.Empty,
                ProjectNameCN = project.ProjectNameCN ?? string.Empty,
                PhotoCategory = photo.PhotoCategory,
                PhotoCategoryName = GetCategoryName(photo.PhotoCategory, categoryMap),
                GroupName = photo.GroupName,
                Title = photo.Title,
                Description = photo.Description,
                TakenAt = photo.TakenAt,
                LocationName = photo.LocationName,
                Latitude = photo.Latitude,
                Longitude = photo.Longitude,
                ImageWidth = photo.ImageWidth,
                ImageHeight = photo.ImageHeight,
                CameraMake = photo.CameraMake,
                CameraModel = photo.CameraModel,
                Orientation = photo.Orientation,
                ExifTakenAt = photo.ExifTakenAt,
                ExifLatitude = photo.ExifLatitude,
                ExifLongitude = photo.ExifLongitude,
                IsCover = photo.IsCover,
                IsProjectCover = project.CoverProjectPhotoId == photo.Id,
                IsPublic = photo.IsPublic,
                SortOrder = photo.SortOrder,
                OriginalFileName = file.OriginalFileName,
                FileExtension = file.FileExtension,
                ContentType = file.ContentType,
                FileSizeBytes = file.FileSizeBytes,
                SizeText = FormatFileSize(file.FileSizeBytes),
                DownloadCount = file.DownloadCount,
                CreatedAt = photo.CreatedAt,
                UpdatedAt = photo.UpdatedAt
            };
        }

        private static ProjectPhotoImageMetadata ExtractImageMetadata(Stream content)
        {
            var metadata = new ProjectPhotoImageMetadata();

            if (!content.CanSeek)
            {
                return metadata;
            }

            var originalPosition = content.Position;

            try
            {
                content.Position = 0;
                var directories = ImageMetadataReader.ReadMetadata(content);

                metadata.ImageWidth = FindInt(directories, "Image Width", "Exif Image Width", "Pixel X Dimension");
                metadata.ImageHeight = FindInt(directories, "Image Height", "Exif Image Height", "Pixel Y Dimension");
                metadata.CameraMake = FindString(directories, "Make", "Camera Make");
                metadata.CameraModel = FindString(directories, "Model", "Camera Model");
                metadata.Orientation = FindInt(directories, "Orientation");
                metadata.ExifTakenAt = FindDateTime(directories, "Date/Time Original", "Date/Time Digitized", "Date/Time");

                var gps = directories.OfType<GpsDirectory>().FirstOrDefault()?.GetGeoLocation();
                if (gps.HasValue && !gps.Value.IsZero)
                {
                    metadata.ExifLatitude = ToDecimal(gps.Value.Latitude);
                    metadata.ExifLongitude = ToDecimal(gps.Value.Longitude);
                }
            }
            catch
            {
                // 圖片可能沒有 EXIF 或格式不支援 MetadataExtractor；上傳仍可繼續。
            }
            finally
            {
                content.Position = originalPosition;
            }

            return metadata;
        }

        private static int? FindInt(IEnumerable<MetadataExtractor.Directory> directories, params string[] names)
        {
            foreach (var tag in FindTags(directories, names))
            {
                if (tag.Directory.TryGetInt32(tag.Tag.Type, out var value))
                {
                    return value;
                }

                var description = tag.Tag.Description ?? string.Empty;
                var match = Regex.Match(description, @"-?\d+");
                if (match.Success && int.TryParse(match.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                {
                    return value;
                }
            }

            return null;
        }

        private static string? FindString(IEnumerable<MetadataExtractor.Directory> directories, params string[] names)
        {
            foreach (var tag in FindTags(directories, names))
            {
                var value = tag.Directory.GetString(tag.Tag.Type) ?? tag.Tag.Description;
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value.Trim();
                }
            }

            return null;
        }

        private static DateTime? FindDateTime(IEnumerable<MetadataExtractor.Directory> directories, params string[] names)
        {
            foreach (var tag in FindTags(directories, names))
            {
                var raw = tag.Directory.GetString(tag.Tag.Type) ?? tag.Tag.Description;
                var parsed = ParseExifDateTime(raw);
                if (parsed.HasValue)
                {
                    return parsed.Value;
                }
            }

            return null;
        }

        private static IEnumerable<(MetadataExtractor.Directory Directory, MetadataExtractor.Tag Tag)> FindTags(
            IEnumerable<MetadataExtractor.Directory> directories,
            IReadOnlyCollection<string> names)
        {
            foreach (var directory in directories)
            {
                foreach (var tag in directory.Tags)
                {
                    if (names.Any(name => string.Equals(tag.Name, name, StringComparison.OrdinalIgnoreCase)))
                    {
                        yield return (directory, tag);
                    }
                }
            }
        }

        private static DateTime? ParseExifDateTime(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var text = value.Trim();
            var formats = new[]
            {
                "yyyy:MM:dd HH:mm:ss",
                "yyyy:MM:dd HH:mm:sszzz",
                "yyyy-MM-dd HH:mm:ss",
                "yyyy-MM-ddTHH:mm:ss",
                "yyyy-MM-ddTHH:mm:sszzz",
                "yyyy/MM/dd HH:mm:ss"
            };

            if (DateTime.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var result))
            {
                return result;
            }

            return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out result)
                ? result
                : null;
        }

        private static decimal ToDecimal(double value)
        {
            return Math.Round((decimal)value, 7, MidpointRounding.AwayFromZero);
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

        private static string BuildTitleFromFileName(string originalFileName)
        {
            var title = Path.GetFileNameWithoutExtension(originalFileName);
            if (string.IsNullOrWhiteSpace(title))
            {
                title = "ProjectPhoto";
            }

            title = title.Trim();
            return title.Length <= 255 ? title : title[..255];
        }

        private static string? NormalizeGroupName(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var text = value.Trim();
            return text.Length <= 200 ? text : text[..200];
        }

        private static string NormalizeCategory(string? value)
        {
            var category = string.IsNullOrWhiteSpace(value)
                ? "SITE_PHOTO"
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
                "SITE_PHOTO" => "現場照片",
                "PROGRESS_PHOTO" => "進度照片",
                "BEFORE_CONSTRUCTION" => "施工前",
                "CONSTRUCTION" => "施工中",
                "AFTER_CONSTRUCTION" => "施工後",
                "INSPECTION" => "查驗照片",
                "ACCEPTANCE" => "驗收照片",
                "ISSUE" => "缺失照片",
                "OTHER" => "其他照片",
                _ => code
            };
        }

        private static IReadOnlyList<LookupOptionDto> GetDefaultCategoryOptions()
        {
            return new List<LookupOptionDto>
            {
                new() { Id = 1, Code = "SITE_PHOTO", Name = "現場照片" },
                new() { Id = 2, Code = "PROGRESS_PHOTO", Name = "進度照片" },
                new() { Id = 3, Code = "BEFORE_CONSTRUCTION", Name = "施工前" },
                new() { Id = 4, Code = "CONSTRUCTION", Name = "施工中" },
                new() { Id = 5, Code = "AFTER_CONSTRUCTION", Name = "施工後" },
                new() { Id = 6, Code = "INSPECTION", Name = "查驗照片" },
                new() { Id = 7, Code = "ACCEPTANCE", Name = "驗收照片" },
                new() { Id = 8, Code = "ISSUE", Name = "缺失照片" },
                new() { Id = 9, Code = "OTHER", Name = "其他照片" }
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
            var text = string.IsNullOrWhiteSpace(value) ? "project" : value.Trim();
            var chars = text.Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '-').ToArray();
            var sanitized = new string(chars).Trim('-');
            return string.IsNullOrWhiteSpace(sanitized) ? "project" : sanitized;
        }

        private sealed class ProjectPhotoImageMetadata
        {
            public int? ImageWidth { get; set; }
            public int? ImageHeight { get; set; }
            public string? CameraMake { get; set; }
            public string? CameraModel { get; set; }
            public int? Orientation { get; set; }
            public DateTime? ExifTakenAt { get; set; }
            public decimal? ExifLatitude { get; set; }
            public decimal? ExifLongitude { get; set; }
        }
    }
}
