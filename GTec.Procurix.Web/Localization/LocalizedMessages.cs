using Microsoft.Extensions.Localization;
namespace GTec.Procurix.Web.Localization;

// Application/domain errors keep a stable key; localize only at the presentation boundary.
public interface ILocalizedMessages { string Text(string key, params object[] arguments); }
public sealed class LocalizedMessages(IStringLocalizer<SharedResource> resource) : ILocalizedMessages
{
    public string Text(string key, params object[] arguments) => resource[key,arguments].Value;
}
