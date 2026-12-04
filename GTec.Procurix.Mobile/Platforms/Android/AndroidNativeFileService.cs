#if ANDROID
using Android.Content;
using Android.Content.PM;
using Android.Util;
using Microsoft.Maui.ApplicationModel;
using AndroidFileProvider = AndroidX.Core.Content.FileProvider;

namespace GTec.Procurix.Mobile;

internal static class AndroidNativeFileService
{
    private const string ProviderSuffix = ".gtecfileprovider";
    private const string LogTag = "GTecNativeFile";

    public static async Task<object> OpenAsync(
        string localPath,
        string fileName,
        string contentType,
        string? title = null)
    {
        var stage = "取得 Android Activity";
        try
        {
            Log.Info(LogTag, $"Open start: {fileName} / {contentType} / {localPath}");
            var activity = Platform.CurrentActivity
                ?? throw new InvalidOperationException("目前無法取得 Android Activity。");

            stage = "確認暫存檔案";
            if (!File.Exists(localPath))
                throw new FileNotFoundException("找不到要開啟的暫存檔案。", localPath);

            var mime = string.IsNullOrWhiteSpace(contentType)
                ? "application/octet-stream"
                : contentType;

            stage = "建立 FileProvider URI";
            var authority = $"{activity.PackageName}{ProviderSuffix}";
            var contentUri = AndroidFileProvider.GetUriForFile(
                activity,
                authority,
                new Java.IO.File(localPath));
            Log.Info(LogTag, $"Open uri: {contentUri} / authority={authority}");

            stage = "建立 ACTION_VIEW";
            var viewIntent = new Intent(Intent.ActionView);
            viewIntent.SetDataAndType(contentUri, mime);
            viewIntent.AddFlags(ActivityFlags.GrantReadUriPermission);
            viewIntent.ClipData = ClipData.NewRawUri(fileName, contentUri);

            // 對可處理此檔案的 App 額外授權 content:// URI。
            // 某些 MIUI/HyperOS 版本只靠 chooser flags 不一定會把權限傳遞完整。
            stage = "授權外部應用程式";
            var handlers = activity.PackageManager?.QueryIntentActivities(viewIntent, PackageInfoFlags.MatchDefaultOnly);
            if (handlers is not null)
            {
                foreach (var handler in handlers)
                {
                    var packageName = handler.ActivityInfo?.PackageName;
                    if (!string.IsNullOrWhiteSpace(packageName))
                        activity.GrantUriPermission(packageName, contentUri, ActivityFlags.GrantReadUriPermission);
                }
                Log.Info(LogTag, $"Open handlers: {handlers.Count}");
            }

            stage = "啟動 Android 系統開啟選擇器";
            var chooser = Intent.CreateChooser(
                viewIntent,
                string.IsNullOrWhiteSpace(title) ? "使用系統開啟" : title);
            chooser.AddFlags(ActivityFlags.GrantReadUriPermission);
            chooser.ClipData = ClipData.NewRawUri(fileName, contentUri);

            await MainThread.InvokeOnMainThreadAsync(() => activity.StartActivity(chooser));
            Log.Info(LogTag, "Open chooser started.");

            return new
            {
                opened = true,
                supported = true,
                stage = "chooser-started",
                fileName,
                contentType = mime,
                uri = contentUri.ToString()
            };
        }
        catch (ActivityNotFoundException ex)
        {
            Log.Error(LogTag, $"Open failed at {stage}: {ex}");
            return new
            {
                opened = false,
                supported = false,
                stage,
                fileName,
                contentType,
                message = "找不到可開啟此檔案格式的應用程式。"
            };
        }
        catch (Exception ex)
        {
            Log.Error(LogTag, $"Open failed at {stage}: {ex}");
            throw new InvalidOperationException($"使用系統開啟失敗（{stage}）：{ex.Message}", ex);
        }
    }
}
#endif
