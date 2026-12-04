# 660 R06 — Stock Lookup Cancellation Fix（2026-10-27）

- 延續唯一660 R05工作樹，VERSION=660，Revision=R06。
- StockLookupAccess保留Authorization，移除主動取消throw；Suggestions／DesktopRows僅處理已取消HTTP Request為499，其他取消／權限／查詢失敗仍保留。
- 前端釋放已完成的Suggestion及DataTable request參照，舊finally不干擾新Loading／結果；保留EF取消及AbortError防護。
- 實際Build成功，24 Warning／0 Error；21項Controller／Access與6項前端非同步取消單元檢查通過。
- 無DB／SQL／Domain／Posting變更；Browser由使用者localhost驗收，IDE first-chance exception限制詳見Documentation/660_R06_StockLookupCancellationFix_20261027.md。

# 660 R05 — 大園期初Review／ReadyToPost／Posting完整核對（2026-10-27）

- 唯一Baseline660 R04，VERSION=660、Revision=R05；最新DB Truth為results(20261027-083530).zip。
- 定位136、139～142缺真實尺寸對應SKU；保留5 Blocking、12 PendingReview，不建立假SKU、不用SQL改狀態或庫存。
- 補既有Review／ConfirmItem UI入口；Prepare禁止自動確認PendingReview，Check保留現場待確認資訊並撤回失效確認。
- Review優先顯示SkuName；Post保留原Serializable／Lot／Transaction／Balance writer，增加操作人員不可缺檢查。
- Desktop零庫存顯示0與NoStock；新增只讀HasStock避免將非空Layer／Bin誤標零庫存，R04Query及搜尋互動保留。
- 新增本批限定唯讀Posting驗證Query；無Schema／Data SQL／Migration／Domain變更，未執行SQL或Posting。
- 實際Web／相依專案／Razor Build成功，83 Warning／0 Error；Static及函式查核通過。Browser與正式Posting由使用者本機驗收。
- 詳見Documentation/660_R05_DayuanOpeningReviewPostingFix_20261027.md及PrePostingAudit／PostingOperations。

# 660 R04 — Stock Lookup Query Core Fix（2026-10-27）

- 唯一Baseline為660 R03；VERSION仍660，Revision=R04。
- Desktop三Tab移除獨立Search按鈕，Enter／Autocomplete／Filter Apply沿用同一executeSearch及Query State。
- DesktopRows明確分開section與nullable selectedId驗證；null走SearchAsync，正數走SearchSelectedAsync。
- 明確Q／selectedId查主檔不再要求InventoryBalance存在；一般瀏覽的IncludeZero規則保留。庫存摘要仍只來自正式Balance。
- 修正EmptyFormalStock漏送desktop boot.texts造成Key外漏；明確查詢未找到主檔用標準Empty。
- R03尺寸等價查詢、Bin正規化與候選浮層保留；無DB／SQL／Migration異動。
- 完成JS語法、48筆正式前端函式參數案例、192組查詢visibility gate及4組Empty文案檢查。環境無.NET SDK，未Build；Browser由使用者localhost驗收。
- 詳見Documentation/660_R04_StockLookupQueryCoreFix_20261027.md。

# 660 R03 — Stock Lookup Search／Enter／Autocomplete修正（2026-10-27）

- 直接延續已編譯成功的660 R02；三Tab提供搜尋按鈕，Button／Enter／候選／Apply／Clear共用executeSearch與Query State。
- Bin改一般關鍵字＋候選，純數字沿用正式Service正規化；Reload不再刪除IncludeZero等Filter。
- 候選移出Card／Table，保留KTUI menu並使用body portal／原生manual popover，修正blur／click順序與事件穿透風險。
- Suggestion與正式清單共用Item／Layer／Bin匹配規則，補Brand／屬性／位置祖先／Current Warehouse搜尋；INCH分數／小數同義查詢不改資料。
- 加入Loading、已套用但無正式庫存提示、Tab ID隔離、pushState／popstate及PageSize重設。
- 無DB／SQL／Domain／Migration異動，不需重跑SQL。完成靜態／JS語法與15個前端函式參數案例；環境無.NET SDK，未C# Build，Browser驗收由使用者本機完成。
- 詳見Documentation/660_R03_StockLookupSearchInteractionFix_20261027.md。

