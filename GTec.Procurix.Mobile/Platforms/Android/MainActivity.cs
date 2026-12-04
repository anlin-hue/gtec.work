using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Util;

namespace GTec.Procurix.Mobile;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        Log.Info("GTecNativeSave", $"MainActivity.OnActivityResult requestCode={requestCode} resultCode={resultCode} uri={data?.Data}");
        base.OnActivityResult(requestCode, resultCode, data);
        AndroidDocumentSaveService.HandleActivityResult(requestCode, resultCode, data);
    }
}
