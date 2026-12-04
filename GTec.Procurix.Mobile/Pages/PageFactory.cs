namespace GTec.Procurix.Mobile.Pages;

internal static class PageFactory
{
    public static VerticalStackLayout CreatePageLayout(string title, string subtitle)
    {
        return new VerticalStackLayout
        {
            Padding = new Thickness(24),
            Spacing = 16,
            Children =
            {
                new Label { Text = title, FontSize = 28, FontAttributes = FontAttributes.Bold },
                new Label { Text = subtitle, FontSize = 14 }
            }
        };
    }

    public static Label AddValue(VerticalStackLayout layout, string label)
    {
        layout.Children.Add(new Label { Text = label, FontAttributes = FontAttributes.Bold, Margin = new Thickness(0, 8, 0, 0) });
        var value = new Label { Text = "—", FontSize = 16 };
        layout.Children.Add(value);
        return value;
    }
}
