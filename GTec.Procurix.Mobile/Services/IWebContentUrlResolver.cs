namespace GTec.Procurix.Mobile.Services;

/// <summary>
/// Resolves server-managed business content (announcements, employee photos,
/// project photos, document previews, etc.) to absolute Procurix URLs.
/// Fixed application artwork remains packaged in Resources/Images.
/// </summary>
public interface IWebContentUrlResolver
{
    Uri Resolve(string? pathOrUrl);
}
