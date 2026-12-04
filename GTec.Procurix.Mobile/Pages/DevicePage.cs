using GTec.Procurix.Mobile.Services;

namespace GTec.Procurix.Mobile.Pages;

public sealed class DevicePage : ContentPage
{
    public DevicePage(IDeviceService deviceService)
    {
        Title = "裝置";
        var layout = PageFactory.CreatePageLayout("裝置資訊", "直接讀取原生 DeviceInfo。" );
        var model = PageFactory.AddValue(layout, "型號");
        var manufacturer = PageFactory.AddValue(layout, "製造商");
        var platform = PageFactory.AddValue(layout, "平台");
        var version = PageFactory.AddValue(layout, "系統版本");
        var idiom = PageFactory.AddValue(layout, "裝置類型");

        var refresh = new Button { Text = "重新讀取" };
        refresh.Clicked += (_, _) =>
        {
            var snapshot = deviceService.GetSnapshot();
            model.Text = snapshot.Model;
            manufacturer.Text = snapshot.Manufacturer;
            platform.Text = snapshot.Platform;
            version.Text = snapshot.Version;
            idiom.Text = snapshot.Idiom;
        };
        layout.Children.Add(refresh);

        Content = new ScrollView { Content = layout };
        Loaded += (_, _) => refresh.SendClicked();
    }
}
