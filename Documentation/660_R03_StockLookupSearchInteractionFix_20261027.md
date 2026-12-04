# 660 R03 — Stock Lookup Search／Enter／Autocomplete Fix

日期：2026-10-27。VERSION=660，Revision=R03。唯一Baseline為本次已編譯成功的660 R02；工作樹從R02直接延續，未退回659／R01。

## 實作與驗證狀態

程式修正、完整靜態檢查、Node JS語法檢查，以及直接執行正式JS函式片段的查詢狀態檢查已完成。沒有連入使用者localhost，沒有啟動ASP.NET、連DB、執行SQL或部署。

本環境沒有.NET SDK，未執行C# Build／Compile，不宣稱R03已編譯成功；使用者已明確允許Runtime Browser Test由本機驗收，交付時保留此驗收步驟。

## 修正前的具體問題

- Bin的load()會刪除WarehouseId／ZoneId／Storage／IncludeZero／Sort，URL、Filter和送出的查詢因此不一致。
- Bin被限制在數字Input，不支援一般關鍵字或Autocomplete；隱藏的輸入控制與分散的requestSubmit／submit路徑增加事件與原生驗證干擾。
- 建議與清單各維護一份文字匹配規則，欠缺Brand、屬性、儲位祖先及Bin目前位置／倉庫搜尋。
- Suggestion放在DataTable Card的Header內，會受父層overflow／stacking context影響；加z-index本身不能保證脫離父層裁切。input blur關閉與click選取亦需明確處理順序。
- 搜尋歷程只replaceState，Back無法逐次返回先前查詢；PageSize切換未固定重設當前頁。
- 零正式庫存與搜尋事件未執行共用同一種空白結果文案，使用者不容易判斷條件是否已套用。

以上是源碼中確認並修正的問題，不宣稱已在使用者瀏覽器重現／排除每一個Runtime症狀。

## 三條入口共用一個executeSearch

Desktop三個Tab都保留獨立「搜尋」按鈕，且共用同一輸入框。搜尋按鈕click、Enter、Suggestion Click、Filter Apply、Clear都進入executeSearch，再經syncForms→更新URL→refresh→load→DesktopRows。

按鈕click會preventDefault，避免再觸發原生submit而發出第二次查詢；form submit亦有相同函式作鍵盤／無滑鼠入口。Enter明確preventDefault，IME composition不送出；方向鍵已選候選時Enter選候選，未選候選時Enter做文字搜尋。移除requestSubmit及舊數字Bin控制。

boot.dataset.desktopBound阻擋相同頁面重複綁定；事件綁定留在初始化，沒有在Tab／Reload／renderRows中重複綁定。

## Query State規則

| 條件 | 正式規則 |
| --- | --- |
| Q | 一般文字查詢；不選候選也能搜尋 |
| selectedId | 目前Tab的正式PK：Item=ProductSkuId、Layer=WarehouseLocationId、Bin=WarehouseBinId |
| Q＋selectedId | selectedId存在時後端SearchSelectedAsync清除Q作精確ID查詢；畫面／URL的Q只是選取代碼顯示，不再AND舊keyword |
| 修改Input | 與既有顯示不同時清除selectedId及本Tab selected快照；另清Layer picker，避免舊選取復活 |
| WarehouseId／ZoneId／Storage | 從同一Filter form取得，三個Tab的Reload均保留，不再為Bin刪掉 |
| IncludeZero | checkbox true／false明確送出，清除時重設false；Bin也可用同一Filter控制 |
| Sort | Code／Name沿用既有Server-side排序，不改client-only sort |
| PageSize | 20／50／100，切換重設目前Tab頁數為1 |
| Page | AJAX當次頁數；URL以pageItem／pageLayer／pageBin保存各Tab頁數；舊URL Page轉為目前Tab頁碼後清除，避免衝突 |
| Search／選取／Apply | 目前Tab Page=1，保留其他Tab頁碼 |
| Clear | 清Q、selectedId、Warehouse／Zone／Storage、三Tab文字／選取快照，重設頁碼、Sort與IncludeZero；保留PageSize |
| Tab | 使用qItem／selectedItem等各自快照，不把前Tab的selectedId當另一種Entity使用 |

載入與AJAX結果仍為Server-side Query／Count／OrderBy／Skip／Take；沒有先載全部資料再JS filter。

## Autocomplete浮層與Template

保留KTUI menu、menu-item、menu-link及R02的名稱／代碼／短規格分行；有品牌才顯示品牌，Layer／Bin的末行顯示倉庫。超長內容truncate，完整內容保留button.title，全部以textContent建立，不使用innerHTML。

