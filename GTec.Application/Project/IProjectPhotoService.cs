using GTec.Application.Project.Dtos;
using GTec.Application.Storage.Dtos;

namespace GTec.Application.Project
{
    public interface IProjectPhotoService
    {
        Task<ProjectPhotoIndexDto> GetIndexAsync(int projectId, int? albumId = null, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<ProjectPhotoListItemDto>> GetListByProjectIdAsync(int projectId, CancellationToken cancellationToken = default);

        Task<ProjectPhotoListItemDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

        Task<ProjectPhotoUploadDto> GetForUploadAsync(int projectId, string? photoCategory = null, int? albumId = null, CancellationToken cancellationToken = default);

        Task<ProjectPhotoEditDto?> GetForEditAsync(int id, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<LookupOptionDto>> GetPhotoCategoryOptionsAsync(CancellationToken cancellationToken = default);

        Task<IReadOnlyList<int>> UploadManyAsync(
            ProjectPhotoUploadDto input,
            IReadOnlyList<ProjectPhotoUploadFileDto> files,
            string? userId,
            CancellationToken cancellationToken = default);

        Task UpdateAsync(ProjectPhotoEditDto input, string? userId, CancellationToken cancellationToken = default);

        Task<CloudStorageDownloadResult> DownloadAsync(
            int photoId,
            string? userId,
            string? ipAddress,
            string? userAgent,
            CancellationToken cancellationToken = default);

        Task<CloudStorageDownloadResult?> TryDownloadAsync(
            int photoId,
            string? userId,
            string? ipAddress,
            string? userAgent,
            CancellationToken cancellationToken = default);

        Task<CloudStorageDownloadResult> DownloadProjectCoverAsync(
            int projectId,
            string? userId,
            string? ipAddress,
            string? userAgent,
            CancellationToken cancellationToken = default);

        Task<CloudStorageDownloadResult?> TryDownloadProjectCoverAsync(
            int projectId,
            string? userId,
            string? ipAddress,
            string? userAgent,
            CancellationToken cancellationToken = default);

        Task SetCoverAsync(int projectId, int photoId, string? userId, CancellationToken cancellationToken = default);

        Task SetProjectCoverAsync(int projectId, int photoId, string? userId, CancellationToken cancellationToken = default);

        Task DeleteAsync(int projectId, int photoId, string? userId, CancellationToken cancellationToken = default);
    }

    public class ProjectPhotoUploadFileDto
    {
        public Stream Content { get; set; } = Stream.Null;
        public string OriginalFileName { get; set; } = string.Empty;
        public string? ContentType { get; set; }
        public long FileSizeBytes { get; set; }
    }
}
