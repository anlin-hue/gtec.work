using GTec.Procurix.Mobile.Models;

namespace GTec.Procurix.Mobile.Services;

public sealed class DeviceService : IDeviceService
{
    public MobileDeviceSnapshot GetSnapshot() => new(
        DeviceInfo.Current.Model,
        DeviceInfo.Current.Manufacturer,
        DeviceInfo.Current.Platform.ToString(),
        DeviceInfo.Current.VersionString,
        DeviceInfo.Current.Idiom.ToString(),
        DeviceInfo.Current.DeviceType.ToString());
}
