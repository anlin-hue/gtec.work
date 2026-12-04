using System.Text.Json;
using GTec.Procurix.Mobile.Services;

namespace GTec.Procurix.Mobile.Pages;

public sealed class PwaPage : ContentPage
{
    private const string NativeScheme = "gtec-native";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly WebView _webView;
    private readonly ActivityIndicator _loading;
    private readonly Label _errorLabel;
    private readonly Entry _urlEntry;
    private readonly Label _currentUrlLabel;
    private readonly Border _urlPanel;
    private readonly INativeBridgeService _nativeBridgeService;
    private readonly IMobileUrlService _mobileUrlService;

    private bool _bridgeInjectionRunning;

    public PwaPage(IMobileUrlService mobileUrlService, INativeBridgeService nativeBridgeService)
    {
        _mobileUrlService = mobileUrlService;
        _nativeBridgeService = nativeBridgeService;

        _webView = new WebView
        {
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill
        };
        _webView.Navigating += OnNavigating;
        _webView.Navigated += OnNavigated;

        _loading = new ActivityIndicator
        {
            IsRunning = true,
            IsVisible = true,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        };

        _errorLabel = new Label
        {
            IsVisible = false,
            Text = "PWA 載入失敗，請確認網路或 URL 後重新整理。",
            HorizontalTextAlignment = TextAlignment.Center,
            Margin = new Thickness(20)
        };

        var retryButton = new Button
        {
            Text = "重新載入",
            IsVisible = false,
            HorizontalOptions = LayoutOptions.Center
        };
        retryButton.Clicked += (_, _) => ReloadCurrentUrl();

        _errorLabel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(Label.IsVisible))
                retryButton.IsVisible = _errorLabel.IsVisible;
        };

        var loadingOverlay = new VerticalStackLayout
        {
            Spacing = 12,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            Children = { _loading, _errorLabel, retryButton }
        };

        _urlEntry = new Entry
        {
            Text = _mobileUrlService.CurrentPwaUri.AbsoluteUri,
            Placeholder = "https://.../Pwa/Home",
            Keyboard = Keyboard.Url,
            ClearButtonVisibility = ClearButtonVisibility.WhileEditing,
            HorizontalOptions = LayoutOptions.Fill
        };

        _currentUrlLabel = new Label
        {
            Text = BuildCurrentUrlText(),
            FontSize = 11,
            LineBreakMode = LineBreakMode.TailTruncation
        };

        var testButton = new Button { Text = "測試區" };
        testButton.Clicked += (_, _) => LoadUri(_mobileUrlService.UseTest());

        var productionButton = new Button { Text = "正式區" };
        productionButton.Clicked += (_, _) => LoadUri(_mobileUrlService.UseProduction());

        var resetButton = new Button { Text = "預設" };
        resetButton.Clicked += (_, _) => LoadUri(_mobileUrlService.ResetToDefault());

        var loadButton = new Button { Text = "載入 URL" };
        loadButton.Clicked += async (_, _) => await LoadEnteredUrlAsync();

        var closeButton = new Button { Text = "關閉" };
        closeButton.Clicked += (_, _) => _urlPanel.IsVisible = false;

        var quickButtons = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 8
        };
        quickButtons.Add(testButton, 0, 0);
        quickButtons.Add(productionButton, 1, 0);
        quickButtons.Add(resetButton, 2, 0);

        var actionButtons = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 8
        };
        actionButtons.Add(loadButton, 0, 0);
        actionButtons.Add(closeButton, 1, 0);

        _urlPanel = new Border
        {
            IsVisible = false,
            BackgroundColor = Colors.White,
            Stroke = Colors.LightGray,
            StrokeThickness = 1,
            Padding = new Thickness(14),
            Margin = new Thickness(12, 52, 12, 0),
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Start,
            Content = new VerticalStackLayout
            {
                Spacing = 10,
                Children =
                {
                    new Label { Text = "MAUI Web URL", FontAttributes = FontAttributes.Bold, FontSize = 16 },
                    new Label { Text = "執行期間可直接切換測試區、正式區，或輸入任意 PWA URL。", FontSize = 12 },
                    _urlEntry,
                    quickButtons,
                    actionButtons,
                    _currentUrlLabel
                }
            }
        };

        var urlButton = new Button
        {
            Text = "URL",
            FontSize = 12,
            Padding = new Thickness(12, 6),
            Margin = new Thickness(0, 8, 8, 0),
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Start
        };
        urlButton.Clicked += (_, _) =>
        {
            RefreshUrlPanel();
            _urlPanel.IsVisible = !_urlPanel.IsVisible;
        };

        var root = new Grid();
        root.Children.Add(_webView);
        root.Children.Add(loadingOverlay);
        root.Children.Add(urlButton);
        root.Children.Add(_urlPanel);
        Content = root;

        // 頁面完成建構後只做一次初始導覽。
        LoadUri(_mobileUrlService.CurrentPwaUri, hidePanel: false);
    }

    protected override bool OnBackButtonPressed()
    {
        if (_urlPanel.IsVisible)
        {
            _urlPanel.IsVisible = false;
            return true;
        }

        if (_webView.CanGoBack)
        {
            _webView.GoBack();
            return true;
        }

        return base.OnBackButtonPressed();
    }

    private async Task LoadEnteredUrlAsync()
    {
        if (!_mobileUrlService.TrySetCurrent(_urlEntry.Text, out var uri, out var errorMessage))
        {
            await DisplayAlertAsync("URL 格式錯誤", errorMessage ?? "URL 無效。", "確定");
            return;
        }

        LoadUri(uri);
    }

    private void ReloadCurrentUrl() => LoadUri(_mobileUrlService.CurrentPwaUri, hidePanel: false);

    private void LoadUri(Uri uri, bool hidePanel = true)
    {
        _errorLabel.IsVisible = false;
        _loading.IsVisible = true;
        _loading.IsRunning = true;

        _urlEntry.Text = uri.AbsoluteUri;
        _currentUrlLabel.Text = BuildCurrentUrlText();
        if (hidePanel)
            _urlPanel.IsVisible = false;

        // WebView Source 的變更集中在這一個方法，避免多個事件互相重載。
        _webView.Source = uri.AbsoluteUri;
    }

    private void RefreshUrlPanel()
    {
        _urlEntry.Text = _mobileUrlService.CurrentPwaUri.AbsoluteUri;
        _currentUrlLabel.Text = BuildCurrentUrlText();
    }

    private string BuildCurrentUrlText() =>
        $"目前：{_mobileUrlService.EnvironmentName} · {_mobileUrlService.CurrentPwaUri.AbsoluteUri}";

    private async void OnNavigating(object? sender, WebNavigatingEventArgs e)
    {
        if (Uri.TryCreate(e.Url, UriKind.Absolute, out var uri) &&
            uri.Scheme.Equals(NativeScheme, StringComparison.OrdinalIgnoreCase))
        {
            e.Cancel = true;
            await HandleNativeBridgeRequestAsync(uri);
            return;
        }

        _errorLabel.IsVisible = false;
        _loading.IsVisible = true;
        _loading.IsRunning = true;
    }

    private async void OnNavigated(object? sender, WebNavigatedEventArgs e)
    {
        _loading.IsRunning = false;
        _loading.IsVisible = false;

        if (e.Result != WebNavigationResult.Success)
        {
            _errorLabel.IsVisible = true;
            return;
        }

        // 僅在導覽成功後注入一次。取消 OnAppearing 與多段延遲重複注入，
        // 降低 WebView 初始化/切站時的生命週期競爭。
        await InjectNativeBridgeOnceAsync();
    }

    private async Task InjectNativeBridgeOnceAsync()
    {
        if (_bridgeInjectionRunning)
            return;

        _bridgeInjectionRunning = true;
        try
        {
            var platform = JsonSerializer.Serialize(DeviceInfo.Current.Platform.ToString());
            var environmentName = JsonSerializer.Serialize(_mobileUrlService.EnvironmentName);
            var bridgeScript = $$"""
                (function(){
                    window.__gtecNativeAvailable = true;
                    window.__gtecNativePlatform = {{platform}};
                    window.__gtecNativeEnvironment = {{environmentName}};
                    document.documentElement.dataset.gtecNative = 'true';

                    if (!window.gtecNative || window.gtecNative.__mauiHost !== true) {
                        const pending = new Map();
                        const preferenceKey = 'gtec.native.preferred';
                        const createId = () => 'nb-' + Date.now().toString(36) + '-' + Math.random().toString(36).slice(2, 10);
                        const call = (action, payload, timeoutMs) => new Promise((resolve, reject) => {
                            const id = createId();
                            const timeout = window.setTimeout(() => {
                                pending.delete(id);
                                reject(new Error('原生功能回應逾時。'));
                            }, Number.isFinite(timeoutMs) ? timeoutMs : 60000);
                            pending.set(id, { resolve, reject, timeout });
                            const encodedPayload = encodeURIComponent(JSON.stringify(payload || {}));
                            window.location.href = 'gtec-native://invoke?id=' + encodeURIComponent(id)
                                + '&action=' + encodeURIComponent(action)
                                + '&payload=' + encodedPayload;
                        });
                        const complete = (id, success, result) => {
                            const request = pending.get(id);
                            if (!request) return;
                            pending.delete(id);
                            window.clearTimeout(request.timeout);
                            if (success) request.resolve(result);
                            else request.reject(new Error(result && result.message ? result.message : '原生功能執行失敗。'));
                        };
                        window.gtecNative = {
                            __mauiHost: true,
                            isAvailable: () => true,
                            // 070：MAUI Host 內一律使用 Native Bridge；不再允許舊偏好值讓檔案操作誤走 WebView。
                            isPreferred: () => true,
                            setPreferred: value => {
                                window.localStorage.setItem(preferenceKey, 'true');
                                window.dispatchEvent(new CustomEvent('gtec:native-preference-changed', { detail: { preferred: true } }));
                            },
                            call,
                            ping: () => call('ping'),
                            getDeviceInfo: () => call('deviceInfo'),
                            getPermissionStatus: () => call('permissionStatus'),
                            requestLocationPermission: () => call('requestLocationPermission'),
                            requestCameraPermission: () => call('requestCameraPermission'),
                            getNotificationPermissionStatus: () => call('notificationPermissionStatus'),
                            requestNotificationPermission: () => call('requestNotificationPermission'),
                            getLocation: () => call('getLocation'),
                            dialPhone: phone => call('dialPhone', { phone }),
                            composeSms: (phone, message) => call('composeSms', { phone, message }),
                            openFile: () => call('openFile', {}, 120000),
                            takePhoto: () => call('takePhoto', {}, 120000),
                            shareText: (text, title, url) => call('shareText', { text, title, url }),
                            shareRemoteFile: options => call('shareRemoteFile', options || {}, 120000),
                            saveRemoteFile: options => call('saveRemoteFile', options || {}, 120000),
                            openRemoteFile: options => call('openRemoteFile', options || {}, 120000),
                            haptic: () => call('haptic'),
                            __complete: complete
                        };
                    }

                    window.dispatchEvent(new CustomEvent('gtec:native-bridge-loaded', { detail: { available: true, preferred: window.gtecNative.isPreferred() } }));
                    window.dispatchEvent(new CustomEvent('gtec:native-ready', { detail: { available: true, platform: window.__gtecNativePlatform, environment: window.__gtecNativeEnvironment } }));
                    return 'ok';
                })();
                """;

            await _webView.EvaluateJavaScriptAsync(bridgeScript);
        }
        catch
        {
            // 導覽剛完成但 WebView 尚未接受 JS 時不讓例外破壞頁面生命週期；
            // 下一次正常導覽仍會再次注入。
        }
        finally
        {
            _bridgeInjectionRunning = false;
        }
    }

    private async Task HandleNativeBridgeRequestAsync(Uri uri)
    {
        var query = ParseQuery(uri.Query);
        var requestId = query.TryGetValue("id", out var id) ? id : string.Empty;
        var action = query.TryGetValue("action", out var requestedAction) ? requestedAction : string.Empty;
        var payload = query.TryGetValue("payload", out var payloadJson) ? payloadJson : null;

        if (string.IsNullOrWhiteSpace(requestId) || string.IsNullOrWhiteSpace(action))
            return;

        try
        {
#if ANDROID
            Android.Util.Log.Info("GTecNativeBridge", $"invoke action={action} payloadLength={payload?.Length ?? 0}");
#endif
            var result = await _nativeBridgeService.InvokeAsync(action, payload);
            var json = JsonSerializer.Serialize(result, JsonOptions);
#if ANDROID
            Android.Util.Log.Info("GTecNativeBridge", $"complete action={action} result={json}");
#endif
            await CompleteNativeRequestAsync(requestId, true, json);
        }
        catch (Exception ex)
        {
#if ANDROID
            Android.Util.Log.Error("GTecNativeBridge", $"failed action={action}: {ex}");
#endif
            var errorJson = JsonSerializer.Serialize(new { message = ex.Message }, JsonOptions);
            await CompleteNativeRequestAsync(requestId, false, errorJson);
        }
    }

    private Task<string> CompleteNativeRequestAsync(string requestId, bool success, string resultJson)
    {
        var idJson = JsonSerializer.Serialize(requestId);
        var script = $"window.gtecNative&&window.gtecNative.__complete({idJson},{success.ToString().ToLowerInvariant()},{resultJson});";
        return _webView.EvaluateJavaScriptAsync(script);
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var index = part.IndexOf('=');
            var key = index >= 0 ? part[..index] : part;
            var value = index >= 0 ? part[(index + 1)..] : string.Empty;
            result[Uri.UnescapeDataString(key.Replace('+', ' '))] = Uri.UnescapeDataString(value.Replace('+', ' '));
        }

        return result;
    }
}
