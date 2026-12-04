using System.Text.Json;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.ApplicationModel.Communication;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Media;
using Microsoft.Maui.Storage;

namespace GTec.Procurix.Mobile.Services;

public sealed class NativeBridgeService : INativeBridgeService
{
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = true });
    private readonly IDeviceService _deviceService;
    private readonly ILocationService _locationService;

    public NativeBridgeService(IDeviceService deviceService, ILocationService locationService)
    {
        _deviceService = deviceService;
        _locationService = locationService;
    }

    public async Task<object?> InvokeAsync(string action, string? payloadJson, CancellationToken cancellationToken = default)
    {
        var payload = ParsePayload(payloadJson);
        switch ((action ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "ping":
                return new
                {
                    available = true,
                    platform = DeviceInfo.Current.Platform.ToString(),
                    version = AppInfo.Current.VersionString,
                    build = AppInfo.Current.BuildString
                };

            case "deviceinfo":
                return _deviceService.GetSnapshot();

            case "permissionstatus":
            {
                var location = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
                var camera = await Permissions.CheckStatusAsync<Permissions.Camera>();
                return new
                {
                    location = location.ToString(),
                    camera = camera.ToString()
                };
            }

            case "requestlocationpermission":
            {
                var permission = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
                if (permission != PermissionStatus.Granted)
                    permission = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
                return new { status = permission.ToString(), granted = permission == PermissionStatus.Granted };
            }

            case "requestcamerapermission":
            {
                var permission = await Permissions.CheckStatusAsync<Permissions.Camera>();
                if (permission != PermissionStatus.Granted)
                    permission = await Permissions.RequestAsync<Permissions.Camera>();
                return new { status = permission.ToString(), granted = permission == PermissionStatus.Granted };
            }

            case "notificationpermissionstatus":
            {
#if ANDROID
                var permission = await Permissions.CheckStatusAsync<PostNotificationsPermission>();
                return new
                {
                    supported = true,
                    status = permission.ToString(),
                    granted = permission == PermissionStatus.Granted,
                    transportReady = false,
                    message = permission == PermissionStatus.Granted
                        ? "MAUI 原生通知權限已允許；FCM 裝置註冊尚未啟用。"
                        : "MAUI 原生通知權限尚未允許。"
                };
#else
                return new
                {
                    supported = false,
                    status = "Unknown",
                    granted = false,
                    transportReady = false,
                    message = "此版本尚未實作目前平台的原生通知權限橋接。"
                };
#endif
            }

            case "requestnotificationpermission":
            {
#if ANDROID
                var permission = await Permissions.CheckStatusAsync<PostNotificationsPermission>();
                if (permission != PermissionStatus.Granted)
                    permission = await Permissions.RequestAsync<PostNotificationsPermission>();
                return new
                {
                    supported = true,
                    status = permission.ToString(),
                    granted = permission == PermissionStatus.Granted,
                    transportReady = false,
                    message = permission == PermissionStatus.Granted
                        ? "MAUI 原生通知權限已允許；FCM 裝置註冊尚未啟用。"
                        : "MAUI 原生通知權限未允許。"
                };
#else
                return new
                {
                    supported = false,
                    status = "Unknown",
                    granted = false,
                    transportReady = false,
                    message = "此版本尚未實作目前平台的原生通知權限橋接。"
                };
#endif
            }

            case "getlocation":
            {
                var permission = await _locationService.GetPermissionStatusAsync();
                if (permission != PermissionStatus.Granted)
                {
                    permission = await _locationService.RequestPermissionAsync();
                }

                if (permission != PermissionStatus.Granted)
                    throw new InvalidOperationException("位置權限未允許。");

                return await _locationService.GetCurrentAsync(cancellationToken)
                       ?? throw new InvalidOperationException("目前無法取得位置。");
            }

            case "dialphone":
            {
                var phone = GetString(payload, "phone");
                if (string.IsNullOrWhiteSpace(phone))
                    throw new ArgumentException("請提供電話號碼。");

                try
                {
                    PhoneDialer.Default.Open(phone);
                    return new { opened = true, supported = true, phone };
                }
                catch (Exception ex) when (IsCapabilityUnavailable(ex))
                {
                    return new
                    {
                        opened = false,
                        supported = false,
                        phone,
                        message = "此裝置目前不支援撥號功能，或沒有可處理電話撥號的應用程式。"
                    };
                }
            }

            case "composesms":
            {
                var phone = GetString(payload, "phone");
                var message = GetString(payload, "message") ?? string.Empty;
                if (string.IsNullOrWhiteSpace(phone))
                    throw new ArgumentException("請提供簡訊收件號碼。");

                try
                {
                    await Sms.Default.ComposeAsync(new SmsMessage(message, new[] { phone }));
                    return new { opened = true, supported = true, phone };
                }
                catch (Exception ex) when (IsCapabilityUnavailable(ex))
                {
                    return new
                    {
                        opened = false,
                        supported = false,
                        phone,
                        message = "此裝置目前不支援簡訊撰寫，或沒有可處理簡訊的應用程式。"
                    };
                }
            }

            case "openfile":
            {
                var picked = await FilePicker.Default.PickAsync(new PickOptions
                {
                    PickerTitle = "選擇要開啟的檔案"
                });
                if (picked is null)
                    return new { cancelled = true };

                await Launcher.Default.OpenAsync(new OpenFileRequest(
                    "開啟檔案",
                    new ReadOnlyFile(picked.FullPath)));

                return new { opened = true, fileName = picked.FileName, contentType = picked.ContentType };
            }

            case "takephoto":
            {
                if (!MediaPicker.Default.IsCaptureSupported)
                    throw new NotSupportedException("此裝置不支援拍照功能。");

                var photo = await MediaPicker.Default.CapturePhotoAsync();
                if (photo is null)
                    return new { cancelled = true };

                return new { captured = true, fileName = photo.FileName, fullPath = photo.FullPath };
            }

            case "sharetext":
            {
                var text = GetString(payload, "text") ?? "GTec Hub Mobile Native Bridge 測試";
                var title = GetString(payload, "title") ?? "分享";
                var url = GetString(payload, "url");
                await Share.Default.RequestAsync(new ShareTextRequest
                {
                    Text = text,
                    Title = title,
                    Uri = string.IsNullOrWhiteSpace(url) ? null : url
                });
                return new { opened = true };
            }

            case "shareremotefile":
            {
                var remote = await DownloadRemoteFileAsync(payload, cancellationToken);
                await Share.Default.RequestAsync(new ShareFileRequest
                {
                    Title = GetString(payload, "title") ?? remote.FileName,
                    File = new ShareFile(remote.LocalPath, remote.ContentType)
                });
                return new { opened = true, fileName = remote.FileName, contentType = remote.ContentType };
            }

            case "openremotefile":
            {
                var remote = await DownloadRemoteFileAsync(payload, cancellationToken);
#if ANDROID
                return await AndroidNativeFileService.OpenAsync(
                    remote.LocalPath,
                    remote.FileName,
                    remote.ContentType,
                    GetString(payload, "title") ?? "使用系統開啟");
#else
                var opened = await Launcher.Default.OpenAsync(new OpenFileRequest(
                    GetString(payload, "title") ?? "使用系統開啟",
                    new ReadOnlyFile(remote.LocalPath, remote.ContentType)));
                return new { opened, supported = opened, fileName = remote.FileName, contentType = remote.ContentType };
#endif
            }

            case "saveremotefile":
            {
                var remote = await DownloadRemoteFileAsync(payload, cancellationToken);
#if ANDROID
                return await AndroidDocumentSaveService.SaveAsync(remote.LocalPath, remote.FileName, remote.ContentType);
#else
                return new
                {
                    saved = false,
                    supported = false,
                    message = "目前版本的原生『另存新檔』先支援 Android；iOS 請使用系統分享中的『儲存到檔案』。"
                };
#endif
            }

            case "haptic":
            {
                try
                {
                    HapticFeedback.Default.Perform(HapticFeedbackType.Click);
                    return new { performed = true, supported = true };
                }
                catch (Exception ex) when (IsCapabilityUnavailable(ex))
                {
                    return new
                    {
                        performed = false,
                        supported = false,
                        message = "此裝置目前不支援震動／觸覺回饋。"
                    };
                }
            }

            default:
                throw new NotSupportedException($"不支援的 Native Bridge 動作：{action}");
        }
    }

    private static async Task<RemoteFile> DownloadRemoteFileAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var url = GetString(payload, "url");
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("請提供有效的 HTTPS 檔案網址。");
        if (!uri.Host.Equals("share.gtecsi.com.tw", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("原生檔案操作僅允許 GTec 附件分享主機。");

        var requestedName = GetString(payload, "fileName");
        var requestedContentType = GetString(payload, "contentType");

        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        var contentType = response.Content.Headers.ContentType?.MediaType;
        if (string.IsNullOrWhiteSpace(contentType))
            contentType = string.IsNullOrWhiteSpace(requestedContentType) ? "application/octet-stream" : requestedContentType;

        var fileName = SafeFileName(requestedName);
        if (string.IsNullOrWhiteSpace(Path.GetExtension(fileName)))
        {
            var extension = ExtensionFromContentType(contentType);
            if (!string.IsNullOrWhiteSpace(extension)) fileName += extension;
        }

        var localPath = Path.Combine(FileSystem.CacheDirectory, $"gtec-{Guid.NewGuid():N}-{fileName}");
        await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken))
        await using (var output = File.Create(localPath))
        {
            await input.CopyToAsync(output, cancellationToken);
        }

        return new RemoteFile(localPath, fileName, contentType);
    }

    private static string SafeFileName(string? value)
    {
        var name = Path.GetFileName(string.IsNullOrWhiteSpace(value) ? "attachment" : value.Trim());
        foreach (var invalid in Path.GetInvalidFileNameChars()) name = name.Replace(invalid, '_');
        return string.IsNullOrWhiteSpace(name) ? "attachment" : name;
    }

    private static string ExtensionFromContentType(string? contentType) => (contentType ?? string.Empty).ToLowerInvariant() switch
    {
        "application/pdf" => ".pdf",
        "image/jpeg" => ".jpg",
        "image/png" => ".png",
        "image/gif" => ".gif",
        "image/webp" => ".webp",
        "text/plain" => ".txt",
        "text/csv" => ".csv",
        "application/msword" => ".doc",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document" => ".docx",
        "application/vnd.ms-excel" => ".xls",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" => ".xlsx",
        "application/vnd.ms-powerpoint" => ".ppt",
        "application/vnd.openxmlformats-officedocument.presentationml.presentation" => ".pptx",
        "application/zip" => ".zip",
        _ => string.Empty
    };

    private sealed record RemoteFile(string LocalPath, string FileName, string ContentType);

    private static bool IsCapabilityUnavailable(Exception ex)
    {
        // MAUI Essentials 在不同平台可能拋出 NotSupportedException、
        // FeatureNotSupportedException 或 PermissionException。此處只把
        // 「裝置/系統能力不可用」轉成可讀結果，其他真正的程式錯誤仍往外拋。
        if (ex is NotSupportedException)
            return true;

        var name = ex.GetType().Name;
        return name.Contains("FeatureNotSupported", StringComparison.OrdinalIgnoreCase)
            || name.Contains("PermissionException", StringComparison.OrdinalIgnoreCase);
    }

    private static JsonElement? ParsePayload(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private static string? GetString(JsonElement? payload, string propertyName)
    {
        if (payload is not { ValueKind: JsonValueKind.Object } element) return null;
        if (!element.TryGetProperty(propertyName, out var value)) return null;
        return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
    }
#if ANDROID
    private sealed class PostNotificationsPermission : Permissions.BasePlatformPermission
    {
        public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
            new[] { (Android.Manifest.Permission.PostNotifications, true) };
    }
#endif

}
