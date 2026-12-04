using GTec.Application.Common.Models;
using GTec.Application.Project.Dtos;

namespace GTec.Application.Project
{
    public interface IProjectContractChangeService
    {
        Task<IReadOnlyList<ProjectContractChangeListItemDto>> GetListByContractIdAsync(int projectContractId, CancellationToken cancellationToken = default);
        Task<ProjectContractChangeListItemDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<ProjectContractChangeEditDto> GetForCreateAsync(int projectContractId, CancellationToken cancellationToken = default);
        Task<ProjectContractChangeEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(ProjectContractChangeEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task UpdateAsync(ProjectContractChangeEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, int? currentEmployeeId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupOptionDto>> GetChangeTypeOptionsAsync(CancellationToken cancellationToken = default);
    }
}
