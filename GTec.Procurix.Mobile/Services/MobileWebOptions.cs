namespace GTec.Procurix.Mobile.Services;

public sealed class MobileWebOptions
{
    public required string EnvironmentName { get; init; }
    public required string PwaUrl { get; init; }

    public Uri PwaUri => new(PwaUrl, UriKind.Absolute);
}
