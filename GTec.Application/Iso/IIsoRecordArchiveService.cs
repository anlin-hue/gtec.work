using GTec.Application.Iso.Dtos;

namespace GTec.Application.Iso
{
    public interface IIsoRecordArchiveService
    {
        Task<IsoRecordArchiveEditDto> GetForCreateAsync(CancellationToken cancellationToken = default);
        Task<IsoRecordArchiveResultDto> ArchiveAsync(IsoRecordArchiveEditDto model, string? currentUserId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<IsoRecordDocumentOptionDto>> GetSourceFormOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<IsoRecordDocumentOptionDto>> GetSourceVersionOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<IsoRecordDocumentOptionDto>> GetDepartmentOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<IsoRecordDocumentOptionDto>> GetProjectOptionsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<IsoRecordDocumentOptionDto>> GetEmployeeOptionsAsync(CancellationToken cancellationToken = default);
    }
}
