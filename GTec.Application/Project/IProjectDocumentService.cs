using GTec.Application.Project.Dtos;
using GTec.Application.Storage.Dtos;
namespace GTec.Application.Project;
public interface IProjectDocumentService
{
 Task<IReadOnlyList<ProjectDocumentListItemDto>> GetListByProjectIdAsync(int projectId,CancellationToken cancellationToken=default);
 Task<ProjectDocumentEditDto> GetForCreateAsync(int projectId,string? documentCategory=null,CancellationToken cancellationToken=default);
 Task<ProjectDocumentEditDto?> GetForEditAsync(int id,CancellationToken cancellationToken=default);
 Task<ProjectDocumentDetailsDto?> GetDetailsAsync(int id,CancellationToken cancellationToken=default);
 Task<int> CreateAsync(ProjectDocumentEditDto input,string? userId,CancellationToken cancellationToken=default);
 Task UpdateAsync(ProjectDocumentEditDto input,string? userId,CancellationToken cancellationToken=default);
 Task DeleteDocumentAsync(int id,string? userId,CancellationToken cancellationToken=default);
 Task<ProjectDocumentVersionEditDto> GetForCreateVersionAsync(int projectDocumentId,CancellationToken cancellationToken=default);
 Task<int> CreateVersionAsync(ProjectDocumentVersionEditDto input,string? userId,CancellationToken cancellationToken=default);
 Task<ProjectDocumentVersionDetailsDto?> GetVersionDetailsAsync(int id,CancellationToken cancellationToken=default);
 Task UploadVersionFileAsync(int versionId,Stream content,string originalFileName,string? contentType,long fileSizeBytes,string? userId,CancellationToken cancellationToken=default);
 Task<IReadOnlyList<LookupOptionDto>> GetDocumentCategoryOptionsAsync(CancellationToken cancellationToken=default);
 Task<CloudStorageDownloadResult> DownloadAsync(int fileMasterId,string? userId,string? ipAddress,string? userAgent,CancellationToken cancellationToken=default);
}
