using GTec.Application.Common.Models;
using GTec.Application.Iso.Dtos;

namespace GTec.Application.Iso
{
    public interface IIsoFormDownloadService
    {
        Task<PagedResult<IsoFormDownloadListItemDto>> GetPagedListAsync(
            IsoFormDownloadListFilterDto filter,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<IsoDocumentCategoryOptionDto>> GetCategoryOptionsAsync(
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<string>> GetFileExtensionOptionsAsync(
            CancellationToken cancellationToken = default);

        Task<IsoFormDownloadFileDto?> GetDownloadFileAsync(
            int documentVersionId,
            CancellationToken cancellationToken = default);

        Task WriteDownloadLogAsync(
            IsoFormDownloadFileDto file,
            string? userId,
            string? ipAddress,
            string? userAgent,
            CancellationToken cancellationToken = default);
    }
}
