using GTec.Application.Documents.Dtos;
namespace GTec.Application.Documents
{
    public interface IInternalDocumentAccessService
    {
        Task<bool> CanViewAsync(int documentId, string? userId = null, CancellationToken cancellationToken = default);
        Task<bool> CanDownloadAsync(int documentId, string? userId = null, CancellationToken cancellationToken = default);
    }
}
