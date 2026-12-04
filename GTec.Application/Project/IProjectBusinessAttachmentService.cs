using GTec.Application.Project.Dtos;
using GTec.Application.Storage.Dtos;

namespace GTec.Application.Project
{
    public interface IProjectBusinessAttachmentService
    {
        Task<IReadOnlyList<ProjectBusinessAttachmentDto>> GetListAsync(string referenceType, int referenceId, CancellationToken cancellationToken = default);
        Task UploadManyAsync(string referenceType, int referenceId, string fileCategory, string? description, IReadOnlyList<(Stream Content, string FileName, string? ContentType, long Length)> files, string? userId, CancellationToken cancellationToken = default);
        Task<CloudStorageDownloadResult> DownloadAsync(string referenceType, int referenceId, int fileMasterId, string? userId, string? ipAddress, string? userAgent, CancellationToken cancellationToken = default);
        Task DeleteAsync(string referenceType, int referenceId, int fileMasterId, string? userId, CancellationToken cancellationToken = default);
    }
}