實際Template：`ThemeReference/metronic-9.5.0/demo1/index.html` 的search_modal_mixed／Integrations項目。搜尋Input沿用原kt-input，搜尋與Apply按鈕沿用kt-btn／kt-btn-primary；不是新增UI套件。

本次新增`wwwroot/css/stock-lookup-desktop.css`，只處理浮層定位：position:fixed、inset、margin、z-index和pointer-events；外觀仍用原Template classes。DOM移到document.body以脫離Card／Table的overflow與stacking context。支援原生Popover的瀏覽器使用manual popover top layer；不支援者使用同一body portal的fixed／z-index fallback。

依輸入框getBoundingClientRect定位，resize／scroll更新位置，輸入框離開viewport即關閉。沒有改Sidebar／表格hover CSS，也沒有引進第二套Autocomplete Library。

Pointer落在候選按鈕時pointerdown preventDefault保留Input焦點，先避免blur移除候選，再由單一delegated click選取並執行executeSearch；候選事件stopPropagation，不讓下方Table／外層Click接手。候選DOM與Table是不同子樹，避免row:hover祖先關係。Scrollbar區不preventDefault，仍可滾動。

保留160ms debounce與AbortController；回應比對request identity／Tab／文字／focus，過期結果不覆蓋新候選。選取會取消未完成候選Request，將selectedId及顯示代碼寫入同一state，再重設頁碼Reload，不直接跳Detail。

## 共用Server Query

既有StockLookupService新增SuggestAsync，Controller不再複製匹配條件。ItemQuery／LayerQuery／BinQuery同時供Suggestion與正式清單使用，Web／PWA仍共用既有Query Core；Suggestion只查主檔並最多10筆，沒有敏感附件或AI Detail。

- Item：ProductName、ProductCode、active ProductAlias、SkuName、SkuCode、BrandName、SpecificationSummary、MPN、typed Attribute ValueText；Alias用Any，不以join產生重複列。
- Layer：Level LocationCode／Name、WarehouseCode／Name、Rack及Zone代碼／名稱；Suggestion同時顯示位置／Rack／Warehouse。
- Bin：BinCode／Name、Current LocationCode／Name、Current WarehouseCode／Name。沒有把Opening Draft當目前正式庫存位置。
- selectedId依當前section查PK，不再保留與ID衝突的keyword條件。
- Bin純數字或BIN-數字呼叫既有IWarehouseBinService.NormalizeCodeNumberAsync，讀正式INV_BIN設定，不取號、不更新sequence。26→BIN-0026，超過四位不截斷；一般文字原樣走搜尋。
- StockPage.Query回傳實際查詢文字；數字Bin完成查詢後將正式BinCode同步回Input／URL，不新增另一套JS D4格式器。

既有Inventory.StockLookup.Use、access.RequireAsync及所有Detail Authorization保留。新增依賴IWarehouseBinService已由既有DI註冊；僅呼叫其read-only normalizer，不呼叫Move／Retire／Create。

## 尺寸等價查詢

保留原始1.25 INCH屬性與SkuName，搜尋層解析1-1/4、1 1/4、1.25及帶in／INCH／吋的尺寸。合法分數用decimal計算並對齊ValueNumber六位精度；分母0／非法字串不作尺寸解析。

具分數／小數／明確吋單位的純尺寸查詢使用同一INCH UnitCode＋ValueNumber相等條件，不對小數另外做無單位的SkuName contains，避免1.25 mm²線材混入。純整數Item keyword仍走一般文字匹配。

依results(20261027-065404).zip資料靜態核對，三種輸入都對應相同7個SKU：13、14、27、44、139、156、161。這是匯出資料／查詢規則預期，不是已連線執行EF查詢的結果。

## 零庫存與Retired規則

不改InventoryBalance來源、不把Opening Draft混入、不自動Posting。

- IncludeZero=false：一般查詢仍依正式Balance的既有可見性過濾。條件已套用且無結果時顯示「查詢條件已套用，目前沒有符合條件的正式庫存資料。」
- IncludeZero=true：依既有規則顯示空庫存主檔；Item若另有限定Warehouse／Zone／Storage，仍需要既有正式位置資料，不從Opening Draft推定。
- Retired Bin一般搜尋／候選仍隱藏；精確BinCode／掃描／selected Bin保留既有唯讀例外。Layer Detail的異常Bin顯示未改。
- 既有精確Bin可以顯示空箱的例外保留，沒有為本版調整Balance狀態加總規則。

Loading沿用既有Stock.Loading資源，加上目前Table的role=status／aria-busy；Query結束才更新row／footer／count，錯誤仍用既有feedback與Retry，沒有靜默當成空資料。

## Back／Forward

