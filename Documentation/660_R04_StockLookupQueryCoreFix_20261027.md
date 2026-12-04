# 660 R04 — Stock Lookup Query Core Fix

日期：2026-10-27。VERSION=660，Revision=R04。
唯一 Baseline：已交付 660 R03 StockLookupSearchInteractionFix 完整包。本次開始前已確認工作樹全部3296檔與該R03 ZIP逐位元相同，未退回任何較早版本。

## 修正摘要

1. 移除Desktop三Tab共用Header內的獨立搜尋按鈕，以及stock-search click handler。保留KTUI Input、Page Tab、DataTable、Filter Apply、Enter及Autocomplete。沒有新增CSS或UI框架。
2. DesktopRows將section驗證與selectedId.HasValue && selectedId.Value <= 0分開。合法section＋null ID走SearchAsync；正數ID走SearchSelectedAsync；無效section／非正ID／ModelState錯誤仍BadRequest。
3. SearchCoreAsync新增explicitSearch = 非空正規化Q 或 selectedId存在。三種主檔查詢只有在非explicitSearch時才套用原本visible.Any的Balance存在條件。明確搜尋可以回傳尚無正式庫存的主檔。
4. EmptyFormalStock原有neutral／zh-TW／en-US Resource均已存在，但R03漏送入desktop boot.texts，JS fallback因而顯示Key。本版補入boot清單；明確Q／selectedId查無主檔時使用標準Empty，篩選一般瀏覽無正式庫存時才用正式庫存提示。

### BadRequest原因的精確說明

C# nullable relational pattern `selectedId is <= 0` 不會匹配null。因此不能聲稱單憑R03那行就會讓null必然BadRequest。本版依定案改成明確HasValue／Value寫法，並保留ModelState驗證；沒有放寬無效參數。源碼確認的零結果核心原因是主檔query後的visible.Any gate，而不是把沒有Balance視為不存在的主檔。

未連入使用者Server，沒有假稱已重現其實際HTTP 400。若本機仍有400，需看實際request參數及HTTP response；本次已靜態確認正常null選取路徑存在。

## 最終查詢規則

| 查詢模式 | IncludeZero=false | IncludeZero=true |
| --- | --- | --- |
| 沒有Q與selectedId的一般瀏覽 | 沿用正式Balance存在條件 | 沿用原本零庫存瀏覽規則 |
| 有Q | 主檔符合匹配即可回傳，無Balance也不排除 | 同左 |
| 有selectedId | 按Entity PK查主檔，無Balance也不排除 | 同左 |

明確搜尋優先於零庫存隱藏，不優先於明確的主檔位置／類型條件：

- Location的Warehouse／Zone仍根據正式WarehouseLocation階層篩選；輸入其他倉庫的Location，不會因explicitSearch繞過倉庫條件。
- Bin的Warehouse／Zone仍根據CurrentWarehouseLocationId篩選；Storage=Loose與Bin Entity衝突時仍不回傳箱子。Bin Current Location與Detail資訊沿用原本Header服務。
- Item本身沒有Warehouse／Zone／Storage主檔歸屬。明確搜尋時這些條件篩選正式Balance摘要，不再要求SKU一定有該位置的Balance才能出現。不根據Opening Draft推定目前位置。
- Location的Storage在明確搜尋時篩選正式Balance摘要，不因沒有符合該Storage的Balance刪掉Level主檔。
- 無Q／selectedId時，Item加Warehouse／Zone／Storage及Location加Storage仍沿用原R03一般瀏覽規則。本次沒有擴張普通零庫存列表範圍。
- 一般Bin模糊搜尋仍排除Retired；完整BinCode與正數selectedId保留既有精確唯讀查詢例外。Layer Detail顯示空箱及Retired異常的規則保持。

正式庫存摘要仍只來自InventoryBalance，保留SKU BaseUnit與InventoryStatus拆分。沒有Balance的主檔保留既有「—」無庫存顯示及0個正式位置／品項計數；沒有偽造Available狀態或將Draft數量當庫存。

## Enter／候選／Filter Query State

- Enter：preventDefault → executeSearch → 當前Tab Page=1 → syncForms／URL同步 → refresh → DesktopRows。
- 候選Click：保留R03 pointerdown防blur、delegated click、stopPropagation、body portal／manual popover、z-index、AbortController與過期回應保護；pickSuggestion直接executeSearch，顯示正式Code並帶selectedId，不需再Enter。
- 手改文字清selectedId與本Tab快照；三TabID隔離維持。後端SearchSelectedAsync清Q後以ID查詢，不把候選Code再當模糊條件AND。
- Filter Apply保留同一executeSearch({fromFilter:true})路徑及Warehouse／Zone／Storage／IncludeZero／Sort／PageSize。查詢文字／選取、頁碼重設、URL、Reload使用同一state。
- 移除的只有一般搜尋按鈕及其click listener；quick form submit防原生導航的共用handler保留，沒有另一個可見搜尋Button。Detail／PWA既有按鈕與Card UI不在本次Desktop按鈕移除範圍。
- Sort／20-50-100／server-side Count-OrderBy-Skip-Take、頁碼、Back／Forward及Breadcrumb／Sidebar保持。

## R03搜尋規則保留

