using Microsoft.Maui.Storage;

namespace GTec.Procurix.Mobile.Services;

/// <summary>
/// GTec Hub Mobile 執行期間 PWA URL 的唯一管理入口。
/// PwaPage 不直接讀寫 Preferences，避免頁面生命週期與持久化設定互相耦合。
/// </summary>
public sealed class MobileUrlService : IMobileUrlService
{
    private const string PreferenceKey = "gtec.mobile.pwa-url";
    private readonly Uri _defaultUri;
    private Uri _currentUri;

    public MobileUrlService(MobileWebOptions options)
    {
        _defaultUri = options.PwaUri;

        var saved = Preferences.Default.Get(PreferenceKey, string.Empty);
        _currentUri = TryCreateHttpUri(saved, out var persisted)
            ? NormalizeKnownEndpoint(persisted)
            : _defaultUri;

        // 052/053 曾保存過 intranet.gtecsi.com（缺少 .tw）或 /pwa Landing URL。
        // 啟動時自動遷移成目前正確的已知端點，避免舊 Preferences 永久覆蓋新設定。
        if (!string.IsNullOrWhiteSpace(saved) &&
            !_currentUri.AbsoluteUri.Equals(saved.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            Preferences.Default.Set(PreferenceKey, _currentUri.AbsoluteUri);
        }
    }

    public Uri CurrentPwaUri => _currentUri;

    public string EnvironmentName => ResolveEnvironmentName(_currentUri);

    public bool TrySetCurrent(string? value, out Uri uri, out string? errorMessage)
    {
        if (!TryCreateHttpUri(value, out uri))
        {
            errorMessage = "請輸入完整的 http:// 或 https:// URL。";
            return false;
        }

        uri = NormalizeKnownEndpoint(uri);
        _currentUri = uri;
        Preferences.Default.Set(PreferenceKey, uri.AbsoluteUri);
        errorMessage = null;
        return true;
    }

    public Uri UseTest() => SetKnown(MobileEndpointSettings.TestPwaUrl);

    public Uri UseProduction() => SetKnown(MobileEndpointSettings.ProductionPwaUrl);

    public Uri ResetToDefault()
    {
        Preferences.Default.Remove(PreferenceKey);
        _currentUri = _defaultUri;
        return _currentUri;
    }

    private Uri SetKnown(string value)
    {
        var uri = new Uri(value, UriKind.Absolute);
        _currentUri = uri;
        Preferences.Default.Set(PreferenceKey, uri.AbsoluteUri);
        return uri;
    }

    private static Uri NormalizeKnownEndpoint(Uri uri)
    {
        // 正式站舊網址（少 .tw）與正式站任何 PWA 入口，一律導向可直接使用的 /Pwa/Home。
        if (uri.Host.Equals("intranet.gtecsi.com", StringComparison.OrdinalIgnoreCase) ||
            uri.Host.Equals("intranet.gtecsi.com.tw", StringComparison.OrdinalIgnoreCase))
        {
            return new Uri(MobileEndpointSettings.ProductionPwaUrl, UriKind.Absolute);
        }

        // 測試站也統一進 /Pwa/Home，避免誤停在 /pwa 安裝 Landing。
        var testHost = new Uri(MobileEndpointSettings.TestPwaUrl).Host;
        if (uri.Host.Equals(testHost, StringComparison.OrdinalIgnoreCase))
        {
            return new Uri(MobileEndpointSettings.TestPwaUrl, UriKind.Absolute);
        }

        return uri;
    }

    private static string ResolveEnvironmentName(Uri uri)
    {
        if (uri.Host.Equals(new Uri(MobileEndpointSettings.ProductionPwaUrl).Host, StringComparison.OrdinalIgnoreCase))
            return "Production";

        if (uri.Host.Equals(new Uri(MobileEndpointSettings.TestPwaUrl).Host, StringComparison.OrdinalIgnoreCase))
            return "Test";

        return "Custom";
    }

    private static bool TryCreateHttpUri(string? value, out Uri uri)
    {
        if (Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var parsed) &&
            (parsed.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
             parsed.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)))
        {
            uri = parsed;
            return true;
        }

        uri = null!;
        return false;
    }
}
