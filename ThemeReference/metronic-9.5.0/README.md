# Metronic 9.5.0 Theme Reference

此目錄保留 GTec.Procurix 使用之 Metronic 9.5.0 Demo 1 原生 HTML，供開發時比對 DOM、KTUI Class、元件初始化與互動方式。

## 使用原則

- 此目錄僅作開發參考，不是 Runtime 資源。
- 正式執行資源使用 `GTec.Procurix.Web/wwwroot/assets`。
- 不直接修改此目錄內的 Metronic 原始 Demo。
- GTec 自訂 CSS/JS 請放在 `wwwroot/css`、`wwwroot/js`。
- UI 調整時優先比對本目錄之原生範例，再進行必要的 GTec 擴充。

Source: `metronic-v9.5.0/dist/html/demo1`

## Development 瀏覽方式

GTec.Procurix 在 Development 環境會將此 Demo 以唯讀靜態參考站掛載：

`/theme-reference/demo1/`

例如本機網站為 `https://localhost:32961` 時：

`https://localhost:32961/theme-reference/demo1/`

此路由只在 `ASPNETCORE_ENVIRONMENT=Development` 時啟用；Production / Cloud Run 不公開。
