using GTec.Procurix.Mobile.Services;

namespace GTec.Procurix.Mobile.Pages;

public sealed class LocationPage : ContentPage
{
    public LocationPage(ILocationService locationService)
    {
        Title = "定位";
        var layout = PageFactory.CreatePageLayout("GPS 定位", "測試行動裝置定位權限與目前位置。" );
        var permission = PageFactory.AddValue(layout, "定位權限");
        var coordinates = PageFactory.AddValue(layout, "經緯度");
        var accuracy = PageFactory.AddValue(layout, "精確度");

        var requestPermission = new Button { Text = "要求定位權限" };
        requestPermission.Clicked += async (_, _) =>
        {
            var status = await locationService.RequestPermissionAsync();
            permission.Text = status.ToString();
        };

        var locate = new Button { Text = "取得目前位置" };
        locate.Clicked += async (_, _) =>
        {
            try
            {
                var status = await locationService.GetPermissionStatusAsync();
                permission.Text = status.ToString();
                if (status != PermissionStatus.Granted)
                {
                    await DisplayAlert("定位權限", "請先允許定位權限。", "確定");
                    return;
                }

                locate.IsEnabled = false;
                var value = await locationService.GetCurrentAsync();
                coordinates.Text = value is null ? "無法取得" : $"{value.Latitude:F6}, {value.Longitude:F6}";
                accuracy.Text = value?.Accuracy is null ? "—" : $"± {value.Accuracy:F0} m";
            }
            catch (Exception ex)
            {
                await DisplayAlert("定位失敗", ex.Message, "確定");
            }
            finally
            {
                locate.IsEnabled = true;
            }
        };

        layout.Children.Add(requestPermission);
        layout.Children.Add(locate);
        Content = new ScrollView { Content = layout };

        Loaded += async (_, _) => permission.Text = (await locationService.GetPermissionStatusAsync()).ToString();
    }
}
