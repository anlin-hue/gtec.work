using GTec.Procurix.Mobile.Pages;

namespace GTec.Procurix.Mobile;

public sealed class AppShell : Shell
{
    public AppShell(IServiceProvider services)
    {
        Title = "GTec Procurix";
        FlyoutBehavior = FlyoutBehavior.Disabled;

        Items.Add(new TabBar
        {
            Items =
            {
                new ShellContent
                {
                    Title = "系統",
                    ContentTemplate = new DataTemplate(() => services.GetRequiredService<PwaPage>())
                },
                new ShellContent
                {
                    Title = "裝置",
                    ContentTemplate = new DataTemplate(() => services.GetRequiredService<DevicePage>())
                },
                new ShellContent
                {
                    Title = "定位",
                    ContentTemplate = new DataTemplate(() => services.GetRequiredService<LocationPage>())
                },
                new ShellContent
                {
                    Title = "API",
                    ContentTemplate = new DataTemplate(() => services.GetRequiredService<ApiStatusPage>())
                }
            }
        });
    }
}