# 660 R02 — 資料核對、Autocomplete與庫存明細帳名稱修正（2026-10-27）

- 使用者已執行660_01／660_02；新results的201筆來源與主檔／typed屬性逐筆核對一致。資料仍是Draft，尚無正式庫存。
- Stock Lookup候選與Enter搜尋加入active ProductAlias；候選依Metronic搜尋menu顯示三行，移除重複品名並收斂長規格。
- 中文「庫存台帳」改為「庫存明細帳」，既有Key／route／Permission保留。
- 無DB／SQL變更，不需重新執行SQL。VERSION維持660，Revision增為R02。
- 僅靜態審查，未Build、Run、Runtime Test或部署；詳見Documentation/660_R02_DbAudit_Autocomplete_LedgerLabel_20261027.md。

# 660 — 大園倉庫期初初始化＋ProductAlias Foundation（2026-10-27）

- 基於使用者提供的659 R04，新增正式ProductAlias Entity／EF／獨立Schema SQL，Product與PWA資材搜尋加入啟用別名。
- 04 Excel 201筆映射：70 Product、164 SKU、67 Alias、18分類、19屬性；88 Bin首次指派，保留原Level與Bin。
- Data SQL僅建立INITIAL Draft，12筆PendingReview／5筆暫無SKU；不寫入最終Lot／Transaction／Balance，Posting沿用659。
- Schema／Data兩支SQL分離；交易鎖、異形資料阻擋、未修改Draft重跑no-op，禁止重複期初過帳。
- 原始資料、逐列Mapping、開帳日期參數與現場確認處理見Documentation/660_WarehouseOpening_ProductAlias_20261027.md。
- 驗證狀態：僅靜態核對／差異審查；未Build、Run、Runtime Test、部署或執行SQL。

## 659 R04 — Document Center Sidebar Template Fix — 2026-10-19

- 使用者要求直接修改現有Work；本工作樹延續659 R03，VERSION保持659、Revision增為R04。
- 實讀ThemeReference/metronic-9.5.0/demo1/index.html；文件中心箭頭沿用ms-1 me-[-10px]，對齊正常主選單。
- 文件中心四個直接模組入口移除kt-menu-icon/i，使用Template原生kt-menu-bullet；不自行設計子選單樣式。
- 無CSS／JS／Route／Permission／Active／Drilldown／Temporary Hold／DB／SQL變更。
- 未Build／Run／Runtime Test／Deploy；逐項靜態驗收與Diff Review見同版文件。

## 659 R03 — SOP Support ISO Child Row UI Fix — 2026-10-12

- 延續659 R02；VERSION659、RevisionR03。
- 主SOP配套展開改成ISO成熟同表Child Row，直接接在Parent下方；移除嵌套Table、重複表頭與額外空白區。
- 配套編號縮排＋ki-arrow-turn-down-right，名稱、類型、版本、發布日期、狀態及三點操作與Parent欄位對齊。
- 配套類型顯示於分類欄；適用SOP版本顯示在文件名稱下方，不遺失既有資訊。
- 沿用原Parent展開／自動定位、查詢、排序、分頁及權限；不新增獨立Expand欄。
- 批次上傳入口保留Parent三點與Child三點；Child資料投影只補CurrentPublishDate，維持一次批次Query、無新增N+1。
- 不改Controller／取號／上傳／補償／DB／SQL／Migration／Snapshot／Sidebar；無新CSS／套件。
- 未Build／Run／Runtime Test／Deploy／執行SQL，僅靜態確認與封裝，待使用者驗收。

## 659 R02 — SOP Support KTUI Upload Block Fix — 2026-10-12

