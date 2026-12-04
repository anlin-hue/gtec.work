using GTec.Procurix.Mobile.Models;

namespace GTec.Procurix.Mobile.Services;

public sealed class LocationService : ILocationService
{
    public Task<PermissionStatus> GetPermissionStatusAsync() =>
        Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();

    public Task<PermissionStatus> RequestPermissionAsync() =>
        Permissions.RequestAsync<Permissions.LocationWhenInUse>();

    public async Task<MobileLocationSnapshot?> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        var request = new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(15));
        var location = await Geolocation.Default.GetLocationAsync(request, cancellationToken);
        if (location is null)
        {
            return null;
        }

        return new MobileLocationSnapshot(
            location.Latitude,
            location.Longitude,
            location.Accuracy,
            DateTimeOffset.UtcNow);
    }
}
