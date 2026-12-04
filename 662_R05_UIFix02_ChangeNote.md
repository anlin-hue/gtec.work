# 662 R05 UI Fix 02｜Stock Lookup Item List

日期：2026-11-05

本 Overlay 以 662 R05 UI Fix 01 為基礎，只處理 Stock Lookup 品項清單 UI。

## 修改
- 圖片欄固定為 72px，縮圖 52×52，減少多餘留白。
- Stock Lookup 專屬 CSS 覆寫 Shared Layout 對第二 Sticky 欄的 110px !important，改為 72px。
- 品名 Sticky 欄固定 210px，避免覆蓋規格欄。
- 規格欄最小 320px、代碼欄最小 260px，保留完整可讀性。
- 保留 DataTable 欄位切割與水平捲動。
- 保留 Item Table 輕量格線樣式。
- 代碼 Tooltip 改為 KTUI / Keen icon 說明列，統一 ProductCode、SkuCode 與後續說明的行距。
- 保留三點選單「查看 / 編輯（依 Product.Products.Edit 權限）」。

## Codex 接手規則
此 UI 修改由 Chat / UI Review 階段完成，後續 Codex 應以目前磁碟工作樹為唯一 Baseline，只做 Build、Browser、Responsive、Regression 與 FAIL 修正，不得回退或重新設計此頁。
