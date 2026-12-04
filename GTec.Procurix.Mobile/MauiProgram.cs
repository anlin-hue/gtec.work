using GTec.Procurix.Mobile.Pages;
using GTec.Procurix.Mobile.Services;
using Microsoft.Extensions.DependencyInjection;

namespace GTec.Procurix.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        // Native Bridge 第二層辨識：WebView User-Agent 加入 GTecHubMobile。
        Microsoft.Maui.Handlers.WebViewHandler.Mapper.AppendToMapping("GTecHubMobileUserAgent", (handler, view) =>
        {
#if ANDROID
            var current = handler.PlatformView.Settings.UserAgentString ?? string.Empty;
            if (!current.Contains("GTecHubMobile/", StringComparison.OrdinalIgnoreCase))
                handler.PlatformView.Settings.UserAgentString = current + " GTecHubMobile/" + AppInfo.Current.VersionString;
#elif IOS
            var current = handler.PlatformView.CustomUserAgent ?? string.Empty;
            if (!current.Contains("GTecHubMobile/", StringComparison.OrdinalIgnoreCase))
                handler.PlatformView.CustomUserAgent = current + " GTecHubMobile/" + AppInfo.Current.VersionString;
#endif
        });

        // 所有 MAUI Web/API 網址集中在 MobileEndpointSettings.cs。
        // 測試階段切換環境只需要修改 CurrentEnvironment 一行。
        var mobileEnvironment = new MobileEnvironmentOptions
        {
            Name = MobileEndpointSettings.EnvironmentName,
            ApiBaseUrl = MobileEndpointSettings.ApiBaseUrl,
            PwaUrl = MobileEndpointSettings.PwaUrl
        };

        builder.Services.AddSingleton(mobileEnvironment);
        builder.Services.AddSingleton(new MobileApiOptions
        {
            BaseUrl = mobileEnvironment.ApiBaseUrl
        });
        builder.Services.AddSingleton(new MobileWebOptions
        {
            EnvironmentName = mobileEnvironment.Name,
            PwaUrl = mobileEnvironment.PwaUrl
        });

        builder.Services.AddSingleton<HttpClient>();
        builder.Services.AddSingleton<IMobileApiClient, MobileApiClient>();
        builder.Services.AddSingleton<IWebContentUrlResolver, WebContentUrlResolver>();
        builder.Services.AddSingleton<IDeviceService, DeviceService>();
        builder.Services.AddSingleton<ILocationService, LocationService>();
        builder.Services.AddSingleton<INativeBridgeService, NativeBridgeService>();
        builder.Services.AddSingleton<IMobileUrlService, MobileUrlService>();
        builder.Services.AddSingleton<PwaPage>();

        return builder.Build();
    }
}
