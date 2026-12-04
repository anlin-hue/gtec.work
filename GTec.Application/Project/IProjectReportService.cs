using GTec.Application.Common.Authorization;
using GTec.Application.Project.Dtos;

namespace GTec.Application.Project
{
    public interface IProjectReportService
    {
        Task<ProjectReportIndexDto> GetIndexAsync(int projectId, CancellationToken cancellationToken = default);
        Task<ProjectReportFileDto> ExportProjectsAsync(CancellationToken cancellationToken = default);
        Task<ProjectReportFileDto> ExportContractsAsync(int projectId, CancellationToken cancellationToken = default);
        Task<ProjectReportFileDto> ExportContractsAsync(int projectId, ProjectDataAccessContext access, CancellationToken cancellationToken = default);
        Task<ProjectReportFileDto> ExportFinanceAsync(int projectId, CancellationToken cancellationToken = default);
        Task<ProjectReportFileDto> ExportBudgetAsync(int projectId, CancellationToken cancellationToken = default);
        Task<ProjectReportFileDto> ExportDocumentsAsync(int projectId, CancellationToken cancellationToken = default);
        Task<ProjectReportFileDto> ExportPhotosAsync(int projectId, CancellationToken cancellationToken = default);
    }
}
