using GTec.Application.Masters.Dtos;

namespace GTec.Application.Masters
{
    public interface IGoogleWorkspaceEmployeeSource
    {
        Task<IReadOnlyList<GoogleWorkspaceEmployeeDto>> GetEmployeesAsync(CancellationToken cancellationToken = default);
    }
}
