namespace GTec.Procurix.Mobile.Pages;

public sealed class HomePage : ContentPage
{
    public HomePage()
    {
        Title = "首頁";
        var layout = PageFactory.CreatePageLayout(
            "GTec Procurix Mobile",
            "原生行動專案基礎版。PWA 維持既有流程，本 App 專門承擔行動裝置能力。" );

        layout.Children.Add(new Label
        {
            Text = "目前基礎能力：裝置資訊、定位權限、GPS、Mobile API 健康檢查。登入 Token、推播、背景定位與相機／QR 將在後續階段接續。",
            FontSize = 16
        });

        Content = new ScrollView { Content = layout };
    }
}
