using GTec.Application.Iso.Dtos;

namespace GTec.Application.Iso
{
    public interface IIsoRecordDashboardService
    {
        Task<IsoRecordDashboardDto> GetDashboardAsync(CancellationToken cancellationToken = default);
    }
}
