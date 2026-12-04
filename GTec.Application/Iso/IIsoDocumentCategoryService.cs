using GTec.Application.Common.Models;
using GTec.Application.Iso.Dtos;

namespace GTec.Application.Iso
{
    public interface IIsoDocumentCategoryService
    {
        Task<PagedResult<IsoDocumentCategoryListItemDto>> GetPagedListAsync(IsoDocumentCategoryListFilterDto filter, CancellationToken cancellationToken = default);
        Task<IsoDocumentCategoryDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<IsoDocumentCategoryEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<IsoDocumentCategoryOptionDto>> GetParentOptionsAsync(int? excludeId = null, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(IsoDocumentCategoryEditDto model, string? userId = null, CancellationToken cancellationToken = default);
        Task UpdateAsync(IsoDocumentCategoryEditDto model, string? userId = null, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, string? userId = null, CancellationToken cancellationToken = default);
    }
}
