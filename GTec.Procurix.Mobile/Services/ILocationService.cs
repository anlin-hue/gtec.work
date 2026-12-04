using GTec.Procurix.Mobile.Models;

namespace GTec.Procurix.Mobile.Services;

public interface ILocationService
{
    Task<PermissionStatus> GetPermissionStatusAsync();
    Task<PermissionStatus> RequestPermissionAsync();
    Task<MobileLocationSnapshot?> GetCurrentAsync(CancellationToken cancellationToken = default);
}
