using GTec.Procurix.Web.Areas.OperationManuals.Models;

namespace GTec.Procurix.Web.Areas.OperationManuals.Services;

public interface IOperationManualSearchService
{
    Task<OperationManualSearchViewModel> SearchAsync(
        string? query,
        string? systemKey,
        CancellationToken cancellationToken = default);
}
