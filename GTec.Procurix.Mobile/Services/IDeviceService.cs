using GTec.Procurix.Mobile.Models;

namespace GTec.Procurix.Mobile.Services;

public interface IDeviceService
{
    MobileDeviceSnapshot GetSnapshot();
}
