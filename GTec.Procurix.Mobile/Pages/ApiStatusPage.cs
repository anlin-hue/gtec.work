using GTec.Procurix.Mobile.Services;

namespace GTec.Procurix.Mobile.Pages;

public sealed class ApiStatusPage : ContentPage
{
    public ApiStatusPage(IMobileApiClient apiClient)
    {
        Title = "API";
        var layout = PageFactory.CreatePageLayout("Mobile API", "確認 App 與 Procurix Web API 的 HTTPS 連線。" );
        var status = PageFactory.AddValue(layout, "狀態");
        var serverTime = PageFactory.AddValue(layout, "伺服器 UTC 時間");
        var check = new Button { Text = "測試連線" };
        check.Clicked += async (_, _) =>
        {
            try
            {
                check.IsEnabled = false;
                status.Text = "連線中…";
                var result = await apiClient.GetHealthAsync();
                status.Text = result?.Status ?? "無回應";
                serverTime.Text = result?.ServerTimeUtc.ToString("u") ?? "—";
            }
            catch (Exception ex)
            {
                status.Text = $"失敗：{ex.Message}";
            }
            finally
            {
                check.IsEnabled = true;
            }
        };
        layout.Children.Add(check);
        Content = new ScrollView { Content = layout };
    }
}