- 延續最新659 R01；VERSION659、RevisionR02。
- 批次上傳頁改Metronic標準file-upload／dropzone-message／雲端圖示／Browse Button／file-upload-list。
- 檔案列沿用core.bundle.js的dropzone-file-item結構及既有styles.css，顯示檔名、大小、驗證狀態與移除。
- 參考ThemeReference/settings-plain及既有ProjectDocumentInlineVersion，採本地queue＋正常multipart表單整批提交。
- 明確停用KTDropzone預設自動初始化／逐檔upload／form AJAX；選檔和拖曳不送HTTP、不占號。
- 支援重複選檔追加、拖曳追加、移除及取消選檔保留queue；20檔／同名／大小驗證保留。
- 不新增CSS／套件、不修改Controller／Service／Domain／DB／SQL／Migration／Snapshot或R08 Sidebar。
- 未Build／Run／Runtime Test／Deploy／執行SQL；僅靜態語法、Resources與封裝確認，待使用者驗收。

## 659 R01 — SOP Support Relationship and Batch Upload — 2026-10-12

- 延續已驗收 Sidebar Hold 的 658 R08；VERSION 659、Revision R01。
- 主 SOP 清單依正式 FK 批次載入配套，Expand 整合文件編號欄，無空白 Expand Column／空配套區；配套沿用 KTUI 三點操作。
- 主 SOP 三點選單固定提供有權限者批次上傳入口；已有配套時展開區也提供入口；獨立配套管理保留。
- SOP Support Create／Edit 共用 Card 改 Label 上／欄位下；Edit 可不換檔保存目前版本的適用 SOP 版本並寫 Audit。
- 新增最多20檔批次上傳：Parent 受使用者綁定的 Data Protection token 鎖定、GENERAL 預設、Current Version 預帶、名稱去副檔名。
- 同批與同 Parent 既有非 Soft Deleted 文件，Trim＋OrdinalIgnoreCase 比較名稱；整批阻擋同名。
- 共用單筆準備檔案／Create／版本／Attach 邏輯；Serializable＋既有 SOPS UPDLOCK/HOLDLOCK，序號／所有主檔／初版／Audit 同交易。
- 失敗回滾後逐檔 Storage 補償；Strict batch upload 本身清理失敗也記錄並回報，不宣稱清理完成。
- 成功返回主 SOP 查詢清單，保留條件並定位／展開 Parent；主清單排序以 Id 處理同值，定位與分頁共用 Query。
- 新增 Seed-only 659_R01_SopSupportType_Seed_20261012.sql：GENERAL／MANUAL／COMIC／FORM_TEMPLATE／REFERENCE；COMIC_MANUAL 安全對應，無刪除重建，可重跑。SQL 未執行。
- 補齊中英文 Resources。無新增 CSS／UI Library；無 Schema／Migration／Snapshot／Sidebar／Inventory／其他 Numbering 異動。
- 未 Build／Run／Runtime Test／Deploy；僅靜態確認與封裝，待使用者 Visual Studio 驗收。

## 658 R08 — Sidebar Module Navigation Hold Fix — 2026-10-12

- VERSION 658、Revision R08，延續最新 R07 工作樹。
- 修正模組入口 div 透過 location.assign 導覽未被 anchor listener 捕捉的缺口。
- 共用 enterModule 在換頁前通知 Hold；模組總覽目的頁以第二層導覽處理，滑鼠與鍵盤入口共用。
- Anchor 與程式導覽共用 Pending writer；URL 命中新頁後保持展開，第一次 Enter 後 Leave 才收合；不新增 Timer。
- 保留原生 KTToggle、Manual Toggle 優先、Desktop gate、永久偏好隔離及 R07 Ready 初始化。
- 無 CSS／DB／SQL／Migration／Controller／其他模組異動；未 Build／Run／Runtime Test／Deploy，待使用者驗收。

## 658 R07 — Sidebar Hold-Open Initialization Fix — 2026-10-12

