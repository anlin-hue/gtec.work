using GTec.Procurix.Mobile.Models;

namespace GTec.Procurix.Mobile.Services;

public interface IMobileApiClient
{
    Task<MobileHealthResponse?> GetHealthAsync(CancellationToken cancellationToken = default);
}
