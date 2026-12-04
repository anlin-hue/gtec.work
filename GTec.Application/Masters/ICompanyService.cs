using GTec.Application.Common.Models;
using GTec.Application.Masters.Dtos;

namespace GTec.Application.Masters
{
    public interface ICompanyService
    {
        Task<PagedResult<CompanyListItemDto>> GetPagedListAsync(CompanyListFilterDto filter, CancellationToken cancellationToken = default);
        Task<CompanyDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<CompanyEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(CompanyEditDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task UpdateAsync(CompanyEditDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, long? userId = null, CancellationToken cancellationToken = default);
    }
}
