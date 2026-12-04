using GTec.Application.Project.Dtos;
using GTec.Application.Storage.Dtos;

namespace GTec.Application.Project
{
    public interface IProjectContractFileService
    {
        Task<IReadOnlyList<ProjectContractFileListItemDto>> GetListByContractIdAsync(int projectContractId, CancellationToken cancellationToken = default);
        Task<ProjectContractFileUploadDto> GetForUploadAsync(int projectContractId, string? fileCategory = null, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetFileCategoryOptionsAsync(CancellationToken cancellationToken = default);
        Task<int> UploadAsync(ProjectContractFileUploadDto input, Stream content, string originalFileName, string? contentType, long fileSizeBytes, string? userId, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task<CloudStorageDownloadResult> DownloadAsync(int fileMasterId, string? userId, string? ipAddress, string? userAgent, CancellationToken cancellationToken = default);
        Task DeleteAsync(int projectContractId, int fileMasterId, string? userId, int? currentEmployeeId, CancellationToken cancellationToken = default);
    }
}
