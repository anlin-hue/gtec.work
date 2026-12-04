# 662｜Stock Lookup 品項代碼 Hint 自我驗收

日期：2026/11/04；VERSION：662；沿用最新 662 工作樹直接修改，未解壓或重建。

## 修改

唯一正式異動檔案：`GTec.Procurix.Web/Views/StockLookup/_DesktopIndex.cshtml`。

僅在 `resultKind == "Item" && column == "Code"` 時，於原「代碼」右側加入小尺寸灰色 `ki-outline ki-information-2`。已用專案實際 keenicons-outline 字型核對 glyph：圓形 i，非圓形驚嘆號。沿用 inline-flex / items-center / gap-1.5 / text-secondary-foreground。

使用既有 KTUI Tooltip 的 data-kt-tooltip / content / hover / placement / container，依 Shared Layout 現有 Tooltip 寫法實作。Hint 使用現成 `w-80`（320px）、text-left / font-normal / block；透過 KTUI 既有 body container 掛載，避免繼承 TH 的 nowrap 或被 Table scroller 裁切。沒有新增 CSS、JavaScript、SVG、Modal、Drawer 或 Popover。

內容：

> 代碼編碼原則
>
> ProductCode：分類－類型－流水號
> SkuCode：ProductCode－規格流水號
>
> 第一個 SKU 從 -00001 開始，後續依序遞增。
>
> 代碼僅作唯一識別，完整內容請參考名稱與規格。

## 驗證方式與結果

使用此 View 實際新增的 DOM，加上目前專案原版 KTUI JS / CSS / keenicons 字型，在獨立靜態頁以 Chromium 真實 hover 驗證；沒有重建 SQL 或啟動需資料庫的網站 E2E。版面量測代表上述 DOM 的實際元件驗證，不宣稱已連線使用者部署站台。

| Viewport | Hint 可見 | Hint 寬度 | 換行 | Page scrollWidth = clientWidth |
| --- | --- | --- | --- | --- |
| 1920 | PASS | 320px | normal | PASS |
| 1280 | PASS | 320px | normal | PASS |
| 1024 | PASS | 320px | normal | PASS |

Tooltip 掛載於 BODY，文字左對齊；檢查 popup 左右邊界均在 viewport 內。1280 驗證頁的 Table 與所有 TH 寬度，在加入圖示前後逐值一致。已視覺檢查實際 hover 畫面，標題及四段內文完整顯示、自然換行。

Static / Diff Review：只有上述一個 View 與 662 baseline bytes 不同。其他 Tab 的表頭仍走原顯示式；Table / sticky class、欄位清單、Search、Filter、Sorting、Paging、Details、Export、Sidebar、Layout、Backend、662 Migration SQL、JS / CSS 皆未改動。Sticky 行為以既有 DOM / class 保持不變作靜態驗收，未宣稱重新測試整個 Stock Lookup Workflow。

最終 Web / Razor Build succeeded：0 Errors、76 個既有 Warnings，36.55 秒。兩份 VERSION 均為 662。

Full 與 ChangedFiles 已做 CRC、成員唯一性、來源 bytes 及版本一致性核對；沒有放入 Browser runtime、測試頁、截圖、bin / obj 或臨時驗證程式。

## 交付前自我驗收結果

| 項目 | 結果 | 證據 |
| --- | --- | --- |
| 代碼右側 Information icon | PASS | 僅 Item / Code 分支；圓形 i 字型核對 |
| KTUI / Metronic 樣式 | PASS | 原 keenicons、KTUI 元件及既有 utility classes |
| Hover Hint | PASS | 真實 Chromium hover，三種寬度可見 |
| Hint 完整文案 | PASS | DOM 及顯示內容逐句比對 |
| 左對齊／自然換行／無水平溢出 | PASS | LayoutVerification.json |
| Table 寬度／Sticky 結構 | PASS | 驗證頁欄寬一致；既有 Table / sticky DOM 與 class 未修改 |
| 其他 Tab / 功能不變 | PASS | 全部其他原始成員 byte 相同 |
| VERSION 不升版 | PASS | 根與實際 Web VERSION 都是 662 |
| Build | PASS | 最終 0 Errors；Build.log |
| Changed Files Diff Review | PASS | 唯一正式 View 異動，完整 diff 附檔 |
| Full / ChangedFiles | PASS | 正確 Repository Root、版本與 ZIP 完整性 |
| SQL / 完整網站 E2E | N/A | 本次只有 TH Hint；未改 Backend 或 DB |

無未解決驗收 FAIL；完成後停止。