- VERSION658、RevisionR07，延續最新R06完整包，未退回舊版本。
- Layout明確通知設定套用完成；Hold等待DOM與設定ready後，使用原生KTToggle主動展開。
- Navigation改document capture，範圍仍限Sidebar正常Link；Level2+一律記Pending，URL命中一律Hold。
- FirstEnter／FirstLeave、ManualToggle、Level1、Desktop gate與永久設定隔離規則保留。
- 新增只讀gtecSidebarNavigationHoldState()，無console log／Timer／CSS；不修改其他模組或SQL。
- 未Build／Run／Runtime Test／Deploy；使用者回報R06失败，本次靜態修正尚待實際驗收，不宣稱已重現根因或Runtime成功。

## 658 R06 — Sidebar Hold-Open Logic Fix — 2026-10-12

- VERSION：658；Revision：R06，直接延續最新R05工作樹。
- 移除Level2+ Click中的Toggle state gate；每次正常Level2+導覽都保存最新pending URL。
- 新頁URL命中一律held=true、armed=false，無論Sidebar已展開或收合；isActive僅決定是否需要原生toggle。
- Level1清除pending/held/armed並在原來held時回復Hover；FirstEnter只armed、FirstLeave才release、ManualToggle優先。
- 保留原生KTToggle API、logical depth與Desktop gate；無CSS／Layout／Sidebar結構／權限／Active／Numbering／SQL異動。
- 未Build／Run／Runtime Test／Deploy；JS靜態語法及ZIP檢查，實際新頁Hold行為待使用者16步流程驗收。

## 658 R05 — Numbering Phase 1 Closure + Sidebar Hold Open — 2026-10-12

- 交付版號更正：前次本 Closure 包誤用已使用的 R04，正式更正為 R05；功能與 SQL 邏輯不變，下次交付 R06。
- VERSION：658；REVISION：R05。直接延續 R03 最新工作樹；R03 使用者確認 Build 成功，R05 待 Visual Studio 驗收。
- 五組人工 Preview／Create 核心完整保留；盤點最新實際匯出：IDOC_REG 4→正式max2、IDOC_SOP 2→正式max0，其餘五組一致。
- 新增 R05 Documents NumberingSequence Reconciliation 資料修復 SQL，執行時動態重算並輸出 Before／Audit／After；只更新不同值，TRY/CATCH／交易／UPDLOCK/HOLDLOCK，未執行。
- SOP／SOPS 包含已軟刪除正式碼，FORM 跨所有分類共用流水，版本資料不混入；資產 counter 差額只報告不回退。
- 公告附件確認 ReferenceId 為正式公告Id、ObjectName 讀寫，不必因 Candidate／Final Code 不同搬檔。
- Desktop Sidebar Level2+ 共用 sessionStorage Temporary Hold，以原生 KTToggle API 展開，首次 Enter→Leave 才解除；使用者 Toggle 優先，不改永久偏好，不影響 Mobile/PWA。
- 新增 Closure／Numbering Audit 文件；PAY Empty Number、Receipt／ISO Concurrency Risk 留待 Phase2，不修改。
- 無 Schema／Seed／Migration／Snapshot／CSS／Domain／業務 Controller 異動，未 Build／Run／Runtime Test／Deploy／執行 SQL。VERSION 保持658。

## 658 R03 — Numbering Policy Phase 1 — 2026-10-12

- 唯一 Baseline 為本次上傳 WarehouseFoundationListHeaderClosure 完整包；非 R02 DocumentNumberPreviewCommitFix 包，VERSION 維持 658。
- 統一五組人工取號：Documents、Product、Announcement、Asset／General Asset、Bid Project。Preview 只讀，Auto Create 在正式交易內重新 Allocate。
- Product／Announcement／Asset 以 UI-only AutoNumber 區分模式，取號後 Auto、人工改碼 Manual；不新增 DB 欄位，Manual 唯一驗證與 Edit 行為保留。
- Product／Announcement／Asset／Bid 使用 Serializable＋Transaction-owned application lock；Documents 使用 Serializable＋Sequence UPDLOCK/HOLDLOCK。號碼與 Entity Insert 同交易。
- Documents／Announcement 先準備附件，再短交易正式編號、主檔／初版或附件關聯；失敗回滾號碼，透過既有 Storage Service 補償準備檔。
- Asset Copy Auto Allocate，B/D 共用流水及 Bid→Formal 原流水保留，既有 Number Format 不變。
- Numbering Audit Summary 涵蓋15個項目；PAY 標記 Potential Empty Number Risk，Receipt／ISO 標記 Concurrency Risk。Phase2 未開始。
- 無 DB／SQL Script／Migration／Snapshot 異動，未 Build／Run／Runtime Test／Deploy／執行 SQL，待 Visual Studio 驗收。

