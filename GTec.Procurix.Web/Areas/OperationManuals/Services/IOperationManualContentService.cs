using GTec.Procurix.Web.Areas.OperationManuals.Models;

namespace GTec.Procurix.Web.Areas.OperationManuals.Services;

public interface IOperationManualContentService
{
    Task<OperationManualViewModel> LoadAsync(string systemKey, CancellationToken cancellationToken = default);
}
