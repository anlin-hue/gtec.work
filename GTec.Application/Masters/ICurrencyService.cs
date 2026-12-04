using GTec.Application.Common.Models;
using GTec.Application.Masters.Dtos;

namespace GTec.Application.Masters
{
    public interface ICurrencyService
    {
        Task<PagedResult<CurrencyListItemDto>> GetPagedListAsync(CurrencyListFilterDto filter, CancellationToken cancellationToken = default);
        Task<CurrencyDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<CurrencyEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(CurrencyEditDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task UpdateAsync(CurrencyEditDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, long? userId = null, CancellationToken cancellationToken = default);
    }
}
