using GTec.Application.Common.Models;
using GTec.Application.Masters.Dtos;

namespace GTec.Application.Masters
{
    public interface IEmployeeService
    {
        Task<PagedResult<EmployeeListItemDto>> GetPagedListAsync(EmployeeListFilterDto filter, CancellationToken cancellationToken = default);
        Task<EmployeeDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<EmployeeEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(EmployeeEditDto model, CancellationToken cancellationToken = default);
        Task UpdateAsync(EmployeeEditDto model, CancellationToken cancellationToken = default);
        Task DeactivateAsync(int id, CancellationToken cancellationToken = default);
        Task<EmployeeSyncResultDto> SynchronizeGoogleWorkspaceAsync(CancellationToken cancellationToken = default);
        Task<EmployeeSyncResultDto?> SynchronizeGoogleWorkspaceIfNeededAsync(CancellationToken cancellationToken = default);
    }
}
