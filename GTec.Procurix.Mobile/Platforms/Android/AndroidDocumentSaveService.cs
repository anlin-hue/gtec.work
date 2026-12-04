#if ANDROID
using Android.App;
using Android.Content;
using Android.Util;
using Microsoft.Maui.ApplicationModel;

namespace GTec.Procurix.Mobile;

internal static class AndroidDocumentSaveService
{
    private const int RequestCode = 6401;
    private const string LogTag = "GTecNativeSave";
    private static readonly object Sync = new();
    private static PendingSave? _pending;

    public static async Task<object> SaveAsync(string sourceFilePath, string fileName, string contentType)
    {
        var stage = "取得 Android Activity";
        try
        {
            Log.Info(LogTag, $"Save start: {fileName} / {contentType} / {sourceFilePath}");
            var activity = Platform.CurrentActivity
                ?? throw new InvalidOperationException("目前無法取得 Android Activity。");

            stage = "確認暫存檔案";
            if (!File.Exists(sourceFilePath))
                throw new FileNotFoundException("找不到要儲存的暫存檔案。", sourceFilePath);

            TaskCompletionSource<object> completion;
            lock (Sync)
            {
                if (_pending is not null)
                    throw new InvalidOperationException("已有檔案儲存作業正在進行中。");

                completion = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
                _pending = new PendingSave(sourceFilePath, fileName, contentType, completion);
            }

            stage = "建立 ACTION_CREATE_DOCUMENT";
            var intent = new Intent(Intent.ActionCreateDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType(string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);
            intent.PutExtra(Intent.ExtraTitle, fileName);
            intent.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission);

            stage = "啟動 Android 系統另存新檔";
            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                Log.Info(LogTag, $"StartActivityForResult requestCode={RequestCode}");
                activity.StartActivityForResult(intent, RequestCode);
            });

            stage = "等待使用者選擇儲存位置";
            var result = await completion.Task;
            Log.Info(LogTag, $"Save completion: {System.Text.Json.JsonSerializer.Serialize(result)}");
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(LogTag, $"Save failed at {stage}: {ex}");
            lock (Sync)
            {
                _pending = null;
            }
            throw new InvalidOperationException($"儲存檔案失敗（{stage}）：{ex.Message}", ex);
        }
    }

    public static void HandleActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        if (requestCode != RequestCode)
            return;

        Log.Info(LogTag, $"OnActivityResult requestCode={requestCode} resultCode={resultCode} uri={data?.Data}");

        PendingSave? pending;
        lock (Sync)
        {
            pending = _pending;
            _pending = null;
        }

        if (pending is null)
        {
            Log.Warn(LogTag, "OnActivityResult received but pending save is null.");
            return;
        }

        if (resultCode != Result.Ok || data?.Data is null)
        {
            pending.Completion.TrySetResult(new
            {
                saved = false,
                cancelled = true,
                stage = "activity-result-cancelled",
                fileName = pending.FileName,
                message = "已取消儲存檔案。"
            });
            return;
        }

        _ = CompleteSaveAsync(pending, data.Data);
    }

    private static async Task CompleteSaveAsync(PendingSave pending, Android.Net.Uri targetUri)
    {
        var stage = "開啟系統儲存目的地";
        try
        {
            var activity = Platform.CurrentActivity
                ?? throw new InvalidOperationException("目前無法取得 Android Activity。");

            stage = "寫入檔案內容";
            await using var source = File.OpenRead(pending.SourceFilePath);
            await using var target = activity.ContentResolver?.OpenOutputStream(targetUri, "w")
                ?? throw new IOException("無法開啟選定的儲存位置。");
            await source.CopyToAsync(target);
            await target.FlushAsync();

            Log.Info(LogTag, $"Save completed: {pending.FileName} -> {targetUri}");
            pending.Completion.TrySetResult(new
            {
                saved = true,
                cancelled = false,
                stage = "saved",
                fileName = pending.FileName,
                contentType = pending.ContentType,
                uri = targetUri.ToString(),
                message = "檔案已儲存。"
            });
        }
        catch (Exception ex)
        {
            Log.Error(LogTag, $"CompleteSave failed at {stage}: {ex}");
            pending.Completion.TrySetException(
                new InvalidOperationException($"儲存檔案失敗（{stage}）：{ex.Message}", ex));
        }
    }

    private sealed record PendingSave(
        string SourceFilePath,
        string FileName,
        string ContentType,
        TaskCompletionSource<object> Completion);
}
#endif
