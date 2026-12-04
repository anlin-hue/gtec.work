using GTec.Application.Common.Models;
using GTec.Application.Masters.Dtos;

namespace GTec.Application.Masters
{
    public interface IUnitMasterService
    {
        Task<PagedResult<UnitListItemDto>> GetPagedListAsync(UnitListFilterDto filter, CancellationToken cancellationToken = default);
        Task<UnitDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<UnitEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(UnitEditDto model, CancellationToken cancellationToken = default);
        Task UpdateAsync(UnitEditDto model, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, CancellationToken cancellationToken = default);
        Task<UnitDto?> ResolveAsync(string? rawUnit, CancellationToken cancellationToken = default);
        // Unknown source text creates an inactive candidate and returns null until explicitly confirmed in Unit master.
        Task<UnitDto?> ResolveOrCreateAsync(string? rawUnit, int? projectId, string source, CancellationToken cancellationToken = default);
        Task<IReadOnlyDictionary<string,string>> GetDisplayMapAsync(CancellationToken cancellationToken = default);
    }
}
