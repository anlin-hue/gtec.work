using GTec.Application.Iso.Dtos;

namespace GTec.Application.Iso
{
    public interface IIsoRecordDocumentDownloadService
    {
        Task<IsoRecordDownloadFileDto> DownloadAsync(
            int recordDocumentId,
            int? recordDocumentVersionId,
            string? currentUserId,
            string? ipAddress,
            string? userAgent,
            CancellationToken cancellationToken = default);
    }
}