## 658 Warehouse Foundation List Header Closure — 2026-10-09

- 延續最新 Warehouse Foundation UI Closure Fix Work；VERSION 維持 658。
- 倉庫／儲位／箱子管理清單的 DataTable Header 左側新增 kt-card-heading／kt-card-title，分別顯示倉庫清單／儲位清單／箱子清單。
- 保留右側既有 Search／Location Filter／Bin Switch＋Input Addon、原 padding／wrap。移除三頁 Header 的頂端對齊輔助 Class，使用 KTUI 原生垂直置中；未新增 CSS。
- 新增三個 Inventory Resource Keys，neutral／zh-TW／en-US 同步。
- 原 Page Header／Tab／Spacing／Breadcrumb／Sort／Paging／Footer／No Records／Create／業務邏輯均不變；Controller／ViewModel／Service／JS 未修改。
- 無 DB／SQL／Migration／Snapshot 異動，未 Build／Run／Runtime Test／部署，待使用者 Visual Studio 驗收。
- 詳見 Documentation/658_WarehouseFoundationListHeaderClosure_20261009.md。

## 658 Warehouse Foundation UI Closure Fix — 2026-10-09

- 直接延續最新 Warehouse Foundation Page Tabs and DataTable Work，VERSION=658，未套用舊 ZIP。
- 共用 Page Tab 移除 mb-7.5，三頁只保留外層標準 grid gap-5 lg:gap-7.5。
- Warehouse 僅 Keyword Enter Search；Location 新增 KTUI Filter Accordion，Server-side WarehouseId／Zone-Rack-Level／Active-Inactive 篩選，條件由既有共用 PageUrl／Footer 保存。
- Bin Header 改為左側 KTUI Include Retired Switch＋kt-input-group／kt-input-addon 數字輸入，無 Filter／Accordion／Search Button。Switch 即時 GET，搜尋或切換回第一頁。
- Service 只讀正式 INV_BIN／Year=0 Prefix-Padding，使用既有 D-format 規則轉碼、精確查 BinCode；不占號、不更改設定；舊 Keyword Search 相容性保留。
- 新增最小頁面 JS，僅限制 Bin 輸入數字與同步 Location Filter 的當前 Keyword；未新增 CSS／第三方元件。
- 保留 Server-side Sort／Paging、20-50-100 Footer、No Records、Breadcrumb、Active、Create Header 與 Bin 操作。
- 無 Domain／DB／SQL／Migration／Snapshot 異動；未 Build／Run／Runtime Test／部署，待 Visual Studio 驗收。
- 詳見 Documentation/658_WarehouseFoundationUiClosureFix_20261009.md。

## 658 Warehouse Foundation Page Tabs and DataTable — 2026-10-09

- 延續最新 658 Stock Lookup Desktop Header Fix Work 工作樹；VERSION 維持 658。
- 倉庫／儲位／箱子管理三頁移除大型 Navigation Cards，改共用 Page Tab，直連原正式 Route，沿用 Foundation.Manage 權限與 Active 判斷。
- 三頁使用標準 KTUI Table／Search／Common.Empty／Footer；Create Action 統一 Page Header，不重複 Table Title。
- 倉庫與儲位補代碼／名稱 Keyword Search，Enter 查詢，無獨立 Search Button／新增進階篩選。箱子既有 Include Retired 放入 KTUI Filter Accordion。
- 三頁補欄位白名單的資料庫升降冪排序、20／50／100 PageSize、TotalCount、正式 Server-side Paging；搜尋／換頁／PageSize 均保留排序與有效條件。
- Bin 管理清單使用新增 SearchPageAsync，不再受原 Take(200) 限制；舊 picker SearchAsync、所有 Bin 操作／Modal／JS 不變。
- 三頁 Breadcrumb 本地化為首頁／倉儲管理／基本資料／管理頁；Stock Lookup 既有修正保留。
- 無 DB／SQL／Migration／Snapshot／Domain 異動；未 Build、Run、Runtime Test 或部署，待 Visual Studio Build 驗收。
- 完整包與 ChangedFiles 使用同一主名稱，異動包只多 _ChangedFiles。
- 詳見 Documentation/658_WarehouseFoundationPageTabsAndDataTable_20261009.md。

