using GTec.Application.Documents.Dtos;

namespace GTec.Procurix.Web.Areas.Pwa.Models;

public sealed class PwaCompanyDocumentsOverviewViewModel
{
    public int TotalPublishedDocuments { get; init; }
    public int RootCategoryCount { get; init; }
    public int TotalCategoryCount { get; init; }
    public IReadOnlyList<PwaCompanyDocumentRootSummaryViewModel> Roots { get; init; } = Array.Empty<PwaCompanyDocumentRootSummaryViewModel>();
}

public sealed class PwaCompanyDocumentRootSummaryViewModel
{
    public InternalDocumentRootNavigationDto Root { get; init; } = new();
    public int PublishedDocumentCount { get; init; }
    public int CategoryCount { get; init; }
}
