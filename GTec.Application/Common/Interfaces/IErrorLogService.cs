using GTec.Application.Common.Models;

namespace GTec.Application.Common.Interfaces
{
    public interface IErrorLogService
    {
        Task AddAsync(
            ErrorLogCreateDto input,
            CancellationToken cancellationToken = default);

        Task AddPendingAsync(
            ErrorLogCreateDto input,
            CancellationToken cancellationToken = default);
    }
}
