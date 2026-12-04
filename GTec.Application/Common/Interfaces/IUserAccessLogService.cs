using GTec.Application.Common.Models;

namespace GTec.Application.Common.Interfaces
{
    public interface IUserAccessLogService
    {
        Task AddAsync(
            UserAccessLogCreateDto input,
            CancellationToken cancellationToken = default);

        Task AddPendingAsync(
            UserAccessLogCreateDto input,
            CancellationToken cancellationToken = default);
    }
}
