namespace GTec.Application.AgentTools;

public interface IVendorDiscoveryExportService
{
    Task<VendorComparisonExportDto> GetAsync(int searchId, IReadOnlyCollection<int> candidateIds, bool canManageAll, string userId, CancellationToken cancellationToken = default);
    byte[] BuildExcel(VendorComparisonExportDto model);
}
