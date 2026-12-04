using GTec.Application.Common.Models;
using GTec.Application.Iso.Dtos;

namespace GTec.Application.Iso
{
    public interface IIsoDocumentVersionService
    {
        Task<PagedResult<IsoDocumentVersionListItemDto>> GetPagedListAsync(IsoDocumentVersionListFilterDto filter, CancellationToken cancellationToken = default);
        Task<IsoDocumentDto?> GetDocumentAsync(int documentId, CancellationToken cancellationToken = default);
        Task<IsoDocumentVersionDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<IsoDocumentVersionEditDto> GetForCreateAsync(int documentId, CancellationToken cancellationToken = default);
        Task<IsoDocumentVersionEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<IsoDocumentDownloadFileDto?> GetDownloadFileAsync(int documentVersionId, bool requireCurrentVersion = false, CancellationToken cancellationToken = default);
        Task<IsoDocumentDownloadFileDto?> GetCurrentDownloadFileAsync(int documentId, CancellationToken cancellationToken = default);
        Task WriteDownloadLogAsync(IsoDocumentDownloadFileDto file, string? userId, string? ipAddress, string? userAgent, string? remark, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<IsoDocumentOptionDto>> GetEmployeeOptionsAsync(CancellationToken cancellationToken = default);
        Task<int> CreateAsync(IsoDocumentVersionEditDto model, string? userId = null, CancellationToken cancellationToken = default);
        Task AttachFileAsync(int id, int fileMasterId, string originalFileName, string? displayFileName, string? userId = null, CancellationToken cancellationToken = default);
        Task UpdateAsync(IsoDocumentVersionEditDto model, string? userId = null, CancellationToken cancellationToken = default);
        Task SetCurrentAsync(int id, string? userId = null, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, string? userId = null, CancellationToken cancellationToken = default);
    }
}
