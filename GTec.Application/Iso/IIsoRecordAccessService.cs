using GTec.Application.Iso.Dtos;

namespace GTec.Application.Iso
{
    public interface IIsoRecordAccessService
    {
        Task<IsoRecordAccessResultDto> GetRecordAccessAsync(
            int recordDocumentId,
            string? currentUserId,
            CancellationToken cancellationToken = default);

        Task<IsoRecordAccessResultDto> GetCreateAccessAsync(
            int sourceDocumentId,
            string? currentUserId,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyCollection<int>?> GetAccessibleRecordDocumentIdsAsync(
            string? currentUserId,
            string action,
            CancellationToken cancellationToken = default);
    }
}
