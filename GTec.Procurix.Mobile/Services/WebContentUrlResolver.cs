namespace GTec.Procurix.Mobile.Services;

public sealed class WebContentUrlResolver : IWebContentUrlResolver
{
    private readonly Uri _baseUri;

    public WebContentUrlResolver(MobileEnvironmentOptions options)
    {
        _baseUri = options.ApiBaseUri;
    }

    public Uri Resolve(string? pathOrUrl)
    {
        if (string.IsNullOrWhiteSpace(pathOrUrl))
        {
            return _baseUri;
        }

        if (Uri.TryCreate(pathOrUrl, UriKind.Absolute, out var absolute))
        {
            return absolute;
        }

        return new Uri(_baseUri, pathOrUrl.TrimStart('/'));
    }
}
