using GTec.Application.Common.Models;
using GTec.Application.Documents.Dtos;
namespace GTec.Application.Documents
{
    public interface IInternalDocumentVersionService
    {
        Task<PagedResult<InternalDocumentVersionListItemDto>> GetPagedListAsync(InternalDocumentVersionListFilterDto filter, CancellationToken cancellationToken = default);
        Task<InternalDocumentVersionDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<InternalDocumentVersionEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<string> GetSuggestedNextVersionNoAsync(int documentId, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(InternalDocumentVersionUploadDto model, string? userId = null, CancellationToken cancellationToken = default);
        Task UpdateAsync(InternalDocumentVersionEditDto model, string? userId = null, CancellationToken cancellationToken = default);
        Task AttachFileAsync(int versionId, int fileMasterId, string originalFileName, string? displayFileName, string? userId = null, CancellationToken cancellationToken = default);
        Task SetCurrentAsync(int id, string? userId = null, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, string? userId = null, CancellationToken cancellationToken = default);
        Task<InternalDocumentDownloadFileDto?> GetCurrentDownloadFileAsync(int documentId, CancellationToken cancellationToken = default);
        Task<InternalDocumentDownloadFileDto?> GetDownloadFileAsync(int versionId, CancellationToken cancellationToken = default);
    }
}
