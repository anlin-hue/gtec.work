# GTec.Procurix wwwroot 標準

基準版本：944（2026-08-15）  
Metronic Tailwind：9.5.0

## 1. 目錄責任

### `wwwroot/assets` — Metronic Vendor Area

此目錄只允許放 Metronic 9.5.0 `dist/assets` 原廠檔案：

- `assets/css/*`
- `assets/js/*`
- `assets/media/*`
- `assets/vendors/*`

原則：

- 不直接修改 `core.bundle.js`、`styles.css`、`core.bundle.css` 或其他原廠檔。
- Metronic 升版時以完整 `dist/assets` 取代，不以單檔混升。
- 不在 `assets/media` 新增 GTec 自有 Logo、圖示、照片或附件。

### `wwwroot/css` — GTec 自訂 CSS

所有 GTec 全站或共用樣式放在此處。若需覆寫 Metronic，新增 GTec CSS，不修改 Vendor CSS。

### `wwwroot/js` — GTec 自訂 JavaScript

所有 GTec 共用元件、初始化、相容性修正放在此處。不得把 GTec Patch 寫回 `assets/js/core.bundle.js`。

### `wwwroot/images` — GTec 自有圖片

GTec 自有 Logo、平台圖示、插圖與其他 UI 圖片放在此處。

目前已移出 Vendor Area：

- `images/platforms/android-logo.svg`
- `images/platforms/apple-logo.svg`
- `images/avatars/profile-robot.svg`

### `wwwroot/pwa` — PWA 專用資源

PWA 專用 CSS、JS、icon、manifest / service worker 等維持在此處，不混入 Metronic Vendor Area。

## 2. Layout 載入順序

固定原則：

1. Metronic / Vendor CSS
2. GTec CSS
3. Page-specific CSS
4. 頁面內容
5. Metronic / Vendor JS
6. GTec 共用 JS
7. Page-specific Scripts

GTec 自訂程式必須在 Vendor 元件後擴充，不修改 Vendor bundle。

## 3. DatePicker 原則

- 使用 Metronic / KTUI 原生 `data-kt-date-picker="true"`。
- 共用 Layout / Partial 不得掃描整個 document 後對 DatePicker `dispose()` / `new KTDatePicker()`。
- 動態 Drawer 若需初始化，只能限制在該 Drawer 容器。
- Metronic 9.4 與 9.5.0 原生 Input Mode 經隔離測試皆有「已有日期時改選新日期，第一次選取不一定自動關閉」的行為；此問題不得再直接 Patch `core.bundle.js`。
- 若 GTec 決定覆寫該 UX，應使用 `wwwroot/js/gtec-datepicker.js` 類型的獨立 GTec Patch，並可隨 Theme 升版獨立驗證或移除。

## 4. Metronic 9.5.0 升級驗證

944 將 `wwwroot/assets` 完整替換為使用者提供的 `metronic-v9.5.0/dist/assets`。

升級前專案 Vendor Area 與 9.5.0 的差異只有：

- `assets/js/core.bundle.js`：專案版本曾被 DatePicker 實驗性修改。
- 5 個 GTec / 非 Vendor 檔案混放於 `assets/media`。

944 已：

- 恢復原廠 `core.bundle.js`。
- 將 GTec 平台圖示與自訂 avatar 移到 `wwwroot/images`。
- 移除兩個與原廠 `assets/media/illustrations/10.svg` 完全相同的重複插圖檔。

## 5. 版本識別

`wwwroot/METRONIC_VERSION.txt` 記錄目前 Metronic 基準與 Vendor Area 政策。
## DatePicker policy
- Metronic 9.5 DatePicker uses the vendor-provided KTUI / Vanilla Calendar behavior as-is.
- Do not modify `wwwroot/assets/js/core.bundle.js` for DatePicker UX.
- Do not add global focus/hide/timeout/dispose-recreate workarounds in Layouts or shared Partials.
- Dynamic containers may initialize only components inside their own scope when genuinely required.

