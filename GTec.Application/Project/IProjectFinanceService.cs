using GTec.Application.Project.Dtos;

namespace GTec.Application.Project
{
    public interface IProjectFinanceService
    {
        Task<ProjectFinanceDetailDto> GetProjectFinanceDetailAsync(int projectId, CancellationToken cancellationToken = default);
    }
}
