# 658 Stock Lookup Desktop Header / Input Fix

日期：2026-10-09。VERSION=658。

## 基準與結果

直接延續上一輪已完成的 Web Page Tab / Razor Fix 工作樹；未使用較早 ZIP。本次僅修 Desktop 查詢 Header / Input 行為，Page Header、Breadcrumb、Sidebar、Localization、Page Tab、DataTable、Footer、PageSize、Pagination、Empty Row 均保留。

- 品項與儲位保留左側內建搜尋 Icon、Keyword / LocationCode Autocomplete，移除右側獨立 Search Button；Enter 執行查詢。
- Autocomplete 選取候選仍依正式 ID 顯示目前 Tab 的 Table，由「查看」進 Detail。
- Bin 改用正式 `div.kt-input-group > span.kt-input-addon + input.kt-input`，與 Template 結構一致。Addon 與 Input 相鄰，中間無 gap／margin；接縫、圓角、高度與 Focus 由原 KTUI CSS 處理。
- Bin Tab 僅顯示 BIN-＋數字 Control，不顯示 Search Button、Filter Button 或 Advanced Accordion。共享 Item／Location Filter 節點保留供切 Tab，但在 Bin 上由 Razor 與 JS 均隱藏。
- Bin 查詢 request 不帶 WarehouseId／ZoneId／Storage／IncludeZero／Sort，避免其他 Tab 的隱藏篩選影響結果；Item／Location 條件仍保存，切回時可繼續使用。
- Bin Enter 沿用上一輪已確認的 BIN／Padding=4／D4 normalize：5→BIN-0005、25→BIN-0025、125→BIN-0125、10000→BIN-10000。未修改產碼或正規化規則。
- 明確綁定 quick form 的 Enter，避免移除 submit button 後，多 text controls 阻止瀏覽器的 implicit submission。Autocomplete Enter 優先選定候選，再由既有 requestSubmit 搜尋；IME Enter 不提前查詢。

## Template 實際來源（依指定優先順序巡檢）

| 項目 | 實際參考檔案 | 使用結構 |
| --- | --- | --- |
| 品項 Search | ThemeReference/metronic-9.5.0/demo1/account/members/team-members.html | Table Header 中 label.kt-input → i.ki-filled.ki-magnifier＋input |
| 儲位 Search | ThemeReference/metronic-9.5.0/demo1/account/members/team-members.html | 同正式 Search Pattern，保留既有 LocationCode Autocomplete |
| Bin Addon | ThemeReference/metronic-9.5.0/demo1/store-client/search-results-list.html（Price inputs） | div.kt-input-group → span.kt-input-addon＋input.kt-input；文字 Prefix 不使用 icon-only modifier |
| Input Group CSS | GTec.Procurix.Web/wwwroot/assets/css/styles.css | 既有 .kt-input-group、.kt-input-addon、相鄰元素接縫／radius 規則，未修改 |
| Select / Form | ThemeReference/metronic-9.5.0/demo1/account/security/privacy-settings.html；GTec.Procurix.Web/Areas/AgentTools/Views/VendorDiscovery/Index.cshtml | 保留 kt-select／kt-form-label／kt-form-item 等正式既有結構 |
| Filter / Accordion | GTec.Procurix.Web/Areas/AgentTools/Views/VendorDiscovery/Index.cshtml | 原 kt-accordion／item／toggle／content／wrapper，不重做 |
| Page Tab（保留） | GTec.Procurix.Web/Areas/AgentTools/Views/Shared/_VendorDiscoveryPageTabs.cshtml | 原 gtec-page-navigation Active pattern，不修改 |
| DataTable / Empty（保留） | GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Index.cshtml | 原 KTUI Table／Common.Empty Row／Footer，不修改 |

巡檢 ThemeReference HTML 中 autocomplete／suggestion／combobox／typeahead：命中的 autocomplete 為 2FA one-time-code，沒有找到可直接使用的業務候選清單範例。因此保留上一輪已參考 `GTec.Procurix.Web/Areas/ElectronicForms/Views/PaymentRequests/Create.cshtml` 的 Suggestion List Pattern。本次不新增候選元件、第三方套件或另一套 CSS。

## 靜態確認

1. 品項／儲位 Search Input 結構符合上述 Metronic Template，沒有右側獨立 Search Button。
2. Bin Addon 改為正式相鄰 Input Group，非兩個分離 div，不用 gap／margin 補接縫。
3. 沒有新增自訂 Input Group CSS，也沒有修改任何 CSS 或增加 UI 套件。
4. Item／Location 保留原 KTUI Filter／Accordion／Select；Bin 不顯示且不套用其 Advanced Filters。
5. 三個 Tab 都明確綁定 Enter；原候選選擇、IME、D4 與 Validation 保留。
6. JS 只做 node --check 語法解析；未執行應用程式或 Runtime Test。
7. 修改前後逐檔比對：本次程式異動只有 Desktop Partial 與 Desktop JS；其餘程式、Controller、Service、資源、PWA、Detail、導覽、SQL、Migration、Snapshot、設定檔完全相同。

畫面視覺與互動未進行 Runtime 驗證；仍由使用者 Visual Studio Build 與操作驗收。不宣稱已 Build 成功。

## 異動檔案

- GTec.Procurix.Web/Views/StockLookup/_DesktopIndex.cshtml
- GTec.Procurix.Web/wwwroot/js/inventory/stock-lookup-desktop.js
- CHANGELOG.md
- Documentation/658_StockLookup_DesktopHeaderFix_20261009.md

ChangedFiles ZIP 另外包含未變動的 VERSION=658，保留 Repository-relative path；只包含本次相對上一輪最新成果的修改。完整專案 ZIP 包含所有目前最新累積成果。

## 限制與狀態

無 DB／SQL／Migration／Snapshot 異動，無新增 Endpoint／Service 修改，無自訂 CSS，無 Secret 修改。未 Build、Run、Runtime Test、部署、執行 SQL 或開始 659。本輪已停止，等待使用者驗收。