已套用的查詢／Tab／分頁／PageSize用pushState保存；回應的正式BinCode／有效頁碼以replaceState校正，不多塞一筆歷程。使用者首次編輯文字建立草稿歷程，後續逐字replace，保留前一組已套用條件，不把每個字都push。popstate從URL還原Tab與state、syncForms、cascade及Server Reload。新分頁Tab連結也同步各Tab正確ID，不沿用目前Tab ID。

## 查核結果與限制

`660_R03_QueryParameterChecks_20261027.json` 保存15個由實際JS函式／參數建構程式產生的案例：三Tab Button／Enter／FormSubmit、三Tab候選、Filter、Clear、Bin AJAX參數。另核對Input取消選取、IME、Tab快照隔離與history push／replace。測試使用明示fixture ID，並非已送到使用者Server的HTTP紀錄。

`660_R03_SourceExpectedMatches_20261027.json` 保存資料匯出的預期：PVC 44 SKU、RSG 5、FIT-ELBOW 33、白鐵束環3、RSG管保護蓋1、等價尺寸7，以及三個Level／Bin的實際PK。此檔是資料來源預期，不是假冒Server／Browser實測。

使用者本機建議驗收：先Build，進綜合查詢勾IncludeZero，依原規格逐一輸入品名／Alias／尺寸／LocationCode／BinCode及純數字，驗證Button／Enter／Mouse Hover／Click，再驗證Apply／Clear／Tab／20-50-100／Sort／Paging／Back／Forward。IncludeZero=false且尚無正式Balance時應見已套用條件的空庫存提示。瀏覽器Network中DesktopRows應有section、Q或selectedId、WarehouseId、ZoneId、Storage、IncludeZero、Sort、Page、PageSize。

## DB／SQL／其他模組

無DB／SQL／Migration／Snapshot／Domain Entity變更，不需重跑任何660 SQL。完整包保留舊SQL作版本歷史，ChangedFiles不包含舊SQL。Warehouse Master、Opening／Posting、Numbering、SOP、Sidebar、權限、Secrets、PWA Card／Scanner未修改。

## 交付前自我驗收結果

| 項目 | 結果 | 證據／範圍 |
| --- | --- | --- |
| 唯一R02 Baseline與VERSION | PASS | 與R02 ZIP逐檔比對，VERSION仍660，Revision R03 |
| Button／Enter／選取單一路徑 | PASS | executeSearch唯一；15案例中的三Tab入口直接執行正式JS函式檢查 |
| selectedId／Q與Page重設 | PASS | 精確選取清後端Q，手改取消ID及快照，Search／Apply重設目前頁 |
| 三Tab Query State隔離 | PASS | 直接執行Tab handler核對不同Entity ID恢復；無跨Tab搬用 |
| Filter／Clear／Bin條件 | PASS | 實際load參數建構保留IncludeZero與Warehouse等；Clear完整重設 |
| Server-side Paging／Sort | PASS | SQL IQueryable Count／OrderBy／Skip／Take保留；PageSize變更Page=1 |
| Autocomplete／Enter Query一致 | PASS | Suggest與清單共用三個Master Query helper；不另建Query Core |
| Alias與尺寸規則 | PASS | Any不產生重複列；匯出資料預期集合與INCH typed predicate核對 |
| Hover／Click事件靜態核對 | PASS | body portal／top layer、pointer命中、click委派、blur順序、stopPropagation已檢查 |
| Debounce／過期回應／重複綁定 | PASS | 保留160ms／AbortController及回應identity；boot初始化guard |
| Loading／Empty／Localization | PASS | 既有Loading＋新增neutral／zh-TW／en-US兩個Key；XML與Key無重複 |
| Back／Forward | PASS | push／replace函式檢查、popstate還原流程靜態檢查；尚非真實瀏覽器測試 |
| 只讀與DB語意 | PASS | Core無SaveChanges／ExecuteUpdate；SQL／Domain／Posting檔與R02相同 |
| Changed Files Diff Review | PASS | 限Stock Lookup Contracts／Service／Controller／View／JS／定位CSS／Resources及文件 |
| ZIP完整性 | PASS | 打包時CRC、root VERSION、相對路徑及兩包同檔位元核對 |
| C# Build／Compile | N/A | 執行環境未安裝.NET SDK；本版允許Build但未要求假裝可執行，由使用者Visual Studio驗收 |
| Runtime Browser Test（Hover／Click／HTTP Request／Back） | N/A | 需由使用者本機環境驗收，依本次明確定案；前述程式邏輯／參數檢查仍已完成 |
| SQL執行／部署 | N/A | 無DB變更，不需執行；本次未部署 |

本次沒有以Browser N/A替代事件／參數檢查，也沒有將靜態／Node函式檢查寫成真實Browser或SQL實測成功。未發現本次範圍內尚未處理的靜態Blocking Issue。
