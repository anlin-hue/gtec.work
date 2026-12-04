using GTec.Application.Common.Models;
using GTec.Application.Iso.Dtos;

namespace GTec.Application.Iso
{
    public interface IIsoRecordDocumentService
    {
        Task<PagedResult<IsoRecordDocumentListItemDto>> GetPagedListAsync(
            IsoRecordDocumentListFilterDto filter,
            string? currentUserId = null,
            CancellationToken cancellationToken = default);
        Task<IsoRecordDocumentDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<IsoRecordDocumentEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(IsoRecordDocumentEditDto model, string? currentUserId, CancellationToken cancellationToken = default);
        Task UpdateAsync(IsoRecordDocumentEditDto model, string? currentUserId, CancellationToken cancellationToken = default);
        Task DeactivateAsync(int id, string? currentUserId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<IsoRecordDocumentOptionDto>> GetSourceFormOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<IsoRecordDocumentOptionDto>> GetSourceVersionOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<IsoRecordDocumentOptionDto>> GetDepartmentOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<IsoRecordDocumentOptionDto>> GetProjectOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<IsoRecordDocumentOptionDto>> GetEmployeeOptionsAsync(CancellationToken cancellationToken = default);
    }
}
