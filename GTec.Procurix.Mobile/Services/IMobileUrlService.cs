namespace GTec.Procurix.Mobile.Services;

public interface IMobileUrlService
{
    Uri CurrentPwaUri { get; }
    string EnvironmentName { get; }

    bool TrySetCurrent(string? value, out Uri uri, out string? errorMessage);
    Uri UseTest();
    Uri UseProduction();
    Uri ResetToDefault();
}
