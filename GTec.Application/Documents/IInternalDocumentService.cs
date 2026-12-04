using GTec.Application.Common.Models;
using GTec.Application.Documents.Dtos;
namespace GTec.Application.Documents
{
    public interface IInternalDocumentService
    {
        Task<PagedResult<InternalDocumentListItemDto>> GetPagedListAsync(InternalDocumentListFilterDto filter, CancellationToken cancellationToken = default);
        Task<int?> GetSopPageIndexAsync(int parentId, InternalDocumentListFilterDto filter, CancellationToken cancellationToken = default);
        Task<InternalDocumentDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<InternalDocumentEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<InternalDocumentOptionDto>> GetDepartmentOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<InternalDocumentOptionDto>> GetEmployeeOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<InternalDocumentOptionDto>> GetIsoParentDocumentOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<InternalDocumentOptionDto>> GetInternalParentDocumentOptionsAsync(int? excludeDocumentId = null, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<InternalDocumentOptionDto>> GetSopParentOptionsAsync(int? retainedParentId = null, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<InternalDocumentOptionDto>> GetSopVersionOptionsAsync(int parentId, int? retainedVersionId = null, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<InternalDocumentListItemDto>> GetSopSupportDocumentsAsync(int parentId, string? userId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<InternalDocumentListItemDto>> GetSopSupportForParentsAsync(int[] parentIds, CancellationToken cancellationToken = default);
        Task SetSupportSortOrderAsync(int documentId, int sortOrder, string? userId, CancellationToken cancellationToken = default);
        Task<string> PreviewDocumentCodeAsync(string documentType, int categoryId, CancellationToken cancellationToken = default);
        Task<string> GenerateDocumentCodeAsync(string documentType, int categoryId, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(InternalDocumentEditDto model, string? userId = null, CancellationToken cancellationToken = default);
        Task UpdateAsync(InternalDocumentEditDto model, string? userId = null, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, string? userId = null, CancellationToken cancellationToken = default);
    }
}
