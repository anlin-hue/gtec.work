using GTec.Application.Common.Models;
using GTec.Application.Iso.Dtos;

namespace GTec.Application.Iso
{
    public interface IIsoRecordDocumentDownloadLogService
    {
        Task<PagedResult<IsoRecordDocumentDownloadLogListItemDto>> GetPagedListAsync(
            IsoRecordDocumentDownloadLogListFilterDto filter,
            string? currentUserId = null,
            CancellationToken cancellationToken = default);
    }
}
