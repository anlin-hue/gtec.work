using GTec.Procurix.Mobile.Pages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui;
using Microsoft.Maui.Controls;

namespace GTec.Procurix.Mobile;

/// <summary>
/// GTec Hub Mobile application head.
/// 使用完整限定的 Microsoft.Maui.Controls.Application，避免 Android Target 下
/// 與 Android.App.Application 產生命名衝突。
/// </summary>
public sealed class App : Microsoft.Maui.Controls.Application
{
    private readonly IServiceProvider _services;

    public App(IServiceProvider services)
    {
        _services = services;
    }

    protected override Microsoft.Maui.Controls.Window CreateWindow(IActivationState? activationState)
    {
        // 正式 Mobile Shell：只呈現 GTec Hub PWA。
        return new Microsoft.Maui.Controls.Window(_services.GetRequiredService<PwaPage>());
    }
}
