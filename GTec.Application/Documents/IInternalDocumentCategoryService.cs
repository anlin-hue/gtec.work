using GTec.Application.Common.Models;
using GTec.Application.Documents.Dtos;
namespace GTec.Application.Documents
{
    public interface IInternalDocumentCategoryService
    {
        Task<PagedResult<InternalDocumentCategoryListItemDto>> GetPagedListAsync(InternalDocumentCategoryListFilterDto filter, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<InternalDocumentCategoryOptionDto>> GetOptionsAsync(string? documentType = null, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<InternalDocumentCategoryOptionDto>> GetOptionsByRootAsync(int rootCategoryId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<InternalDocumentRootNavigationDto>> GetRootNavigationItemsAsync(CancellationToken cancellationToken = default);
        Task<InternalDocumentRootNavigationDto?> GetRootNavigationItemAsync(int rootCategoryId, CancellationToken cancellationToken = default);
        Task<InternalDocumentRootNavigationDto?> GetRootNavigationByCategoryIdAsync(int categoryId, CancellationToken cancellationToken = default);
        Task<InternalDocumentCategoryDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<InternalDocumentCategoryEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(InternalDocumentCategoryEditDto model, string? userId = null, CancellationToken cancellationToken = default);
        Task UpdateAsync(InternalDocumentCategoryEditDto model, string? userId = null, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, string? userId = null, CancellationToken cancellationToken = default);
    }
}
