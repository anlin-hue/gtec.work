using GTec.Application.Iso.Dtos;

namespace GTec.Application.Iso
{
    public interface IIsoDashboardService
    {
        Task<IsoDashboardDto> GetDashboardAsync(bool publishedOnly = false, CancellationToken cancellationToken = default);
    }
}
