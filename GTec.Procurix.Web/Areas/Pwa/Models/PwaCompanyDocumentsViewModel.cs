using GTec.Application.Common.Models;
using GTec.Application.Documents.Dtos;

namespace GTec.Procurix.Web.Areas.Pwa.Models;

public sealed class PwaCompanyDocumentsViewModel
{
    public IReadOnlyList<InternalDocumentRootNavigationDto> Roots { get; init; } = Array.Empty<InternalDocumentRootNavigationDto>();
    public InternalDocumentRootNavigationDto Root { get; init; } = new();
    public IReadOnlyList<InternalDocumentCategoryOptionDto> Categories { get; init; } = Array.Empty<InternalDocumentCategoryOptionDto>();
    public PagedResult<InternalDocumentListItemDto> Documents { get; init; } = new();
    public string? Keyword { get; init; }
    public int? CategoryId { get; init; }
    public bool Support { get; init; }
    public bool CanDownload { get; init; }
}
