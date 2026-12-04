using GTec.Application.Common.Models;
using GTec.Application.Iso.Dtos;

namespace GTec.Application.Iso
{
    public interface IIsoFormService
    {
        Task<PagedResult<IsoDocumentListItemDto>> GetPagedListAsync(IsoDocumentListFilterDto filter, CancellationToken cancellationToken = default);
        Task<IsoDocumentDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<IsoDocumentEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<IsoDocumentCategoryOptionDto>> GetCategoryOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<IsoDocumentOptionDto>> GetDepartmentOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<IsoDocumentOptionDto>> GetEmployeeOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<IsoDocumentOptionDto>> GetParentDocumentOptionsAsync(CancellationToken cancellationToken = default);
        Task<int> CreateAsync(IsoDocumentEditDto model, string? userId = null, CancellationToken cancellationToken = default);
        Task UpdateAsync(IsoDocumentEditDto model, string? userId = null, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, string? userId = null, CancellationToken cancellationToken = default);
    }
}