ItemQuery、LayerQuery、BinQuery、InchValue、BinTermAsync及Balances／Filter的實作與R03位元相同。Item搜尋仍包括ProductName／ProductAlias／SkuName／SkuCode／ProductCode／Brand／SpecificationSummary／ManufacturerPartNumber／ProductAttributeValue。

1-1/4、1 1/4、1.25、1-1/4吋、1.25 in仍解析成相同1.25 INCH typed Attribute，不改來源值，不額外匹配1.25 mm²線材。

BIN-0026／26／0026仍經原IWarehouseBinService.NormalizeCodeNumberAsync取得正式BIN-0026，沒有新增JS格式器、不更新sequence。BinName／Current Location／Warehouse關鍵字與候選規則保留。

## 修改位置

| 檔案 | 修改 |
| --- | --- |
| GTec.Infrastructure/Services/Inventory/StockLookupService.cs | SearchCoreAsync explicit master visibility；三個visible.Any gate |
| GTec.Procurix.Web/Areas/Inventory/Controllers/StockLookupController.cs | DesktopRows明確nullable ID驗證 |
| GTec.Procurix.Web/Views/StockLookup/_DesktopIndex.cshtml | 刪除共用Search submit按鈕 |
| GTec.Procurix.Web/Views/StockLookup/Index.cshtml | desktop boot補EmptyFormalStock既有Resource |
| GTec.Procurix.Web/wwwroot/js/inventory/stock-lookup-desktop.js | 移除按鈕listener、調整Empty文案判斷 |
| CHANGELOG.md | 新增R04紀錄，保留R03歷史 |
| Documentation/660_R04_* | 報告、異動清單及查核證據 |

VERSION檔內容未變，仍660；按交付規範一併放入ChangedFiles。沒有Controller以外的新Endpoint，沒有ViewModel／Contract／Resource檔／CSS變更。

## 靜態查核結果

| 項目 | 結果與證據 |
| --- | --- |
| 唯一R03基準、改動範圍 | PASS：開始前全工作樹與R03 ZIP逐檔相同；交付時再次限制diff範圍 |
| null ID／一般Q分流 | PASS：Controller明確null分支SearchAsync、正數SearchSelectedAsync、非正數／section／ModelState驗證 |
| Q／selectedId不要求Balance | PASS：擷取正式C#三個visibility gate，以可執行布林判斷核對192個組合；explicit時三gate均不要求Balance |
| 一般瀏覽 | PASS：無Q／selectedId且IncludeZero=false仍要求Balance；Layer Detail既有例外保留 |
| JS語法 | PASS：node --check正式JS |
| Enter／候選／Apply／參數 | PASS：直接執行正式JS函式片段，48筆記錄；含36個三Tab×Q或selectedId×Warehouse或Zone或Storage×IncludeZero false/true組合 |
| Page／URL／selectedId | PASS：同一executeSearch、Page=1、filter保留；R03輸入取消ID／IME／Tab隔離／history checks保留 |
| Empty文案 | PASS：三語Resource XML及boot key確認；直接執行正式emptyRow的4個情境，均無Key外漏 |
| R03匹配／尺寸／Bin正規化 | PASS：相關正式程式與R03逐位元相同；舊DB匯出資料核對預期主檔集合及5種INCH輸入對應相同7個SKU |
| Balance來源／明細／Source Trace | PASS：Balances投影及SearchCore摘要後半部、Transactions／Detail與R03相同；沒有查Opening Draft充當庫存 |
| DB／SQL／Domain／Snapshot | PASS：全部未修改；ChangedFiles無SQL／Domain／Migration／Snapshot |
| ZIP | PASS：CRC、repo相對路徑、VERSION、完整包與異動包同檔位元一致 |
| C# Build／Compile | 未執行：環境未安裝.NET SDK；不宣稱編譯成功，待使用者Visual Studio驗收 |
| Runtime Browser Test | N/A－使用者 localhost 環境執行 |

函式片段／布林判斷與來源資料預期不是完整DOM、EF、SQL或HTTP實測。沒有將靜態PASS寫成Browser成功。未啟動應用程式、未部署、未執行SQL。

資料預期檔使用先前已提供的results(20261027-065404).zip作靜態主檔參考，沒有冒稱是最新即時DB。決定本版查詢行為的依據為R03正式源碼與本次規則，不需要重新匯出或重跑任何Seed。

## 使用者本機驗收

1. Visual Studio Build後開/Inventory/StockLookup，確認三Tab沒有搜尋按鈕、仍有Filter Apply。
2. IncludeZero=false，品項Enter ELEC-BOX-00006、八角盒、RSG 管保護蓋；儲位Enter WH-DY-A-R01-L01；箱子依序Enter BIN-0026／26／0026。尚未Posting仍須顯示主檔及既有無庫存摘要。
3. 三Tab各點候選，不再Enter，確認selectedId及正式Code、立即Reload、Page=1。
4. 保留Q／選取，逐一加Warehouse／Zone／Storage與IncludeZero false/true；核對上列主檔位置與正式摘要篩選規則。沒有Q／ID且IncludeZero=false時無正式Balance可以0筆。
5. 核對5種英吋輸入集合相同、Paging／PageSize／Sort／Back、候選Hover／Click及Resource文案。

本次無新的Schema SQL／Data SQL／Migration，不用重新執行660既有SQL。未發現本次範圍內未解的靜態Blocking Issue；本機Build及Browser結果仍待使用者驗收。
