namespace GTec.Procurix.Mobile.Models;

public sealed record MobileDeviceSnapshot(
    string Model,
    string Manufacturer,
    string Platform,
    string Version,
    string Idiom,
    string DeviceType);