## 658 Stock Lookup Desktop Header / Input Fix — 2026-10-09

- 延續上一輪最新 Work 的 Web Page Tab／Razor Fix；VERSION=658。
- 品項／儲位移除獨立搜尋按鈕，保留內建 Icon／Autocomplete／KTUI Filter，明確綁定 Enter 搜尋。
- Bin 依 ThemeReference/metronic-9.5.0/demo1/store-client/search-results-list.html 改用正式 kt-input-group／kt-input-addon＋input.kt-input，無 gap／margin 拼接或自訂 CSS。
- Bin 僅顯示數字 Input Group，隱藏 Filter／Advanced Accordion，查詢不帶其他 Tab 的進階條件；原 D4 normalize 不變。
- Page Tab／DataTable／Footer／Empty／Breadcrumb／Sidebar／Localization／PWA 保留，Controller／Service／DB／SQL 未修改。
- 未 Build、Run、Runtime Test 或部署，待 Visual Studio Build 與操作驗收。
- 詳見 Documentation/658_StockLookup_DesktopHeaderFix_20261009.md。

## 658 Stock Lookup Web Page Tab Revision — 2026-10-09

- 延續上一輪已完成的 658 Stock Lookup Web UI／Razor Fix 工作樹，未回退到舊 Baseline；VERSION 維持 658。
- Desktop 改為品項／儲位／儲存箱 Page Tab，一次只顯示及載入 Active Tab 的標準 KTUI Table；撤回三張 Table 上下排列與重複 Title。
- 品項 Keyword＋Autocomplete，儲位 LocationCode Autocomplete／Warehouse→Zone→Layer 相依下拉；選取正式 ID 後留在 Tab，由查看進入 Detail。
- 儲存箱採 BIN- Input Addon＋非負整數，依既有 BIN／D4 規則正規化；精確查詢保留 Retired 唯讀入口及異常警告。
- 保留 pageItem／pageLayer／pageBin，PageSize 共用 20／50／100，Empty Row／Footer 不因零筆隱藏。
- 新增 Desktop 專用唯讀 Suggestions／Layers／DesktopRows 接口；選定 ID 查詢共用既有 Service 批次彙總，不改一般查詢、Balance 計算或交易。
- 保留上一輪 Breadcrumb／Sidebar／Localization；PWA、Detail、Scanner、Recent、Footer 原流程與共用 JS 未修改。
- 無 DB／SQL／Migration／Snapshot 異動；未 Build、Run、Runtime Test 或部署，待使用者 Visual Studio Build 驗收。
- 詳見 Documentation/658_StockLookup_WebPageTabs_20261009.md。

## 658 Stock Lookup Web Index UI Standardization + Razor Fix — 2026-10-09

- 唯一 Baseline：使用者上傳的 658Test.Procurix_Baseline_20261009(1).zip；VERSION 維持 658。
- Desktop 綜合查詢使用標準 KTUI DataTable Header／Search／Advanced Search，品項、儲位、儲存箱三區保留獨立筆數及分頁，PageSize 共用 20／50／100。
- 零筆保留 Table Header、Common.Empty Row、Footer 及 Pagination；正常 Empty 與 API Error 分開。
- Sidebar 第一子項改綜合查詢，沿用既有 Active；共用 Breadcrumb 補本頁本地化。
- 新增僅 Desktop 綜合查詢載入的 Partial／JS；原 PWA／Detail DOM 及 JS 保持原樣。
- Controller、Service、DTO、Query Core、DB／SQL／Migration／Snapshot 未修改。未 Build、Run、Runtime Test 或部署，待使用者 Visual Studio Build 驗收。
- Razor Fix：_DesktopIndex 迴圈變數 section 改為 resultKind，避免 @section 被解析成 Razor 指令（RZ2005／RZ1011）；未執行 Build。
- 詳見 Documentation/658_StockLookup_WebIndexUiStandardization_20261009.md。

