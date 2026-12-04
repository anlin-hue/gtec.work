namespace GTec.Procurix.Mobile.Services;

public sealed class MobileEnvironmentOptions
{
    public required string Name { get; init; }
    public required string ApiBaseUrl { get; init; }
    public required string PwaUrl { get; init; }

    public Uri ApiBaseUri => new(ApiBaseUrl, UriKind.Absolute);
    public Uri PwaUri => new(PwaUrl, UriKind.Absolute);
}
