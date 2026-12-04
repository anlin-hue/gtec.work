using GTec.Domain.Entities;

namespace GTec.Application.AgentTools;

public interface IVendorDiscoveryService
{
    Task<VendorDiscoverySettings> GetSettingsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<VendorDiscoverySearch>> GetListAsync(VendorDiscoveryFilterDto filter, bool canManageAll, string userId, bool excludeFailed = true, CancellationToken cancellationToken = default);
    Task<VendorDiscoverySearch?> GetAsync(int id, bool tracking, CancellationToken cancellationToken = default);
    Task<VendorDiscoveryEditDto?> GetEditAsync(int id, CancellationToken cancellationToken = default);
    Task<int> CreateDraftAsync(VendorDiscoveryEditDto model, string userId, string userName, CancellationToken cancellationToken = default);
    Task UpdateDraftAsync(VendorDiscoveryEditDto model, string userId, CancellationToken cancellationToken = default);
    Task DeleteDraftAsync(int id, string userId, bool canManageAll, CancellationToken cancellationToken = default);
    Task<int> StartAsync(int id, string userId, string userName, bool canManageAll, CancellationToken cancellationToken = default);
    Task CancelAsync(int id, string userId, bool canManageAll, CancellationToken cancellationToken = default);
    Task RequestReparseAsync(int executionId, string userId, bool canManageAll, CancellationToken cancellationToken = default);
    Task UpdateDecisionAsync(int candidateId, string status, string? note, string userId, string userName, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Vendor>> FindVendorDuplicatesAsync(int candidateId, CancellationToken cancellationToken = default);
    Task LinkVendorAsync(int candidateId, int vendorId, CancellationToken cancellationToken = default);
}
