using GTec.Application.Common.Models;
using GTec.Application.Iso.Dtos;

namespace GTec.Application.Iso
{
    public interface IIsoRecordDocumentPermissionService
    {
        Task<PagedResult<IsoRecordDocumentPermissionListItemDto>> GetPagedListAsync(IsoRecordDocumentPermissionListFilterDto filter, CancellationToken cancellationToken = default);
        Task<IsoRecordDocumentDto?> GetRecordDocumentAsync(int recordDocumentId, CancellationToken cancellationToken = default);
        Task<IsoRecordDocumentPermissionDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<IsoRecordDocumentPermissionEditDto> GetForCreateAsync(int recordDocumentId, CancellationToken cancellationToken = default);
        Task<IsoRecordDocumentPermissionEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(IsoRecordDocumentPermissionEditDto model, string? currentUserId, CancellationToken cancellationToken = default);
        Task UpdateAsync(IsoRecordDocumentPermissionEditDto model, string? currentUserId, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, string? currentUserId, CancellationToken cancellationToken = default);
    }
}
