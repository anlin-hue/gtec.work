using GTec.Application.Common.Models;

namespace GTec.Application.Common.Interfaces
{
    public interface IAuditLogService
    {
        Task AddAsync(
            AuditLogCreateDto input,
            CancellationToken cancellationToken = default);

        Task AddPendingAsync(
            AuditLogCreateDto input,
            CancellationToken cancellationToken = default);
    }
}
