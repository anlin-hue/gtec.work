using GTec.Application.Common.Models;
using GTec.Application.Iso.Dtos;

namespace GTec.Application.Iso
{
    public interface IIsoRecordDocumentDefaultPermissionService
    {
        Task<PagedResult<IsoRecordDocumentDefaultPermissionListItemDto>> GetPagedListAsync(IsoRecordDocumentDefaultPermissionListFilterDto filter, CancellationToken cancellationToken = default);
        Task<IsoRecordDocumentDefaultPermissionDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<IsoRecordDocumentDefaultPermissionEditDto> GetForCreateAsync(CancellationToken cancellationToken = default);
        Task<IsoRecordDocumentDefaultPermissionEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(IsoRecordDocumentDefaultPermissionEditDto model, string? currentUserId, CancellationToken cancellationToken = default);
        Task UpdateAsync(IsoRecordDocumentDefaultPermissionEditDto model, string? currentUserId, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, string? currentUserId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<IsoDocumentCategoryOptionDto>> GetCategoryOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<IsoDocumentOptionDto>> GetSourceDocumentOptionsAsync(CancellationToken cancellationToken = default);
    }
}
