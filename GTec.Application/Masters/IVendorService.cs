using GTec.Application.Common.Models;
using GTec.Application.Masters.Dtos;

namespace GTec.Application.Masters
{
    public interface IVendorService
    {
        Task<PagedResult<VendorListItemDto>> GetPagedListAsync(VendorListFilterDto filter, CancellationToken cancellationToken = default);
        Task<VendorDetailDto?> GetDetailAsync(int id, CancellationToken cancellationToken = default);
        Task<VendorEditDto?> GetEditAsync(int id, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<CodeOptionDto>> GetVendorCategoryOptionsAsync(CancellationToken cancellationToken = default);
        Task<int> CreateAsync(VendorEditDto model, CancellationToken cancellationToken = default);
        Task UpdateAsync(VendorEditDto model, CancellationToken cancellationToken = default);
        Task DeactivateAsync(int id, CancellationToken cancellationToken = default);

        Task<VendorContactEditDto?> CreateContactModelAsync(int vendorId, CancellationToken cancellationToken = default);
        Task<VendorContactEditDto?> GetContactEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateContactAsync(VendorContactEditDto model, CancellationToken cancellationToken = default);
        Task UpdateContactAsync(VendorContactEditDto model, CancellationToken cancellationToken = default);
        Task DeactivateContactAsync(int id, CancellationToken cancellationToken = default);
    }
}
