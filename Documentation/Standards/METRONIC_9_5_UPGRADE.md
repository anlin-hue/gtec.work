# Metronic 9.5.0 升級紀錄

版本：944  
日期：2026-08-15

## 結果

- `wwwroot/assets` 已完整改用 `metronic-v9.5.0/dist/assets`。
- 不保留先前直接修改過的 `assets/js/core.bundle.js`。
- GTec 自訂資源與 Vendor Area 分離。

## 9.4 / 9.5 資源比對

使用者先前提供的 Theme 資源與本次 `metronic-v9.5.0/dist/assets` 經檔案路徑、大小與 SHA256 比對，在 `dist/assets` 範圍內內容一致（994 個檔案，無差異）。

因此本次升級的主要價值是：

1. 將專案 Vendor Area 回復為乾淨原廠基準。
2. 撤除 DatePicker 實驗性 Vendor bundle 修改。
3. 建立未來 Theme 升級可重複使用的 wwwroot 邊界。

## GTec 自訂資源移轉

- `/assets/media/app/platforms/android-logo.svg` → `/images/platforms/android-logo.svg`
- `/assets/media/app/platforms/apple-logo.svg` → `/images/platforms/apple-logo.svg`
- `/assets/media/avatars/profile-robot.svg` → `/images/avatars/profile-robot.svg`

兩個錯誤命名且內容與原廠 `10.svg` 完全相同的 illustration 複本不再保留。
