# GTec Hub Mobile

041 起採 Single WebView Shell：GTec Hub PWA 為主要 UI，MAUI 專責 Native Runtime / Hardware Layer。
原生能力由 `gtecNative` Bridge 提供給 PWA；裝置、定位、API 測試不再建立獨立 Mobile Tab。

# GTec.Procurix.Mobile

Native .NET MAUI companion application for GTec.Procurix.

## 037 hybrid foundation

- Android / iOS MAUI shell.
- Existing Procurix PWA is loaded in a native `WebView` under the **系統** tab.
- Native test pages remain available for device information, GPS/location and Mobile API connectivity.
- The existing PWA project is not modified by the Mobile shell.

## Image/content rule

- **App-owned fixed artwork** (logo, native UI icon, splash/artwork): package under `Resources/Images`.
- **Business content** (announcement images, employee photos, project/site photos, document thumbnails/attachments): keep on Procurix Web/storage and expose through Web/API URLs.
- `IWebContentUrlResolver` exists so future native pages can resolve relative server paths without copying business images into the App package.

## Current URLs

Test base URL:

`https://test-procurix-web-82480500079.asia-east1.run.app/`

PWA entry:

`/Pwa/Home`

## Next foundation steps

1. Native authentication / token flow.
2. `SecureStorage` for authorized Mobile credentials/tokens.
3. Native ↔ WebView bridge for GPS, camera, QR, sharing and push-related actions.
4. Device registration and push token API.
5. Background location design and platform permission policies.

## Environment profiles (049)

Mobile 不再在程式流程中固定只連一個站台：

- Debug 預設：Test
  - PWA: https://test-procurix-web-82480500079.asia-east1.run.app/pwa
- Release 預設：Production
  - PWA: https://intranet.gtecsi.com.tw/pwa

可用 MSBuild property 明確覆寫：

```powershell
dotnet build .\GTec.Procurix.Mobile\GTec.Procurix.Mobile.csproj -f net10.0-android -c Debug -p:GTecMobileEnvironment=Production

dotnet publish .\GTec.Procurix.Mobile\GTec.Procurix.Mobile.csproj -f net10.0-android -c Release -p:GTecMobileEnvironment=Test -p:AndroidPackageFormats=apk
```
