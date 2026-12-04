namespace GTec.Procurix.Mobile.Models;

public sealed record MobileLocationSnapshot(
    double Latitude,
    double Longitude,
    double? Accuracy,
    DateTimeOffset Timestamp);
