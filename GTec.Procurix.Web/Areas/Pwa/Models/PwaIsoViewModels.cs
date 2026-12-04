using GTec.Application.Iso.Dtos;

namespace GTec.Procurix.Web.Areas.Pwa.Models;

public sealed class PwaIsoCenterViewModel
{
    public bool CanViewLibrary { get; init; }
    public bool CanViewRecords { get; init; }
    public bool CanDownloadLibrary { get; init; }
    public bool CanManageIsoDocuments { get; init; }
    public IsoDashboardSummaryDto Summary { get; init; } = new();
    public string InitialTab { get; init; } = "overview";
}
