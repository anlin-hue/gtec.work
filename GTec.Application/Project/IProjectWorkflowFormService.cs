using GTec.Application.Project.Dtos;

namespace GTec.Application.Project
{
    public interface IProjectWorkflowFormService
    {
        Task<ProjectWorkflowFormIndexDto> GetIndexAsync(int projectId, CancellationToken cancellationToken = default);
        Task<ProjectWorkflowFormManagementIndexDto> GetManagementIndexAsync(string formTypeCode, CancellationToken cancellationToken = default);
        Task<ProjectWorkflowFormEditDto> GetOrCreateAsync(int projectId, string formTypeCode, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task<ProjectWorkflowFormEditDto?> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateQuotationAuthorizationVersionAsync(int projectId, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task<int> CreateBidCostAnalysisVersionAsync(int projectId, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task<int> CreateBidCostAnalysisAgentDraftAsync(int projectId, decimal? estimatedCostAmount, decimal? quotationAmount, string? notes, IReadOnlyList<ProjectWorkflowCostItemEditDto>? costItems, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task<ProjectWorkflowFormDto?> GetCurrentQuotationAuthorizationAsync(int projectId, CancellationToken cancellationToken = default);
        Task<int> SaveAsync(ProjectWorkflowFormEditDto input, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task MarkReadyForSubmissionAsync(int id, int signaturePdfFileMasterId, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task SubmitAsync(int id, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task ApproveAsync(int id, long? currentEmployeeId, bool requireSignedPaper, CancellationToken cancellationToken = default);
        Task ReturnAsync(int id, string? reason, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task DeleteAsync(int id, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task VoidAsync(int id, string? reason, string? voidType, long? currentEmployeeId, CancellationToken cancellationToken = default);
        Task<bool> HasApprovedAsync(int projectId, string formTypeCode, CancellationToken cancellationToken = default);
    }
}
