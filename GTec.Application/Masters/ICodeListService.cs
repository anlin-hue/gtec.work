using GTec.Application.Common.Models;
using GTec.Application.Masters.Dtos;

namespace GTec.Application.Masters
{
    public interface ICodeListService
    {
        Task<PagedResult<CodeListListItemDto>> GetPagedListAsync(CodeListListFilterDto filter, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<string>> GetCodeTypesAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<string>> GetCodeGroupsAsync(string? codeType = null, CancellationToken cancellationToken = default);
        Task<CodeListDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<CodeListEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(CodeListEditDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task UpdateAsync(CodeListEditDto model, long? userId = null, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, long? userId = null, CancellationToken cancellationToken = default);
    }
}
