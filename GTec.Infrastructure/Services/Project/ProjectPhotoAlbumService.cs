using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Project
{
    public class ProjectPhotoAlbumService : IProjectPhotoAlbumService
    {
        private readonly ApplicationDbContext _db;

        public ProjectPhotoAlbumService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IReadOnlyList<ProjectPhotoAlbumListItemDto>> GetListByProjectIdAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var project = await _db.Projects.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == projectId, cancellationToken);

            if (project == null)
            {
                return Array.Empty<ProjectPhotoAlbumListItemDto>();
            }

            var albums = await _db.ProjectPhotoAlbums.AsNoTracking()
                .Where(x => x.ProjectId == projectId && x.IsActive && x.DeletedAt == null)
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
                    IsActive = x.IsActive,
                    CreatedAt = x.CreatedAt
                })
                .ToListAsync(cancellationToken);

            if (!albums.Any())
            {
                return albums;
            }

            var albumIds = albums.Select(x => x.Id).ToArray();
            var stats = await _db.ProjectPhotos.AsNoTracking()
                .Where(x => x.ProjectPhotoAlbumId.HasValue && albumIds.Contains(x.ProjectPhotoAlbumId.Value) && x.IsActive && x.DeletedAt == null)
                .Join(_db.FileMasters.AsNoTracking(), photo => photo.FileMasterId, file => file.Id, (photo, file) => new { photo, file })
                .Where(x => x.file.IsActive && x.file.DeletedAt == null)
                .GroupBy(x => x.photo.ProjectPhotoAlbumId!.Value)
                .Select(x => new
                {
                    AlbumId = x.Key,
                    PhotoCount = x.Count(),
                    TotalBytes = x.Sum(y => y.file.FileSizeBytes),
                    LatestTakenAt = x.Max(y => y.photo.TakenAt),
                    LatestCreatedAt = x.Max(y => y.photo.CreatedAt),
                    IsProjectCoverAlbum = x.Any(y => project.CoverProjectPhotoId.HasValue && y.photo.Id == project.CoverProjectPhotoId.Value)
                })
                .ToDictionaryAsync(x => x.AlbumId, cancellationToken);

            var locationRows = await _db.ProjectPhotos.AsNoTracking()
                .Where(x => x.ProjectPhotoAlbumId.HasValue
                    && albumIds.Contains(x.ProjectPhotoAlbumId.Value)
                    && x.IsActive
                    && x.DeletedAt == null
                    && x.LocationName != null
                    && x.LocationName != "")
                .Select(x => new
                {
                    AlbumId = x.ProjectPhotoAlbumId!.Value,
                    LocationName = x.LocationName!
                })
                .ToListAsync(cancellationToken);

            var locations = locationRows
                .GroupBy(x => x.AlbumId)
                .ToDictionary(
                    x => x.Key,
                    x => x.Select(y => y.LocationName).Distinct().Take(3).ToList());

            foreach (var album in albums)
            {
                if (stats.TryGetValue(album.Id, out var stat))
                {
                    album.PhotoCount = stat.PhotoCount;
                    album.TotalBytes = stat.TotalBytes;
                    album.TotalSizeText = FormatFileSize(stat.TotalBytes);
                    album.LatestTakenAt = stat.LatestTakenAt;
                    album.LatestCreatedAt = stat.LatestCreatedAt;
                    album.IsProjectCoverAlbum = stat.IsProjectCoverAlbum;
                }
                else
                {
                    album.TotalSizeText = FormatFileSize(0);
                }

                if (locations.TryGetValue(album.Id, out var locationNames))
                {
                    album.LocationSummary = string.Join("、", locationNames);
                }
            }

            return albums;
        }

        public async Task<ProjectPhotoAlbumEditDto?> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var row = await _db.ProjectPhotoAlbums.AsNoTracking()
                .Where(x => x.Id == id && x.IsActive && x.DeletedAt == null)
                .Join(_db.Projects.AsNoTracking(), album => album.ProjectId, project => project.Id, (album, project) => new { album, project })
                .FirstOrDefaultAsync(cancellationToken);

            if (row == null)
            {
                return null;
            }

            return new ProjectPhotoAlbumEditDto
            {
                Id = row.album.Id,
                ProjectId = row.album.ProjectId,
                ProjectNo = row.project.ProjectNo ?? string.Empty,
                ProjectNameCN = row.project.ProjectNameCN ?? string.Empty,
                AlbumName = row.album.AlbumName,
                Description = row.album.Description,
                CoverProjectPhotoId = row.album.CoverProjectPhotoId,
                SortOrder = row.album.SortOrder,
                IsActive = row.album.IsActive
            };
        }

        public async Task<int> CreateAsync(ProjectPhotoAlbumEditDto input, string? userId, CancellationToken cancellationToken = default)
        {
            var project = await _db.Projects.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == input.ProjectId, cancellationToken);

            if (project == null)
            {
                throw new KeyNotFoundException("找不到指定的專案資料。");
            }

            var albumName = NormalizeAlbumName(input.AlbumName);
            var duplicated = await _db.ProjectPhotoAlbums.AsNoTracking()
                .AnyAsync(x => x.ProjectId == input.ProjectId && x.AlbumName == albumName && x.IsActive && x.DeletedAt == null, cancellationToken);

            if (duplicated)
            {
                throw new InvalidOperationException("照片輯名稱已存在。");
            }

            var album = new ProjectPhotoAlbum
            {
                ProjectId = input.ProjectId,
                AlbumName = albumName,
                Description = input.Description?.Trim(),
                CoverProjectPhotoId = input.CoverProjectPhotoId,
                SortOrder = input.SortOrder,
                IsActive = input.IsActive,
                CreatedById = userId,
                CreatedAt = DateTime.UtcNow
            };

            _db.ProjectPhotoAlbums.Add(album);
            await _db.SaveChangesAsync(cancellationToken);
            return album.Id;
        }

        public async Task UpdateAsync(ProjectPhotoAlbumEditDto input, string? userId, CancellationToken cancellationToken = default)
        {
            var album = await _db.ProjectPhotoAlbums
                .FirstOrDefaultAsync(x => x.Id == input.Id && x.ProjectId == input.ProjectId && x.IsActive && x.DeletedAt == null, cancellationToken);

            if (album == null)
            {
                throw new KeyNotFoundException("找不到指定的照片輯。");
            }

            var albumName = NormalizeAlbumName(input.AlbumName);
            var duplicated = await _db.ProjectPhotoAlbums.AsNoTracking()
                .AnyAsync(x => x.Id != input.Id && x.ProjectId == input.ProjectId && x.AlbumName == albumName && x.IsActive && x.DeletedAt == null, cancellationToken);

            if (duplicated)
            {
                throw new InvalidOperationException("照片輯名稱已存在。");
            }

            if (input.CoverProjectPhotoId.HasValue)
            {
                var coverExists = await _db.ProjectPhotos.AsNoTracking()
                    .AnyAsync(x => x.Id == input.CoverProjectPhotoId.Value &&
                                   x.ProjectId == input.ProjectId &&
                                   x.ProjectPhotoAlbumId == input.Id &&
                                   x.IsActive &&
                                   x.DeletedAt == null, cancellationToken);

                if (!coverExists)
                {
                    throw new InvalidOperationException("封面照片必須屬於目前照片輯。");
                }
            }

            var photos = await _db.ProjectPhotos
                .Where(x => x.ProjectPhotoAlbumId == album.Id && x.IsActive && x.DeletedAt == null)
                .ToListAsync(cancellationToken);

            if (!input.IsActive && photos.Any())
            {
                throw new InvalidOperationException("照片輯內仍有照片，請先移除或移動照片後再停用。");
            }

            album.AlbumName = albumName;
            album.Description = input.Description?.Trim();
            album.CoverProjectPhotoId = input.CoverProjectPhotoId;
            album.SortOrder = input.SortOrder;
            album.IsActive = input.IsActive;
            album.UpdatedById = userId;
            album.UpdatedAt = DateTime.UtcNow;

            foreach (var photo in photos)
            {
                photo.GroupName = albumName;
                photo.IsCover = input.CoverProjectPhotoId.HasValue && photo.Id == input.CoverProjectPhotoId.Value;
                photo.UpdatedById = userId;
                photo.UpdatedAt = DateTime.UtcNow;
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteAsync(int projectId, int id, string? userId, CancellationToken cancellationToken = default)
        {
            var album = await _db.ProjectPhotoAlbums
                .FirstOrDefaultAsync(x => x.Id == id && x.ProjectId == projectId && x.IsActive && x.DeletedAt == null, cancellationToken);

            if (album == null)
            {
                throw new KeyNotFoundException("找不到指定的照片輯。");
            }

            var hasActivePhotos = await _db.ProjectPhotos.AsNoTracking()
                .AnyAsync(x => x.ProjectPhotoAlbumId == id && x.IsActive && x.DeletedAt == null, cancellationToken);

            if (hasActivePhotos)
            {
                throw new InvalidOperationException("照片輯內仍有照片，請先移除或移動照片後再刪除照片輯。");
            }

            album.IsActive = false;
            album.DeletedById = userId;
            album.DeletedAt = DateTime.UtcNow;
            album.UpdatedById = userId;
            album.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        private static string NormalizeAlbumName(string? value)
        {
            var normalized = value?.Trim();
            return string.IsNullOrWhiteSpace(normalized) ? "未分類" : normalized;
        }

        private static string FormatFileSize(long bytes)
        {
            if (bytes <= 0) return "0 B";
            string[] units = { "B", "KB", "MB", "GB" };
            var size = (double)bytes;
            var unitIndex = 0;
            while (size >= 1024 && unitIndex < units.Length - 1)
            {
                size /= 1024;
                unitIndex++;
            }
            return $"{size:0.#} {units[unitIndex]}";
        }
    }
}
