using GTec.Application.Common.Models;
using GTec.Application.Iso.Dtos;

namespace GTec.Application.Iso
{
    public interface IIsoRecordDocumentVersionService
    {
        Task<PagedResult<IsoRecordDocumentVersionListItemDto>> GetPagedListAsync(IsoRecordDocumentVersionListFilterDto filter, CancellationToken cancellationToken = default);
        Task<IsoRecordDocumentDto?> GetRecordDocumentAsync(int recordDocumentId, CancellationToken cancellationToken = default);
        Task<IsoRecordDocumentVersionDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<IsoRecordDocumentVersionEditDto> GetForCreateAsync(int recordDocumentId, CancellationToken cancellationToken = default);
        Task<IsoRecordDocumentVersionEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(IsoRecordDocumentVersionEditDto model, string? currentUserId, CancellationToken cancellationToken = default);
        Task AttachFileAsync(int id, int fileMasterId, string originalFileName, string? displayFileName, string? currentUserId, CancellationToken cancellationToken = default);
        Task UpdateAsync(IsoRecordDocumentVersionEditDto model, string? currentUserId, CancellationToken cancellationToken = default);
        Task SetCurrentAsync(int id, string? currentUserId, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, string? currentUserId, CancellationToken cancellationToken = default);
    }
}
