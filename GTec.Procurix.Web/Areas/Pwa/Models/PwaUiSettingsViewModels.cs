namespace GTec.Procurix.Web.Areas.Pwa.Models;

public sealed class PwaUiSettingsViewModel
{
    public List<PwaNavigationOptionViewModel> NavigationOptions { get; set; } = new();
    public string Slot1 { get; set; } = "ANNOUNCEMENTS";
    public string Slot2 { get; set; } = "VENDORS";
    public string Slot3 { get; set; } = "ISO";
    public string Slot4 { get; set; } = "ISSUE";
    public string Slot5 { get; set; } = "PROFILE";
}

public sealed class PwaNavigationOptionViewModel
{
    public string Code { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public string Icon { get; init; } = string.Empty;
    public string Url { get; init; } = string.Empty;
    public bool Enabled { get; init; } = true;
}