## 658 Stock Lookup Closure Fix — 2026-10-09

- 唯一 Baseline：658Test.Procurix_StockLookup_From658_20261009 (1).zip。
- Layer Detail 顯示現址／Balance 所在 Level 的 Retired Bin Card，保留唯讀異常警告與 Drill-down；一般搜尋繼續排除 Retired。
- Opening Trace 依 Foundation.Manage；Capture／Formal Receive Trace 依 Foundation.Manage＋Capture.Use，既有 Controller／附件保護不變。
- PWA Recent Section 僅 Home／Recent 顯示，Detail／Scan 不重複；沿用唯一既有 Footer。
- SQLFix02 已由使用者於 Test DB 執行成功；指定包內既有權限 SQL 的 65890 同步為最終 6580，無新增 SQL／DB 異動。
- VERSION=658；未 Build、Run、Runtime Test、部署、執行 SQL 或 Cleanup，待 Visual Studio Build 驗收。
- 詳見 Documentation/658_StockLookup_ClosureFix_20261009.md。

## 658 Stock Lookup — 2026-10-09

- Web／PWA 共用唯讀庫存查詢，依 SKU／Level／Bin 查詢，保留狀態與 SKU Base Unit。
- Web 伺服器分頁、QR／單張標籤；PWA 直式 Card、分批載入、掃描與最近查詢，沿用既有 Shell／Footer。
- 新增 Inventory.StockLookup.Use，來源摘要不擴張原始檔案與 AI 權限。
- SQLFix02（既有權限補充 SQL，SortOrder=6580）已由使用者於 Test DB 執行成功；VERSION 保持 658，程式待 Visual Studio Build 驗收。
- 詳見 Documentation/658_StockLookup_20261009.md。

## 658 Navigation Fix — 2026-10-08

- 倉庫／儲位入口先到 Foundation 唯讀管理清單，再使用既有建立表單。
- 既有倉儲總覽及管理頁補三個權限保護的管理 Card；修正 Active 與 Breadcrumb。
- 補箱子管理本地化、說明及空資料提示；Bin 操作實作維持原版本。
- VERSION 維持 658；無 DB／Seed／Migration／SQL／部署變更，未 Build、Run 或測試。

# 658 — Inventory Capture Formal Batch Receive Conversion (2026-10-08)

- Shared Receive posting for Office conversion and existing PWA Direct Receive; opening retains OpeningBalance.
- Atomic conversion, source trace, session finalization, workflow history, preview and authorized Print/PDF.
- Manual 658 SQL adds Receive vocabulary/protection/numbering; no migration or automatic execution.
- Delivery is statically reviewed only; Visual Studio Build/Run/Test remains with the user.

## 657 Fix02 — Inventory Location & Movable Bin Refactor — 2026-10-07

固定 Location 到 Level，箱子獨立使用 WarehouseBin。統一 Inventory／Capture／Opening／PWA／Office／Handwritten 的 Location 與 nullable Bin 維度；加入搬箱、退役、原 ID 重新啟用、Audit 與搬移後原入庫沖銷阻擋。Phase 1／Phase 2 僅為工作階段，VERSION 保持 657，658 Formal Batch Receive 未開始。
依專案既有 Entity Model／EF Configuration 核對，不新增或修改 Migration／Snapshot，本工作階段沒有 DB Schema 或 SQL 修改／執行。依指示未 Build、Run、實際測試、部署。詳見 Documentation/657_Fix02_Phase2_InventoryLocationMovableBinApplicationRefactor_20261007.md。

